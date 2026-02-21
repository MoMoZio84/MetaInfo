using System;
using System.IO;
using System.Text.Json;

namespace MediaInfo.Services
{
    public class AppSettings
    {
        public string TmdbApiKey { get; set; } = string.Empty;
        public string Language   { get; set; } = "en";
        public string ThemeMode  { get; set; } = "System";
    }

    public static class SettingsService
    {
        private static readonly string _path = Path.Combine(
            AppDomain.CurrentDomain.BaseDirectory, "settings.json");

        private static AppSettings _current = new();

        public static AppSettings Current => _current;

        public static void Load()
        {
            try
            {
                if (File.Exists(_path))
                {
                    var json = File.ReadAllText(_path);
                    _current = JsonSerializer.Deserialize<AppSettings>(json) ?? new();
                }
            }
            catch { _current = new(); }
        }

        public static void Save()
        {
            try
            {
                var json = JsonSerializer.Serialize(_current,
                    new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(_path, json);
            }
            catch { }
        }
    }
}
