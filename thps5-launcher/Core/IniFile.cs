using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace Thps5Launcher.Core
{
    /// <summary>A key=value file. Only the keys that are set change; every other line, its order and
    /// its comments stay as they were (gow3.ini is shared with the game's own menu).</summary>
    public sealed class IniFile
    {
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);
        private readonly List<string> _lines = new List<string>();
        private string _newline = "\n";

        public IniFile(string path) { Path = path; Reload(); }

        public string Path { get; }

        public void Reload()
        {
            _lines.Clear();
            if (!File.Exists(Path)) return;
            var text = File.ReadAllText(Path, Utf8);
            _newline = text.Contains("\r\n") ? "\r\n" : "\n"; // kept as the game wrote it
            _lines.AddRange(text.Split('\n').Select(l => l.TrimEnd('\r')));
            if (_lines[_lines.Count - 1].Length == 0) _lines.RemoveAt(_lines.Count - 1);
        }

        private static string KeyOf(string line)
        {
            var trimmed = line.TrimStart();
            var at = trimmed.IndexOf('=');
            return at <= 0 || trimmed[0] == '#' || trimmed[0] == ';' ? null : trimmed.Substring(0, at).Trim();
        }

        public string Get(string key, string fallback = "")
        {
            // The last one wins, as in the game's own reader.
            var line = _lines.LastOrDefault(l => KeyOf(l) == key);
            return line == null ? fallback : line.Substring(line.IndexOf('=') + 1).Trim();
        }

        public int GetInt(string key, int fallback) => int.TryParse(Get(key), out var v) ? v : fallback;

        public bool GetBool(string key, bool fallback) => Has(key) ? Get(key) != "0" : fallback;

        public bool Has(string key) => _lines.Any(l => KeyOf(l) == key);

        public void Set(string key, string value)
        {
            value = (value ?? "").Replace("\r", " ").Replace("\n", " ");
            var found = false;
            for (var i = 0; i < _lines.Count; i++)
            {
                if (KeyOf(_lines[i]) != key) continue;
                _lines[i] = key + "=" + value;
                found = true;
            }
            if (!found) _lines.Add(key + "=" + value);
        }

        /// <summary>Written beside the file and moved over it: a crash never leaves half a file.</summary>
        public void Save()
        {
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(Path));
            var temp = Path + ".new";
            File.WriteAllText(temp, string.Join(_newline, _lines) + _newline, Utf8);
            if (File.Exists(Path)) File.Replace(temp, Path, null);
            else File.Move(temp, Path);
        }
    }
}
