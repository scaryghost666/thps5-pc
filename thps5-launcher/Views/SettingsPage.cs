using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows;
using Microsoft.Win32;
using Thps5Launcher.Core;

namespace Thps5Launcher.Views
{
    public sealed class SettingsPage : PageBase
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "THPS5 Launcher";
        private const string Pictures = "Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.tif;*.tiff";

        public SettingsPage(MainWindow app) : base(app) { }

        private static string Exe => Assembly.GetExecutingAssembly().Location;

        public override void Enter()
        {
            var p = App.Prefs;
            var page = Scroll("Settings", "How the launcher looks and behaves.");

            var play = Ui.Group(page, "When you play");
            Ui.Row(play, "Once the game is up", "The launcher comes back when you quit, unless you choose Close.", Ui.Choice(p.AfterLaunch, v => p.AfterLaunch = v, true,
                ("minimize", "Minimize"), ("keep", "Stay open"), ("close", "Close")), 320);

            var start = Ui.Group(page, "Startup");
            Ui.Row(start, "Open on", null, Ui.Choice(p.StartPage, v => p.StartPage = v, false, ("home", "Home"), ("graphics", "Graphics"), ("settings", "Settings"), ("files", "Game files"), ("about", "About")));
            Ui.Row(start, "Launcher window", "Whether it opens as you left it.", Ui.Choice(p.WindowMode, v => p.WindowMode = v, true, ("remember", "As I left it"), ("normal", "Window"), ("maximized", "Maximized")), 320);
            Ui.Row(start, "Start with Windows", "Opens the launcher when you sign in. The game itself does not start.", Ui.Toggle(StartsWithWindows(), StartWithWindows));
            Ui.Row(start, "Desktop shortcut", null, Ui.Buttons(Ui.Button("Create shortcut", Shortcut)));

            var look = Ui.Group(page, "Artwork");
            Ui.Row(look, "Background", string.IsNullOrEmpty(p.Background) ? "The key art from your copy of the game." : p.Background,
                Ui.Buttons(Ui.Button("Choose picture", () => Pick("Choose a background", v => p.Background = v)), Ui.Button("Use game art", () => Set(() => p.Background = ""))));
            Ui.Row(look, "Logo", string.IsNullOrEmpty(p.Logo) ? "Taken from your game's own icon. A PNG with a transparent background works best." : p.Logo,
                Ui.Buttons(Ui.Button("Choose picture", () => Pick("Choose a logo", v => p.Logo = v)), Ui.Button("Use game logo", () => Set(() => p.Logo = ""))));
            Ui.Row(look, "Reduce motion", "Turns off the background movement and page transitions.", Ui.Toggle(p.ReduceMotion, v => { p.ReduceMotion = v; App.Drift(); }));

            var pad = Ui.Group(page, "Game controller");
            pad.IsEnabled = App.Runner.State == GameState.Idle;
            try
            {
                var ini = new IniFile(App.Install.ConfigFile);
                Ui.Row(pad, "Vibration", "0% turns it off.", Ui.Percent(Clamp(ini.GetInt("vibration", 100), 100), 100, v => PutGame("vibration", v)));
                Ui.Row(pad, "Stick deadzone", "Raise it if a stick drifts. 0% keeps the game's own.", Ui.Percent(Clamp(ini.GetInt("stick_deadzone", 0), 50), 50, v => PutGame("stick_deadzone", v)));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { Ui.Row(pad, "Controller settings could not be read", e.Message, null); }
        }

        private static int Clamp(int v, int max) => Math.Max(0, Math.Min(max, v));

        private void PutGame(string key, int value)
        {
            if (App.Runner.State != GameState.Idle) { App.Notify("Close the game before changing this."); return; }
            try { var ini = new IniFile(App.Install.ConfigFile); ini.Set(key, value.ToString()); ini.Save(); App.Notify("Saved. It applies the next time you play."); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { App.ReportError("That change could not be saved", "Windows would not write the game's settings file.", e.Message); }
        }

        private async void Set(Action change) { change(); await App.LoadArt(); Enter(); }

        private void Pick(string title, Action<string> set)
        {
            var d = new OpenFileDialog { Title = title, Filter = Pictures, InitialDirectory = Directory.Exists(App.Install.ScreenshotDir) ? App.Install.ScreenshotDir : null };
            if (d.ShowDialog(App) != true) return;
            if (Artwork.Read(d.FileName) == null) { App.ReportError("That picture could not be opened", "It may be damaged or in a format Windows cannot read. PNG and JPEG always work.", d.FileName); return; }
            Set(() => set(d.FileName));
        }

        private static bool StartsWithWindows()
        {
            try { using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return (k?.GetValue(RunName) as string)?.Trim('"').Equals(Exe, StringComparison.OrdinalIgnoreCase) == true; }
            catch (Exception e) when (e is System.Security.SecurityException || e is UnauthorizedAccessException) { return false; }
        }

        private void StartWithWindows(bool on)
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (on) k.SetValue(RunName, "\"" + Exe + "\""); else k.DeleteValue(RunName, false);
            }
            catch (Exception e) when (e is System.Security.SecurityException || e is UnauthorizedAccessException || e is IOException)
            { App.ReportError("Windows did not allow this change", "Startup apps may be managed on this PC.", e.Message); Enter(); }
        }

        private void Shortcut()
        {
            try
            {
                var type = Type.GetTypeFromProgID("WScript.Shell", true);
                var shell = Activator.CreateInstance(type);
                var file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "THPS5 PC Edition.lnk");
                var link = type.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { file });
                var t = link.GetType();
                t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, link, new object[] { Exe });
                t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, link, new object[] { Path.GetDirectoryName(Exe) });
                t.InvokeMember("Save", BindingFlags.InvokeMethod, null, link, null);
                Marshal.ReleaseComObject(link); Marshal.ReleaseComObject(shell);
                App.Notify("Shortcut added to your desktop.");
            }
            catch (Exception e) when (e is COMException || e is TargetInvocationException || e is UnauthorizedAccessException || e is TypeLoadException)
            { App.ReportError("The shortcut could not be created", "You can still right-click the launcher and choose Show more options, Send to, Desktop.", (e.InnerException ?? e).Message); }
        }
    }
}
