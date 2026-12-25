using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace SwiftFinder
{
    public class PortableDeviceInfo
    {
        public string Name { get; set; }
        public string TypeLabel { get; set; }
        public string ShellPath { get; set; }
    }

    /// <summary>
    /// Native Windows Shell COM (Shell.Application) bridge for USB MTP / WPD portable devices
    /// (Android smartphones, Samsung Galaxy, iPhones, tablets, cameras) without drive letters.
    /// Runs safely on STA threads so slow USB MTP transfers never freeze the WPF UI.
    /// </summary>
    public static class PortableDeviceService
    {
        private static readonly Dictionary<string, string> PathToFriendlyName = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly Dictionary<string, string> PathToParentPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        private static readonly object CacheLock = new object();

        public static bool IsMtpPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            return path.StartsWith("::", StringComparison.Ordinal) ||
                   path.StartsWith(@"\\?\usb#", StringComparison.OrdinalIgnoreCase) ||
                   path.IndexOf(@"\\?\usb#", StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static string GetFriendlyName(string shellPath)
        {
            if (string.IsNullOrEmpty(shellPath)) return "기기";
            lock (CacheLock)
            {
                string name;
                if (PathToFriendlyName.TryGetValue(shellPath, out name) && !string.IsNullOrEmpty(name))
                {
                    return name;
                }
            }
            int lastSlash = shellPath.LastIndexOf('\\');
            if (lastSlash >= 0 && lastSlash < shellPath.Length - 1)
            {
                string tail = shellPath.Substring(lastSlash + 1);
                if (!tail.StartsWith("{") && !tail.StartsWith("::")) return tail;
            }
            return "연결된 기기";
        }

        public static string GetParentPath(string shellPath)
        {
            if (string.IsNullOrEmpty(shellPath)) return null;
            lock (CacheLock)
            {
                string parent;
                if (PathToParentPath.TryGetValue(shellPath, out parent))
                {
                    return parent;
                }
            }
            return null;
        }

        public static List<Tuple<string, string>> GetBreadcrumbChain(string shellPath)
        {
            // Returns ordered list of (DisplayName, ShellPath) from device root down to shellPath
            List<Tuple<string, string>> chain = new List<Tuple<string, string>>();
            HashSet<string> visited = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            string curr = shellPath;
            int guard = 0;

            while (!string.IsNullOrEmpty(curr) && guard < 32 && !visited.Contains(curr))
            {
                visited.Add(curr);
                chain.Add(Tuple.Create(GetFriendlyName(curr), curr));
                curr = GetParentPath(curr);
                guard++;
            }

            chain.Reverse();
            return chain;
        }

        private static void RegisterNode(string path, string friendlyName, string parentPath)
        {
            if (string.IsNullOrEmpty(path)) return;
            lock (CacheLock)
            {
                if (!string.IsNullOrEmpty(friendlyName)) PathToFriendlyName[path] = friendlyName.Trim();
                if (!string.IsNullOrEmpty(parentPath)) PathToParentPath[path] = parentPath;
            }
        }

        private static Task<T> RunOnStaAsync<T>(Func<T> func)
        {
            TaskCompletionSource<T> tcs = new TaskCompletionSource<T>();
            Thread t = new Thread(new ThreadStart(delegate
            {
                try
                {
                    T res = func();
                    tcs.TrySetResult(res);
                }
                catch (Exception ex)
                {
                    tcs.TrySetException(ex);
                }
            }));
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
            return tcs.Task;
        }

        private static object CreateShellApp()
        {
            Type shellType = Type.GetTypeFromProgID("Shell.Application");
            if (shellType == null) return null;
            return Activator.CreateInstance(shellType);
        }

        private static object InvokeMethod(object target, string name, params object[] args)
        {
            if (target == null) return null;
            return target.GetType().InvokeMember(name, BindingFlags.InvokeMethod, null, target, args);
        }

        private static object GetProp(object target, string name)
        {
            if (target == null) return null;
            return target.GetType().InvokeMember(name, BindingFlags.GetProperty, null, target, null);
        }

        // ============================================================
        // Discover Connected USB Phones / MTP Devices (This PC = 17)
        // ============================================================
        public static List<PortableDeviceInfo> GetConnectedDevicesSync()
        {
            List<PortableDeviceInfo> list = new List<PortableDeviceInfo>();
            try
            {
                object shell = CreateShellApp();
                if (shell == null) return list;
                object myPc = InvokeMethod(shell, "NameSpace", 17); // ssfDRIVES (This PC)
                if (myPc == null) return list;
                object itemsObj = InvokeMethod(myPc, "Items");
                if (itemsObj == null) return list;
                int count = Convert.ToInt32(GetProp(itemsObj, "Count"));

                for (int i = 0; i < count; i++)
                {
                    object item = InvokeMethod(itemsObj, "Item", i);
                    if (item == null) continue;
                    try
                    {
                        bool isFs = Convert.ToBoolean(GetProp(item, "IsFileSystem"));
                        bool isFolder = Convert.ToBoolean(GetProp(item, "IsFolder"));
                        if (!isFs && isFolder)
                        {
                            string rawName = Convert.ToString(GetProp(item, "Name")) ?? "휴대용 기기";
                            string name = rawName.Trim();
                            string typeStr = Convert.ToString(GetProp(item, "Type")) ?? "휴대용 기기";
                            string path = Convert.ToString(GetProp(item, "Path")) ?? "";

                            if (!string.IsNullOrEmpty(path))
                            {
                                RegisterNode(path, name, null);
                                list.Add(new PortableDeviceInfo
                                {
                                    Name = name,
                                    TypeLabel = typeStr,
                                    ShellPath = path
                                });
                            }
                        }
                    }
                    catch { }
                }
            }
            catch { }
            return list;
        }

        public static Task<List<PortableDeviceInfo>> GetConnectedDevicesAsync()
        {
            return RunOnStaAsync<List<PortableDeviceInfo>>(delegate { return GetConnectedDevicesSync(); });
        }

        // ============================================================
        // Enumerate MTP Device / Subfolder Contents
        // ============================================================
        public static Task<DirectoryScanResult> EnumerateShellFolderAsync(string shellPath)
        {
            return RunOnStaAsync<DirectoryScanResult>(delegate
            {
                DirectoryScanResult res = new DirectoryScanResult();
                Stopwatch sw = Stopwatch.StartNew();
                try
                {
                    object shell = CreateShellApp();
                    if (shell == null)
                    {
                        res.ErrorMessage = "Windows Shell COM을 초기화할 수 없습니다.";
                        return res;
                    }

                    object folder = InvokeMethod(shell, "NameSpace", shellPath);
                    if (folder == null)
                    {
                        res.ErrorMessage = "기기에 연결할 수 없거나 연결이 해제되었습니다.";
                        return res;
                    }

                    object itemsObj = InvokeMethod(folder, "Items");
                    if (itemsObj != null)
                    {
                        int count = Convert.ToInt32(GetProp(itemsObj, "Count"));
                        for (int i = 0; i < count; i++)
                        {
                            object item = InvokeMethod(itemsObj, "Item", i);
                            if (item == null) continue;
                            try
                            {
                                string name = (Convert.ToString(GetProp(item, "Name")) ?? "").Trim();
                                if (string.IsNullOrEmpty(name)) continue;

                                string childPath = Convert.ToString(GetProp(item, "Path")) ?? "";
                                bool isFolder = Convert.ToBoolean(GetProp(item, "IsFolder"));
                                string typeLabel = Convert.ToString(GetProp(item, "Type")) ?? "";

                                long size = 0;
                                try
                                {
                                    object szObj = GetProp(item, "Size");
                                    if (szObj != null) size = Convert.ToInt64(szObj);
                                }
                                catch { }

                                DateTime modified = DateTime.MinValue;
                                try
                                {
                                    object modObj = GetProp(item, "ModifyDate");
                                    if (modObj is DateTime)
                                    {
                                        DateTime dt = (DateTime)modObj;
                                        if (dt.Year > 1970) modified = dt;
                                    }
                                }
                                catch { }

                                string ext = isFolder ? "" : Path.GetExtension(name);
                                FileCategory cat = FileService.Classify(isFolder, ext);

                                RegisterNode(childPath, name, shellPath);

                                res.Items.Add(new FileItem
                                {
                                    Name = name,
                                    FullPath = childPath,
                                    Extension = ext,
                                    IsDirectory = isFolder,
                                    IsHidden = false,
                                    Size = isFolder ? 0 : size,
                                    Modified = modified,
                                    Created = modified,
                                    Category = cat,
                                    TypeLabel = string.IsNullOrEmpty(typeLabel) ? FileService.GetTypeLabel(isFolder, ext, cat) : typeLabel,
                                    Icon = IconFactory.GetCategoryIcon(cat)
                                });
                            }
                            catch { }
                        }
                    }
                }
                catch (Exception ex)
                {
                    res.ErrorMessage = "기기 폴더를 읽는 중 오류가 발생했습니다: " + ex.Message;
                }

                sw.Stop();
                res.ElapsedMs = sw.Elapsed.TotalMilliseconds;
                return res;
            });
        }

        // ============================================================
        // Copy PC -> MTP Phone
        // ============================================================
        public static Task<int> CopyLocalFilesToMtpAsync(IEnumerable<string> localPaths, string destMtpFolderPath)
        {
            List<string> sources = new List<string>(localPaths);
            return RunOnStaAsync<int>(delegate
            {
                int count = 0;
                object shell = CreateShellApp();
                object destFolder = InvokeMethod(shell, "NameSpace", destMtpFolderPath);
                if (destFolder == null) return 0;

                foreach (string src in sources)
                {
                    if (!File.Exists(src) && !Directory.Exists(src)) continue;
                    InvokeMethod(destFolder, "CopyHere", src, 16); // 16 = FOF_NOCONFIRMATION
                    count++;
                }
                return count;
            });
        }

        // ============================================================
        // Copy MTP Phone -> Local PC Folder (or Temp for Open/Preview)
        // ============================================================
        public static Task<int> CopyMtpItemsToLocalAsync(string sourceMtpParentPath, List<string> itemNames, string destLocalDir)
        {
            return RunOnStaAsync<int>(delegate
            {
                if (!Directory.Exists(destLocalDir)) Directory.CreateDirectory(destLocalDir);
                object shell = CreateShellApp();
                object srcFolder = InvokeMethod(shell, "NameSpace", sourceMtpParentPath);
                object dstFolder = InvokeMethod(shell, "NameSpace", destLocalDir);
                if (srcFolder == null || dstFolder == null) return 0;

                int count = 0;
                foreach (string name in itemNames)
                {
                    object item = InvokeMethod(srcFolder, "ParseName", name);
                    if (item != null)
                    {
                        InvokeMethod(dstFolder, "CopyHere", item, 16);
                        count++;
                    }
                }
                return count;
            });
        }

        public static Task<string> CopySingleMtpFileToTempAsync(string sourceMtpParentPath, string fileName)
        {
            return RunOnStaAsync<string>(delegate
            {
                string tempDir = Path.Combine(Path.GetTempPath(), "SwiftFinder_MTP");
                if (!Directory.Exists(tempDir)) Directory.CreateDirectory(tempDir);

                string targetPath = Path.Combine(tempDir, fileName);
                try { if (File.Exists(targetPath)) File.Delete(targetPath); } catch { }

                object shell = CreateShellApp();
                object srcFolder = InvokeMethod(shell, "NameSpace", sourceMtpParentPath);
                object dstFolder = InvokeMethod(shell, "NameSpace", tempDir);
                if (srcFolder == null || dstFolder == null) return null;

                object item = InvokeMethod(srcFolder, "ParseName", fileName);
                if (item == null) return null;

                InvokeMethod(dstFolder, "CopyHere", item, 16 | 4); // silent overwrite in temp
                for (int i = 0; i < 60; i++)
                {
                    if (File.Exists(targetPath)) return targetPath;
                    Thread.Sleep(50);
                }
                return File.Exists(targetPath) ? targetPath : null;
            });
        }

        public static Task<bool> CreateFolderInMtpAsync(string destMtpFolderPath, string folderName)
        {
            return RunOnStaAsync<bool>(delegate
            {
                object shell = CreateShellApp();
                object folder = InvokeMethod(shell, "NameSpace", destMtpFolderPath);
                if (folder == null) return false;
                InvokeMethod(folder, "NewFolder", folderName);
                return true;
            });
        }

        public static Task<bool> DeleteMtpItemAsync(string parentMtpPath, string itemName)
        {
            return RunOnStaAsync<bool>(delegate
            {
                object shell = CreateShellApp();
                object folder = InvokeMethod(shell, "NameSpace", parentMtpPath);
                if (folder == null) return false;
                object item = InvokeMethod(folder, "ParseName", itemName);
                if (item == null) return false;
                InvokeMethod(item, "InvokeVerb", "delete");
                return true;
            });
        }
    }
}
