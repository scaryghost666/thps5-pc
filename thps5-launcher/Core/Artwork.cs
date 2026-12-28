using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Thps5Launcher.Core
{
    /// <summary>The pictures. None ship with the launcher: they come from the player's own game folder,
    /// or from a picture the player chose.</summary>
    public sealed class Artwork
    {
        public BitmapSource Background, Blurred, Logo;
        public bool CustomBackground, CustomLogo;
        public string Problem;

        public static Artwork Load(Installation it, string background, string logo)
        {
            var art = new Artwork();
            art.Background = Custom(background, art, "background");
            art.CustomBackground = art.Background != null;
            if (art.Background == null) art.Background = FromGame(it, "pic1.png") ?? FromGame(it, "pic0.png");
            if (art.Background != null) art.Blurred = Blur(art.Background);
            art.Logo = Custom(logo, art, "logo");
            art.CustomLogo = art.Logo != null;
            if (art.Logo == null) art.Logo = LogoFromIcon(FromGame(it, "icon0.png"));
            return art;
        }

        private static BitmapSource Custom(string file, Artwork art, string what)
        {
            if (string.IsNullOrEmpty(file)) return null;
            var picture = Read(file);
            if (picture == null) art.Problem = $"Your {what} picture could not be opened, so the game's own is shown.";
            return picture;
        }

        private static BitmapSource FromGame(Installation it, string name) =>
            new[] { it.GameDir, it.UpdateDir }.Where(d => !string.IsNullOrEmpty(d))
                .Select(d => Read(Path.Combine(d, "sce_sys", name))).FirstOrDefault(p => p != null);

        public static BitmapSource Read(string file)
        {
            try
            {
                if (!File.Exists(file)) return null;
                var bytes = File.ReadAllBytes(file);
                int width;
                using (var peek = new MemoryStream(bytes))
                    width = BitmapDecoder.Create(peek, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None).Frames[0].PixelWidth;
                var image = new BitmapImage();
                image.BeginInit();
                image.CacheOption = BitmapCacheOption.OnLoad;
                image.StreamSource = new MemoryStream(bytes);
                if (width > 2560) image.DecodePixelWidth = 2560;
                image.EndInit();
                var plain = new FormatConvertedBitmap(image, PixelFormats.Bgra32, null, 0);
                // At 96 DPI whatever the file says, so one picture pixel is one unit.
                var stride = plain.PixelWidth * 4;
                var pixels = new byte[stride * plain.PixelHeight];
                plain.CopyPixels(pixels, stride, 0);
                return Make(pixels, plain.PixelWidth, plain.PixelHeight);
            }
            catch (Exception e) when (e is IOException || e is NotSupportedException || e is UnauthorizedAccessException ||
                                      e is ArgumentException || e is FileFormatException || e is InvalidOperationException || e is OverflowException ||
                                      e is System.Runtime.InteropServices.COMException)
            { return null; }
        }

        private static BitmapSource Make(byte[] pixels, int w, int h)
        {
            var b = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, pixels, w * 4);
            b.Freeze();
            return b;
        }

        /// <summary>A small, soft copy for the glass panels: blurred once here instead of on every frame.</summary>
        private static BitmapSource Blur(BitmapSource source)
        {
            const int w = 160;
            var h = Math.Max(1, w * source.PixelHeight / source.PixelWidth);
            int sw = source.PixelWidth, sh = source.PixelHeight;
            var from = new byte[sw * 4 * sh];
            source.CopyPixels(from, sw * 4, 0);
            var pixels = new byte[w * h * 4];
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    int x0 = x * sw / w, x1 = Math.Max(x0 + 1, (x + 1) * sw / w), y0 = y * sh / h, y1 = Math.Max(y0 + 1, (y + 1) * sh / h);
                    long b = 0, g = 0, r = 0, n = 0;
                    for (var v = y0; v < y1; v += 2)
                        for (var u = x0; u < x1; u += 2) { var i = (v * sw + u) * 4; b += from[i]; g += from[i + 1]; r += from[i + 2]; n++; }
                    var o = (y * w + x) * 4;
                    pixels[o] = (byte)(b / n); pixels[o + 1] = (byte)(g / n); pixels[o + 2] = (byte)(r / n); pixels[o + 3] = 255;
                }
            for (var pass = 0; pass < 3; pass++) { Box(pixels, w, h, 5, 4, w * 4); Box(pixels, h, w, 5, w * 4, 4); }
            return Make(pixels, w, h);
        }

        private static void Box(byte[] p, int length, int lines, int radius, int step, int line)
        {
            var copy = new byte[length];
            for (var l = 0; l < lines; l++)
                for (var c = 0; c < 3; c++)
                {
                    var start = l * line + c;
                    for (var i = 0; i < length; i++) copy[i] = p[start + i * step];
                    var sum = 0;
                    for (var i = -radius; i <= radius; i++) sum += copy[Math.Min(length - 1, Math.Max(0, i))];
                    for (var i = 0; i < length; i++)
                    {
                        p[start + i * step] = (byte)(sum / (2 * radius + 1));
                        sum += copy[Math.Min(length - 1, i + radius + 1)] - copy[Math.Max(0, i - radius)];
                    }
                }
        }

        // Around the lettering on the black plate of the game's 512x512 icon.
        private static readonly double[] Plate =
        {
            59, 238.4, 471, 238.4, 467, 256.5, 459, 260, 460.5, 270, 455, 312, 450, 324, 441, 332.5, 79.5, 332.5, 78, 320,
            60, 320, 57, 332.5, 40, 332.5, 50, 282, 63, 252
        };

        /// <summary>The title lettering lifted off the icon: the plate is black, so brightness is the shape.</summary>
        private static BitmapSource LogoFromIcon(BitmapSource icon)
        {
            if (icon == null || icon.PixelWidth != 512 || icon.PixelHeight != 512) return null;
            var shape = new StreamGeometry();
            using (var g = shape.Open())
            {
                g.BeginFigure(new Point(Plate[0], Plate[1]), true, true);
                for (var i = 2; i < Plate.Length; i += 2) g.LineTo(new Point(Plate[i], Plate[i + 1]), true, false);
            }
            const int left = 38, top = 236, w = 436, h = 99;
            var from = new byte[w * h * 4];
            icon.CopyPixels(new Int32Rect(left, top, w, h), from, w * 4, 0);
            double seen = 0;
            for (var y = 0; y < h; y++)
                for (var x = 0; x < w; x++)
                {
                    var o = (y * w + x) * 4;
                    var peak = Math.Max(from[o], Math.Max(from[o + 1], from[o + 2]));
                    var a = shape.FillContains(new Point(left + x + .5, top + y + .5)) ? Math.Min(1, Math.Max(0, (peak - 26) / 170.0)) : 0;
                    if (a > 0 && a < 1) for (var c = 0; c < 3; c++) from[o + c] = (byte)Math.Min(255, from[o + c] / Math.Max(a, .12));
                    from[o + 3] = (byte)(a * 255);
                    seen += a;
                }
            // Another region's icon could be laid out differently: then the typed title is used.
            var share = seen / (w * h);
            return share > .3 && share < .75 ? Make(from, w, h) : null;
        }
    }
}
