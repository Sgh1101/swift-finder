using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media;

namespace SwiftFinder
{
    public enum SortField { Name, Modified, Type, Size }
    public enum ViewMode { List, Grid }
    public enum CategoryFilter { All, Folder, Image, Document, Code, Media, Archive }

    public enum FileCategory
    {
        Folder, Image, Video, Audio, Document, Code, Archive,
        Executable, Pdf, Spreadsheet, Presentation, Shortcut, Other
    }

    public static class TagPalette
    {
        public static readonly string[] Keys = new string[] { "red", "orange", "green", "blue", "purple" };

        public static string GetLabel(string key)
        {
            switch (key)
            {
                case "red": return "빨강";
                case "orange": return "주황";
                case "green": return "초록";
                case "blue": return "파랑";
                case "purple": return "보라";
                default: return "";
            }
        }

        public static string GetHex(string key)
        {
            switch (key)
            {
                case "red": return "#F04452";
                case "orange": return "#F59E0B";
                case "green": return "#00C471";
                case "blue": return "#3182F6";
                case "purple": return "#8B5CF6";
                default: return "#8B95A1";
            }
        }

        public static SolidColorBrush GetBrush(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;
            Color c = (Color)ColorConverter.ConvertFromString(GetHex(key));
            SolidColorBrush b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }
    }

    public class UndoEntry
    {
        public string Description { get; set; }
        public Action UndoAction { get; set; }
    }

    public class CommandPaletteItem
    {
        public string Title { get; set; }
        public string Subtitle { get; set; }
        public string Shortcut { get; set; }
        public string IconKey { get; set; }
        public string Category { get; set; }
        public Action Execute { get; set; }
    }

    public class FileItem : INotifyPropertyChanged
    {
        private string _name;
        private string _fullPath;
        private string _extension;
        private bool _isDirectory;
        private bool _isHidden;
        private long _size;
        private DateTime _modified;
        private DateTime _created;
        private string _typeLabel;
        private FileCategory _category;
        private ImageSource _icon;
        private ImageSource _thumbnail;
        private bool _isCut;
        private string _tagKey;

        public string Name { get { return _name; } set { _name = value; OnPropertyChanged("Name"); } }
        public string FullPath { get { return _fullPath; } set { _fullPath = value; OnPropertyChanged("FullPath"); } }
        public string Extension { get { return _extension; } set { _extension = value; OnPropertyChanged("Extension"); } }
        public bool IsDirectory { get { return _isDirectory; } set { _isDirectory = value; OnPropertyChanged("IsDirectory"); } }
        public bool IsHidden { get { return _isHidden; } set { _isHidden = value; OnPropertyChanged("IsHidden"); OnPropertyChanged("ItemOpacity"); } }
        public bool IsCut { get { return _isCut; } set { _isCut = value; OnPropertyChanged("IsCut"); OnPropertyChanged("ItemOpacity"); } }

        public string TagKey
        {
            get { return _tagKey; }
            set
            {
                _tagKey = value;
                OnPropertyChanged("TagKey");
                OnPropertyChanged("TagBrush");
                OnPropertyChanged("TagVisibility");
            }
        }

        public Brush TagBrush { get { return TagPalette.GetBrush(_tagKey); } }
        public Visibility TagVisibility { get { return string.IsNullOrEmpty(_tagKey) ? Visibility.Collapsed : Visibility.Visible; } }
        public double ItemOpacity { get { if (_isCut) return 0.45; if (_isHidden) return 0.62; return 1.0; } }

        public long Size { get { return _size; } set { _size = value; OnPropertyChanged("Size"); OnPropertyChanged("SizeFormatted"); } }
        public string SizeFormatted { get { return _isDirectory ? "—" : FormatBytes(_size); } }

        public DateTime Modified { get { return _modified; } set { _modified = value; OnPropertyChanged("Modified"); OnPropertyChanged("ModifiedFormatted"); } }
        public string ModifiedFormatted
        {
            get
            {
                if (_modified == DateTime.MinValue) return "—";
                DateTime now = DateTime.Now;
                if (_modified.Date == now.Date) return "오늘 " + _modified.ToString("HH:mm");
                if (_modified.Date == now.Date.AddDays(-1)) return "어제 " + _modified.ToString("HH:mm");
                if (_modified.Year == now.Year) return _modified.ToString("M월 d일 HH:mm");
                return _modified.ToString("yyyy. M. d.");
            }
        }

        public DateTime Created { get { return _created; } set { _created = value; OnPropertyChanged("Created"); } }
        public string TypeLabel { get { return _typeLabel; } set { _typeLabel = value; OnPropertyChanged("TypeLabel"); } }
        public FileCategory Category { get { return _category; } set { _category = value; OnPropertyChanged("Category"); } }
        public ImageSource Icon { get { return _icon; } set { _icon = value; OnPropertyChanged("Icon"); OnPropertyChanged("GridVisual"); } }
        public ImageSource Thumbnail { get { return _thumbnail; } set { _thumbnail = value; OnPropertyChanged("Thumbnail"); OnPropertyChanged("GridVisual"); OnPropertyChanged("HasThumbnail"); } }
        public bool HasThumbnail { get { return _thumbnail != null; } }
        public ImageSource GridVisual { get { return _thumbnail != null ? _thumbnail : _icon; } }
        public string RelativeFolderHint { get; set; }

        public static string FormatBytes(long bytes)
        {
            if (bytes < 0) return "—";
            if (bytes < 1024) return bytes.ToString() + " B";
            double kb = bytes / 1024.0;
            if (kb < 1024) return kb.ToString("0.#") + " KB";
            double mb = kb / 1024.0;
            if (mb < 1024) return mb.ToString("0.#") + " MB";
            double gb = mb / 1024.0;
            if (gb < 1024) return gb.ToString("0.##") + " GB";
            return (gb / 1024.0).ToString("0.##") + " TB";
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propName)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propName));
        }
    }

    public class SidebarLocation
    {
        public string Label { get; set; }
        public string Path { get; set; }
        public string IconKey { get; set; }
        public bool IsPinned { get; set; }
        public bool IsDrive { get; set; }
        public double UsedRatio { get; set; }
        public string Subtitle { get; set; }
    }

    public class TabSession : INotifyPropertyChanged
    {
        private string _currentPath;
        private string _title;
        private bool _isActive;

        public Stack<string> BackStack { get; private set; }
        public Stack<string> ForwardStack { get; private set; }

        public TabSession(string initialPath)
        {
            BackStack = new Stack<string>();
            ForwardStack = new Stack<string>();
            CurrentPath = initialPath;
        }

        public string CurrentPath
        {
            get { return _currentPath; }
            set
            {
                _currentPath = value;
                _title = ComputeTitle(value);
                OnPropertyChanged("CurrentPath");
                OnPropertyChanged("Title");
            }
        }

        public string Title { get { return _title; } }
        public bool IsActive { get { return _isActive; } set { _isActive = value; OnPropertyChanged("IsActive"); } }

        private static string ComputeTitle(string path)
        {
            if (string.IsNullOrEmpty(path) || path == "__THIS_PC__") return "내 PC";
            if (PortableDeviceService.IsMtpPath(path)) return PortableDeviceService.GetFriendlyName(path);
            string trimmed = path.TrimEnd('\\');
            if (trimmed.Length == 2 && trimmed[1] == ':') return trimmed + "\\";
            int idx = trimmed.LastIndexOf('\\');
            if (idx >= 0 && idx < trimmed.Length - 1) return trimmed.Substring(idx + 1);
            return trimmed;
        }

        public event PropertyChangedEventHandler PropertyChanged;
        protected void OnPropertyChanged(string propName)
        {
            PropertyChangedEventHandler handler = PropertyChanged;
            if (handler != null) handler(this, new PropertyChangedEventArgs(propName));
        }
    }

    public class AppSettings
    {
        public bool IsDarkMode { get; set; }
        public bool ShowHiddenFiles { get; set; }
        public bool ShowPreviewPane { get; set; }
        public bool ShowSidebar { get; set; }
        public bool DualPaneEnabled { get; set; }
        public string SecondaryPanePath { get; set; }
        public string ViewModeName { get; set; }
        public string SortFieldName { get; set; }
        public bool SortAscending { get; set; }
        public double WindowWidth { get; set; }
        public double WindowHeight { get; set; }
        public string LastPath { get; set; }
        public List<string> PinnedFolders { get; set; }
        public List<string> RecentFolders { get; set; }
        public Dictionary<string, string> FileTags { get; set; }

        public AppSettings()
        {
            IsDarkMode = false;
            ShowHiddenFiles = false;
            ShowPreviewPane = true;
            ShowSidebar = true;
            DualPaneEnabled = false;
            SecondaryPanePath = "";
            ViewModeName = "List";
            SortFieldName = "Name";
            SortAscending = true;
            WindowWidth = 1280;
            WindowHeight = 800;
            LastPath = "";
            PinnedFolders = new List<string>();
            RecentFolders = new List<string>();
            FileTags = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }
}
