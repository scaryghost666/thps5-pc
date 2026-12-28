using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Thps5Launcher.Core;

namespace Thps5Launcher.Views
{
    /// <summary>Only what the PC port reads from gow3.ini (gpu/shim/gow3_settings.cpp) and works with this game.</summary>
    public sealed class GraphicsPage : PageBase
    {
        // The port's own defaults (gow3_settings.h).
        private static readonly Dictionary<string, string> Defaults = new Dictionary<string, string>
        {
            ["display_mode"] = "windowed", ["vsync"] = "1", ["fps_limit"] = "0", ["anisotropy"] = "0", ["rcas"] = "1", ["rcas_strength"] = "75",
            ["frames_queued"] = "1", ["async_shaders"] = "1", ["show_fps"] = "0"
        };
        private static List<(string, string)> _cards;
        private IniFile _ini;
        private StackPanel _groups;
        private Border _locked;

        public GraphicsPage(MainWindow app) : base(app)
        {
            App.StateChangedForPages += (s, e) => { if (_groups != null) Lock(); };
        }

        private void Lock()
        {
            var on = App.Runner.State != GameState.Idle;
            if (_groups.IsEnabled == on && !on) Enter(); // the game saves its own menu's changes: read them
            _groups.IsEnabled = !on;
            _locked.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        }

        private string Get(string key) => _ini.Get(key, Defaults[key]);

        private void Put(string key, string value)
        {
            try
            {
                _ini.Reload(); _ini.Set(key, value); _ini.Save();
                App.Notify("Saved. It applies the next time you play.");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            { App.ReportError("That change could not be saved", "Windows would not write the game's settings file. Check that the folder is not read-only.", e.Message); }
        }

        public override void Enter()
        {
            try { _ini = new IniFile(App.Install.ConfigFile); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            { Scroll("Graphics", "The game's settings file could not be read: " + e.Message); _groups = null; return; }

            var page = Scroll("Graphics", "Changes save as you make them and apply the next time you play.");
            _locked = new Border { Background = System.Windows.Media.Brushes.Transparent, BorderBrush = (System.Windows.Media.Brush)FindResource("Orange"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(16, 12, 16, 12), Margin = new Thickness(0, 20, 0, 0),
                Child = Ui.Text("The game is running. Change these in the game with Insert, or R3 + L2, or close it first.") };
            page.Children.Add(_locked);
            _groups = new StackPanel(); page.Children.Add(_groups);

            var display = Ui.Group(_groups, "Display");
            Ui.Row(display, "Display mode", "Fullscreen uses your desktop's own resolution.", Ui.Choice(Get("display_mode"), v => Put("display_mode", v), true,
                ("windowed", "Window"), ("borderless", "Borderless"), ("fullscreen", "Fullscreen")), 320);
            var fixedSize = Ui.Choice("native", v => { }, false, ("native", "1920 × 1080")); fixedSize.IsEnabled = false;
            Ui.Row(display, "Resolution", "This build draws the game at 1920 × 1080, its original size, and fits it to your screen. Other sizes are not available yet.", fixedSize);
            var mode = Native.Display(App);
            Ui.Row(display, "Refresh rate", (mode == null || mode.Value.hz < 2 ? "" : $"This display runs at {mode.Value.hz} Hz. ") + "The game always follows the rate set in Windows.",
                Ui.Buttons(Ui.Button("Windows display settings", () => App.OpenLink("ms-settings:display"))));
            Ui.Row(display, "VSync", "Prevents tearing. Adds a little input delay.", Ui.Toggle(Get("vsync") != "0", v => Put("vsync", v ? "1" : "0")));
            Ui.Row(display, "Frame rate limit", "60 is the game's full speed and the most this build supports. 30 and 40 have not been tested with this game.",
                Ui.Choice(Get("fps_limit") == "60" ? "0" : Get("fps_limit"), v => Put("fps_limit", v), true, ("30", "30"), ("40", "40"), ("0", "60")));

            var quality = Ui.Group(_groups, "Image quality");
            Ui.Row(quality, "Anisotropic filtering", "Sharper floors and ramps in the distance. Costs little on most graphics cards.",
                Ui.Choice(Get("anisotropy"), v => Put("anisotropy", v), false, ("0", "Game default"), ("2", "2x"), ("4", "4x"), ("8", "8x"), ("16", "16x")));
            var strength = Ui.Percent(Math.Max(0, Math.Min(100, _ini.GetInt("rcas_strength", 75))), 100, v => Put("rcas_strength", v.ToString()));
            strength.IsEnabled = Get("rcas") != "0";
            Ui.Row(quality, "Sharpening", "Works only when the game fills exactly 1920 × 1080 on your screen.",
                Ui.Toggle(Get("rcas") != "0", v => { Put("rcas", v ? "1" : "0"); strength.IsEnabled = v; }));
            Ui.Row(quality, "Sharpening strength", null, strength);

            var speed = Ui.Group(_groups, "Performance");
            var cards = new Grid();
            var gpuHint = Ui.Row(speed, "Graphics card", "Automatic uses your fastest one.", cards);
            FillCards(cards, gpuHint);
            Ui.Row(speed, "Frames prepared ahead", "Fewer means less input delay. More can smooth out uneven frame times.",
                Ui.Choice(Get("frames_queued"), v => Put("frames_queued", v), true, ("1", "1"), ("2", "2"), ("0", "No limit")));
            Ui.Row(speed, "Load shaders in the background", "Fewer pauses the first time an effect appears. The effect itself may show up a moment late.",
                Ui.Toggle(Get("async_shaders") != "0", v => Put("async_shaders", v ? "1" : "0")));
            Ui.Row(speed, "Show frame rate", "A small counter in the corner of the game.", Ui.Toggle(Get("show_fps") != "0", v => Put("show_fps", v ? "1" : "0")));

            var reset = Ui.Button("Reset graphics to defaults", async () =>
            {
                if (await App.Ask("Reset graphics?", "All graphics options on this page go back to their defaults. Your saves and controls are not affected.", null, "Cancel", "Reset") != 1) return;
                try { _ini.Reload(); foreach (var d in Defaults) _ini.Set(d.Key, d.Value); _ini.Save(); App.Prefs.Gpu = ""; Enter(); App.Notify("Graphics reset."); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { App.ReportError("The settings could not be reset", "Windows would not write the game's settings file.", e.Message); }
            });
            reset.HorizontalAlignment = HorizontalAlignment.Left; reset.Margin = new Thickness(0, 24, 0, 0);
            _groups.Children.Add(reset);
            _groups.IsEnabled = App.Runner.State == GameState.Idle;
            _locked.Visibility = _groups.IsEnabled ? Visibility.Collapsed : Visibility.Visible;
        }

        private async void FillCards(Grid host, TextBlock hint)
        {
            var root = App.Install.Root;
            if (_cards == null) _cards = await Task.Run(() => Cards(root));
            if (_cards.Count == 0) hint.Text = "Your graphics cards could not be listed, so the game picks one itself.";
            var options = new[] { ("", "Automatic") }.Concat(_cards).ToArray();
            host.Children.Clear();
            host.Children.Add(Ui.Choice(App.Prefs.Gpu, v => { App.Prefs.Gpu = v; App.Notify("Saved. It applies the next time you play."); }, false, options));
        }

        /// <summary>gow3-gpu-capabilities --list numbers the cards the way GOW3_GPU_ID does.</summary>
        private static List<(string, string)> Cards(string root)
        {
            var found = new List<(string, string)>();
            try
            {
                using (var p = Process.Start(new ProcessStartInfo(Path.Combine(root, "bin", "gow3-gpu-capabilities.exe"), "--list") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true }))
                {
                    var read = p.StandardOutput.ReadToEndAsync();
                    if (!p.WaitForExit(6000)) { p.Kill(); return found; }
                    foreach (var line in read.Result.Split('\n'))
                    {
                        var f = line.TrimEnd('\r').Split('\t');
                        if (f.Length >= 3 && f[0].All(char.IsDigit) && f[0].Length > 0) found.Add((f[0], f[1]));
                    }
                }
            }
            catch (Exception e) when (e is Win32Exception || e is InvalidOperationException || e is IOException) { }
            return found;
        }
    }
}
