using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Thps5Launcher.Core;

namespace Thps5Launcher.Views
{
    public sealed class AboutPage : PageBase
    {
        public static string Version => Assembly.GetExecutingAssembly().GetName().Version.ToString(3);

        public AboutPage(MainWindow app) : base(app) { }

        public override void Enter()
        {
            var it = App.Install;
            var page = Scroll("THPS5 PC Edition", "A community project that runs your own copy of the game natively on Windows. It is not made or endorsed by Activision, Sony or Tony Hawk, and it includes no game files.");
            var build = Ui.Group(page, "Build");
            Ui.Row(build, "Launcher", Version, null);
            var port = Ui.Row(build, "PC port", "Reading…", Ui.Buttons(Ui.Button("Copy details", () =>
            {
                try { Clipboard.SetText(Details(it)); App.Notify("Build details copied."); }
                catch (System.Runtime.InteropServices.COMException) { App.Notify("Another app is using the clipboard. Try again."); }
            })));
            Ui.Row(build, "Game", $"{it.GameTitle}, {Installation.TitleId}, version {(it.GameVersion.Length > 0 ? Installation.Pretty(it.GameVersion) : "unknown")}", null);
            Fill(port, it);

            var credits = Ui.Group(page, "Credits");
            Ui.Row(credits, "wipeout_pc", "The native runtime this port is built on, by its author and contributors.", null);
            Ui.Row(credits, "bloodborne_pc", "The original native port, by deadinside28. Windows version by Supermedo.", null);
            Ui.Row(credits, "shadPS4", "Graphics translation to Vulkan, by the shadPS4 team. Blending and depth fixes by cuesta4.", null);
            Ui.Row(credits, "Libraries", "SDL3, FFmpeg, Dear ImGui, LibAtrac9, sirit, xbyak, Vulkan Memory Allocator, miniz, Python and others.", null);
            Ui.Row(credits, "Typefaces", "Barlow and Barlow Condensed, by The Barlow Project Authors. SIL Open Font License.", null);
            Ui.Row(credits, "Artwork", "Shown from your own copy of the game. It belongs to its owners.", null);
            Ui.Row(credits, "License", "The port is free software under the GNU GPL, version 2 or later.", Ui.Buttons(Ui.Button("Read license", () =>
            {
                var f = Path.Combine(it.Root, "LICENSE");
                if (File.Exists(f)) App.OpenWith("notepad.exe", f); else App.Notify("The LICENSE file is missing from the port's folder.");
            })));
        }

        private static async void Fill(TextBlock line, Installation it) => line.Text = await Task.Run(() => PortBuild(it));

        private static string PortBuild(Installation it)
        {
            try
            {
                using (var f = File.OpenRead(it.Runtime)) using (var sha = SHA256.Create())
                    return $"Build {BitConverter.ToString(sha.ComputeHash(f)).Replace("-", "").Substring(0, 10).ToLowerInvariant()}, installed {File.GetLastWriteTime(it.Runtime):yyyy-MM-dd}";
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return "Not found"; }
        }

        private static string Details(Installation it) =>
            $"THPS5 PC Edition launcher {Version}\r\nPC port: {PortBuild(it)}\r\nGame: {Installation.TitleId} {it.GameVersion}\r\nWindows: {Environment.OSVersion.Version}\r\n";
    }
}
