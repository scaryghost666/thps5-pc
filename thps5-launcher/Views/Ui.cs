using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace Thps5Launcher.Views
{
    /// <summary>Small builders, so each page reads as a list of what is on it.</summary>
    internal static class Ui
    {
        private static T Res<T>(string key) => (T)Application.Current.FindResource(key);

        public static void Animate(Animatable target, DependencyProperty property, double to, int ms, IEasingFunction ease = null) =>
            target.BeginAnimation(property, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = ease ?? new CubicEase() });

        public static void Animate(UIElement target, DependencyProperty property, double to, int ms) =>
            target.BeginAnimation(property, new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)));

        /// <summary>Grip tape: faint grain, drawn once and tiled.</summary>
        public static Brush Grain()
        {
            const int n = 192;
            var random = new Random(5);
            var p = new byte[n * n * 4];
            for (var i = 0; i < p.Length; i += 4)
            {
                var v = random.NextDouble();
                var a = v > .965 ? 26 : (int)(v * 9);
                p[i] = p[i + 1] = p[i + 2] = p[i + 3] = (byte)a; // premultiplied white
            }
            var image = BitmapSource.Create(n, n, 96, 96, PixelFormats.Pbgra32, null, p, n * 4);
            var brush = new ImageBrush(image) { TileMode = TileMode.Tile, ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, n, n) };
            brush.Freeze();
            return brush;
        }

        public static TextBlock Text(string text, string style = "T", double top = 0) =>
            new TextBlock { Text = text, Style = Res<Style>(style), Margin = new Thickness(0, top, 0, 0) };

        public static Button Button(string text, Action click, string style = "Btn")
        {
            var b = new Button { Content = text, Style = Res<Style>(style) };
            b.Click += (s, e) => click();
            return b;
        }

        public static StackPanel Buttons(params Button[] buttons)
        {
            var p = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            foreach (var b in buttons) { b.Margin = new Thickness(p.Children.Count == 0 ? 0 : 8, 0, 0, 0); p.Children.Add(b); }
            return p;
        }

        /// <summary>One group of rows under a heading.</summary>
        public static StackPanel Group(Panel page, string heading)
        {
            page.Children.Add(new TextBlock { Text = heading, Style = Res<Style>("H2"), Margin = new Thickness(0, 30, 0, 12) });
            var rows = new StackPanel();
            page.Children.Add(new Border { Background = Res<Brush>("Panel"), CornerRadius = new CornerRadius(6), Padding = new Thickness(22, 4, 22, 4), Child = rows });
            return rows;
        }

        public static TextBlock Row(StackPanel group, string title, string hint, FrameworkElement control, double width = 290)
        {
            var grid = new Grid { MinHeight = 68 };
            grid.ColumnDefinitions.Add(new ColumnDefinition());
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 13, 28, 13) };
            text.Children.Add(Text(title, "Title"));
            var sub = Text(hint ?? "", "Hint", 2);
            if (string.IsNullOrEmpty(hint)) sub.Visibility = Visibility.Collapsed;
            text.Children.Add(sub);
            grid.Children.Add(text);
            if (control != null)
            {
                AutomationProperties.SetName(control, title);
                control.VerticalAlignment = VerticalAlignment.Center;
                if (!(control is StackPanel) && !(control is CheckBox)) control.Width = width;
                Grid.SetColumn(control, 1);
                grid.Children.Add(control);
            }
            if (group.Children.Count > 0) group.Children.Add(new Rectangle_().Line);
            group.Children.Add(grid);
            return sub;
        }

        private sealed class Rectangle_ { public readonly FrameworkElement Line = new Border { Height = 1, Background = Res<Brush>("Line") }; }

        public static CheckBox Toggle(bool on, Action<bool> changed)
        {
            var t = new CheckBox { Style = Res<Style>("Toggle"), IsChecked = on };
            t.Click += (s, e) => changed(t.IsChecked == true);
            return t;
        }

        /// <summary>A choice of (stored value, label). An unknown stored value selects nothing and is left alone.</summary>
        public static System.Windows.Controls.Primitives.Selector Choice(string value, Action<string> changed, bool segments, params (string value, string label)[] options)
        {
            var c = segments ? (System.Windows.Controls.Primitives.Selector)new ListBox { Style = Res<Style>("Segments") } : new ComboBox { Style = Res<Style>("Combo") };
            foreach (var o in options) c.Items.Add(o.label);
            c.SelectedIndex = Array.FindIndex(options, o => o.value == value);
            c.SelectionChanged += (s, e) => { if (c.SelectedIndex >= 0 && c.IsLoaded) changed(options[c.SelectedIndex].value); };
            return c;
        }

        public static FrameworkElement Percent(int value, int max, Action<int> changed)
        {
            var d = new Grid();
            d.ColumnDefinitions.Add(new ColumnDefinition());
            d.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(58) });
            var label = Text(value + "%"); label.VerticalAlignment = VerticalAlignment.Center; label.HorizontalAlignment = HorizontalAlignment.Right;
            var s = new Slider { Style = Res<Style>("Slide"), Minimum = 0, Maximum = max, SmallChange = 1, LargeChange = 10, IsSnapToTickEnabled = true, TickFrequency = 1, Value = value };
            var wait = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            wait.Tick += (o, e) => { wait.Stop(); changed((int)s.Value); };
            s.ValueChanged += (o, e) => { label.Text = (int)s.Value + "%"; wait.Stop(); wait.Start(); };
            Grid.SetColumn(label, 1);
            d.Children.Add(s); d.Children.Add(label);
            return d;
        }
    }

    public abstract class PageBase : UserControl
    {
        protected readonly MainWindow App;
        protected PageBase(MainWindow app) { App = app; Focusable = false; }

        /// <summary>Before the page is shown: read again whatever may have changed.</summary>
        public virtual void Enter() { }

        /// <summary>A scrolling page with a title.</summary>
        protected StackPanel Scroll(string title, string intro)
        {
            var body = new StackPanel { Margin = new Thickness(44, 52, 40, 44), MaxWidth = 940, HorizontalAlignment = HorizontalAlignment.Stretch };
            var h = Ui.Text(title, "H1"); body.Children.Add(h);
            if (intro != null) body.Children.Add(Ui.Text(intro, "Hint", 2));
            // Below the window's own buttons.
            var scroll = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false, Margin = new Thickness(0, 34, 0, 0) };
            body.Margin = new Thickness(44, 18, 40, 44);
            Content = scroll;
            return body;
        }
    }
}
