using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using Microsoft.VisualBasic.FileIO;

namespace SwiftFinder
{
    public class DirectoryScanResult
    {
        public List<FileItem> Items { get; set; }
        public double ElapsedMs { get; set; }
        public string ErrorMessage { get; set; }

        public DirectoryScanResult()
        {
            Items = new List<FileItem>();
        }
    }

    public static class FileService
    {
        private static readonly HashSet<string> ImageExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".png", ".jpg", ".jpeg", ".gif", ".bmp", ".webp", ".ico", ".tiff", ".tif", ".svg", ".heic" };

        private static readonly HashSet<string> VideoExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mkv", ".avi", ".mov", ".wmv", ".webm", ".flv", ".m4v", ".ts" };

        private static readonly HashSet<string> AudioExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".mp3", ".wav", ".flac", ".aac", ".ogg", ".m4a", ".wma", ".opus" };

        private static readonly HashSet<string> CodeExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".cs", ".js", ".ts", ".tsx", ".jsx", ".py", ".java", ".cpp", ".c", ".h", ".hpp", ".rs", ".go", ".html", ".css", ".scss", ".json", ".xml", ".yaml", ".yml", ".toml", ".sh", ".ps1", ".bat", ".cmd", ".sql", ".kt", ".swift", ".php", ".rb", ".lua", ".vue", ".svelte", ".env", ".gitignore" };

        private static readonly HashSet<string> DocExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".txt", ".md", ".doc", ".docx", ".rtf", ".hwp", ".hwpx", ".odt", ".log", ".ini", ".cfg" };

        private static readonly HashSet<string> ArchiveExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".zip", ".rar", ".7z", ".tar", ".gz", ".bz2", ".xz", ".iso", ".cab", ".mcworld", ".jar", ".apk" };

        private static readonly HashSet<string> ExeExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".exe", ".msi", ".msix", ".appx", ".dll", ".sys" };

        private static readonly HashSet<string> SheetExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".xls", ".xlsx", ".csv", ".ods" };

        private static readonly HashSet<string> SlideExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".ppt", ".pptx", ".key", ".odp" };

        private static readonly HashSet<string> TextPreviewExts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        { ".txt", ".md", ".json", ".xml", ".yaml", ".yml", ".toml", ".log", ".ini", ".cfg", ".csv", ".cs", ".js", ".ts", ".tsx", ".jsx", ".py", ".java", ".cpp", ".c", ".h", ".rs", ".go", ".html", ".css", ".scss", ".sh", ".ps1", ".bat", ".cmd", ".sql", ".kt", ".swift", ".php", ".rb", ".lua", ".env", ".gitignore", ".url" };

        public static bool IsPreviewableImage(string ext)
        {
            if (string.IsNullOrEmpty(ext)) return false;
            return ext.Equals(".png", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".bmp", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".gif", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".ico", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".tif", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".tiff", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsPreviewableText(string ext)
        {
            return !string.IsNullOrEmpty(ext) && TextPreviewExts.Contains(ext);
        }

        public static FileCategory Classify(bool isDirectory, string ext)
        {
            if (isDirectory) return FileCategory.Folder;
            if (string.IsNullOrEmpty(ext)) return FileCategory.Other;
            if (ext.Equals(".pdf", StringComparison.OrdinalIgnoreCase)) return FileCategory.Pdf;
            if (ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) || ext.Equals(".url", StringComparison.OrdinalIgnoreCase)) return FileCategory.Shortcut;
            if (ImageExts.Contains(ext)) return FileCategory.Image;
            if (VideoExts.Contains(ext)) return FileCategory.Video;
            if (AudioExts.Contains(ext)) return FileCategory.Audio;
            if (CodeExts.Contains(ext)) return FileCategory.Code;
            if (DocExts.Contains(ext)) return FileCategory.Document;
            if (SheetExts.Contains(ext)) return FileCategory.Spreadsheet;
            if (SlideExts.Contains(ext)) return FileCategory.Presentation;
            if (ArchiveExts.Contains(ext)) return FileCategory.Archive;
            if (ExeExts.Contains(ext)) return FileCategory.Executable;
            return FileCategory.Other;
        }

        public static string GetTypeLabel(bool isDirectory, string ext, FileCategory cat)
        {
            if (isDirectory) return "폴더";
            if (string.IsNullOrEmpty(ext)) return "파일";
            string upper = ext.TrimStart('.').ToUpperInvariant();
            switch (cat)
            {
                case FileCategory.Image: return upper + " 이미지";
                case FileCategory.Video: return upper + " 동영상";
                case FileCategory.Audio: return upper + " 오디오";
                case FileCategory.Pdf: return "PDF 문서";
                case FileCategory.Document: return upper + " 문서";
                case FileCategory.Code: return upper + " 코드";
                case FileCategory.Spreadsheet: return upper + " 시트";
                case FileCategory.Presentation: return upper + " 프레젠테이션";
                case FileCategory.Archive: return upper + " 압축 파일";
                case FileCategory.Executable: return upper == "EXE" ? "응용 프로그램" : upper + " 파일";
                case FileCategory.Shortcut: return "바로 가기";
                default: return upper + " 파일";
            }
        }

        public static DirectoryScanResult EnumerateDirectoryFast(string directoryPath, bool includeHidden)
        {
            DirectoryScanResult result = new DirectoryScanResult();
            Stopwatch sw = Stopwatch.StartNew();

            if (string.IsNullOrWhiteSpace(directoryPath))
            {
                result.ErrorMessage = "경로가 비어 있습니다.";
                return result;
            }

            string normalized = directoryPath.TrimEnd('\\');
            if (normalized.Length == 2 && normalized[1] == ':') normalized += "\\";

            string searchPattern = normalized.EndsWith("\\") ? normalized + "*" : normalized + "\\*";
            if (searchPattern.Length > 248 && !searchPattern.StartsWith(@"\\?\")) searchPattern = @"\\?\" + searchPattern;

            NativeWin32.WIN32_FIND_DATAW findData;
            IntPtr hFind = NativeWin32.FindFirstFileExW(
                searchPattern,
                NativeWin32.FINDEX_INFO_LEVELS.FindExInfoBasic,
                out findData,
                NativeWin32.FINDEX_SEARCH_OPS.FindExSearchNameMatch,
                IntPtr.Zero,
                NativeWin32.FIND_FIRST_EX_LARGE_FETCH);

            if (hFind == new IntPtr(NativeWin32.INVALID_HANDLE_VALUE))
            {
                int err = System.Runtime.InteropServices.Marshal.GetLastWin32Error();
                if (err == 5) result.ErrorMessage = "이 폴더에 접근할 권한이 없습니다.";
                else if (err == 2 || err == 3) result.ErrorMessage = "경로를 찾을 수 없습니다.";
                else result.ErrorMessage = "폴더를 열 수 없습니다. (오류 코드: " + err + ")";
                sw.Stop();
                result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
                return result;
            }

            string basePrefix = normalized.EndsWith("\\") ? normalized : normalized + "\\";
            try
            {
                do
                {
                    string name = findData.cFileName;
                    if (name == "." || name == "..") continue;

                    bool isHidden = (findData.dwFileAttributes & NativeWin32.FILE_ATTRIBUTE_HIDDEN) != 0 ||
                                    (findData.dwFileAttributes & NativeWin32.FILE_ATTRIBUTE_SYSTEM) != 0;
                    if (!includeHidden && isHidden) continue;

                    bool isDir = (findData.dwFileAttributes & NativeWin32.FILE_ATTRIBUTE_DIRECTORY) != 0;
                    string ext = isDir ? "" : Path.GetExtension(name);
                    FileCategory cat = Classify(isDir, ext);

                    result.Items.Add(new FileItem
                    {
                        Name = name,
                        FullPath = basePrefix + name,
                        Extension = ext,
                        IsDirectory = isDir,
                        IsHidden = isHidden,
                        Size = isDir ? 0 : NativeWin32.CombineFileSize(findData.nFileSizeHigh, findData.nFileSizeLow),
                        Modified = NativeWin32.FileTimeToDateTime(findData.ftLastWriteTime),
                        Created = NativeWin32.FileTimeToDateTime(findData.ftCreationTime),
                        Category = cat,
                        TypeLabel = GetTypeLabel(isDir, ext, cat),
                        Icon = IconFactory.GetCategoryIcon(cat)
                    });
                }
                while (NativeWin32.FindNextFileW(hFind, out findData));
            }
            finally
            {
                NativeWin32.FindClose(hFind);
            }

            sw.Stop();
            result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
            return result;
        }

        public static List<FileItem> SortItems(List<FileItem> items, SortField sortField, bool ascending)
        {
            List<FileItem> copy = new List<FileItem>(items);
            copy.Sort(delegate(FileItem a, FileItem b)
            {
                if (a.IsDirectory != b.IsDirectory) return a.IsDirectory ? -1 : 1;
                int cmp = 0;
                switch (sortField)
                {
                    case SortField.Name: cmp = NativeWin32.StrCmpLogicalW(a.Name, b.Name); break;
                    case SortField.Modified: cmp = DateTime.Compare(a.Modified, b.Modified); break;
                    case SortField.Size: cmp = a.Size.CompareTo(b.Size); break;
                    case SortField.Type: cmp = string.Compare(a.TypeLabel, b.TypeLabel, StringComparison.CurrentCultureIgnoreCase); break;
                }
                if (cmp == 0) cmp = NativeWin32.StrCmpLogicalW(a.Name, b.Name);
                return ascending ? cmp : -cmp;
            });
            return copy;
        }

        public static Task<DirectoryScanResult> DeepSearchAsync(string rootPath, string query, bool includeHidden, CancellationToken ct, int maxResults)
        {
            return Task.Run(delegate
            {
                DirectoryScanResult result = new DirectoryScanResult();
                Stopwatch sw = Stopwatch.StartNew();
                if (string.IsNullOrWhiteSpace(query) || string.IsNullOrWhiteSpace(rootPath)) return result;

                Queue<string> queue = new Queue<string>();
                queue.Enqueue(rootPath.TrimEnd('\\'));
                string q = query.Trim();

                while (queue.Count > 0 && result.Items.Count < maxResults)
                {
                    if (ct.IsCancellationRequested) break;
                    string current = queue.Dequeue();
                    string dirPrefix = current.Length == 2 && current[1] == ':' ? current + "\\" : current + "\\";
                    string pattern = dirPrefix + "*";
                    if (pattern.Length > 248 && !pattern.StartsWith(@"\\?\")) pattern = @"\\?\" + pattern;

                    NativeWin32.WIN32_FIND_DATAW findData;
                    IntPtr hFind = NativeWin32.FindFirstFileExW(
                        pattern,
                        NativeWin32.FINDEX_INFO_LEVELS.FindExInfoBasic,
                        out findData,
                        NativeWin32.FINDEX_SEARCH_OPS.FindExSearchNameMatch,
                        IntPtr.Zero,
                        NativeWin32.FIND_FIRST_EX_LARGE_FETCH);
                    if (hFind == new IntPtr(NativeWin32.INVALID_HANDLE_VALUE)) continue;

                    try
                    {
                        do
                        {
                            if (ct.IsCancellationRequested) break;
                            string name = findData.cFileName;
                            if (name == "." || name == "..") continue;

                            bool isHidden = (findData.dwFileAttributes & NativeWin32.FILE_ATTRIBUTE_HIDDEN) != 0 ||
                                            (findData.dwFileAttributes & NativeWin32.FILE_ATTRIBUTE_SYSTEM) != 0;
                            if (!includeHidden && isHidden) continue;

                            bool isDir = (findData.dwFileAttributes & NativeWin32.FILE_ATTRIBUTE_DIRECTORY) != 0;
                            bool isReparse = (findData.dwFileAttributes & NativeWin32.FILE_ATTRIBUTE_REPARSE_POINT) != 0;
                            string fullPath = dirPrefix + name;

                            if (name.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0)
                            {
                                string ext = isDir ? "" : Path.GetExtension(name);
                                FileCategory cat = Classify(isDir, ext);
                                string rel = current.Length > rootPath.Length ? current.Substring(rootPath.Length).TrimStart('\\') : "";
                                result.Items.Add(new FileItem
                                {
                                    Name = name,
                                    FullPath = fullPath,
                                    Extension = ext,
                                    IsDirectory = isDir,
                                    IsHidden = isHidden,
                                    Size = isDir ? 0 : NativeWin32.CombineFileSize(findData.nFileSizeHigh, findData.nFileSizeLow),
                                    Modified = NativeWin32.FileTimeToDateTime(findData.ftLastWriteTime),
                                    Created = NativeWin32.FileTimeToDateTime(findData.ftCreationTime),
                                    Category = cat,
                                    TypeLabel = string.IsNullOrEmpty(rel) ? GetTypeLabel(isDir, ext, cat) : rel,
                                    RelativeFolderHint = rel,
                                    Icon = IconFactory.GetCategoryIcon(cat)
                                });
                                if (result.Items.Count >= maxResults) break;
                            }

                            if (isDir && !isReparse) queue.Enqueue(fullPath);
                        }
                        while (NativeWin32.FindNextFileW(hFind, out findData));
                    }
                    finally { NativeWin32.FindClose(hFind); }
                }

                sw.Stop();
                result.ElapsedMs = sw.Elapsed.TotalMilliseconds;
                return result;
            }, ct);
        }

        public static List<SidebarLocation> GetFavoriteLocations(List<string> pinnedFolders)
        {
            List<SidebarLocation> list = new List<SidebarLocation>();
            string userProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            AddIfExists(list, "홈", userProfile, "home", false);
            AddIfExists(list, "바탕 화면", NativeWin32.GetKnownFolderPath(NativeWin32.FOLDERID_Desktop) ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop), "desktop", false);
            AddIfExists(list, "다운로드", NativeWin32.GetKnownFolderPath(NativeWin32.FOLDERID_Downloads), "download", false);
            AddIfExists(list, "문서", NativeWin32.GetKnownFolderPath(NativeWin32.FOLDERID_Documents) ?? Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "document", false);
            AddIfExists(list, "사진", NativeWin32.GetKnownFolderPath(NativeWin32.FOLDERID_Pictures), "image", false);
            AddIfExists(list, "음악", NativeWin32.GetKnownFolderPath(NativeWin32.FOLDERID_Music), "music", false);
            AddIfExists(list, "동영상", NativeWin32.GetKnownFolderPath(NativeWin32.FOLDERID_Videos), "video", false);

            string oneDrive = Environment.GetEnvironmentVariable("OneDrive");
            if (!string.IsNullOrEmpty(oneDrive) && Directory.Exists(oneDrive)) AddIfExists(list, "OneDrive", oneDrive, "cloud", false);

            if (pinnedFolders != null)
            {
                foreach (string p in pinnedFolders)
                {
                    if (!string.IsNullOrEmpty(p) && Directory.Exists(p))
                    {
                        bool existsAlready = list.Any(delegate(SidebarLocation s) { return string.Equals(s.Path, p, StringComparison.OrdinalIgnoreCase); });
                        if (!existsAlready)
                        {
                            string folderName = Path.GetFileName(p.TrimEnd('\\'));
                            if (string.IsNullOrEmpty(folderName)) folderName = p;
                            list.Add(new SidebarLocation { Label = folderName, Path = p, IconKey = "pin", IsPinned = true });
                        }
                    }
                }
            }
            return list;
        }

        private static void AddIfExists(List<SidebarLocation> list, string label, string path, string iconKey, bool isPinned)
        {
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
            {
                list.Add(new SidebarLocation { Label = label, Path = path, IconKey = iconKey, IsPinned = isPinned });
            }
        }

        public static List<SidebarLocation> GetDriveLocations()
        {
            List<SidebarLocation> list = new List<SidebarLocation>();
            try
            {
                foreach (DriveInfo d in DriveInfo.GetDrives())
                {
                    if (!d.IsReady) continue;
                    string vol = string.IsNullOrWhiteSpace(d.VolumeLabel) ? "로컬 디스크" : d.VolumeLabel;
                    string letter = d.Name.TrimEnd('\\');
                    long total = d.TotalSize;
                    long free = d.AvailableFreeSpace;
                    double ratio = total > 0 ? (double)(total - free) / total : 0;

                    list.Add(new SidebarLocation
                    {
                        Label = vol + " (" + letter + ")",
                        Path = d.Name,
                        IconKey = "drive",
                        IsDrive = true,
                        UsedRatio = ratio,
                        Subtitle = FileItem.FormatBytes(free) + " 사용 가능 / " + FileItem.FormatBytes(total)
                    });
                }
            }
            catch { }
            return list;
        }

        public static void SetClipboardFiles(IEnumerable<string> paths, bool isCut)
        {
            StringCollection sc = new StringCollection();
            foreach (string p in paths) sc.Add(p);
            if (sc.Count == 0) return;

            DataObject data = new DataObject();
            data.SetFileDropList(sc);
            byte[] dropEffect = new byte[] { (byte)(isCut ? 2 : 5), 0, 0, 0 };
            data.SetData("Preferred DropEffect", new MemoryStream(dropEffect));
            Clipboard.SetDataObject(data, true);
        }

        public static List<string> GetClipboardFiles(out bool isCut)
        {
            isCut = false;
            List<string> result = new List<string>();
            try
            {
                if (Clipboard.ContainsFileDropList())
                {
                    foreach (string s in Clipboard.GetFileDropList()) result.Add(s);
                    IDataObject data = Clipboard.GetDataObject();
                    if (data != null && data.GetDataPresent("Preferred DropEffect"))
                    {
                        MemoryStream ms = data.GetData("Preferred DropEffect") as MemoryStream;
                        if (ms != null && ms.Length >= 1 && ms.ReadByte() == 2) isCut = true;
                    }
                }
            }
            catch { }
            return result;
        }

        public static string GetUniquePath(string targetPath, bool isDirectory)
        {
            if (isDirectory ? !Directory.Exists(targetPath) : !File.Exists(targetPath)) return targetPath;
            string dir = Path.GetDirectoryName(targetPath);
            string baseName = isDirectory ? Path.GetFileName(targetPath) : Path.GetFileNameWithoutExtension(targetPath);
            string ext = isDirectory ? "" : Path.GetExtension(targetPath);

            int counter = 1;
            while (true)
            {
                string candidate = Path.Combine(dir, string.Format("{0} ({1}){2}", baseName, counter, ext));
                if (isDirectory ? !Directory.Exists(candidate) : !File.Exists(candidate)) return candidate;
                counter++;
            }
        }

        public static int PasteFiles(IEnumerable<string> sources, string destDir, bool isCut)
        {
            int count = 0;
            foreach (string src in sources)
            {
                if (string.IsNullOrEmpty(src)) continue;
                bool isDir = Directory.Exists(src);
                bool isFile = File.Exists(src);
                if (!isDir && !isFile) continue;

                string name = Path.GetFileName(src.TrimEnd('\\'));
                string target = Path.Combine(destDir, name);
                if (isDir && destDir.StartsWith(src, StringComparison.OrdinalIgnoreCase)) continue;

                if (isCut)
                {
                    if (string.Equals(src, target, StringComparison.OrdinalIgnoreCase)) continue;
                    target = GetUniquePath(target, isDir);
                    if (isDir) FileSystem.MoveDirectory(src, target, UIOption.OnlyErrorDialogs);
                    else FileSystem.MoveFile(src, target, UIOption.OnlyErrorDialogs);
                    count++;
                }
                else
                {
                    target = GetUniquePath(target, isDir);
                    if (isDir) CopyDirectoryRecursive(src, target);
                    else File.Copy(src, target, false);
                    count++;
                }
            }
            return count;
        }

        private static void CopyDirectoryRecursive(string sourceDir, string destDir)
        {
            Directory.CreateDirectory(destDir);
            foreach (string file in Directory.GetFiles(sourceDir)) File.Copy(file, Path.Combine(destDir, Path.GetFileName(file)), true);
            foreach (string subDir in Directory.GetDirectories(sourceDir)) CopyDirectoryRecursive(subDir, Path.Combine(destDir, Path.GetFileName(subDir)));
        }

        public static int DeleteItems(IEnumerable<FileItem> items, bool permanent)
        {
            int count = 0;
            RecycleOption opt = permanent ? RecycleOption.DeletePermanently : RecycleOption.SendToRecycleBin;
            foreach (FileItem item in items)
            {
                if (item.IsDirectory && Directory.Exists(item.FullPath))
                {
                    FileSystem.DeleteDirectory(item.FullPath, UIOption.OnlyErrorDialogs, opt);
                    count++;
                }
                else if (!item.IsDirectory && File.Exists(item.FullPath))
                {
                    FileSystem.DeleteFile(item.FullPath, UIOption.OnlyErrorDialogs, opt);
                    count++;
                }
            }
            return count;
        }

        public static string ReadTextPreview(string filePath, int maxBytes)
        {
            try
            {
                using (FileStream fs = new FileStream(filePath, System.IO.FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    int len = (int)Math.Min(fs.Length, maxBytes);
                    byte[] buffer = new byte[len];
                    int read = fs.Read(buffer, 0, len);
                    int checkLimit = Math.Min(read, 512);
                    for (int i = 0; i < checkLimit; i++) if (buffer[i] == 0) return null;
                    string text = Encoding.UTF8.GetString(buffer, 0, read);
                    if (fs.Length > maxBytes) text += "\n\n... (미리보기 제한: 처음 " + FileItem.FormatBytes(maxBytes) + "만 표시)";
                    return text;
                }
            }
            catch { return null; }
        }

        public static string CreateZipArchive(List<FileItem> items, string destDir)
        {
            if (items == null || items.Count == 0) return null;
            string baseName = items.Count == 1
                ? (items[0].IsDirectory ? items[0].Name : Path.GetFileNameWithoutExtension(items[0].Name))
                : Path.GetFileName(destDir.TrimEnd('\\'));
            if (string.IsNullOrWhiteSpace(baseName)) baseName = "압축파일";

            string zipPath = GetUniquePath(Path.Combine(destDir, baseName + ".zip"), false);
            using (FileStream fs = new FileStream(zipPath, System.IO.FileMode.Create))
            using (ZipArchive archive = new ZipArchive(fs, ZipArchiveMode.Create, false, Encoding.UTF8))
            {
                foreach (FileItem item in items)
                {
                    if (item.IsDirectory) AddDirectoryToZip(archive, item.FullPath, item.Name);
                    else if (File.Exists(item.FullPath)) archive.CreateEntryFromFile(item.FullPath, item.Name, CompressionLevel.Optimal);
                }
            }
            return zipPath;
        }

        private static void AddDirectoryToZip(ZipArchive archive, string dirPath, string entryRoot)
        {
            string[] files = Directory.GetFiles(dirPath);
            string[] dirs = Directory.GetDirectories(dirPath);
            if (files.Length == 0 && dirs.Length == 0)
            {
                archive.CreateEntry(entryRoot.Replace('\\', '/') + "/");
                return;
            }
            foreach (string f in files)
            {
                archive.CreateEntryFromFile(f, (entryRoot + "/" + Path.GetFileName(f)).Replace('\\', '/'), CompressionLevel.Optimal);
            }
            foreach (string d in dirs)
            {
                AddDirectoryToZip(archive, d, entryRoot + "/" + Path.GetFileName(d));
            }
        }

        public static string ExtractZipArchive(string zipPath, string destDir, bool createSubfolder)
        {
            string targetRoot = destDir;
            if (createSubfolder)
            {
                targetRoot = GetUniquePath(Path.Combine(destDir, Path.GetFileNameWithoutExtension(zipPath)), true);
                Directory.CreateDirectory(targetRoot);
            }

            string fullTargetRoot = Path.GetFullPath(targetRoot);
            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    string outPath = Path.GetFullPath(Path.Combine(fullTargetRoot, entry.FullName.Replace('/', '\\')));
                    if (!outPath.StartsWith(fullTargetRoot, StringComparison.OrdinalIgnoreCase)) continue;

                    if (string.IsNullOrEmpty(entry.Name)) Directory.CreateDirectory(outPath);
                    else
                    {
                        string parent = Path.GetDirectoryName(outPath);
                        if (!Directory.Exists(parent)) Directory.CreateDirectory(parent);
                        entry.ExtractToFile(GetUniquePath(outPath, false), false);
                    }
                }
            }
            return targetRoot;
        }

        public static string PreviewZipContents(string zipPath, int maxLines)
        {
            try
            {
                using (ZipArchive archive = ZipFile.OpenRead(zipPath))
                {
                    StringBuilder sb = new StringBuilder();
                    int total = archive.Entries.Count;
                    long totalUncompressed = 0;
                    foreach (ZipArchiveEntry e in archive.Entries) totalUncompressed += e.Length;
                    sb.AppendLine(string.Format("총 {0}개 항목 · 압축 해제 시 {1}", total, FileItem.FormatBytes(totalUncompressed)));
                    sb.AppendLine("──────────────────────────");
                    int shown = 0;
                    foreach (ZipArchiveEntry e in archive.Entries)
                    {
                        if (shown >= maxLines) { sb.AppendLine(string.Format("... 외 {0}개 항목", total - shown)); break; }
                        if (string.IsNullOrEmpty(e.Name)) sb.AppendLine("[폴더] " + e.FullName);
                        else sb.AppendLine(string.Format("{0}  ({1})", e.FullName, FileItem.FormatBytes(e.Length)));
                        shown++;
                    }
                    return sb.ToString();
                }
            }
            catch { return "(ZIP 내용을 읽을 수 없습니다)"; }
        }

        public static Task<Tuple<long, int, int>> CalculateFolderSizeAsync(string rootPath, CancellationToken ct)
        {
            return Task.Run(delegate
            {
                long totalBytes = 0;
                int fileCount = 0;
                int dirCount = 0;
                Queue<string> q = new Queue<string>();
                q.Enqueue(rootPath.TrimEnd('\\'));

                while (q.Count > 0)
                {
                    if (ct.IsCancellationRequested) break;
                    string curr = q.Dequeue();
                    string prefix = (curr.Length == 2 && curr[1] == ':') ? curr + "\\" : curr + "\\";
                    string pattern = prefix + "*";
                    if (pattern.Length > 248 && !pattern.StartsWith(@"\\?\")) pattern = @"\\?\" + pattern;

                    NativeWin32.WIN32_FIND_DATAW fd;
                    IntPtr h = NativeWin32.FindFirstFileExW(pattern, NativeWin32.FINDEX_INFO_LEVELS.FindExInfoBasic, out fd, NativeWin32.FINDEX_SEARCH_OPS.FindExSearchNameMatch, IntPtr.Zero, NativeWin32.FIND_FIRST_EX_LARGE_FETCH);
                    if (h == new IntPtr(NativeWin32.INVALID_HANDLE_VALUE)) continue;

                    try
                    {
                        do
                        {
                            if (ct.IsCancellationRequested) break;
                            string name = fd.cFileName;
                            if (name == "." || name == "..") continue;
                            bool isDir = (fd.dwFileAttributes & NativeWin32.FILE_ATTRIBUTE_DIRECTORY) != 0;
                            bool isReparse = (fd.dwFileAttributes & NativeWin32.FILE_ATTRIBUTE_REPARSE_POINT) != 0;
                            if (isDir) { dirCount++; if (!isReparse) q.Enqueue(prefix + name); }
                            else { fileCount++; totalBytes += NativeWin32.CombineFileSize(fd.nFileSizeHigh, fd.nFileSizeLow); }
                        }
                        while (NativeWin32.FindNextFileW(h, out fd));
                    }
                    finally { NativeWin32.FindClose(h); }
                }

                return Tuple.Create(totalBytes, dirCount, fileCount);
            }, ct);
        }

        public static Task<string> ComputeSha256Async(string filePath, CancellationToken ct)
        {
            return Task.Run(delegate
            {
                using (SHA256 sha = SHA256.Create())
                using (FileStream fs = new FileStream(filePath, System.IO.FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 131072))
                {
                    byte[] hash = sha.ComputeHash(fs);
                    if (ct.IsCancellationRequested) return null;
                    StringBuilder sb = new StringBuilder(hash.Length * 2);
                    for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                    return sb.ToString();
                }
            }, ct);
        }

        public static List<Tuple<string, string, bool>> ExecuteBatchRename(List<Tuple<FileItem, string>> renamePlan)
        {
            List<Tuple<string, string, bool>> completed = new List<Tuple<string, string, bool>>();
            List<Tuple<string, string, string, bool>> staged = new List<Tuple<string, string, string, bool>>();

            foreach (Tuple<FileItem, string> pair in renamePlan)
            {
                FileItem item = pair.Item1;
                string targetName = pair.Item2;
                if (string.IsNullOrWhiteSpace(targetName) || string.Equals(item.Name, targetName, StringComparison.Ordinal)) continue;

                string dir = Path.GetDirectoryName(item.FullPath);
                string finalPath = Path.Combine(dir, targetName);
                string tempPath = Path.Combine(dir, ".__sf_tmp_" + Guid.NewGuid().ToString("N"));

                if (item.IsDirectory) Directory.Move(item.FullPath, tempPath);
                else File.Move(item.FullPath, tempPath);
                staged.Add(Tuple.Create(item.FullPath, tempPath, finalPath, item.IsDirectory));
            }

            foreach (Tuple<string, string, string, bool> s in staged)
            {
                string safeFinal = GetUniquePath(s.Item3, s.Item4);
                if (s.Item4) Directory.Move(s.Item2, safeFinal);
                else File.Move(s.Item2, safeFinal);
                completed.Add(Tuple.Create(s.Item1, safeFinal, s.Item4));
            }
            return completed;
        }

        public static FileItem CreateFileItemFromPath(string fullPath)
        {
            bool isDir = Directory.Exists(fullPath);
            bool isFile = !isDir && File.Exists(fullPath);
            if (!isDir && !isFile) return null;

            string name = Path.GetFileName(fullPath.TrimEnd('\\'));
            if (string.IsNullOrEmpty(name)) name = fullPath;
            string ext = isDir ? "" : Path.GetExtension(name);
            FileCategory cat = Classify(isDir, ext);

            FileItem item = new FileItem
            {
                Name = name,
                FullPath = fullPath,
                Extension = ext,
                IsDirectory = isDir,
                Category = cat,
                TypeLabel = GetTypeLabel(isDir, ext, cat),
                Icon = IconFactory.GetCategoryIcon(cat)
            };

            try
            {
                if (isDir) { DirectoryInfo di = new DirectoryInfo(fullPath); item.Modified = di.LastWriteTime; item.Created = di.CreationTime; }
                else { FileInfo fi = new FileInfo(fullPath); item.Size = fi.Length; item.Modified = fi.LastWriteTime; item.Created = fi.CreationTime; }
            }
            catch { }
            return item;
        }

        public static bool MatchesCategoryFilter(FileItem item, CategoryFilter filter)
        {
            if (filter == CategoryFilter.All) return true;
            switch (filter)
            {
                case CategoryFilter.Folder: return item.IsDirectory;
                case CategoryFilter.Image: return item.Category == FileCategory.Image;
                case CategoryFilter.Document:
                    return item.Category == FileCategory.Document || item.Category == FileCategory.Pdf ||
                           item.Category == FileCategory.Spreadsheet || item.Category == FileCategory.Presentation;
                case CategoryFilter.Code: return item.Category == FileCategory.Code;
                case CategoryFilter.Media: return item.Category == FileCategory.Video || item.Category == FileCategory.Audio;
                case CategoryFilter.Archive: return item.Category == FileCategory.Archive;
                default: return true;
            }
        }

        // ============================================================
        // Create Native Windows Desktop Shortcut (.lnk) via WScript.Shell
        // When target is a folder & openInSwiftFinder=true, launches SwiftFinder directly!
        // ============================================================
        public static string CreateDesktopShortcut(string targetPath, string customName, string description, bool openInSwiftFinder)
        {
            string desktop = NativeWin32.GetKnownFolderPath(NativeWin32.FOLDERID_Desktop)
                             ?? Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            if (string.IsNullOrEmpty(desktop) || !Directory.Exists(desktop))
            {
                throw new DirectoryNotFoundException("바탕 화면 폴더를 찾을 수 없습니다.");
            }

            bool isDir = Directory.Exists(targetPath);
            string baseName = customName;
            if (string.IsNullOrWhiteSpace(baseName))
            {
                baseName = isDir
                    ? Path.GetFileName(targetPath.TrimEnd('\\'))
                    : Path.GetFileNameWithoutExtension(targetPath);
                if (string.IsNullOrWhiteSpace(baseName)) baseName = "바로 가기";
                if (!isDir) baseName += " - 바로 가기";
            }

            string lnkPath = GetUniquePath(Path.Combine(desktop, baseName + ".lnk"), false);

            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(shellType);
            object shortcut = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
            Type scType = shortcut.GetType();

            if (openInSwiftFinder && isDir)
            {
                string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                scType.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { exePath });
                scType.InvokeMember("Arguments", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { "\"" + targetPath + "\"" });
                scType.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { Path.GetDirectoryName(exePath) });
                scType.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { exePath + ",0" });
                scType.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { "SwiftFinder로 열기: " + targetPath });
            }
            else
            {
                scType.InvokeMember("TargetPath", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                string workDir = isDir ? targetPath : Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(workDir))
                {
                    scType.InvokeMember("WorkingDirectory", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { workDir });
                }
                if (!string.IsNullOrEmpty(description))
                {
                    scType.InvokeMember("Description", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { description });
                }
                if (File.Exists(targetPath) && targetPath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    scType.InvokeMember("IconLocation", System.Reflection.BindingFlags.SetProperty, null, shortcut, new object[] { targetPath + ",0" });
                }
            }

            scType.InvokeMember("Save", System.Reflection.BindingFlags.InvokeMethod, null, shortcut, null);
            return lnkPath;
        }

        public static string ResolveShortcutTargetFolder(string lnkPath)
        {
            if (string.IsNullOrEmpty(lnkPath) || !lnkPath.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return null;
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                object shell = Activator.CreateInstance(shellType);
                object shortcut = shellType.InvokeMember("CreateShortcut", System.Reflection.BindingFlags.InvokeMethod, null, shell, new object[] { lnkPath });
                Type scType = shortcut.GetType();
                string target = Convert.ToString(scType.InvokeMember("TargetPath", System.Reflection.BindingFlags.GetProperty, null, shortcut, null)) ?? "";
                string args = Convert.ToString(scType.InvokeMember("Arguments", System.Reflection.BindingFlags.GetProperty, null, shortcut, null)) ?? "";

                if (!string.IsNullOrEmpty(target) && Directory.Exists(target))
                {
                    return target;
                }
                if (!string.IsNullOrEmpty(target) && target.EndsWith("SwiftFinder.exe", StringComparison.OrdinalIgnoreCase))
                {
                    string argPath = args.Trim().Trim('"');
                    if (!string.IsNullOrEmpty(argPath))
                    {
                        return argPath;
                    }
                }
            }
            catch { }
            return null;
        }

        private static string GetSettingsPath()
        {
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SwiftFinder");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(dir, "settings.json");
        }

        public static AppSettings LoadSettings()
        {
            try
            {
                string path = GetSettingsPath();
                if (File.Exists(path))
                {
                    JavaScriptSerializer ser = new JavaScriptSerializer();
                    AppSettings loaded = ser.Deserialize<AppSettings>(File.ReadAllText(path, Encoding.UTF8));
                    if (loaded != null)
                    {
                        if (loaded.PinnedFolders == null) loaded.PinnedFolders = new List<string>();
                        if (loaded.RecentFolders == null) loaded.RecentFolders = new List<string>();
                        if (loaded.FileTags == null) loaded.FileTags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                        else loaded.FileTags = new Dictionary<string, string>(loaded.FileTags, StringComparer.OrdinalIgnoreCase);
                        if (loaded.WindowWidth < 760) loaded.WindowWidth = 1280;
                        if (loaded.WindowHeight < 500) loaded.WindowHeight = 800;
                        return loaded;
                    }
                }
            }
            catch { }
            return new AppSettings();
        }

        public static void SaveSettings(AppSettings settings)
        {
            try
            {
                JavaScriptSerializer ser = new JavaScriptSerializer();
                File.WriteAllText(GetSettingsPath(), ser.Serialize(settings), Encoding.UTF8);
            }
            catch { }
        }
    }
}
