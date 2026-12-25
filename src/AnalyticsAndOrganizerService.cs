using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SwiftFinder
{
    public enum OrganizeStrategy
    {
        ByCategory,
        ByYearMonth,
        ByExtension
    }

    public class CategoryStat
    {
        public string Label { get; set; }
        public string ColorHex { get; set; }
        public long TotalBytes { get; set; }
        public int FileCount { get; set; }
        public double Ratio { get; set; }
    }

    public class FolderStat
    {
        public string Name { get; set; }
        public string FullPath { get; set; }
        public long TotalBytes { get; set; }
        public int FileCount { get; set; }
        public double Ratio { get; set; }
    }

    public class ExtensionStat
    {
        public string Extension { get; set; }
        public long TotalBytes { get; set; }
        public int FileCount { get; set; }
    }

    public class FolderAnalyticsReport
    {
        public string RootPath { get; set; }
        public long TotalBytes { get; set; }
        public int TotalFiles { get; set; }
        public int TotalFolders { get; set; }
        public double ElapsedMs { get; set; }
        public List<CategoryStat> Categories { get; set; }
        public List<FolderStat> TopFolders { get; set; }
        public List<FileItem> LargestFiles { get; set; }
        public List<ExtensionStat> TopExtensions { get; set; }

        public FolderAnalyticsReport()
        {
            Categories = new List<CategoryStat>();
            TopFolders = new List<FolderStat>();
            LargestFiles = new List<FileItem>();
            TopExtensions = new List<ExtensionStat>();
        }
    }

    public class OrganizeMoveItem
    {
        public string FileName { get; set; }
        public string SourcePath { get; set; }
        public string TargetFolderName { get; set; }
        public string TargetFullPath { get; set; }
        public long Size { get; set; }
    }

    public class DuplicateGroup
    {
        public string HashKey { get; set; }
        public long FileSize { get; set; }
        public List<FileItem> Files { get; set; }
        public long WastedBytes { get { return Files.Count > 1 ? FileSize * (Files.Count - 1) : 0; } }

        public DuplicateGroup()
        {
            Files = new List<FileItem>();
        }
    }

    /// <summary>
    /// High-speed Win32 Storage Analytics, Smart Auto-Organizer (with full Undo), and 2-stage SHA-256 Duplicate Cleaner.
    /// </summary>
    public static class AnalyticsAndOrganizerService
    {
        // ============================================================
        // 1. Storage & Folder Statistics Dashboard Analyzer
        // ============================================================
        public static Task<FolderAnalyticsReport> AnalyzeFolderAsync(string rootPath, CancellationToken ct)
        {
            return Task.Run(delegate
            {
                Stopwatch sw = Stopwatch.StartNew();
                FolderAnalyticsReport report = new FolderAnalyticsReport { RootPath = rootPath };

                Dictionary<string, CategoryStat> catMap = new Dictionary<string, CategoryStat>
                {
                    { "동영상", new CategoryStat { Label = "동영상", ColorHex = "#8B5CF6" } },
                    { "이미지", new CategoryStat { Label = "이미지", ColorHex = "#10B981" } },
                    { "문서·PDF", new CategoryStat { Label = "문서·PDF", ColorHex = "#3182F6" } },
                    { "압축·설치", new CategoryStat { Label = "압축·설치", ColorHex = "#F59E0B" } },
                    { "코드", new CategoryStat { Label = "코드", ColorHex = "#6366F1" } },
                    { "오디오", new CategoryStat { Label = "오디오", ColorHex = "#EC4899" } },
                    { "기타", new CategoryStat { Label = "기타", ColorHex = "#8B95A1" } }
                };

                Dictionary<string, FolderStat> topFolderMap = new Dictionary<string, FolderStat>(StringComparer.OrdinalIgnoreCase);
                Dictionary<string, ExtensionStat> extMap = new Dictionary<string, ExtensionStat>(StringComparer.OrdinalIgnoreCase);
                List<FileItem> largeCandidates = new List<FileItem>(256);
                long minCandidateSize = 0;

                string normRoot = rootPath.TrimEnd('\\');
                if (normRoot.Length == 2 && normRoot[1] == ':') normRoot += "\\";
                string rootPrefix = normRoot.EndsWith("\\") ? normRoot : normRoot + "\\";

                // Queue of (dirPath, topLevelBucketKey)
                Queue<Tuple<string, string>> queue = new Queue<Tuple<string, string>>();
                queue.Enqueue(Tuple.Create(normRoot, ""));

                while (queue.Count > 0)
                {
                    if (ct.IsCancellationRequested) break;
                    Tuple<string, string> node = queue.Dequeue();
                    string curr = node.Item1;
                    string bucketKey = node.Item2;
                    string prefix = curr.EndsWith("\\") ? curr : curr + "\\";
                    string pattern = prefix + "*";
                    if (pattern.Length > 248 && !pattern.StartsWith(@"\\?\")) pattern = @"\\?\" + pattern;

                    NativeWin32.WIN32_FIND_DATAW fd;
                    IntPtr h = NativeWin32.FindFirstFileExW(
                        pattern,
                        NativeWin32.FINDEX_INFO_LEVELS.FindExInfoBasic,
                        out fd,
                        NativeWin32.FINDEX_SEARCH_OPS.FindExSearchNameMatch,
                        IntPtr.Zero,
                        NativeWin32.FIND_FIRST_EX_LARGE_FETCH);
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
                            string fullPath = prefix + name;

                            if (isDir)
                            {
                                report.TotalFolders++;
                                string childBucket = string.IsNullOrEmpty(bucketKey) ? fullPath : bucketKey;
                                if (string.IsNullOrEmpty(bucketKey) && !topFolderMap.ContainsKey(childBucket))
                                {
                                    topFolderMap[childBucket] = new FolderStat { Name = name, FullPath = fullPath };
                                }
                                if (!isReparse) queue.Enqueue(Tuple.Create(fullPath, childBucket));
                            }
                            else
                            {
                                long size = NativeWin32.CombineFileSize(fd.nFileSizeHigh, fd.nFileSizeLow);
                                report.TotalFiles++;
                                report.TotalBytes += size;

                                // Top-level folder aggregation
                                string fbKey = string.IsNullOrEmpty(bucketKey) ? "(현재 폴더 파일)" : bucketKey;
                                FolderStat fstat;
                                if (!topFolderMap.TryGetValue(fbKey, out fstat))
                                {
                                    fstat = new FolderStat
                                    {
                                        Name = string.IsNullOrEmpty(bucketKey) ? "(현재 폴더 직속 파일)" : Path.GetFileName(fbKey),
                                        FullPath = string.IsNullOrEmpty(bucketKey) ? normRoot : fbKey
                                    };
                                    topFolderMap[fbKey] = fstat;
                                }
                                fstat.TotalBytes += size;
                                fstat.FileCount++;

                                // Category aggregation
                                string ext = Path.GetExtension(name);
                                FileCategory cat = FileService.Classify(false, ext);
                                string catBucket = MapCategoryBucket(cat);
                                CategoryStat cs = catMap[catBucket];
                                cs.TotalBytes += size;
                                cs.FileCount++;

                                // Extension aggregation
                                string extKey = string.IsNullOrEmpty(ext) ? "(확장자 없음)" : ext.ToUpperInvariant();
                                ExtensionStat es;
                                if (!extMap.TryGetValue(extKey, out es))
                                {
                                    es = new ExtensionStat { Extension = extKey };
                                    extMap[extKey] = es;
                                }
                                es.TotalBytes += size;
                                es.FileCount++;

                                // Track top largest files
                                if (size > 0 && (largeCandidates.Count < 200 || size > minCandidateSize))
                                {
                                    largeCandidates.Add(new FileItem
                                    {
                                        Name = name,
                                        FullPath = fullPath,
                                        Extension = ext,
                                        IsDirectory = false,
                                        Size = size,
                                        Modified = NativeWin32.FileTimeToDateTime(fd.ftLastWriteTime),
                                        Category = cat,
                                        TypeLabel = FileService.GetTypeLabel(false, ext, cat),
                                        Icon = IconFactory.GetCategoryIcon(cat)
                                    });
                                    if (largeCandidates.Count >= 220)
                                    {
                                        largeCandidates.Sort(delegate(FileItem a, FileItem b) { return b.Size.CompareTo(a.Size); });
                                        largeCandidates.RemoveRange(40, largeCandidates.Count - 40);
                                        minCandidateSize = largeCandidates[largeCandidates.Count - 1].Size;
                                    }
                                }
                            }
                        }
                        while (NativeWin32.FindNextFileW(h, out fd));
                    }
                    finally { NativeWin32.FindClose(h); }
                }

                // Finalize ratios & sorting
                long denom = report.TotalBytes > 0 ? report.TotalBytes : 1;
                report.Categories = catMap.Values
                    .Where(delegate(CategoryStat c) { return c.FileCount > 0; })
                    .OrderByDescending(delegate(CategoryStat c) { return c.TotalBytes; })
                    .ToList();
                foreach (CategoryStat c in report.Categories) c.Ratio = (double)c.TotalBytes / denom;

                report.TopFolders = topFolderMap.Values
                    .Where(delegate(FolderStat f) { return f.TotalBytes > 0; })
                    .OrderByDescending(delegate(FolderStat f) { return f.TotalBytes; })
                    .Take(10)
                    .ToList();
                foreach (FolderStat f in report.TopFolders) f.Ratio = (double)f.TotalBytes / denom;

                largeCandidates.Sort(delegate(FileItem a, FileItem b) { return b.Size.CompareTo(a.Size); });
                report.LargestFiles = largeCandidates.Take(15).ToList();

                report.TopExtensions = extMap.Values
                    .OrderByDescending(delegate(ExtensionStat e) { return e.TotalBytes; })
                    .Take(8)
                    .ToList();

                sw.Stop();
                report.ElapsedMs = sw.Elapsed.TotalMilliseconds;
                return report;
            }, ct);
        }

        private static string MapCategoryBucket(FileCategory cat)
        {
            switch (cat)
            {
                case FileCategory.Video: return "동영상";
                case FileCategory.Image: return "이미지";
                case FileCategory.Document:
                case FileCategory.Pdf:
                case FileCategory.Spreadsheet:
                case FileCategory.Presentation: return "문서·PDF";
                case FileCategory.Archive:
                case FileCategory.Executable: return "압축·설치";
                case FileCategory.Code: return "코드";
                case FileCategory.Audio: return "오디오";
                default: return "기타";
            }
        }

        // ============================================================
        // 2. Smart Auto-Organizer (Dry-Run Preview + Undoable Move)
        // ============================================================
        public static List<OrganizeMoveItem> BuildOrganizePlan(string folderPath, OrganizeStrategy strategy, bool skipShortcuts)
        {
            List<OrganizeMoveItem> plan = new List<OrganizeMoveItem>();
            if (string.IsNullOrEmpty(folderPath) || !Directory.Exists(folderPath)) return plan;

            DirectoryScanResult scan = FileService.EnumerateDirectoryFast(folderPath, false);
            foreach (FileItem fi in scan.Items)
            {
                if (fi.IsDirectory) continue;
                if (skipShortcuts && fi.Category == FileCategory.Shortcut) continue;
                // Skip SwiftFinder itself if organizing its own folder
                if (fi.Name.Equals("SwiftFinder.exe", StringComparison.OrdinalIgnoreCase)) continue;

                string targetFolderName = ResolveTargetFolder(fi, strategy);
                string targetDir = Path.Combine(folderPath, targetFolderName);
                string targetFull = Path.Combine(targetDir, fi.Name);

                plan.Add(new OrganizeMoveItem
                {
                    FileName = fi.Name,
                    SourcePath = fi.FullPath,
                    TargetFolderName = targetFolderName,
                    TargetFullPath = targetFull,
                    Size = fi.Size
                });
            }

            return plan;
        }

        private static string ResolveTargetFolder(FileItem fi, OrganizeStrategy strategy)
        {
            if (strategy == OrganizeStrategy.ByYearMonth)
            {
                DateTime dt = fi.Modified == DateTime.MinValue ? DateTime.Now : fi.Modified;
                return dt.ToString("yyyy-MM");
            }
            if (strategy == OrganizeStrategy.ByExtension)
            {
                string ext = string.IsNullOrEmpty(fi.Extension) ? "기타" : fi.Extension.TrimStart('.').ToUpperInvariant();
                return ext + "_파일";
            }

            // ByCategory (Clean Korean Toss-friendly folder names)
            switch (fi.Category)
            {
                case FileCategory.Image: return "01_이미지";
                case FileCategory.Video: return "02_동영상";
                case FileCategory.Audio: return "03_오디오";
                case FileCategory.Document:
                case FileCategory.Pdf:
                case FileCategory.Spreadsheet:
                case FileCategory.Presentation: return "04_문서";
                case FileCategory.Code: return "05_코드";
                case FileCategory.Archive: return "06_압축파일";
                case FileCategory.Executable: return "07_설치파일";
                case FileCategory.Shortcut: return "08_바로가기";
                default: return "09_기타";
            }
        }

        public static List<Tuple<string, string>> ExecuteOrganizePlan(List<OrganizeMoveItem> plan)
        {
            // Returns list of (originalPath, movedPath) for full Ctrl+Z Undo!
            List<Tuple<string, string>> moved = new List<Tuple<string, string>>();
            foreach (OrganizeMoveItem item in plan)
            {
                if (!File.Exists(item.SourcePath)) continue;
                string targetDir = Path.GetDirectoryName(item.TargetFullPath);
                if (!Directory.Exists(targetDir)) Directory.CreateDirectory(targetDir);
                string safeTarget = FileService.GetUniquePath(item.TargetFullPath, false);
                File.Move(item.SourcePath, safeTarget);
                moved.Add(Tuple.Create(item.SourcePath, safeTarget));
            }
            return moved;
        }

        // ============================================================
        // 3. Fast 2-Stage Duplicate File Finder (Size -> SHA-256)
        // ============================================================
        public static Task<List<DuplicateGroup>> FindDuplicatesAsync(string rootPath, bool includeSubfolders, CancellationToken ct)
        {
            return Task.Run(delegate
            {
                Dictionary<long, List<FileItem>> bySize = new Dictionary<long, List<FileItem>>();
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
                            string fullPath = prefix + name;

                            if (isDir)
                            {
                                if (includeSubfolders && !isReparse) q.Enqueue(fullPath);
                            }
                            else
                            {
                                long size = NativeWin32.CombineFileSize(fd.nFileSizeHigh, fd.nFileSizeLow);
                                if (size < 1024) continue; // Skip tiny <1KB files
                                List<FileItem> bucket;
                                if (!bySize.TryGetValue(size, out bucket))
                                {
                                    bucket = new List<FileItem>();
                                    bySize[size] = bucket;
                                }
                                string ext = Path.GetExtension(name);
                                FileCategory cat = FileService.Classify(false, ext);
                                bucket.Add(new FileItem
                                {
                                    Name = name,
                                    FullPath = fullPath,
                                    Extension = ext,
                                    Size = size,
                                    Modified = NativeWin32.FileTimeToDateTime(fd.ftLastWriteTime),
                                    Category = cat,
                                    TypeLabel = FileService.GetTypeLabel(false, ext, cat),
                                    Icon = IconFactory.GetCategoryIcon(cat)
                                });
                            }
                        }
                        while (NativeWin32.FindNextFileW(h, out fd));
                    }
                    finally { NativeWin32.FindClose(h); }
                }

                // Stage 2: SHA-256 hash only for size-matching candidates
                Dictionary<string, DuplicateGroup> byHash = new Dictionary<string, DuplicateGroup>();
                foreach (KeyValuePair<long, List<FileItem>> kv in bySize)
                {
                    if (ct.IsCancellationRequested) break;
                    if (kv.Value.Count < 2) continue;

                    foreach (FileItem fi in kv.Value)
                    {
                        if (ct.IsCancellationRequested) break;
                        string hash = ComputeQuickAndFullHash(fi.FullPath);
                        if (string.IsNullOrEmpty(hash)) continue;

                        DuplicateGroup grp;
                        if (!byHash.TryGetValue(hash, out grp))
                        {
                            grp = new DuplicateGroup { HashKey = hash, FileSize = kv.Key };
                            byHash[hash] = grp;
                        }
                        grp.Files.Add(fi);
                    }
                }

                List<DuplicateGroup> duplicates = byHash.Values
                    .Where(delegate(DuplicateGroup g) { return g.Files.Count >= 2; })
                    .OrderByDescending(delegate(DuplicateGroup g) { return g.WastedBytes; })
                    .Take(100)
                    .ToList();

                foreach (DuplicateGroup g in duplicates)
                {
                    // Sort oldest/shortest-path first so original stays first
                    g.Files.Sort(delegate(FileItem a, FileItem b)
                    {
                        int lenCmp = a.FullPath.Length.CompareTo(b.FullPath.Length);
                        return lenCmp != 0 ? lenCmp : DateTime.Compare(a.Modified, b.Modified);
                    });
                }

                return duplicates;
            }, ct);
        }

        private static string ComputeQuickAndFullHash(string filePath)
        {
            try
            {
                using (SHA256 sha = SHA256.Create())
                using (FileStream fs = new FileStream(filePath, System.IO.FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 131072))
                {
                    byte[] hash = sha.ComputeHash(fs);
                    StringBuilder sb = new StringBuilder(64);
                    for (int i = 0; i < hash.Length; i++) sb.Append(hash[i].ToString("x2"));
                    return sb.ToString();
                }
            }
            catch { return null; }
        }
    }
}
