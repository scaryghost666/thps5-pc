using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Thps5Launcher.Core;

namespace Thps5Launcher.Views
{
    public sealed class HomePage : PageBase
    {
        private readonly Button _play, _side;
        private readonly TextBlock _line, _sub, _title;
        private readonly Image _logo;
        private readonly Grid _strip = new Grid();
        private readonly Border _glass = new Border { CornerRadius = new CornerRadius(6) };
        private readonly TextBlock[] _values = new TextBlock[4], _notes = new TextBlock[4];
        private Size _glassAt;

        public HomePage(MainWindow app) : base(app)
        {
            var g = new Grid { Margin = new Thickness(44, 0, 44, 36), VerticalAlignment = VerticalAlignment.Bottom };
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var hero = new Grid { Margin = new Thickness(0, 0, 0, 30) };
            hero.ColumnDefinitions.Add(new ColumnDefinition());
            hero.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Left };
            _logo = new Image { MaxWidth = 436, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 24, 0) };
            RenderOptions.SetBitmapScalingMode(_logo, BitmapScalingMode.HighQuality);
            _title = Ui.Text("Tony Hawk's Pro Skater 5", "H1"); _title.FontSize = 58; _title.LineHeight = 56; _title.MaxWidth = 440;
            _line = Ui.Text("", "Title", 18); _line.FontSize = 18;
            _sub = Ui.Text("", "Hint", 3); _sub.MaxWidth = 520; _sub.FontSize = 14; _sub.Foreground = (Brush)FindResource("Text"); _sub.Opacity = .78;
            foreach (var e in new UIElement[] { _logo, _title, _line, _sub }) left.Children.Add(e);
            hero.Children.Add(left);

            var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(24, 0, 9, 0) };
            _play = new Button { Style = (Style)FindResource("Play"), Width = 292, Height = 84, Content = "PLAY", IsDefault = true };
            _play.Click += async (s, e) =>
            {
                if (!App.Install.Ready) { App.Go("files"); return; }
                App.LaunchStarted();
                await App.Play();
            };
            _side = Ui.Button("Close game", async () => await App.StopGame());
            _side.VerticalAlignment = VerticalAlignment.Center; _side.Margin = new Thickness(0, 0, 32, 0);
            right.Children.Add(_side); right.Children.Add(_play);
            Grid.SetColumn(right, 1); hero.Children.Add(right);
            g.Children.Add(hero);

            var panel = new Grid();
            panel.Children.Add(_glass);
            panel.Children.Add(new Border { CornerRadius = new CornerRadius(6), Background = new SolidColorBrush(Color.FromArgb(0xCC, 0x10, 0x10, 0x12)) });
            panel.Children.Add(new Border { CornerRadius = new CornerRadius(6), BorderBrush = (Brush)FindResource("Line"), BorderThickness = new Thickness(1) });
            _strip.Margin = new Thickness(8, 16, 8, 16);
            var names = new[] { "Installation", "Game version", "PC build", "Last played" };
            for (var i = 0; i < 4; i++)
            {
                _strip.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(i == 3 ? 1.15 : 1, GridUnitType.Star) });
                var cell = new StackPanel { Margin = new Thickness(16, 0, 8, 0) };
                cell.Children.Add(Ui.Text(names[i], "Hint"));
                _values[i] = Ui.Text("", "H2"); _notes[i] = Ui.Text("", "Hint", 1);
                _notes[i].FontSize = 13; _notes[i].TextWrapping = TextWrapping.NoWrap; _notes[i].TextTrimming = TextTrimming.CharacterEllipsis;
                cell.Children.Add(_values[i]); cell.Children.Add(_notes[i]);
                Grid.SetColumn(cell, i); _strip.Children.Add(cell);
            }
            panel.Children.Add(_strip);
            Grid.SetRow(panel, 1); g.Children.Add(panel);
            Content = g;

            _glass.LayoutUpdated += (s, e) => PaintGlass(false);
            App.SizeChanged += (s, e) => Dispatcher.BeginInvoke(new Action(() => PaintGlass(true)));
            Loaded += (s, e) => { PaintGlass(true); };
            App.StateChangedForPages += (s, e) => Update();
        }

        public override void Enter() => Update();

        private void PaintGlass(bool force)
        {
            var size = new Size(_glass.ActualWidth, _glass.ActualHeight);
            if (!IsLoaded || !force && size == _glassAt) return;
            _glassAt = size;
            _glass.Background = App.Glass(_glass);
        }

        private void Update()
        {
            var it = App.Install; var state = App.Runner.State;
            _logo.Source = App.Art.Logo;
            _logo.Visibility = App.Art.Logo == null ? Visibility.Collapsed : Visibility.Visible;
            _title.Visibility = App.Art.Logo == null ? Visibility.Visible : Visibility.Collapsed;
            _play.IsEnabled = state == GameState.Idle;
            _side.Visibility = state == GameState.Playing ? Visibility.Visible : Visibility.Collapsed;
            _play.FontSize = 46;
            if (state == GameState.Playing)
            {
                App.GameIsUp();
                _play.Content = "PLAYING"; _line.Text = "The game is running"; _sub.Text = "Press Insert, or R3 + L2, in the game for its own menu.";
            }
            else if (state == GameState.Preparing)
            {
                _play.Content = "STARTING"; _line.Text = App.Runner.Phase + "…"; _sub.Text = "The first start prepares the game and can take a few minutes.";
            }
            else if (it.Ready) { _play.Content = "PLAY"; _line.Text = "Ready to play"; _sub.Text = "Everything the game needs is in place."; }
            else { _play.Content = "SET UP"; _line.Text = it.FirstProblem.Title + ": action needed"; _sub.Text = it.FirstProblem.Detail; }

            var bad = it.Checks.Count(c => !c.Ok);
            Cell(0, bad == 0 ? "Complete" : bad == 1 ? "1 problem" : bad + " problems", bad == 0 ? "Game and update found" : "See Game files", bad == 0 ? "Text" : "Bad");
            Cell(1, it.GameVersion.Length > 0 ? Installation.Pretty(it.GameVersion) : "Unknown", Installation.TitleId);
            var exe = File.Exists(it.Runtime);
            Cell(2, exe ? File.GetLastWriteTime(it.Runtime).ToString("yyyy.MM.dd") : "Missing", exe ? (it.UsesDefaultRuntime ? "Launcher " + AboutPage.Version : Path.GetFileName(it.Runtime)) : "Game executable not found", exe ? "Text" : "Bad");
            var last = state != GameState.Idle ? App.Prefs.LastStart ?? DateTime.Now : App.Prefs.LastEnd ?? App.Prefs.LastStart ?? (File.Exists(it.LogFile) ? File.GetLastWriteTime(it.LogFile) : (DateTime?)null);
            Cell(3, state == GameState.Playing ? "Now" : last == null ? "Not yet" : When(last.Value), Played(App.Prefs.PlayedSeconds));
            if (IsLoaded) Dispatcher.BeginInvoke(new Action(() => PaintGlass(true)));
        }

        private void Cell(int i, string value, string note, string color = "Text")
        {
            _values[i].Text = value; _values[i].Foreground = (Brush)FindResource(color); _notes[i].Text = note; _notes[i].ToolTip = note;
        }

        internal static string When(DateTime t)
        {
            var time = t.ToString("t");
            if (t.Date == DateTime.Today) return "Today, " + time;
            if (t.Date == DateTime.Today.AddDays(-1)) return "Yesterday, " + time;
            return t.ToString(t.Year == DateTime.Today.Year ? "MMM d" : "MMM d, yyyy") + ", " + time;
        }

        private static string Played(long seconds) =>
            seconds < 60 ? "Play time counts from now on" : seconds < 3600 ? $"{seconds / 60} min played" : $"{seconds / 3600} h {seconds / 60 % 60} min played";
    }
}
