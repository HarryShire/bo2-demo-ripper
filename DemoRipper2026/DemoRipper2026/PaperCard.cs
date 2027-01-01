using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace DemoRipper2026
{
    /// <summary>
    /// A card: a flat sheet with a double rule, printed like a banknote. Foil runs across its frame and down a narrow
    /// window stripe at the right, as dots through the dither; where the words are, the paper is clean.
    ///
    /// The print is a still picture in the screen's own pixels, made once for a size and a light.
    /// </summary>
    public sealed class PaperCard : Decorator
    {
        internal static readonly List<PaperCard> Shown = new List<PaperCard>();

        private const double Radius = 12, Rule = 5, Frame = 11, StripeRight = 13, StripeWide = 12;
        private BitmapSource _print;
        private int _w, _h, _version;

        public static readonly DependencyProperty PaddingProperty = DependencyProperty.Register("Padding", typeof(Thickness),
            typeof(PaperCard), new FrameworkPropertyMetadata(new Thickness(20, 15, 36, 17), FrameworkPropertyMetadataOptions.AffectsMeasure));

        public Thickness Padding { get { return (Thickness)GetValue(PaddingProperty); } set { SetValue(PaddingProperty, value); } }

        public PaperCard()
        {
            Loaded += (s, e) => { if (!Shown.Contains(this)) Shown.Add(this); };
            Unloaded += (s, e) => Shown.Remove(this);
        }

        protected override Size MeasureOverride(Size room)
        {
            Thickness p = Padding;
            double x = p.Left + p.Right, y = p.Top + p.Bottom;
            if (Child == null) return new Size(x, y);
            Child.Measure(new Size(Math.Max(0, room.Width - x), Math.Max(0, room.Height - y)));
            return new Size(Child.DesiredSize.Width + x, Child.DesiredSize.Height + y);
        }

        protected override Size ArrangeOverride(Size size)
        {
            Thickness p = Padding;
            if (Child != null)
                Child.Arrange(new Rect(p.Left, p.Top, Math.Max(0, size.Width - p.Left - p.Right), Math.Max(0, size.Height - p.Top - p.Bottom)));
            return size;
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 30 || h < 20) return;
            double scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
            int pw = (int)Math.Ceiling(w * scale), ph = (int)Math.Ceiling(h * scale);
            if (_print == null || pw != _w || ph != _h || _version != Look.Version)
            {
                _print = Print(pw, ph, scale);
                _w = pw; _h = ph; _version = Look.Version;
                RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor);
            }

            var sheet = new RectangleGeometry(new Rect(0, 0, w, h), Radius, Radius);
            dc.PushClip(sheet);
            dc.DrawImage(_print, new Rect(0, 0, pw / scale, ph / scale));
            dc.Pop();
            var edge = new SolidColorBrush(Look.C(Look.Edge));
            edge.Freeze();
            dc.DrawRoundedRectangle(null, new Pen(edge, 2), new Rect(1, 1, w - 2, h - 2), Radius - 1, Radius - 1);
            dc.DrawRoundedRectangle(null, new Pen(edge, 1), new Rect(Rule + 0.5, Rule + 0.5, w - 2 * Rule - 1, h - 2 * Rule - 1), Radius - Rule, Radius - Rule);
        }

        /// <summary>How much foil lies at a place, 0 to 1, and its colour.</summary>
        private static int FoilAt(double t)
        {
            t = (t % 1 + 1) % 1 * Look.Foil.Length;
            int i = (int)t;
            return Look.Mix(Look.Foil[i % Look.Foil.Length], Look.Foil[(i + 1) % Look.Foil.Length], t - i);
        }

        private static BitmapSource Print(int w, int h, double scale)
        {
            int paper = Look.Base;
            bool dark = Look.DarkPaper;
            var px = new int[w * h];
            int cell = Math.Max(1, (int)Math.Round(scale));               // a dot is one or two of the screen's pixels
            double frame = Frame * scale, s0 = w - (StripeRight + StripeWide) * scale, s1 = w - StripeRight * scale, rule = Rule * scale;
            double span = w + h * 0.6;
            for (int y = 0; y < h; y += cell)
                for (int x = 0; x < w; x += cell)
                {
                    double d = Look.Dither(x / cell, y / cell);
                    double inside = Math.Min(Math.Min(x, w - 1 - x), Math.Min(y, h - 1 - y));
                    bool stripe = x >= s0 && x < s1 && y > rule && y < h - rule;
                    int c = paper;
                    double amount; int foil;
                    if (stripe)
                    {
                        foil = FoilAt(y / (double)h * 1.15 + 0.05);
                        amount = dark ? 0.42 : 0.5;
                    }
                    else
                    {
                        double across = (x + y * 0.6) / span;
                        foil = FoilAt(across * 1.3);
                        // on the frame; the sheet inside keeps only a stray dot of it
                        amount = (inside < frame ? (dark ? 0.30 : 0.34) : (dark ? 0 : 0.013)) * (0.62 + 0.38 * Math.Sin(across * Math.PI * 3.1));
                    }
                    if (amount > d) c = dark ? Look.Mix(paper, foil, 0.5) : Look.Mix(paper, foil, 0.55);
                    // light falling on the upper left corner
                    double shine = 1 - Math.Sqrt(Math.Pow((x - w * 0.18) / (w * 0.5), 2) + Math.Pow(y / (h * 0.75), 2));
                    if (shine > 0) c = Look.Mix(c, 0xFFFFFF, shine * (dark ? 0.06 : 0.5));
                    for (int yy = y; yy < Math.Min(h, y + cell); yy++)
                        for (int xx = x; xx < Math.Min(w, x + cell); xx++) px[yy * w + xx] = c;
                }
            var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgr32, null, px, w * 4);
            bmp.Freeze();
            return bmp;
        }
    }

    /// <summary>Small words in spaced capitals: Caps.Text="Replay" on a TextBlock. Read aloud, they stay plain words.</summary>
    public static class Caps
    {
        public static readonly DependencyProperty TextProperty = DependencyProperty.RegisterAttached("Text", typeof(string), typeof(Caps),
            new PropertyMetadata("", (d, e) =>
            {
                string plain = (string)e.NewValue ?? "";
                ((TextBlock)d).Text = string.Join("\u200A", plain.ToUpperInvariant().ToCharArray());
                System.Windows.Automation.AutomationProperties.SetName(d, plain);
            }));
        public static string GetText(DependencyObject d) { return (string)d.GetValue(TextProperty); }
        public static void SetText(DependencyObject d, string v) { d.SetValue(TextProperty, v); }
    }
}
