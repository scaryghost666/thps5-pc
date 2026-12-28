using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;

namespace Thps5Launcher.Core
{
    public sealed class Backup
    {
        public string File;
        public DateTime When;
        public bool HasSaves;
        public long Size;
    }

    /// <summary>Copies of the settings and saves, kept in user\launcher_backups. Game files are never part of them.</summary>
    public static class Backups
    {
        private const string Config = "gow3.ini", Launcher = "launcher.ini", Saves = "savedata/";

        public static string Folder(Installation it) => Path.Combine(it.UserDir, "launcher_backups");

        public static List<Backup> List(Installation it)
        {
            var found = new List<Backup>();
            if (!Directory.Exists(Folder(it))) return found;
            foreach (var file in Directory.GetFiles(Folder(it), "*.zip"))
            {
                try
                {
                    using (var zip = ZipFile.OpenRead(file))
                        if (zip.GetEntry(Config) != null || zip.GetEntry(Launcher) != null)
                            found.Add(new Backup
                            {
                                File = file, When = File.GetLastWriteTime(file), Size = new FileInfo(file).Length,
                                HasSaves = zip.Entries.Any(e => e.FullName.StartsWith(Saves))
                            });
                }
                catch (Exception e) when (e is IOException || e is InvalidDataException || e is UnauthorizedAccessException) { }
            }
            return found.OrderByDescending(b => b.When).ToList();
        }

        public static string Create(Installation it, string prefix = "backup")
        {
            Directory.CreateDirectory(Folder(it));
            var stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
            var target = Path.Combine(Folder(it), $"{prefix}_{stamp}.zip");
            for (var n = 2; File.Exists(target); n++) target = Path.Combine(Folder(it), $"{prefix}_{stamp}_{n}.zip");
            var temp = target + ".new";
            File.Delete(temp);
            using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                Add(zip, it.ConfigFile, Config);
                Add(zip, Path.Combine(it.UserDir, Launcher), Launcher);
                if (Directory.Exists(it.SaveDir))
                    foreach (var f in Directory.GetFiles(it.SaveDir, "*", SearchOption.AllDirectories))
                        Add(zip, f, Saves + f.Substring(it.SaveDir.Length).TrimStart('\\', '/').Replace('\\', '/'));
            }
            File.Move(temp, target);
            return target;
        }

        private static void Add(ZipArchive zip, string file, string name)
        {
            if (File.Exists(file)) zip.CreateEntryFromFile(file, name, CompressionLevel.Fastest);
        }

        /// <summary>Puts a backup back. What is there now is backed up first; that file is returned.</summary>
        public static string Restore(Installation it, Backup backup, bool saves)
        {
            var safety = Create(it, "before-restore");
            var staged = it.SaveDir + ".restoring";
            if (Directory.Exists(staged)) Directory.Delete(staged, true);
            using (var zip = ZipFile.OpenRead(backup.File))
            {
                zip.GetEntry(Config)?.ExtractToFile(it.ConfigFile, true);
                zip.GetEntry(Launcher)?.ExtractToFile(Path.Combine(it.UserDir, Launcher), true);
                if (!saves || !backup.HasSaves) return safety;
                var root = Path.GetFullPath(staged) + Path.DirectorySeparatorChar;
                foreach (var e in zip.Entries.Where(e => e.FullName.StartsWith(Saves) && e.Name.Length > 0))
                {
                    var target = Path.GetFullPath(Path.Combine(root, e.FullName.Substring(Saves.Length)));
                    if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("This backup is damaged.");
                    Directory.CreateDirectory(Path.GetDirectoryName(target));
                    e.ExtractToFile(target, true);
                }
            }
            // The whole folder is swapped, so a failed copy never leaves mixed saves.
            var old = it.SaveDir + ".replaced";
            if (Directory.Exists(old)) Directory.Delete(old, true);
            if (Directory.Exists(it.SaveDir)) Directory.Move(it.SaveDir, old);
            try { Directory.Move(staged, it.SaveDir); }
            catch { if (Directory.Exists(old)) Directory.Move(old, it.SaveDir); throw; }
            if (Directory.Exists(old)) Directory.Delete(old, true);
            return safety;
        }
    }
}
