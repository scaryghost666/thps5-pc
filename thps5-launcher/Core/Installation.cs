using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Thps5Launcher.Core
{
    public sealed class Check
    {
        public Check(string title, bool ok, string detail) { Title = title; Ok = ok; Detail = detail; }
        public string Title { get; }
        public bool Ok { get; }
        public string Detail { get; }
    }

    /// <summary>The PC port (this folder) and the player's own game files. Everything here only reads.</summary>
    public sealed class Installation
    {
        public const string TitleId = "CUSA01412";
        public const string RequiredVersion = "01.07";
        public const string DefaultRuntime = @"bin\gow3-probe.exe";

        public string Root { get; private set; }
        public string GameDir { get; private set; } = "";
        public string UpdateDir { get; private set; } = "";
        public string Runtime { get; private set; } = "";
        public string GameTitle { get; private set; } = "Tony Hawk's Pro Skater 5";
        public string GameVersion { get; private set; } = "";
        public IReadOnlyList<Check> Checks { get; private set; } = new Check[0];
        public bool Ready => Checks.Count > 0 && Checks.All(c => c.Ok);
        public Check FirstProblem => Checks.FirstOrDefault(c => !c.Ok);
        public bool UsesDefaultRuntime => SamePath(Runtime, Path.Combine(Root, "bin", "gow3-probe.exe"));

        public string UserDir => Path.Combine(Root, "user");
        public string ConfigFile => Path.Combine(Root, "gow3.ini");
        public string LogFile => Path.Combine(UserDir, "last_run.log");
        public string PreviousLogFile => Path.Combine(UserDir, "previous_run.log");
        public string SaveDir => Path.Combine(UserDir, "savedata");
        public string ScreenshotDir => Path.Combine(UserDir, "screenshots");

        public static bool IsRoot(string folder) =>
            !string.IsNullOrEmpty(folder) && File.Exists(Path.Combine(folder, "run.py")) &&
            Directory.Exists(Path.Combine(folder, "scripts"));

        /// <summary>The port's folder: the one the launcher is in, or a parent of it.</summary>
        public static string FindRoot(string start)
        {
            for (var d = new DirectoryInfo(start); d != null; d = d.Parent)
                if (IsRoot(d.FullName)) return Trim(d.FullName);
            return Trim(start);
        }

        private static string Trim(string folder)
        {
            var short_ = folder.TrimEnd('\\', '/');
            return short_.Length < 3 ? folder : short_; // a drive's root keeps its slash
        }

        public static Installation Inspect(string root, string gameDir, string updateDir, string runtime)
        {
            var it = new Installation { Root = root };
            if (!IsGame(gameDir) || !(string.IsNullOrEmpty(updateDir) || IsUpdate(updateDir)) || string.IsNullOrEmpty(updateDir))
            {
                var (foundGame, foundUpdate) = Find(root, gameDir);
                if (!IsGame(gameDir)) gameDir = foundGame ?? gameDir;
                if (!IsUpdate(updateDir)) updateDir = foundUpdate ?? updateDir;
            }
            it.GameDir = gameDir ?? "";
            it.UpdateDir = updateDir ?? "";
            it.Runtime = string.IsNullOrEmpty(runtime) ? Path.Combine(root, "bin", "gow3-probe.exe") : runtime;

            var checks = new List<Check>();
            var missing = new[] { "run.py", @"python\bin\python.exe", @"scripts\patches.py", @"patches\THPS5.xml", @"bin\SDL3.dll" }
                .Where(f => !File.Exists(Path.Combine(root, f.Replace('\\', Path.DirectorySeparatorChar)))).ToList();
            checks.Add(new Check("PC port", missing.Count == 0, missing.Count == 0
                ? root : "Missing from the launcher's folder: " + string.Join(", ", missing)));
            checks.Add(new Check("Game executable", File.Exists(it.Runtime), File.Exists(it.Runtime)
                ? it.Runtime : "Not found: " + it.Runtime));

            var sfo = SfoOf(it.GameDir);
            if (sfo.TryGetValue("TITLE", out var title) && title.Length > 0) it.GameTitle = title;
            checks.Add(GameCheck(it.GameDir, sfo));

            var baseVersion = Version(sfo);
            var updateSfo = SfoOf(it.UpdateDir);
            var updated = IsUpdate(it.UpdateDir);
            it.GameVersion = updated ? Version(updateSfo) : baseVersion;
            if (baseVersion == RequiredVersion && !updated)
                checks.Add(new Check("Update 1.07", true, "Already part of the game folder"));
            else if (updated && it.GameVersion == RequiredVersion)
                checks.Add(new Check("Update 1.07", true, it.UpdateDir));
            else if (updated)
                checks.Add(new Check("Update 1.07", false, $"This update is version {Pretty(it.GameVersion)}. The PC port needs 1.07."));
            else
                checks.Add(new Check("Update 1.07", false, "Not found. The PC port needs the game's 1.07 update folder."));
            it.Checks = checks;
            return it;
        }

        private static Check GameCheck(string folder, Dictionary<string, string> sfo)
        {
            const string name = "Game files";
            if (string.IsNullOrEmpty(folder)) return new Check(name, false, "Choose the folder with your own copy of the game.");
            if (!Directory.Exists(folder)) return new Check(name, false, "This folder does not exist: " + folder);
            if (!File.Exists(Path.Combine(folder, "eboot.bin"))) return new Check(name, false, "No eboot.bin in " + folder);
            if (!sfo.TryGetValue("TITLE_ID", out var id)) return new Check(name, false, @"sce_sys\param.sfo is missing or unreadable in " + folder);
            if (id != TitleId) return new Check(name, false, $"This is a different game ({id}). The port runs {TitleId}.");
            var missing = new[] { Path.Combine("sce_module", "libc.prx"), Path.Combine("sce_module", "libSceFios2.prx") }
                .Where(f => !File.Exists(Path.Combine(folder, f))).ToList();
            if (!Directory.Exists(Path.Combine(folder, "THWGame"))) missing.Add("THWGame");
            return missing.Count > 0
                ? new Check(name, false, "Incomplete copy. Missing: " + string.Join(", ", missing))
                : new Check(name, true, folder);
        }

        private static Dictionary<string, string> SfoOf(string folder) =>
            string.IsNullOrEmpty(folder) ? new Dictionary<string, string>() : Sfo.Read(Path.Combine(folder, "sce_sys", "param.sfo"));

        private static string Version(Dictionary<string, string> sfo) => sfo.TryGetValue("APP_VER", out var v) ? v : "";

        public static string Pretty(string version) =>
            decimal.TryParse(version, NumberStyles.Number, CultureInfo.InvariantCulture, out var v) ? v.ToString("0.00", CultureInfo.InvariantCulture) : version;

        private static bool Is(string folder, bool update)
        {
            if (string.IsNullOrEmpty(folder) || !File.Exists(Path.Combine(folder, "eboot.bin"))) return false;
            var sfo = SfoOf(folder);
            return sfo.TryGetValue("TITLE_ID", out var id) && id == TitleId &&
                   sfo.TryGetValue("CATEGORY", out var c) && (c == "gp") == update;
        }

        public static bool IsGame(string folder) => Is(folder, false);
        public static bool IsUpdate(string folder) => Is(folder, true);

        /// <summary>Looks beside the port, beside its parents and beside a game folder already chosen.</summary>
        private static (string game, string update) Find(string root, string hint)
        {
            string game = null, update = null;
            var places = new List<string>();
            for (var d = new DirectoryInfo(root); d != null && places.Count < 4; d = d.Parent) places.Add(d.FullName);
            if (!string.IsNullOrEmpty(hint) && Directory.Exists(hint)) places.Insert(0, Path.GetDirectoryName(hint.TrimEnd('\\', '/')) ?? hint);
            foreach (var place in places)
            {
                try
                {
                    foreach (var folder in new[] { place }.Concat(Directory.EnumerateDirectories(place).Take(400)))
                    {
                        if (game == null && IsGame(folder)) game = folder;
                        if (update == null && IsUpdate(folder)) update = folder;
                    }
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
                if (game != null && update != null) break;
            }
            return (game, update);
        }

        public static bool SamePath(string a, string b)
        {
            try { return string.Equals(Path.GetFullPath(a), Path.GetFullPath(b), StringComparison.OrdinalIgnoreCase); }
            catch (Exception) { return false; }
        }
    }
}
