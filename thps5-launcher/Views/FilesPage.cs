using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using Microsoft.Win32;
using Thps5Launcher.Core;
using Path = System.IO.Path;

namespace Thps5Launcher.Views
{
    public sealed class FilesPage : PageBase
    {
        private TextBox _log;
        private bool _previous;
        private FrameworkElement _logGroup;

        public FilesPage(MainWindow app) : base(app) { }

        private bool Busy() { if (App.Runner.State == GameState.Idle) return false; App.Notify("Close the game first."); return true; }

        public override void Enter()
        {
            App.Rescan();
            var it = App.Install; var prefs = App.Prefs;
            var page = Scroll("Game files", "The launcher only reads your game files. It never changes them.");

            var status = Ui.Group(page, it.Ready ? "Installation: complete" : "Installation: needs attention");
            foreach (var c in it.Checks)
            {
                var mark = new Path_(c.Ok).Shape;
                var name = c.Title; var buttons = new List<Button>();
                if (name == "Game files") buttons.Add(Ui.Button("Change", () => PickGame()));
                else if (name == "Update 1.07") buttons.Add(Ui.Button("Change", () => PickUpdate()));
                else if (name == "Game executable")
                {
                    buttons.Add(Ui.Button("Change", PickRuntime));
                    if (!it.UsesDefaultRuntime) buttons.Add(Ui.Button("Use standard", () => { if (Busy()) return; prefs.Runtime = ""; Enter(); }));
                }
                else buttons.Add(Ui.Button("Open", () => App.OpenFolder(it.Root)));
                var controls = Ui.Buttons(buttons.ToArray());
                controls.Children.Insert(0, mark);
                var hint = Ui.Row(status, name, c.Detail, controls);
                if (!c.Ok) hint.Foreground = (Brush)FindResource("Bad");
            }

            var open = new WrapPanel { Margin = new Thickness(0, 16, 0, 0) };
            foreach (var (label, folder) in new[] { ("Open game folder", it.GameDir), ("Open PC port folder", it.Root), ("Open saves", it.SaveDir), ("Open screenshots", it.ScreenshotDir) })
            {
                var target = folder;
                var b = Ui.Button(label, () => App.OpenFolder(target)); b.Margin = new Thickness(0, 0, 8, 8);
                b.IsEnabled = !string.IsNullOrEmpty(target) && (Directory.Exists(target) || target.StartsWith(it.UserDir)); open.Children.Add(b);
            }
            var again = Ui.Button("Check again", () => { Enter(); App.Notify(App.Install.Ready ? "Everything is in place." : App.Install.FirstProblem.Title + " needs attention."); });
            again.Margin = new Thickness(0, 0, 0, 8); open.Children.Add(again);
            page.Children.Add(open);

            var backups = Ui.Group(page, "Backups");
            Ui.Row(backups, "Back up settings and saves", "Game settings, launcher settings and your saves, in one file.", Ui.Buttons(
                Ui.Button("Open folder", () => App.OpenFolder(Backups.Folder(it))), Ui.Button("Back up now", BackUp, "Primary")));
            var list = Backups.List(it);
            foreach (var b in list.Take(5))
            {
                var backup = b;
                Ui.Row(backups, HomePage.When(b.When), (Path.GetFileName(b.File).StartsWith("before-restore") ? "Made automatically before a restore. " : "") + (b.HasSaves ? "Settings and saves" : "Settings only") + $", {Math.Max(1, b.Size / 1024):N0} KB",
                    Ui.Buttons(Ui.Button("Restore", () => Restore(backup))));
            }
            if (list.Count > 5) Ui.Row(backups, $"{list.Count - 5} older backups", "Find them all in the backups folder.", null);

            var logs = Ui.Group(page, "Logs"); _logGroup = logs;
            Ui.Row(logs, "Game log", "What the game wrote the last time it ran. Send this file if you report a problem.", Ui.Buttons(
                Ui.Button("Open folder", () => App.OpenFolder(it.UserDir)), Ui.Button("Open file", () => { var f = _previous ? it.PreviousLogFile : it.LogFile; if (File.Exists(f)) App.OpenLink(f); else App.Notify("There is no log yet."); }), Ui.Button("Copy", CopyLog)));
            var which = Ui.Choice(_previous ? "p" : "l", v => { _previous = v == "p"; ReadLog(); }, true, ("l", "Last run"), ("p", "Run before that")); which.Width = 290; which.HorizontalAlignment = HorizontalAlignment.Left; which.Margin = new Thickness(0, 4, 0, 10);
            logs.Children.Add(which);
            _log = new TextBox { IsReadOnly = true, Height = 260, FontFamily = new FontFamily("Consolas"), FontSize = 12.5, Foreground = (Brush)FindResource("Muted"), Background = (Brush)FindResource("Ink"), BorderThickness = new Thickness(0), Padding = new Thickness(12), VerticalScrollBarVisibility = ScrollBarVisibility.Auto, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 18) };
            System.Windows.Automation.AutomationProperties.SetName(_log, "End of the game log");
            logs.Children.Add(_log);
            ReadLog();
        }

        private sealed class Path_
        {
            public readonly FrameworkElement Shape;
            public Path_(bool ok) => Shape = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse(ok ? "M0,5 L4,9 L12,0" : "M0,0 L10,10 M10,0 L0,10"), StrokeThickness = 2.2, Margin = new Thickness(0, 0, 18, 0), VerticalAlignment = VerticalAlignment.Center,
                Stroke = (Brush)Application.Current.FindResource(ok ? "Good" : "Bad"), StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round
            };
        }

        public void ShowLog() => Dispatcher.BeginInvoke(new Action(() => { _previous = false; ReadLog(); _logGroup?.BringIntoView(new Rect(0, 0, 10, 420)); }), System.Windows.Threading.DispatcherPriority.Loaded);

        private async void ReadLog()
        {
            var file = _previous ? App.Install.PreviousLogFile : App.Install.LogFile;
            var text = await Task.Run(() => LogReader.Tail(file, 20 * 1024));
            _log.Text = text.Length == 0 ? "No log yet. It appears after you play." : text;
            _log.ScrollToEnd();
        }

        private void CopyLog()
        {
            try { Clipboard.SetText(_log.Text); App.Notify("The end of the log is on your clipboard."); }
            catch (System.Runtime.InteropServices.COMException) { App.Notify("Another app is using the clipboard. Try again."); }
        }

        private void PickGame()
        {
            if (Busy()) return;
            var folder = Native.PickFolder(App, "Choose your game folder (it holds eboot.bin)", App.Install.GameDir);
            if (folder == null) return;
            if (!Installation.IsGame(folder))
            {
                var inside = Path.Combine(folder, Installation.TitleId + "-app");
                if (Installation.IsGame(inside)) folder = inside;
                else { App.ReportError("That is not the game folder", $"Choose the folder that holds eboot.bin and sce_sys for {Installation.TitleId}. Its name usually ends in -app.", folder); return; }
            }
            App.Prefs.GameDir = folder; Changed();
        }

        private void PickUpdate()
        {
            if (Busy()) return;
            var folder = Native.PickFolder(App, "Choose the 1.07 update folder", App.Install.UpdateDir);
            if (folder == null) return;
            if (!Installation.IsUpdate(folder)) { App.ReportError("That is not the update folder", $"Choose the folder with the 1.07 update for {Installation.TitleId}. Its name usually ends in -patch.", folder); return; }
            App.Prefs.UpdateDir = folder; Changed();
        }

        private async void Changed() { Enter(); await App.LoadArt(); }

        private async void PickRuntime()
        {
            if (Busy()) return;
            var d = new OpenFileDialog { Title = "Choose the PC port's game executable", Filter = "Programs|*.exe", InitialDirectory = Path.Combine(App.Install.Root, "bin") };
            if (d.ShowDialog(App) != true) return;
            if (!Path.GetFileName(d.FileName).StartsWith("gow3-probe", StringComparison.OrdinalIgnoreCase) &&
                await App.Ask("Use this program?", "Only builds of the PC port (gow3-probe) can run the game. Anything else will not work.", d.FileName, "Cancel", "Use it anyway") != 1) return;
            App.Prefs.Runtime = Installation.SamePath(d.FileName, Path.Combine(App.Install.Root, "bin", "gow3-probe.exe")) ? "" : d.FileName;
            Enter();
        }

        private async void BackUp()
        {
            var it = App.Install;
            try { var f = await Task.Run(() => Backups.Create(it)); Enter(); App.Notify("Backed up to " + Path.GetFileName(f)); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { App.ReportError("The backup could not be made", "Check that the disk has space and the folder can be written to.", e.Message); }
        }

        private async void Restore(Backup b)
        {
            if (Busy()) return;
            var choice = b.HasSaves
                ? await App.Ask("Restore this backup?", $"From {HomePage.When(b.When)}. Restoring saves replaces your current progress with the progress in this backup. What you have now is backed up first.", null, "Cancel", "Settings only", "Settings and saves")
                : await App.Ask("Restore this backup?", $"Settings from {HomePage.When(b.When)}. What you have now is backed up first.", null, "Cancel", "Restore settings");
            if (choice == 0 || Busy()) return;
            var it = App.Install;
            try
            {
                await Task.Run(() => Backups.Restore(it, b, choice == 2));
                App.Prefs.Reload(); Enter(); await App.LoadArt(); App.Notify("Backup restored.");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidDataException) { App.ReportError("The backup could not be restored", "Your current settings and saves were backed up first and are in the backups folder.", e.Message); }
        }
    }
}
