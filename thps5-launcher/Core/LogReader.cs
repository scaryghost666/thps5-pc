using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace Thps5Launcher.Core
{
    public static class LogReader
    {
        /// <summary>The end of a log that may be tens of megabytes and still be written to.</summary>
        public static string Tail(string path, int bytes = 48 * 1024)
        {
            try
            {
                using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var skip = Math.Max(0, f.Length - bytes);
                    f.Seek(skip, SeekOrigin.Begin);
                    var buffer = new byte[f.Length - skip];
                    int read = 0, n;
                    while (read < buffer.Length && (n = f.Read(buffer, read, buffer.Length - read)) > 0) read += n;
                    var text = Encoding.UTF8.GetString(buffer, 0, read);
                    if (skip > 0 && text.IndexOf('\n') is var at && at >= 0) text = text.Substring(at + 1);
                    return text;
                }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return ""; }
        }

        /// <summary>run.py ends its log with "Game process exited: N"; null when it never got that far.</summary>
        public static int? ExitCode(string text)
        {
            var match = Regex.Matches(text, @"^Game process exited: (-?\d+)", RegexOptions.Multiline).Cast<Match>().LastOrDefault();
            return match != null && long.TryParse(match.Groups[1].Value, out var v) ? unchecked((int)v) : (int?)null;
        }

        /// <summary>True when one of the port's own fixes did not fit this copy of the game (scripts/patches.py).</summary>
        public static bool FixMissing(string text) =>
            Regex.IsMatch(text, @"^Patches: (.* skipped \(|none\b)", RegexOptions.Multiline);

        /// <summary>What the start is doing now, from the lines run.py and the game print.</summary>
        public static string Phase(string text)
        {
            if (text.Contains("Entering original x86-64 code")) return "Loading the game";
            if (text.Contains("Window: ")) return "Starting graphics";
            if (text.Contains("Linked modules: ")) return "Applying fixes";
            if (text.Contains("imported symbols")) return "Linking game code";
            if (text.Contains("Game and update combined")) return "Reading game files";
            return "Preparing";
        }

        /// <summary>The last lines worth showing after a failure.</summary>
        public static string Reason(string text)
        {
            var lines = text.Split('\n').Select(l => l.TrimEnd('\r')).Where(l => l.Trim().Length > 0)
                .Where(l => !l.StartsWith("Runtime: ") && !l.Contains("<Warning>") && !l.StartsWith("Game process exited")).ToList();
            return string.Join("\n", lines.Skip(Math.Max(0, lines.Count - 4)).Select(l => l.Length > 220 ? l.Substring(0, 220) + "…" : l));
        }
    }
}
