using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DemoRipper2026
{
    /// <summary>
    /// The window's look: flat printed cards on a dithered sky, lit by the time on this computer's clock. Light blue
    /// by day, beige and orange at dusk and dawn, deep blue with stars by night.
    ///
    /// The sky turns slowly through the twilight. The words never do: a card is either light with dark words or dark
    /// with light ones, and it changes over in one step, so words and paper are never the same grey. The few words
    /// straight on the sky take whichever of dark and light stands out more there.
    ///
    /// Nothing moves by itself. The sky and the cards' print are still pictures, made again only when the window's size
    /// or the light changes, and the light is looked at once a minute.
    /// </summary>
    public static class Look
    {
        /// <summary>"auto" follows the clock; "day" and "night" stay.</summary>
        public static string Mode = "auto";

        /// <summary>0 by day to 1 at dusk, and 0 at dusk to 1 in the dark of the night.</summary>
        public static double Dusk, Dark;

        /// <summary>The cards are dark with light words.</summary>
        public static bool DarkPaper { get { return Dark > 0.5; } }

        /// <summary>Counts the changes, so a picture knows when it is out of date.</summary>
        public static int Version;

        public static readonly int[] Foil = { 0xFF4FAE, 0xFFD24F, 0x4FFFC0, 0x4FB4FF, 0xB44FFF };   // pink, gold, mint, sky, violet

        // ---------- the clock ----------

        /// <summary>Looks at the time. True when the light has changed enough to paint again.</summary>
        public static bool Turn(DateTime utc)
        {
            double dusk, dark;
            if (Mode == "day") { dusk = 0; dark = 0; }
            else if (Mode == "night") { dusk = 1; dark = 1; }
            else
            {
                double up = SunHeight(utc);
                dusk = Clamp((0.5 - up) / 6.5);        // from the Sun on the horizon to 6 degrees under it
                dark = Clamp((-6 - up) / 6);           // and on to 12 degrees under
            }
            dusk = Math.Round(dusk * 40) / 40; dark = Math.Round(dark * 40) / 40;
            if (Version > 0 && dusk == Dusk && dark == Dark) return false;
            Dusk = dusk; Dark = dark; Version++;
            return true;
        }

        /// <summary>
        /// The Sun's height in degrees over this computer. Where that is comes from the clock alone: the time zone gives
        /// a longitude and a rough latitude, near enough for the light.
        /// </summary>
        public static double SunHeight(DateTime utc)
        {
            double off = TimeZoneInfo.Local.BaseUtcOffset.TotalHours;
            double lon = Math.Max(-180, Math.Min(180, off * 15));
            double lat = off <= -2.5 ? 40 : off <= 3 ? 50 : off <= 9 ? 30 : off <= 11 ? -32 : -40;
            const double R = Math.PI / 180;
            double n = (utc - new DateTime(2000, 1, 1, 12, 0, 0, DateTimeKind.Utc)).TotalDays;
            double g = (357.528 + 0.9856003 * n) * R;
            double l = (280.460 + 0.9856474 * n + 1.915 * Math.Sin(g) + 0.020 * Math.Sin(2 * g)) * R;
            double tilt = (23.439 - 0.0000004 * n) * R;
            double ra = Math.Atan2(Math.Cos(tilt) * Math.Sin(l), Math.Cos(l));
            double dec = Math.Asin(Math.Sin(tilt) * Math.Sin(l));
            double h = ((280.46061837 + 360.98564736629 * n) % 360 + lon) * R - ra;
            return Math.Asin(Math.Sin(lat * R) * Math.Sin(dec) + Math.Cos(lat * R) * Math.Cos(dec) * Math.Cos(h)) / R;
        }

        // ---------- colours ----------

        public static double Clamp(double v) { return v < 0 ? 0 : v > 1 ? 1 : v; }

        public static int Mix(int a, int b, double t)
        {
            int r = 0;
            for (int s = 16; s >= 0; s -= 8)
                r |= (int)Math.Round(((a >> s) & 255) + (((b >> s) & 255) - ((a >> s) & 255)) * t) << s;
            return r;
        }

        public static Color C(int rgb, int alpha = 255)
        {
            return Color.FromArgb((byte)alpha, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);
        }

        /// <summary>A card's colour: one for the day, one for dusk and dawn with the steps between, one for the night.</summary>
        public static int Pick(int day, int dusk, int night) { return DarkPaper ? night : Mix(day, dusk, Dusk); }

        public static int Base { get { return Pick(0xEEF6FD, 0xF4E8D4, 0x0E1630); } }
        public static int Ink { get { return Pick(0x0B2A4A, 0x3A0716, 0xF4EBDD); } }
        public static int Soft { get { return Pick(0x3A5A79, 0x6B4226, 0xAEBDD6); } }
        public static int Edge { get { return Pick(0x9FC2E0, 0xC58A55, 0x4A5C8C); } }

        /// <summary>How light a colour is, as the eye weighs it (WCAG's relative luminance).</summary>
        public static double Light(int rgb)
        {
            double sum = 0;
            for (int i = 0; i < 3; i++)
            {
                double v = ((rgb >> (16 - 8 * i)) & 255) / 255.0;
                v = v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
                sum += v * (i == 0 ? 0.2126 : i == 1 ? 0.7152 : 0.0722);
            }
            return sum;
        }

        /// <summary>WCAG's contrast, 1 (the same) to 21 (black on white).</summary>
        public static double Contrast(int a, int b)
        {
            double x = Light(a), y = Light(b);
            return (Math.Max(x, y) + 0.05) / (Math.Min(x, y) + 0.05);
        }

        /// <summary>Whichever of a dark and a light ink stands out more on this ground.</summary>
        public static int Readable(int ground, int dark, int light) { return Contrast(dark, ground) >= Contrast(light, ground) ? dark : light; }

        // ---------- the sky ----------

        private static readonly double[] At = { 0, 0.30, 0.50, 0.60, 1 };
        private static readonly int[] DaySky = { 0x7FB0DD, 0xB0D0EC, 0xEAF6FF, 0xDBEAF7, 0xB2CFE9 };
        private static readonly int[] DuskSky = { 0xE7D3B8, 0xEBC89C, 0xE2873C, 0xB28A8E, 0x8484AA };
        private static readonly int[] NightSky = { 0x0A1230, 0x111A3E, 0x1F2B58, 0x34437A, 0x5868A2 };

        private static int Along(int[] sky, double v)
        {
            int i = 0;
            while (i < At.Length - 2 && v > At[i + 1]) i++;
            return Mix(sky[i], sky[i + 1], Clamp((v - At[i]) / (At[i + 1] - At[i])));
        }

        /// <summary>
        /// The sky's colour at a height in the window, 0 at the top to 1 at the bottom. Between dusk and night it would pass
        /// through a middle grey that neither dark nor light words stand out on, so it steps over that, with the cards.
        /// </summary>
        public static int SkyAt(double v)
        {
            double deep = DarkPaper ? 0.5 + Dark / 2 : Dark / 2;
            return Mix(Mix(Along(DaySky, v), Along(DuskSky, v), Dusk), Along(NightSky, v), deep);
        }

        private static readonly int[] Order =
        {
             0, 32,  8, 40,  2, 34, 10, 42,  48, 16, 56, 24, 50, 18, 58, 26,
            12, 44,  4, 36, 14, 46,  6, 38,  60, 28, 52, 20, 62, 30, 54, 22,
             3, 35, 11, 43,  1, 33,  9, 41,  51, 19, 59, 27, 49, 17, 57, 25,
            15, 47,  7, 39, 13, 45,  5, 37,  63, 31, 55, 23, 61, 29, 53, 21
        };

        /// <summary>The ordered dither: 0 to 1, by a cell's place.</summary>
        public static double Dither(int x, int y) { return (Order[(y & 7) * 8 + (x & 7)] + 0.5) / 64; }

        /// <summary>The sky as a picture of w by h cells: a few steps of each colour through the dither, and the stars.</summary>
        public static BitmapSource Sky(int w, int h)
        {
            const double Steps = 12;
            var px = new int[w * h];
            for (int y = 0; y < h; y++)
            {
                int c = SkyAt(y / (double)Math.Max(1, h - 1));
                double r = ((c >> 16) & 255) / 255.0 * Steps, g = ((c >> 8) & 255) / 255.0 * Steps, b = (c & 255) / 255.0 * Steps;
                for (int x = 0; x < w; x++)
                {
                    double d = Dither(x, y);
                    px[y * w + x] = (int)(Math.Floor(r + d) * 255 / Steps) << 16 | (int)(Math.Floor(g + d) * 255 / Steps) << 8
                                    | (int)(Math.Floor(b + d) * 255 / Steps);
                }
            }
            if (Dark > 0)
            {
                var rng = new Random(61);             // the same stars every time
                int n = w * h / 900;
                for (int i = 0; i < n; i++)
                {
                    int x = rng.Next(w), y = (int)(h * Math.Pow(rng.NextDouble(), 1.3));
                    double a = Dark * (0.25 + 0.6 * rng.NextDouble() * rng.NextDouble()) * (1 - 0.6 * y / h);
                    bool big = rng.Next(14) == 0;
                    Star(px, w, h, x, y, a);
                    if (big) { Star(px, w, h, x + 1, y, a); Star(px, w, h, x, y + 1, a); Star(px, w, h, x + 1, y + 1, a); }
                }
            }
            var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, px, w * 4);
            bmp.Freeze();
            return bmp;
        }

        private static void Star(int[] px, int w, int h, int x, int y, double a)
        {
            if (x >= w || y >= h) return;
            px[y * w + x] = Mix(px[y * w + x] & 0xFFFFFF, 0xDCE6FF, a);
        }
    }

    public partial class MainWindow
    {
        private DispatcherTimer _lookTimer;
        private int _skyW, _skyH, _skyVersion;

        private void StartLook()
        {
            Look.Turn(DateTime.UtcNow);
            PaintLook();
            SizeChanged += (s, e) => DrawSky();
            Loaded += (s, e) => { DrawSky(); PaintFoil(); };
            _lookTimer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMinutes(1) };
            _lookTimer.Tick += (s, e) => { if (Look.Turn(DateTime.UtcNow)) PaintLook(); };
            _lookTimer.Start();
        }

        private void LookCombo_SelectionChanged(object sender, System.Windows.Controls.SelectionChangedEventArgs e)
        {
            var item = LookCombo == null ? null : LookCombo.SelectedItem as System.Windows.Controls.ComboBoxItem;
            if (item == null) return;
            Look.Mode = (string)item.Tag;
            if (_lookTimer != null && Look.Turn(DateTime.UtcNow)) PaintLook();
        }

        // ---------- the big button's foil ----------

        private TranslateTransform _foilShift;

        /// <summary>The foil slides with the pointer, as on a card turned in the hand. Nothing moves when nobody is there.</summary>
        private void BigButton_MouseMove(object sender, System.Windows.Input.MouseEventArgs e)
        {
            if (_foilShift == null || RecordButton.ActualWidth < 1) return;
            Point at = e.GetPosition(RecordButton);
            _foilShift.X = (at.X / RecordButton.ActualWidth - 0.5) * 0.7;
        }

        /// <summary>The big button's foil: bands of colour, printed as dots.</summary>
        private void PaintFoil()
        {
            var layer = RecordButton.Template == null ? null : RecordButton.Template.FindName("FoilLayer", RecordButton) as System.Windows.Controls.Border;
            if (layer == null) return;
            var bands = new LinearGradientBrush { StartPoint = new Point(-0.1, 0), EndPoint = new Point(1.1, 0.5) };
            bands.GradientStops.Add(new GradientStop(Look.C(Look.Foil[0], 0), 0.06));
            // on the maroon only the hues that stay clean over it; the pearl takes them all
            int[] hues = Look.DarkPaper ? Look.Foil : new[] { 0xFF4FAE, 0xFF9A6B, 0xB44FFF, 0x4FB4FF, 0xB44FFF };
            for (int i = 0; i < hues.Length; i++) bands.GradientStops.Add(new GradientStop(Look.C(hues[i]), 0.2 + 0.15 * i));
            bands.GradientStops.Add(new GradientStop(Look.C(hues[4], 0), 0.94));
            _foilShift = new TranslateTransform();
            bands.RelativeTransform = _foilShift;
            layer.Background = bands;

            double dot = 1 / VisualTreeHelper.GetDpi(this).DpiScaleX;
            var px = new int[64];
            for (int i = 0; i < 64; i++) px[i] = (int)(255 * Look.Dither(i & 7, i >> 3)) << 24 | 0xFFFFFF;
            var tile = BitmapSource.Create(8, 8, 96, 96, PixelFormats.Bgra32, null, px, 32);
            var mask = new ImageBrush(tile) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 16 * dot, 16 * dot), ViewportUnits = BrushMappingMode.Absolute };
            RenderOptions.SetBitmapScalingMode(mask, BitmapScalingMode.NearestNeighbor);
            RenderOptions.SetCachingHint(mask, CachingHint.Cache);
            layer.OpacityMask = mask;
        }

        /// <summary>Sets every brush the window uses, under one name each ({DynamicResource Ink}; Paint("Ink") in code).</summary>
        private void PaintLook()
        {
            bool dark = Look.DarkPaper;
            int paper = Look.Base, ink = Look.Ink, edge = Look.Edge;
            int accent = Look.Pick(0x5C0F2E, 0x5C0F2E, 0xF5A9D0);
            Set("Ink", ink);
            Set("Soft", Look.Soft);
            Set("Edge", edge);
            Set("Paper", paper);
            Set("Panel", dark ? Look.Mix(paper, 0xFFFFFF, 0.05) : Look.Mix(paper, edge, 0.16));
            Set("Field", dark ? 0x070D20 : Look.Mix(paper, 0xFFFFFF, 0.72));
            Set("FieldEdge", dark ? 0x5568A0 : Look.Mix(edge, ink, 0.18));
            Set("Hover", dark ? 0xFFFFFF : ink, dark ? 0x1E : 0x14);
            Set("Accent", accent);
            Set("OnAccent", dark ? 0x2A0716 : 0xFFF6EC);
            Set("PillEdge", Look.Mix(paper, accent, dark ? 0.62 : 0.5));
            Set("Good", Look.Pick(0x0F6B52, 0x2C5E1E, 0x74E0B4));
            Set("Warn", Look.Pick(0x96400A, 0x8E3206, 0xFFB66B));
            Set("BarTrack", dark ? 0x060B1B : Look.Mix(paper, edge, 0.42));
            Set("BarKnown", dark ? 0x2A3A6C : Look.Mix(paper, edge, 0.95 - 0.35 * Look.Dusk));
            Set("BarNotch", Look.Soft, 0xB0);
            Set("BarHead", dark ? 0xFFFFFF : ink);

            // straight on the sky: the name at the top, the small words lower down
            int high = Look.SkyAt(0.04), low = Look.SkyAt(0.8);
            int name = Look.Readable(high, Look.Mix(0x0B2A4A, 0x3A0716, Look.Dusk), 0xFFF8EE);
            int seed = Look.Light(name) > 0.5 ? 0xFF9BCB : Look.Mix(0xA3165C, 0x8A1F10, Look.Dusk);
            Set("SkyName", name);
            Set("SkySeed", Look.Contrast(seed, high) >= 3 ? seed : name);
            Set("SkyWords", Look.Readable(low, 0x0A0612, 0xFFFFFF));

            // the pills: a face with a little light on its upper half
            Resources["PillFace"] = dark
                ? Down(Look.C(Look.Mix(paper, 0x8FA4E0, 0.34)), Look.C(Look.Mix(paper, 0x8FA4E0, 0.16)))
                : Down(Look.C(0xFFFFFF), Look.C(Look.Mix(paper, edge, 0.14)));
            // the one big button: maroon on a light day, pearl on a dark night
            Resources["BigFace"] = dark ? Slant(0xFFFAF3, 0xF3E8F4, 0xE4ECFB) : Slant(0x8E1B50, 0x5C0F2E, 0x3D0A20);
            Set("BigInk", dark ? 0x3D0A20 : 0xFFF6EC);
            Set("BigSeed", dark ? 0xB0125F : 0xFFD24F);
            Set("BigRim", dark ? 0xFFFFFF : 0xFFF4E8, dark ? 0xFF : 0xD0);
            Set("BigRing", dark ? 0xFFFFFF : 0xFFFFFF, dark ? 0x2C : 0x58);
            Set("BigReady", dark ? 0xA6F0CB : 0x0F7A58);
            Resources["Pearl"] = dark ? Sheen(0x3D0A20, 0x8E1B50, 0x3A2A78, 0x0F4C5C, 0x5C0F2E) : Sheen(0xFFFFFF, 0xFFD9EC, 0xFFF0C8, 0xD6FFEF, 0xD8E9FF);
            Resources["Foil"] = Foil(dark ? 0xFF : 0xFF);
            Resources["BarClip"] = Foil(dark ? 0xC8 : 0xB8);
            Resources["BarUnknown"] = Hatching(Look.C(dark ? 0x060B1B : Look.Mix(paper, edge, 0.2)), Look.C(dark ? 0x38497C : Look.Mix(paper, edge, 0.85)));

            Background = new SolidColorBrush(Look.C(Look.SkyAt(1)));
            DrawSky();
            ThemeTitleBar();
            DrawDemoBar();
            PaintFoil();
            foreach (PaperCard card in PaperCard.Shown) card.InvalidateVisual();
        }

        private void Set(string key, int rgb, int alpha = 255)
        {
            var b = new SolidColorBrush(Look.C(rgb, alpha));
            b.Freeze();
            Resources[key] = b;
        }

        private Brush Paint(string key) { return (Brush)Resources[key]; }

        private static Brush Down(Color top, Color bottom)
        {
            var b = new LinearGradientBrush(top, bottom, 90);
            b.Freeze();
            return b;
        }

        private static Brush Slant(int a, int b, int c)
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0.1, 0), EndPoint = new Point(0.9, 1) };
            g.GradientStops.Add(new GradientStop(Look.C(a), 0));
            g.GradientStops.Add(new GradientStop(Look.C(b), 0.55));
            g.GradientStops.Add(new GradientStop(Look.C(c), 1));
            g.Freeze();
            return g;
        }

        private static Brush Sheen(params int[] tones)
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0.8) };
            for (int i = 0; i <= tones.Length; i++) g.GradientStops.Add(new GradientStop(Look.C(tones[i % tones.Length]), i / (double)tones.Length));
            g.Freeze();
            return g;
        }

        private static Brush Foil(int alpha)
        {
            var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            for (int i = 0; i < Look.Foil.Length; i++) g.GradientStops.Add(new GradientStop(Look.C(Look.Foil[i], alpha), i / (Look.Foil.Length - 1.0)));
            g.Freeze();
            return g;
        }

        /// <summary>Diagonal hatching: the part of the replay not loaded yet.</summary>
        private static Brush Hatching(Color ground, Color line)
        {
            var g = new DrawingGroup();
            g.Children.Add(new GeometryDrawing(new SolidColorBrush(ground), null, new RectangleGeometry(new Rect(0, 0, 8, 8))));
            g.Children.Add(new GeometryDrawing(null, new Pen(new SolidColorBrush(line), 1.3), Geometry.Parse("M-1,9 L9,-1 M-5,5 L5,-5 M3,13 L13,3")));
            g.ClipGeometry = new RectangleGeometry(new Rect(0, 0, 8, 8));
            var b = new DrawingBrush(g) { TileMode = TileMode.Tile, Viewport = new Rect(0, 0, 8, 8), ViewportUnits = BrushMappingMode.Absolute,
                                          Viewbox = new Rect(0, 0, 8, 8), ViewboxUnits = BrushMappingMode.Absolute };
            b.Freeze();
            return b;
        }

        /// <summary>The sky behind everything, in cells of two of the screen's own pixels.</summary>
        private void DrawSky()
        {
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            int w = (int)Math.Ceiling(ActualWidth * scale / 2), h = (int)Math.Ceiling(ActualHeight * scale / 2);
            if (w < 8 || h < 8 || (w == _skyW && h == _skyH && _skyVersion == Look.Version)) return;
            _skyW = w; _skyH = h; _skyVersion = Look.Version;
            SkyLayer.Width = w * 2 / scale; SkyLayer.Height = h * 2 / scale;
            SkyLayer.Source = Look.Sky(w, h);
        }
    }
}
