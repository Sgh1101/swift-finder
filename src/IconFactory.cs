using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace SwiftFinder
{
    public static class IconFactory
    {
        private static readonly Dictionary<FileCategory, ImageSource> CategoryCache = new Dictionary<FileCategory, ImageSource>();
        private static readonly Dictionary<string, BitmapSource> ThumbCache = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);
        private static readonly LinkedList<string> ThumbLru = new LinkedList<string>();
        private static readonly object ThumbLock = new object();
        private const int MaxThumbCache = 240;

        private static readonly Dictionary<string, BitmapSource> ShellIconCache = new Dictionary<string, BitmapSource>(StringComparer.OrdinalIgnoreCase);
        private static readonly object ShellIconLock = new object();

        static IconFactory()
        {
            BuildCategoryIcons();
        }

        private static Color Hex(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        private static SolidColorBrush Solid(string hex) { SolidColorBrush b = new SolidColorBrush(Hex(hex)); b.Freeze(); return b; }

        public static ImageSource GetCategoryIcon(FileCategory cat)
        {
            ImageSource img;
            if (CategoryCache.TryGetValue(cat, out img)) return img;
            return CategoryCache[FileCategory.Other];
        }

        public static ImageSource CreateBrandLogoImage()
        {
            DrawingGroup group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 24, 24))));

            LinearGradientBrush bg = new LinearGradientBrush(Hex("#60C8FF"), Hex("#1759DB"), new Point(0.15, 0.05), new Point(0.85, 0.95));
            bg.GradientStops.Add(new GradientStop(Hex("#3182F6"), 0.48));
            bg.Freeze();
            Geometry squircle = Geometry.Parse("M12,1.5 C18.1,1.5 20.1,1.5 21.3,2.7 C22.5,3.9 22.5,5.9 22.5,12 C22.5,18.1 22.5,20.1 21.3,21.3 C20.1,22.5 18.1,22.5 12,22.5 C5.9,22.5 3.9,22.5 2.7,21.3 C1.5,20.1 1.5,18.1 1.5,12 C1.5,5.9 1.5,3.9 2.7,2.7 C3.9,1.5 5.9,1.5 12,1.5 Z");
            group.Children.Add(new GeometryDrawing(bg, null, squircle));

            SolidColorBrush backTab = new SolidColorBrush(Color.FromArgb(145, 255, 255, 255));
            backTab.Freeze();
            Geometry backGeom = Geometry.Parse("M5.3,7.8 C5.3,6.6 6.2,5.8 7.3,5.8 L10.4,5.8 C11.1,5.8 11.7,6.2 12.1,6.8 L12.9,7.8 L16.8,7.8 C17.9,7.8 18.7,8.6 18.7,9.7 L18.7,11.5 L5.3,11.5 Z");
            group.Children.Add(new GeometryDrawing(backTab, null, backGeom));

            LinearGradientBrush frontBrush = new LinearGradientBrush(Hex("#FFFFFF"), Hex("#E5F1FF"), 90);
            frontBrush.Freeze();
            Geometry frontGeom = Geometry.Parse("M5.3,10 C5.3,9 6,8.4 7,8.4 L17,8.4 C18,8.4 18.7,9 18.7,10 L18.7,16.2 C18.7,17.4 17.8,18.3 16.6,18.3 L7.4,18.3 C6.2,18.3 5.3,17.4 5.3,16.2 Z");
            group.Children.Add(new GeometryDrawing(frontBrush, null, frontGeom));

            Pen trailPen = new Pen(new SolidColorBrush(Color.FromArgb(95, 49, 130, 246)), 1.15);
            trailPen.StartLineCap = PenLineCap.Round;
            trailPen.EndLineCap = PenLineCap.Round;
            trailPen.LineJoin = PenLineJoin.Round;
            trailPen.Freeze();
            group.Children.Add(new GeometryDrawing(null, trailPen, Geometry.Parse("M9.2,11.7 L11.3,13.3 L9.2,14.9")));

            Pen mainPen = new Pen(Solid("#2474EE"), 1.45);
            mainPen.StartLineCap = PenLineCap.Round;
            mainPen.EndLineCap = PenLineCap.Round;
            mainPen.LineJoin = PenLineJoin.Round;
            mainPen.Freeze();
            group.Children.Add(new GeometryDrawing(null, mainPen, Geometry.Parse("M11.3,11.0 L14.2,13.3 L11.3,15.6")));

            DrawingImage img = new DrawingImage(group);
            img.Freeze();
            return img;
        }

        private static void BuildCategoryIcons()
        {
            CategoryCache[FileCategory.Folder] = CreateMacTossFolderIcon();
            CategoryCache[FileCategory.Image] = CreateDocumentIcon("#10B981", "#ECFDF5", "M6,17 L10,12 L13.5,15.5 L16,13 L19,17 Z M9,9.5 A1.5,1.5 0 1 1 9,6.5 A1.5,1.5 0 1 1 9,9.5");
            CategoryCache[FileCategory.Video] = CreateDocumentIcon("#8B5CF6", "#F3E8FF", "M10,8.5 L16.5,12.5 L10,16.5 Z");
            CategoryCache[FileCategory.Audio] = CreateDocumentIcon("#EC4899", "#FCE7F3", "M11,16.5 A2,2 0 1 1 11,12.5 A2,2 0 1 1 11,16.5 M13,14.5 L13,7.5 L17.5,6.5 L17.5,13.5");
            CategoryCache[FileCategory.Code] = CreateDocumentIcon("#4F46E5", "#EEF2FF", "M9.5,9.5 L6.5,12.5 L9.5,15.5 M14.5,9.5 L17.5,12.5 L14.5,15.5 M13,8.5 L11,16.5");
            CategoryCache[FileCategory.Pdf] = CreateDocumentIcon("#F04452", "#FFF1F2", "M8,10 L16,10 M8,13 L16,13 M8,16 L13,16");
            CategoryCache[FileCategory.Document] = CreateDocumentIcon("#3182F6", "#EFF6FF", "M8,9.5 L16,9.5 M8,12.5 L16,12.5 M8,15.5 L13.5,15.5");
            CategoryCache[FileCategory.Spreadsheet] = CreateDocumentIcon("#00C471", "#ECFDF5", "M7.5,9 L16.5,9 L16.5,16 L7.5,16 Z M7.5,12.5 L16.5,12.5 M12,9 L12,16");
            CategoryCache[FileCategory.Presentation] = CreateDocumentIcon("#F59E0B", "#FFFBEB", "M7.5,8.5 L16.5,8.5 L16.5,14.5 L7.5,14.5 Z M12,14.5 L12,17 M9.5,17 L14.5,17");
            CategoryCache[FileCategory.Archive] = CreateDocumentIcon("#D97706", "#FEF3C7", "M8,8.5 L16,8.5 L16,16.5 L8,16.5 Z M12,8.5 L12,16.5 M10.5,11 L13.5,11 M10.5,13.5 L13.5,13.5");
            CategoryCache[FileCategory.Executable] = CreateDocumentIcon("#4E5968", "#F2F4F6", "M7.5,8.5 L16.5,8.5 L16.5,16.5 L7.5,16.5 Z M9.5,11.5 L11.5,13 L9.5,14.5 M12.5,14.5 L15,14.5");
            CategoryCache[FileCategory.Shortcut] = CreateDocumentIcon("#06B6D4", "#ECFEFF", "M8.5,15.5 L15.5,8.5 M10.5,8.5 L15.5,8.5 L15.5,13.5");
            CategoryCache[FileCategory.Other] = CreateDocumentIcon("#8B95A1", "#F2F4F6", "M8.5,10.5 L15.5,10.5 M8.5,13.5 L13.5,13.5");
        }

        private static ImageSource CreateMacTossFolderIcon()
        {
            // Windows 11 Fluent Warm-Gold Folder with crisp Toss geometry
            DrawingGroup group = new DrawingGroup();

            // Back folder tab (rich warm amber-gold)
            LinearGradientBrush backGrad = new LinearGradientBrush(Hex("#E9A825"), Hex("#D18D10"), 90);
            backGrad.Freeze();
            Geometry backGeom = Geometry.Parse("M2,6.2 C2,4.6 3.3,3.5 4.9,3.5 L9.3,3.5 C10.3,3.5 11.1,4 11.7,4.8 L12.7,6.1 L19.5,6.1 C21,6.1 22,7.2 22,8.7 L22,10.5 L2,10.5 Z");
            group.Children.Add(new GeometryDrawing(backGrad, null, backGeom));

            // Subtle white paper edge peeking inside (Windows 11 Fluent folder signature)
            SolidColorBrush paperEdge = new SolidColorBrush(Color.FromArgb(215, 255, 255, 255));
            paperEdge.Freeze();
            group.Children.Add(new GeometryDrawing(paperEdge, null, new RectangleGeometry(new Rect(3.8, 6.9, 16.4, 2.0), 0.9, 0.9)));

            // Front folder body (Windows 11 iconic warm sunny gold gradient)
            LinearGradientBrush frontGrad = new LinearGradientBrush(Hex("#FFE17D"), Hex("#F4B624"), 90);
            frontGrad.Freeze();
            Pen subtleBorder = new Pen(new SolidColorBrush(Color.FromArgb(65, 180, 115, 10)), 0.55);
            subtleBorder.Freeze();
            Geometry frontGeom = Geometry.Parse("M2,8.8 C2,7.8 2.8,7.1 3.8,7.1 L20.2,7.1 C21.2,7.1 22,7.8 22,8.8 L22,18.3 C22,19.7 20.8,20.8 19.4,20.8 L4.6,20.8 C3.2,20.8 2,19.7 2,18.3 Z");
            group.Children.Add(new GeometryDrawing(frontGrad, subtleBorder, frontGeom));

            // Crisp top specular bevel
            Pen highlightPen = new Pen(new SolidColorBrush(Color.FromArgb(145, 255, 255, 255)), 0.8);
            highlightPen.Freeze();
            group.Children.Add(new GeometryDrawing(null, highlightPen, Geometry.Parse("M3.4,7.7 L20.6,7.7")));

            group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 24, 24))));

            DrawingImage img = new DrawingImage(group);
            img.Freeze();
            return img;
        }

        private static ImageSource CreateDocumentIcon(string accentHex, string bgTintHex, string glyphPath)
        {
            DrawingGroup group = new DrawingGroup();
            group.Children.Add(new GeometryDrawing(Brushes.Transparent, null, new RectangleGeometry(new Rect(0, 0, 24, 24))));

            SolidColorBrush cardBg = Solid(bgTintHex);
            Pen cardBorder = new Pen(new SolidColorBrush(Color.FromArgb(90, Hex(accentHex).R, Hex(accentHex).G, Hex(accentHex).B)), 1.0);
            cardBorder.Freeze();
            Geometry card = Geometry.Parse("M4.5,3.5 C4.5,2.7 5.2,2 6,2 L15,2 L19.5,6.5 L19.5,20.5 C19.5,21.3 18.8,22 18,22 L6,22 C5.2,22 4.5,21.3 4.5,20.5 Z");
            group.Children.Add(new GeometryDrawing(cardBg, cardBorder, card));

            SolidColorBrush foldBrush = new SolidColorBrush(Color.FromArgb(65, Hex(accentHex).R, Hex(accentHex).G, Hex(accentHex).B));
            foldBrush.Freeze();
            group.Children.Add(new GeometryDrawing(foldBrush, null, Geometry.Parse("M15,2 L15,6.5 L19.5,6.5 Z")));

            Pen glyphPen = new Pen(Solid(accentHex), 1.5);
            glyphPen.StartLineCap = PenLineCap.Round;
            glyphPen.EndLineCap = PenLineCap.Round;
            glyphPen.LineJoin = PenLineJoin.Round;
            glyphPen.Freeze();
            group.Children.Add(new GeometryDrawing(null, glyphPen, Geometry.Parse(glyphPath)));

            DrawingImage img = new DrawingImage(group);
            img.Freeze();
            return img;
        }

        public static string GetGlyphData(string key)
        {
            switch (key)
            {
                case "sidebar": return "M3,5 C3,3.9 3.9,3 5,3 L19,3 C20.1,3 21,3.9 21,5 L21,19 C21,20.1 20.1,21 19,21 L5,21 C3.9,21 3,20.1 3,19 Z M9,3 L9,21";
                case "back": return "M15,18 L9,12 L15,6";
                case "forward": return "M9,18 L15,12 L9,6";
                case "up": return "M12,19 L12,5 M6,11 L12,5 L18,11";
                case "refresh": return "M20,12 A8,8 0 1 1 17.6,6.3 M20,4 L20,8.5 L15.5,8.5";
                case "search": return "M11,18 A7,7 0 1 1 11,4 A7,7 0 1 1 11,18 M20,20 L16,16";
                case "list": return "M4,6 L20,6 M4,12 L20,12 M4,18 L20,18";
                case "grid": return "M4,4 L10,4 L10,10 L4,10 Z M14,4 L20,4 L20,10 L14,10 Z M4,14 L10,14 L10,20 L4,20 Z M14,14 L20,14 L20,20 L14,20 Z";
                case "newfolder": return "M3,7 C3,5.9 3.9,5 5,5 L9.5,5 L11.5,7.5 L19,7.5 C20.1,7.5 21,8.4 21,9.5 L21,18 C21,19.1 20.1,20 19,20 L5,20 C3.9,20 3,19.1 3,18 Z M12,11 L12,16.5 M9.25,13.75 L14.75,13.75";
                case "preview": return "M3,5 C3,3.9 3.9,3 5,3 L19,3 C20.1,3 21,3.9 21,5 L21,19 C21,20.1 20.1,21 19,21 L5,21 C3.9,21 3,20.1 3,19 Z M15,3 L15,21";
                case "moon": return "M20,14.5 A8,8 0 1 1 9.5,4 A6.5,6.5 0 0 0 20,14.5 Z";
                case "sun": return "M12,16 A4,4 0 1 1 12,8 A4,4 0 1 1 12,16 M12,2 L12,4 M12,20 L12,22 M4.9,4.9 L6.3,6.3 M17.7,17.7 L19.1,19.1 M2,12 L4,12 M20,12 L22,12 M4.9,19.1 L6.3,17.7 M17.7,6.3 L19.1,4.9";
                case "home": return "M3,11 L12,3.5 L21,11 M5.5,9.5 L5.5,19.5 C5.5,20 5.9,20.5 6.5,20.5 L17.5,20.5 C18.1,20.5 18.5,20 18.5,19.5 L18.5,9.5";
                case "desktop": return "M3,5 C3,4.2 3.7,3.5 4.5,3.5 L19.5,3.5 C20.3,3.5 21,4.2 21,5 L21,15 C21,15.8 20.3,16.5 19.5,16.5 L4.5,16.5 C3.7,16.5 3,15.8 3,15 Z M8,20.5 L16,20.5 M12,16.5 L12,20.5";
                case "download": return "M12,3 L12,15 M7,10.5 L12,15.5 L17,10.5 M4,19.5 L20,19.5";
                case "document": return "M6,3 L14.5,3 L19,7.5 L19,20 C19,20.6 18.6,21 18,21 L6,21 C5.4,21 5,20.6 5,20 L5,4 C5,3.4 5.4,3 6,3 Z M9,12 L15,12 M9,16 L13,16";
                case "image": return "M4,5 C4,4.4 4.4,4 5,4 L19,4 C19.6,4 20,4.4 20,5 L20,19 C20,19.6 19.6,20 19,20 L5,20 C4.4,20 4,19.6 4,19 Z M4,16 L9,11 L13.5,15.5 L16.5,12.5 L20,16";
                case "music": return "M9,18 A2.5,2.5 0 1 1 9,13 A2.5,2.5 0 1 1 9,18 M11.5,15.5 L11.5,5.5 L19,4 L19,14 M16.5,16.5 A2.5,2.5 0 1 1 16.5,11.5 A2.5,2.5 0 1 1 16.5,16.5";
                case "video": return "M3.5,6.5 C3.5,5.7 4.2,5 5,5 L14.5,5 C15.3,5 16,5.7 16,6.5 L16,17.5 C16,18.3 15.3,19 14.5,19 L5,19 C4.2,19 3.5,18.3 3.5,17.5 Z M16,10 L20.5,7 L20.5,17 L16,14 Z";
                case "cloud": return "M7,18.5 L17.5,18.5 C19.7,18.5 21.5,16.7 21.5,14.5 C21.5,12.5 20,10.8 18,10.6 C17.4,7.4 14.6,5 11.2,5 C7.5,5 4.5,7.9 4.4,11.6 C3,12.2 2,13.6 2,15.2 C2,17 3.5,18.5 5.3,18.5 Z";
                case "pin": return "M12,3 L14.8,8.7 L21,9.6 L16.5,14 L17.6,20.2 L12,17.3 L6.4,20.2 L7.5,14 L3,9.6 L9.2,8.7 Z";
                case "drive": return "M4,13 L6.5,6.5 C6.8,5.6 7.6,5 8.5,5 L15.5,5 C16.4,5 17.2,5.6 17.5,6.5 L20,13 M4,13 L20,13 L20,17.5 C20,18.3 19.3,19 18.5,19 L5.5,19 C4.7,19 4,18.3 4,17.5 Z M16.5,16 L17.5,16";
                case "plus": return "M12,5 L12,19 M5,12 L19,12";
                case "close": return "M6,6 L18,18 M18,6 L6,18";
                case "minimize": return "M5,12 L19,12";
                case "maximize": return "M5,5 L19,5 L19,19 L5,19 Z";
                case "chevronRight": return "M9,6 L15,12 L9,18";
                case "sort": return "M7,4 L7,20 M3.5,7.5 L7,4 L10.5,7.5 M17,20 L17,4 M13.5,16.5 L17,20 L20.5,16.5";
                case "terminal": return "M4,5 L20,5 L20,19 L4,19 Z M8,10 L11,12.5 L8,15 M12.5,15 L16,15";
                case "copy": return "M9,9 L19,9 L19,20 L9,20 Z M5,15 L5,5 L15,5";
                case "trash": return "M4,7 L20,7 M9,7 L9,4 L15,4 L15,7 M6,7 L7,20 L17,20 L18,7";
                case "folder": return "M3,7 C3,5.9 3.9,5 5,5 L9.5,5 L11.5,7.5 L19,7.5 C20.1,7.5 21,8.4 21,9.5 L21,18 C21,19.1 20.1,20 19,20 L5,20 C3.9,20 3,19.1 3,18 Z";
                case "split": return "M3,5 C3,3.9 3.9,3 5,3 L19,3 C20.1,3 21,3.9 21,5 L21,19 C21,20.1 20.1,21 19,21 L5,21 C3.9,21 3,20.1 3,19 Z M12,3 L12,21";
                case "command": return "M18,3 A3,3 0 0 0 15,6 L15,18 A3,3 0 1 0 18,15 L6,15 A3,3 0 1 0 9,18 L9,6 A3,3 0 1 0 6,9 L18,9 A3,3 0 0 0 18,3 Z";
                case "zip": return "M5,4 L19,4 L19,20 L5,20 Z M12,4 L12,16 M10,7 L14,7 M10,10 L14,10 M10,13 L14,13";
                case "clock": return "M12,21 A9,9 0 1 1 12,3 A9,9 0 1 1 12,21 M12,7 L12,12 L15.5,14";
                case "undo": return "M9,14 L4,9 L9,4 M20,20 C20,13.5 16.5,9 9,9 L4,9";
                case "rename": return "M4,20 L8,19 L19,8 C20,7 20,5.5 19,4.5 C18,3.5 16.5,3.5 15.5,4.5 L4.5,15.5 Z";
                case "phone": return "M7,3 C5.9,3 5,3.9 5,5 L5,19 C5,20.1 5.9,21 7,21 L17,21 C18.1,21 19,20.1 19,19 L19,5 C19,3.9 18.1,3 17,3 Z M10.5,18 L13.5,18";
                case "bolt": return "M13,2 L4,14 L11,14 L10,22 L20,10 L13,10 Z";
                case "chart": return "M4,19 L20,19 M7,16 L7,10 M12,16 L12,5 M17,16 L17,8";
                case "sparkle": return "M12,2 L14.2,9.8 L22,12 L14.2,14.2 L12,22 L9.8,14.2 L2,12 L9.8,9.8 Z";
                case "pc": return "M3,5 C3,4.2 3.7,3.5 4.5,3.5 L19.5,3.5 C20.3,3.5 21,4.2 21,5 L21,15 C21,15.8 20.3,16.5 19.5,16.5 L4.5,16.5 C3.7,16.5 3,15.8 3,15 Z M8,20.5 L16,20.5 M12,16.5 L12,20.5 M6.5,8 L10.5,8 M6.5,11 L9,11";
                case "cut": return "M6,7 A2.2,2.2 0 1 1 6,11.4 A2.2,2.2 0 1 1 6,7 M6,13.6 A2.2,2.2 0 1 1 6,18 A2.2,2.2 0 1 1 6,13.6 M8,9.8 L19,16 M8,15.2 L19,9";
                case "paste": return "M8,4 L16,4 L16,7 L8,7 Z M6,6 L5,6 C4.4,6 4,6.4 4,7 L4,19 C4,19.6 4.4,20 5,20 L19,20 C19.6,20 20,19.6 20,19 L20,7 C20,6.4 19.6,6 19,6 L18,6";
                default: return "M12,12 A2,2 0 1 1 12,8 A2,2 0 1 1 12,12";
            }
        }

        public static bool NeedsNativeShellIcon(FileItem item)
        {
            if (item == null || item.IsDirectory || string.IsNullOrEmpty(item.Extension)) return false;
            string ext = item.Extension;
            return ext.Equals(".lnk", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".exe", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".url", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".ico", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".msi", StringComparison.OrdinalIgnoreCase) ||
                   ext.Equals(".appref-ms", StringComparison.OrdinalIgnoreCase);
        }

        public static Task<BitmapSource> LoadShellIconAsync(string path)
        {
            if (string.IsNullOrEmpty(path)) return Task.FromResult((BitmapSource)null);
            lock (ShellIconLock)
            {
                BitmapSource cached;
                if (ShellIconCache.TryGetValue(path, out cached)) return Task.FromResult(cached);
            }

            return Task.Run(delegate
            {
                IntPtr hIcon = IntPtr.Zero;
                try
                {
                    if (!File.Exists(path)) return (BitmapSource)null;
                    hIcon = NativeWin32.ExtractHighResShellHIcon(path);
                    if (hIcon == IntPtr.Zero) return (BitmapSource)null;

                    BitmapSource bmp = System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(
                        hIcon,
                        Int32Rect.Empty,
                        BitmapSizeOptions.FromEmptyOptions());
                    bmp.Freeze();

                    lock (ShellIconLock)
                    {
                        if (ShellIconCache.Count > 500) ShellIconCache.Clear();
                        ShellIconCache[path] = bmp;
                    }
                    return bmp;
                }
                catch
                {
                    return (BitmapSource)null;
                }
                finally
                {
                    if (hIcon != IntPtr.Zero) NativeWin32.DestroyIcon(hIcon);
                }
            });
        }

        public static Task<BitmapSource> LoadThumbnailAsync(string path, int decodeWidth)
        {
            string cacheKey = path + "|" + decodeWidth;
            lock (ThumbLock)
            {
                BitmapSource cached;
                if (ThumbCache.TryGetValue(cacheKey, out cached)) return Task.FromResult(cached);
            }

            return Task.Run(delegate
            {
                try
                {
                    if (!File.Exists(path)) return (BitmapSource)null;
                    FileInfo fi = new FileInfo(path);
                    if (fi.Length > 25 * 1024 * 1024) return (BitmapSource)null;

                    byte[] bytes = File.ReadAllBytes(path);
                    using (MemoryStream ms = new MemoryStream(bytes))
                    {
                        BitmapImage bi = new BitmapImage();
                        bi.BeginInit();
                        bi.CacheOption = BitmapCacheOption.OnLoad;
                        bi.DecodePixelWidth = decodeWidth;
                        bi.StreamSource = ms;
                        bi.EndInit();
                        bi.Freeze();

                        lock (ThumbLock)
                        {
                            if (!ThumbCache.ContainsKey(cacheKey))
                            {
                                ThumbCache[cacheKey] = bi;
                                ThumbLru.AddLast(cacheKey);
                                if (ThumbLru.Count > MaxThumbCache)
                                {
                                    string oldest = ThumbLru.First.Value;
                                    ThumbLru.RemoveFirst();
                                    ThumbCache.Remove(oldest);
                                }
                            }
                        }
                        return (BitmapSource)bi;
                    }
                }
                catch { return (BitmapSource)null; }
            });
        }
    }
}
