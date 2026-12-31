using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Thps5Launcher.Core
{
    public enum GameState { Idle, Preparing, Playing }

    public sealed class GameEnded : EventArgs
    {
        public bool Failed;
        public string Title, Reason;
        public TimeSpan Played;
    }

    /// <summary>Starts the game the way "Play THPS5.bat" does and follows it. The log goes through cmd's own
    /// redirection, so the game keeps running (and logging) when the launcher is closed.</summary>
    public sealed class GameRunner
    {
        private Process _shell;
        private bool _stopping, _polling;
        private DateTime _started;
        private DateTime? _gone;

        public GameState State { get; private set; }
        public string Phase { get; private set; } = "";
        /// <summary>This start could not apply every fix the game needs.</summary>
        public bool FixMissing { get; private set; }
        public DateTime Started => _started;
        public event EventHandler Changed;
        public event EventHandler<GameEnded> Ended;

        public static Dictionary<string, string> Environment(Installation it, string gpu)
        {
            var env = new Dictionary<string, string>
            {
                ["GOW3_GAME_DIR"] = it.GameDir,
                ["GOW3_MODS_ENABLED"] = "0",
                ["GOW3_DISCORD"] = "0",
                ["PYTHONUTF8"] = "1",
                ["PYTHONDONTWRITEBYTECODE"] = "1",
                ["PYTHONUNBUFFERED"] = "1",
            };
            if (Installation.IsUpdate(it.UpdateDir)) env["GOW3_PATCH_DIR"] = it.UpdateDir;
            if (!it.UsesDefaultRuntime) env["GOW3_PROBE"] = it.Runtime;
            if (!string.IsNullOrEmpty(gpu) && gpu.All(char.IsDigit)) env["GOW3_GPU_ID"] = gpu;
            return env;
        }

        private static ProcessStartInfo Info(Installation it, string file, string arguments, string gpu)
        {
            var info = new ProcessStartInfo(file, arguments) { WorkingDirectory = it.Root, UseShellExecute = false, CreateNoWindow = true };
            foreach (var key in info.EnvironmentVariables.Keys.Cast<string>().Where(k => k.StartsWith("gow3_", StringComparison.OrdinalIgnoreCase)).ToList())
                info.EnvironmentVariables.Remove(key);
            foreach (var pair in Environment(it, gpu)) info.EnvironmentVariables[pair.Key] = pair.Value;
            return info;
        }

        public async Task StartAsync(Installation it, string gpu)
        {
            if (State != GameState.Idle) return;
            _stopping = false; _gone = null; _started = DateTime.Now; FixMissing = false;
            Set(GameState.Preparing, "Preparing");
            try
            {
                Directory.CreateDirectory(it.UserDir);
                await InstallUpdate(it, gpu);
                if (File.Exists(it.LogFile))
                {
                    File.Delete(it.PreviousLogFile);
                    File.Move(it.LogFile, it.PreviousLogFile);
                }
                // Relative names only: the folder's own path can hold characters cmd would expand.
                _shell = Process.Start(Info(it, "cmd.exe",
                    "/d /s /c \"\"python\\bin\\python.exe\" run.py > \"user\\last_run.log\" 2>&1\"", gpu));
            }
            catch (Exception)
            {
                _shell = null;
                Set(GameState.Idle, "");
                throw;
            }
        }

        /// <summary>A port update that was dropped in as bin\gow3-probe.exe.xz (scripts\apply_update.py).</summary>
        private async Task InstallUpdate(Installation it, string gpu)
        {
            if (!File.Exists(Path.Combine(it.Root, "bin", "gow3-probe.exe.xz")) ||
                !File.Exists(Path.Combine(it.Root, "scripts", "apply_update.py"))) return;
            Set(GameState.Preparing, "Installing update");
            var info = Info(it, Path.Combine(it.Root, "python", "bin", "python.exe"), "scripts\\apply_update.py", gpu);
            info.RedirectStandardOutput = true;
            using (var process = Process.Start(info))
            {
                var text = await process.StandardOutput.ReadToEndAsync();
                await Task.Run(() => process.WaitForExit());
                if (process.ExitCode != 0) throw new InvalidOperationException("The update could not be installed.\n" + text.Trim());
            }
        }

        private static List<Process> Find(Installation it)
        {
            var found = new List<Process>();
            foreach (var process in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(it.Runtime)))
            {
                var ours = false;
                try { ours = Installation.SamePath(process.MainModule.FileName, it.Runtime); }
                catch (Exception e) when (e is Win32Exception || e is InvalidOperationException || e is NotSupportedException) { }
                if (ours) found.Add(process); else process.Dispose();
            }
            return found;
        }

        /// <summary>Once a second: follows the game, also one that was already running when the launcher opened.</summary>
        public async Task PollAsync(Installation it)
        {
            if (_polling) return;
            _polling = true;
            try
            {
                var preparing = State == GameState.Preparing;
                var (running, tail) = await Task.Run(() =>
                {
                    var games = Find(it);
                    // The probe also runs for a moment to list CPU features: only a game with a window counts.
                    var up = games.Any(g => { try { return g.MainWindowHandle != IntPtr.Zero; } catch (InvalidOperationException) { return false; } });
                    var any = games.Count > 0;
                    games.ForEach(g => g.Dispose());
                    return ((up, any), preparing ? LogReader.Tail(it.LogFile) : "");
                });
                if (State == GameState.Idle)
                {
                    if (!running.up) return;
                    _started = File.Exists(it.LogFile) ? File.GetCreationTime(it.LogFile) : DateTime.Now;
                    _gone = null; _stopping = false;
                    Set(GameState.Playing, "");
                    return;
                }
                if (State == GameState.Preparing && _shell == null) return; // an update is being installed
                var shell = _shell != null && !_shell.HasExited;
                if (running.any || shell)
                {
                    _gone = null;
                    if (State == GameState.Preparing)
                    {
                        FixMissing |= LogReader.FixMissing(tail);
                        if (running.up) Set(GameState.Playing, "");
                        else Set(GameState.Preparing, LogReader.Phase(tail));
                    }
                    return;
                }
                // "Apply and restart" in the game's menu starts it anew: give that a few seconds.
                if (_gone == null) { _gone = DateTime.Now; if (State == GameState.Playing) return; }
                if (State == GameState.Playing && DateTime.Now - _gone < TimeSpan.FromSeconds(4)) return;
                Finish(it);
            }
            finally { _polling = false; }
        }

        private void Finish(Installation it)
        {
            var wasPlaying = State == GameState.Playing;
            var text = LogReader.Tail(it.LogFile);
            var code = LogReader.ExitCode(text);
            _shell?.Dispose(); _shell = null;
            var ended = new GameEnded { Played = wasPlaying ? (_gone ?? DateTime.Now) - _started : TimeSpan.Zero };
            if (!_stopping && code != 0)
            {
                ended.Failed = true;
                ended.Title = wasPlaying ? "The game closed unexpectedly" : "The game could not start";
                ended.Reason = LogReader.Reason(text);
                if (ended.Reason.Length == 0) ended.Reason = "It stopped before writing anything to its log.";
            }
            Set(GameState.Idle, "");
            Ended?.Invoke(this, ended);
        }

        /// <summary>Asks the game's window to close, as its own close button does.</summary>
        public void RequestClose(Installation it)
        {
            _stopping = true;
            foreach (var game in Find(it)) using (game) { try { game.CloseMainWindow(); } catch (InvalidOperationException) { } }
        }

        public void Kill(Installation it)
        {
            _stopping = true;
            foreach (var game in Find(it))
                using (game) { try { game.Kill(); } catch (Exception e) when (e is Win32Exception || e is InvalidOperationException) { } }
        }

        private void Set(GameState state, string phase)
        {
            if (State == state && Phase == phase) return;
            State = state; Phase = phase;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
