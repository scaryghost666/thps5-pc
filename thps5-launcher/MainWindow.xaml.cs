using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Thps5Launcher.Core;
using Thps5Launcher.Views;

namespace Thps5Launcher
{
    /// <summary>What the pages work with: the installation, the settings and the running game.</summary>
    public partial class MainWindow : Window
    {
        public static readonly string[] PageKeys = { "home", "graphics", "settings", "files", "about" };

        public string PortRoot { get; }
        public Installation Install { get; private set; }
        public LauncherSettings Prefs { get; }
        public GameRunner Runner { get; } = new GameRunner();
        public Artwork Art { get; private set; } = new Artwork();
        public bool Motion => !Prefs.ReduceMotion && SystemParameters.ClientAreaAnimation;
        public event EventHandler StateChangedForPages;

        private readonly Dictionary<string, PageBase> _pages = new Dictionary<string, PageBase>();
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private string _page = "";
        private TaskCompletionSource<int> _dialog;
        private int _cancel;
        private IInputElement _before;
        private bool _wasMinimizedByLaunch;

        public MainWindow()
        {
            InitializeComponent();
            PortRoot = Installation.FindRoot(AppDomain.CurrentDomain.BaseDirectory);
            Prefs = new LauncherSettings(Path.Combine(PortRoot, "user", "launcher.ini"));
            Install = Installation.Inspect(PortRoot, Prefs.GameDir, Prefs.UpdateDir, Prefs.Runtime);
            Grain.Fill = Ui.Grain();
            RestoreBounds_();

            MinB.Click += (s, e) => WindowState = WindowState.Minimized;
            MaxB.Click += (s, e) => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
            CloseB.Click += (s, e) => Close();
            StateChanged += (s, e) =>
            {
                // A maximized window reaches past the screen by its resize border.
                Root.Margin = new Thickness(WindowState == WindowState.Maximized ? 7 : 0);
                MaxB.Content = Geometry.Parse(WindowState == WindowState.Maximized ? "M2.5,2.5 V0 H10 V7.5 H7.5 M0,2.5 H7.5 V10 H0 Z" : "M0,0 H10 V10 H0 Z");
                if (WindowState != WindowState.Minimized) _wasMinimizedByLaunch = false;
            };
            var items = Nav.Children.Cast<RadioButton>().ToList();
            for (var i = 0; i < items.Count; i++) { var key = PageKeys[i]; items[i].Checked += (s, e) => Show(key); }
            SizeChanged += (s, e) => Side.Width = new GridLength(ActualWidth < 1120 ? 192 : 224);
            PreviewKeyDown += Keys;
            Runner.Changed += (s, e) => Refresh();
            Runner.Ended += OnEnded;
            _timer.Tick += async (s, e) => { try { await Runner.PollAsync(Install); } catch (Win32Exception) { } };
            SourceInitialized += (s, e) => Native.StyleFrame(this);
            Loaded += async (s, e) =>
            {
                CloseInterruptedSession();
                Go(PageKeys.Contains(Prefs.StartPage) ? Prefs.StartPage : "home");
                Refresh();
                await LoadArt();
                if (Motion) Drift();
                await Runner.PollAsync(Install);
                _timer.Start();
            };
        }

        // ---- pages ------------------------------------------------------------------------------

        public void Go(string key)
        {
            var item = (RadioButton)Nav.Children[Array.IndexOf(PageKeys, key)];
            if (item.IsChecked == true) Show(key); else item.IsChecked = true;
        }

        private void Show(string key)
        {
            if (_page == key) return;
            var from = Array.IndexOf(PageKeys, _page);
            var to = Array.IndexOf(PageKeys, key);
            _page = key;
            if (!_pages.TryGetValue(key, out var page))
            {
                switch (key)
                {
                    case "graphics": page = new GraphicsPage(this); break;
                    case "settings": page = new SettingsPage(this); break;
                    case "files": page = new FilesPage(this); break;
                    case "about": page = new AboutPage(this); break;
                    default: page = new HomePage(this); break;
                }
                _pages[key] = page;
            }
            page.Enter();
            Page.Content = page;
            Ui.Animate(CopingY, TranslateTransform.YProperty, to * 48, Motion && from >= 0 ? 320 : 0, new BackEase { Amplitude = .35, EasingMode = EasingMode.EaseOut });
            var away = key != "home";
            Ui.Animate(Dim, OpacityProperty, away ? 1 : 0, Motion ? 260 : 0);
            Ui.Animate(Dim2, OpacityProperty, away ? .9 : 0, Motion ? 260 : 0);
            if (!Motion || from < 0) { Page.Opacity = 1; return; }
            Page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
            PageX.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(to > from ? 18 : -18, 0, TimeSpan.FromMilliseconds(300)) { EasingFunction = new CubicEase() });
        }

        private void Refresh()
        {
            string text, color;
            if (Runner.State == GameState.Playing) { text = "Game running"; color = "Good"; }
            else if (Runner.State == GameState.Preparing) { text = "Starting"; color = "Orange"; }
            else if (Install.Ready) { text = "Ready to play"; color = "Good"; }
            else { text = "Needs attention"; color = "Bad"; }
            StatusText.Text = text;
            Dot.Fill = (Brush)FindResource(color);
            StateChangedForPages?.Invoke(this, EventArgs.Empty);
        }

        public void Rescan()
        {
            Install = Installation.Inspect(PortRoot, Prefs.GameDir, Prefs.UpdateDir, Prefs.Runtime);
            Refresh();
        }

        public async Task LoadArt()
        {
            var (it, background, logo) = (Install, Prefs.Background, Prefs.Logo);
            Art = await Task.Run(() => Artwork.Load(it, background, logo));
            Photo.Source = Art.Background;
            Photo.HorizontalAlignment = Art.CustomBackground ? HorizontalAlignment.Center : HorizontalAlignment.Left;
            Photo.VerticalAlignment = Art.CustomBackground ? VerticalAlignment.Center : VerticalAlignment.Top;
            Dim.Fill = Art.Blurred == null ? (Brush)FindResource("Ink") : new ImageBrush(Art.Blurred) { Stretch = Stretch.UniformToFill };
            if (Motion) Photo.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(500)));
            Refresh();
            if (Art.Problem != null) Notify(Art.Problem);
        }

        /// <summary>A slow push-in on the photograph.</summary>
        public void Drift()
        {
            foreach (var p in new[] { ScaleTransform.ScaleXProperty, ScaleTransform.ScaleYProperty })
            {
                if (!Motion) { PhotoScale.BeginAnimation(p, null); continue; }
                var a = new DoubleAnimation(1, 1.045, TimeSpan.FromSeconds(26)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
                Timeline.SetDesiredFrameRate(a, 30);
                PhotoScale.BeginAnimation(p, a);
            }
        }

        /// <summary>The blurred photograph as it lies behind this element.</summary>
        public Brush Glass(FrameworkElement element)
        {
            if (Art.Blurred == null || element.ActualWidth < 1 || !element.IsVisible) return new SolidColorBrush(Color.FromRgb(24, 24, 27));
            var at = element.TranslatePoint(new Point(), Stage);
            double w = Stage.ActualWidth, h = Stage.ActualHeight, iw = Art.Background.PixelWidth, ih = Art.Background.PixelHeight;
            var scale = Math.Max(w / iw, h / ih);
            double ox = Art.CustomBackground ? (w - iw * scale) / 2 : 0, oy = Art.CustomBackground ? (h - ih * scale) / 2 : 0;
            return new ImageBrush(Art.Blurred)
            {
                Stretch = Stretch.Fill,
                Viewbox = new Rect((at.X - ox) / (iw * scale), (at.Y - oy) / (ih * scale), element.ActualWidth / (iw * scale), element.ActualHeight / (ih * scale))
            };
        }

        // ---- the game ---------------------------------------------------------------------------

        public async Task Play()
        {
            if (Runner.State != GameState.Idle) return;
            Rescan();
            if (!Install.Ready) { Go("files"); return; }
            try
            {
                Prefs.LastStart = DateTime.Now;
                await Runner.StartAsync(Install, Prefs.Gpu);
            }
            catch (Exception e) when (e is Win32Exception || e is IOException || e is UnauthorizedAccessException || e is InvalidOperationException)
            {
                ReportError("The game could not start", "Windows would not start it. If this keeps happening, check that your antivirus has not blocked or removed files from the game's folder.", e.Message);
                return;
            }
            if (Prefs.SaveError != null) Notify("Launcher settings could not be saved: " + Prefs.SaveError);
        }

        private bool _launchHandled;
        /// <summary>Called by the state change to Playing that this launcher's own Play caused.</summary>
        internal void GameIsUp()
        {
            if (_launchHandled) return;
            _launchHandled = true;
            if (Runner.FixMissing)
            {
                ReportError("The game may not work properly", "Some of the fixes it needs do not match your copy, so you may get a black screen or a freeze. Check that the update folder is CUSA01412 version 1.07 and has not been changed.");
                return;
            }
            if (Prefs.AfterLaunch == "close") Close();
            else if (Prefs.AfterLaunch == "minimize") { WindowState = WindowState.Minimized; _wasMinimizedByLaunch = true; }
        }
        internal void LaunchStarted() => _launchHandled = false;

        public async Task StopGame()
        {
            if (await Ask("Close the game?", "Anything since your last save will be lost.", null, "Keep playing", "Close game") != 1) return;
            Runner.RequestClose(Install);
            for (var i = 0; i < 16 && Runner.State == GameState.Playing; i++) await Task.Delay(500);
            if (Runner.State != GameState.Playing) return;
            if (await Ask("The game is not responding", "It has not closed after 8 seconds. You can wait or force it to close.", null, "Wait", "Force close") == 1) Runner.Kill(Install);
        }

        private async void OnEnded(object sender, GameEnded e)
        {
            // Started from "Play THPS5.bat": this launcher did not note the start.
            if (e.Played > TimeSpan.Zero && (Prefs.LastStart == null || Prefs.LastEnd >= Prefs.LastStart)) Prefs.LastStart = Runner.Started;
            EndSession(DateTime.Now);
            if (_wasMinimizedByLaunch || e.Failed) { if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal; Activate(); }
            Refresh();
            if (!e.Failed) return;
            if (await Ask(e.Title, "The last lines of the game's log are below. If it happens again, the full log will help find out why.", e.Reason, "Close", "View log") == 1)
            { Go("files"); ((FilesPage)_pages["files"]).ShowLog(); }
        }

        private void EndSession(DateTime end)
        {
            if (Prefs.LastStart is DateTime start && end > start && (Prefs.LastEnd == null || Prefs.LastEnd < start))
            {
                Prefs.PlayedSeconds += (long)(end - start).TotalSeconds;
                Prefs.LastEnd = end;
            }
        }

        /// <summary>The launcher was closed while the game ran: the log's last write is when that ended.</summary>
        private void CloseInterruptedSession()
        {
            if (Runner.State == GameState.Idle && Prefs.LastStart is DateTime start && (Prefs.LastEnd == null || Prefs.LastEnd < start) && File.Exists(Install.LogFile))
            {
                if (LogReader.ExitCode(LogReader.Tail(Install.LogFile)) != null) EndSession(File.GetLastWriteTime(Install.LogFile));
            }
        }

        // ---- messages ---------------------------------------------------------------------------

        public void Notify(string text)
        {
            ToastText.Text = text;
            var a = new DoubleAnimationUsingKeyFrames();
            a.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(140)));
            a.KeyFrames.Add(new LinearDoubleKeyFrame(1, TimeSpan.FromMilliseconds(1600 + text.Length * 45)));
            a.KeyFrames.Add(new LinearDoubleKeyFrame(0, TimeSpan.FromMilliseconds(1900 + text.Length * 45)));
            Toast.BeginAnimation(OpacityProperty, a);
        }

        public async void ReportError(string title, string body, string detail = null) => await Ask(title, body, detail, "Close");

        /// <summary>Asks in the window. The first button is the safe one: Escape chooses it.</summary>
        public async Task<int> Ask(string title, string body, string detail, params string[] buttons)
        {
            while (_dialog != null) await _dialog.Task;
            _dialog = new TaskCompletionSource<int>();
            _before = Keyboard.FocusedElement;
            _cancel = 0;
            DialogTitle.Text = title; DialogBody.Text = body;
            DialogBox.Visibility = string.IsNullOrEmpty(detail) ? Visibility.Collapsed : Visibility.Visible;
            DialogDetail.Text = detail ?? "";
            DialogButtons.Children.Clear();
            for (var i = 0; i < buttons.Length; i++)
            {
                var n = i;
                var b = new Button { Content = buttons[i], Style = (Style)FindResource(i == buttons.Length - 1 && i > 0 ? "Primary" : "Btn"), Margin = new Thickness(i == 0 ? 0 : 10, 0, 0, 0), MinWidth = 100 };
                b.Click += (s, e) => _dialog?.TrySetResult(n);
                DialogButtons.Children.Add(b);
            }
            Dialog.Visibility = Visibility.Visible;
            if (Motion) Dialog.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
            DialogButtons.UpdateLayout();
            ((Button)DialogButtons.Children[0]).Focus();
            var result = await _dialog.Task;
            _dialog = null;
            Dialog.Visibility = Visibility.Collapsed;
            (_before as UIElement)?.Focus();
            return result;
        }

        private void Keys(object sender, KeyEventArgs e)
        {
            if (_dialog != null) { if (e.Key == Key.Escape) { _dialog.TrySetResult(_cancel); e.Handled = true; } return; }
            if (Keyboard.Modifiers == ModifierKeys.Control && e.Key >= Key.D1 && e.Key <= Key.D5) { Go(PageKeys[e.Key - Key.D1]); e.Handled = true; }
        }

        public void OpenFolder(string folder)
        {
            try { Directory.CreateDirectory(folder); Process.Start("explorer.exe", "\"" + folder + "\""); }
            catch (Exception e) when (e is Win32Exception || e is IOException || e is UnauthorizedAccessException) { ReportError("That folder could not be opened", folder, e.Message); }
        }

        public void OpenWith(string program, string file)
        {
            try { Process.Start(program, "\"" + file + "\""); }
            catch (Win32Exception e) { ReportError("Windows could not open this", file, e.Message); }
        }

        public void OpenLink(string target)
        {
            try { Process.Start(new ProcessStartInfo(target) { UseShellExecute = true }); }
            catch (Exception e) when (e is Win32Exception || e is FileNotFoundException) { ReportError("Windows could not open this", target, e.Message); }
        }

        // ---- the window itself ------------------------------------------------------------------

        private void RestoreBounds_()
        {
            var v = Prefs.WindowBounds.Split(',').Select(x => double.TryParse(x, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var d) ? d : double.NaN).ToArray();
            if (Prefs.WindowMode == "maximized" || Prefs.WindowMode == "remember" && v.Length == 5 && v[4] == 1) Loaded += (s, e) => WindowState = WindowState.Maximized;
            if (Prefs.WindowMode == "remember" && v.Length == 5 && !v.Any(double.IsNaN))
            {
                var screen = new Rect(SystemParameters.VirtualScreenLeft, SystemParameters.VirtualScreenTop, SystemParameters.VirtualScreenWidth, SystemParameters.VirtualScreenHeight);
                if (screen.Contains(new Point(v[0] + 60, v[1] + 10)) && v[2] >= MinWidth && v[3] >= MinHeight)
                { WindowStartupLocation = WindowStartupLocation.Manual; Left = v[0]; Top = v[1]; Width = v[2]; Height = v[3]; return; }
            }
            // A small or strongly scaled display: fit it.
            Width = Math.Max(MinWidth, Math.Min(Width, SystemParameters.WorkArea.Width * .94));
            Height = Math.Max(MinHeight, Math.Min(Height, SystemParameters.WorkArea.Height * .94));
        }

        protected override void OnClosing(CancelEventArgs e)
        {
            var b = RestoreBounds;
            if (!b.IsEmpty) Prefs.WindowBounds = string.Join(",", new[] { b.Left, b.Top, b.Width, b.Height, WindowState == WindowState.Maximized ? 1 : 0 }.Select(x => Math.Round(x).ToString(System.Globalization.CultureInfo.InvariantCulture)));
            base.OnClosing(e);
        }
    }
}
