using System;
using System.Windows;
using System.Windows.Media;

namespace SwiftFinder
{
    public static class ThemeManager
    {
        public static bool IsDarkMode { get; private set; }

        private static Color Hex(string hex)
        {
            return (Color)ColorConverter.ConvertFromString(hex);
        }

        private static SolidColorBrush Brush(string hex)
        {
            SolidColorBrush b = new SolidColorBrush(Hex(hex));
            b.Freeze();
            return b;
        }

        public static void ApplyTheme(ResourceDictionary resources, bool darkMode)
        {
            IsDarkMode = darkMode;

            if (!darkMode)
            {
                SetBrush(resources, "BgCanvas", "#FFFFFF");
                SetBrush(resources, "BgSidebar", "#F6F7F9");
                SetBrush(resources, "BgToolbar", "#FAFBFC");
                SetBrush(resources, "BgInspector", "#FAFBFC");
                SetBrush(resources, "BgCard", "#FFFFFF");
                SetBrush(resources, "BgCardSubtle", "#F2F4F6");

                SetBrush(resources, "BgHover", "#EFF2F6");
                SetBrush(resources, "BgPressed", "#E5E8EB");
                SetBrush(resources, "BgSelected", "#E8F3FF");
                SetBrush(resources, "BgSelectedBorder", "#B8D8FF");
                SetBrush(resources, "BgSidebarActive", "#E8F3FF");
                SetBrush(resources, "BgPill", "#F2F4F6");
                SetBrush(resources, "BgPillActive", "#FFFFFF");
                SetBrush(resources, "BgInput", "#F2F4F6");
                SetBrush(resources, "BgInputFocus", "#FFFFFF");
                SetBrush(resources, "BgToast", "#191F28");

                SetBrush(resources, "TextPrimary", "#191F28");
                SetBrush(resources, "TextSecondary", "#4E5968");
                SetBrush(resources, "TextTertiary", "#8B95A1");
                SetBrush(resources, "TextOnAccent", "#FFFFFF");
                SetBrush(resources, "TextToast", "#FFFFFF");

                SetBrush(resources, "AccentBlue", "#3182F6");
                SetBrush(resources, "AccentBlueHover", "#1B64DA");
                SetBrush(resources, "AccentBlueSoft", "#E8F3FF");
                SetBrush(resources, "AccentDanger", "#F04452");
                SetBrush(resources, "AccentDangerSoft", "#FFECEE");
                SetBrush(resources, "AccentWarning", "#F59E0B");
                SetBrush(resources, "AccentSuccess", "#00C471");

                SetBrush(resources, "BorderSubtle", "#ECEEF2");
                SetBrush(resources, "BorderDefault", "#E5E8EB");
                SetBrush(resources, "BorderStrong", "#D1D6DB");
                SetBrush(resources, "ScrollbarThumb", "#D1D6DB");
                SetBrush(resources, "ScrollbarThumbHover", "#B0B8C1");
                SetBrush(resources, "DriveBarTrack", "#E5E8EB");
                SetBrush(resources, "OverlayDim", "#45191F28");
            }
            else
            {
                SetBrush(resources, "BgCanvas", "#17171C");
                SetBrush(resources, "BgSidebar", "#1D1D24");
                SetBrush(resources, "BgToolbar", "#1B1B22");
                SetBrush(resources, "BgInspector", "#1B1B22");
                SetBrush(resources, "BgCard", "#23232C");
                SetBrush(resources, "BgCardSubtle", "#262630");

                SetBrush(resources, "BgHover", "#2A2A35");
                SetBrush(resources, "BgPressed", "#333340");
                SetBrush(resources, "BgSelected", "#1D3252");
                SetBrush(resources, "BgSelectedBorder", "#3182F6");
                SetBrush(resources, "BgSidebarActive", "#1D3252");
                SetBrush(resources, "BgPill", "#262630");
                SetBrush(resources, "BgPillActive", "#343442");
                SetBrush(resources, "BgInput", "#262630");
                SetBrush(resources, "BgInputFocus", "#2C2C38");
                SetBrush(resources, "BgToast", "#F2F4F6");

                SetBrush(resources, "TextPrimary", "#F2F4F6");
                SetBrush(resources, "TextSecondary", "#B0B8C1");
                SetBrush(resources, "TextTertiary", "#6B7684");
                SetBrush(resources, "TextOnAccent", "#FFFFFF");
                SetBrush(resources, "TextToast", "#191F28");

                SetBrush(resources, "AccentBlue", "#4593FC");
                SetBrush(resources, "AccentBlueHover", "#3182F6");
                SetBrush(resources, "AccentBlueSoft", "#1D3252");
                SetBrush(resources, "AccentDanger", "#FF5A65");
                SetBrush(resources, "AccentDangerSoft", "#3B1E23");
                SetBrush(resources, "AccentWarning", "#FBBF24");
                SetBrush(resources, "AccentSuccess", "#22D68A");

                SetBrush(resources, "BorderSubtle", "#262630");
                SetBrush(resources, "BorderDefault", "#2E2E3A");
                SetBrush(resources, "BorderStrong", "#3E3E4E");
                SetBrush(resources, "ScrollbarThumb", "#3E3E4E");
                SetBrush(resources, "ScrollbarThumbHover", "#555568");
                SetBrush(resources, "DriveBarTrack", "#2E2E3A");
                SetBrush(resources, "OverlayDim", "#80000000");
            }
        }

        private static void SetBrush(ResourceDictionary resources, string key, string hex)
        {
            resources[key] = Brush(hex);
        }
    }
}
