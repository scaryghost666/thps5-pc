using System;
using System.Globalization;
using System.IO;

namespace Thps5Launcher.Core
{
    /// <summary>The launcher's own choices, in user\launcher.ini.</summary>
    public sealed class LauncherSettings
    {
        private readonly IniFile _ini;
        public LauncherSettings(string file) { _ini = new IniFile(file); }

        public string GameDir { get => _ini.Get("game_dir"); set => Put("game_dir", value); }
        public string UpdateDir { get => _ini.Get("update_dir"); set => Put("update_dir", value); }
        public string Runtime { get => _ini.Get("runtime"); set => Put("runtime", value); }
        public string Gpu { get => _ini.Get("gpu"); set => Put("gpu", value); }
        public string AfterLaunch { get => _ini.Get("after_launch", "minimize"); set => Put("after_launch", value); }
        public string StartPage { get => _ini.Get("start_page", "home"); set => Put("start_page", value); }
        public string WindowMode { get => _ini.Get("window_mode", "remember"); set => Put("window_mode", value); }
        public string WindowBounds { get => _ini.Get("window_bounds"); set => Put("window_bounds", value); }
        public bool ReduceMotion { get => _ini.GetBool("reduce_motion", false); set => Put("reduce_motion", value ? "1" : "0"); }
        public string Background { get => _ini.Get("background"); set => Put("background", value); }
        public string Logo { get => _ini.Get("logo"); set => Put("logo", value); }
        public DateTime? LastStart { get => Time("last_start"); set => Put("last_start", Text(value)); }
        public DateTime? LastEnd { get => Time("last_end"); set => Put("last_end", Text(value)); }
        public long PlayedSeconds { get => long.TryParse(_ini.Get("played_seconds"), out var v) ? v : 0; set => Put("played_seconds", value.ToString()); }

        private DateTime? Time(string key) => DateTime.TryParse(_ini.Get(key), CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind, out var v) ? v.ToLocalTime() : (DateTime?)null;
        private static string Text(DateTime? v) => v?.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture) ?? "";
        private void Put(string key, string value) { if (_ini.Get(key, null) != value) { _ini.Set(key, value); Save(); } }
        private void Save()
        {
            try { _ini.Save(); SaveError = null; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { SaveError = e.Message; }
        }
        public string SaveError { get; private set; }
        public void Reload() => _ini.Reload();
    }
}
