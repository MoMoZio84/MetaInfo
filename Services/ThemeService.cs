using Microsoft.Win32;
using System.Windows.Media;

namespace MediaInfo.Services
{
    public enum ThemeMode { System, Light, Dark }

    public static class ThemeService
    {
        public static ThemeMode CurrentMode { get; private set; } = ThemeMode.System;

        public static void SetMode(ThemeMode mode) => CurrentMode = mode;

        public static bool IsDarkMode() => CurrentMode switch
        {
            ThemeMode.Dark  => true,
            ThemeMode.Light => false,
            _               => IsSystemDark()
        };

        private static bool IsSystemDark()
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
                var value = key?.GetValue("AppsUseLightTheme");
                return value is int i && i == 0;
            }
            catch { return false; }
        }

        public static Color Background    => IsDarkMode() ? Color.FromRgb(28, 28, 28)   : Color.FromRgb(243, 243, 243);
        public static Color Surface       => IsDarkMode() ? Color.FromRgb(40, 40, 40)   : Colors.White;
        public static Color SurfaceAlt    => IsDarkMode() ? Color.FromRgb(50, 50, 50)   : Color.FromRgb(248, 248, 248);
        public static Color Foreground    => IsDarkMode() ? Color.FromRgb(230, 230, 230) : Color.FromRgb(20, 20, 20);
        public static Color SecondaryText => IsDarkMode() ? Color.FromRgb(160, 160, 160) : Color.FromRgb(90, 90, 90);
        public static Color Accent        => IsDarkMode() ? Color.FromRgb(76, 158, 235)  : Color.FromRgb(0, 95, 184);
        public static Color Border        => IsDarkMode() ? Color.FromRgb(65, 65, 65)   : Color.FromRgb(200, 200, 200);
        public static Color ReadOnly      => IsDarkMode() ? Color.FromRgb(35, 35, 35)   : Color.FromRgb(246, 246, 246);
        public static Color MenuBg        => IsDarkMode() ? Color.FromRgb(40, 40, 40)   : Color.FromRgb(249, 249, 249);
        public static Color MenuHighlight => IsDarkMode() ? Color.FromRgb(65, 65, 65)   : Color.FromRgb(210, 230, 255);
        public static Color TabSelected   => IsDarkMode() ? Color.FromRgb(55, 55, 55)   : Colors.White;
        public static Color TabUnselected => IsDarkMode() ? Color.FromRgb(35, 35, 35)   : Color.FromRgb(232, 232, 232);
        public static Color ButtonBg      => IsDarkMode() ? Color.FromRgb(55, 55, 55)   : Color.FromRgb(238, 238, 238);
        public static Color ButtonHover   => IsDarkMode() ? Color.FromRgb(70, 70, 70)   : Color.FromRgb(220, 235, 255);
        public static Color StatusBg      => IsDarkMode() ? Color.FromRgb(34, 34, 34)   : Color.FromRgb(240, 240, 240);
    }
}
