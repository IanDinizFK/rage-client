using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Rage
{
    /// Abertura: o pavio chega no botao Jogar, a explosao toma a janela, e tudo volta para o lugar: o laranja vira o botao e o nome vira o topo.
    /// Cada quadro depende so de T, em segundos. O app ja esta montado e carregando por baixo.
    public class Opening : FrameworkElement
    {
        public const double End = 1.75;
        public static readonly DependencyProperty TProperty = DependencyProperty.Register("T", typeof(double), typeof(Opening), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender));
        public Rect Button, Word, Art; public ImageSource Mascot; // onde cada peca mora na janela
        readonly Geometry[] letters; readonly double line;
        static Brush B(string hex) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)); b.Freeze(); return b; }
        static readonly Brush Dark = B("#0E1417"), Orange = B("#FF6B1A"), Bone = B("#E8E4DA"), Ember = B("#FFB347"), Fuse = B("#56676E"), Charge = B("#2A383E");
        static double Part(double t, double a, double b) { return Math.Max(0, Math.Min(1, (t - a) / (b - a))); }
        static double Mix(double a, double b, double p) { return a + (b - a) * p; }
        static Rect Mix(Rect a, Rect b, double p) { return new Rect(new Point(Mix(a.Left, b.Left, p), Mix(a.Top, b.Top, p)), new Point(Mix(a.Right, b.Right, p), Mix(a.Bottom, b.Bottom, p))); }

        public Opening(string text, Typeface face, double size)
        {
            Func<string, FormattedText> f = s => new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, face, size, Dark, 1.0); line = f(text).Height;
            letters = Enumerable.Range(0, text.Length).Select(i => { var g = f(text.Substring(i, 1)).BuildGeometry(new Point(f(text.Substring(0, i + 1)).WidthIncludingTrailingWhitespace - f(text.Substring(i, 1)).WidthIncludingTrailingWhitespace, 0)); g.Freeze(); return g; }).ToArray();
        }
        /// done roda no fim.
        public void Start(Action done)
        {
            var a = new DoubleAnimation(0, End, TimeSpan.FromSeconds(End)) { FillBehavior = FillBehavior.Stop }; SetValue(TProperty, End);
            a.Completed += delegate { done(); }; BeginAnimation(TProperty, a);
        }

        protected override void OnRender(DrawingContext d)
        {
            double t = (double)GetValue(TProperty), W = ActualWidth, H = ActualHeight; var all = new Rect(-2, -2, W + 4, H + 4); if (t >= End) return;
            double grow = Move.Out.Of(Part(t, .34, .72)), back = Move.InOut.Of(Part(t, 1.2, 1.7)), up_ = Move.InOut.Of(Part(t, .98, 1.36)); double cy = Button.Top + Button.Height / 2;
            if (t < .72) d.DrawRectangle(Dark, null, all);
            if (t < .36) Burn(d, Move.InOut.Of(Part(t, 0, .34)) * .5 + Part(t, 0, .34) * .5, cy, t);
            if (t < .34) return;

            var sheet = t < 1.2 ? Mix(Button, all, grow) : Mix(all, Button, back); var shape = Shape_.Cut(sheet, 14 * (t < 1.2 ? 1 - grow : back));
            d.PushOpacity(1 - Part(t, 1.66, End)); d.DrawGeometry(Orange, null, shape); d.Pop();
            if (t < 1.1) Flecks(d, Part(t, .36, 1.1), cy);

            // o mascote sobe por tras da borda e ja para no lugar dele na pagina
            double rise = Move.Out.Of(Part(t, .46, .98));
            if (Mascot != null && t < End)
            {
                double floor = Mix(H + 2, Button.Top - 14, Move.InOut.Of(Part(t, 1.14, 1.42))); // a barra sobe na frente dele
                d.PushClip(shape); d.PushClip(new RectangleGeometry(new Rect(-2, -2, W + 4, floor + 2))); d.DrawImage(Mascot, new Rect(Art.X, Art.Y + (1 - rise) * Art.Height * .9, Art.Width, Art.Height)); d.Pop(); d.Pop();
            }

            double big = Math.Min(W * .56 / Word.Width, H * .34 / Word.Height), s = Mix(big, 1, up_), x = Mix(W * .045, Word.X, up_), y = Mix(H * .4 - line * big / 2, Word.Y, up_);
            var outside = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(all), shape);
            Letters(d, shape, Dark, t, x, y, s); if (back > 0) Letters(d, outside, Bone, t, x, y, s);
        }
        void Letters(DrawingContext d, Geometry clip, Brush ink, double t, double x, double y, double s)
        {
            d.PushClip(clip); d.PushTransform(new MatrixTransform(s, 0, 0, s, x, y));
            d.PushClip(new RectangleGeometry(new Rect(-line, line * .1, Word.Width + line * 2, line * .86)));
            for (int i = 0; i < letters.Length; i++)
            {
                double up = Move.Out.Of(Part(t, .5 + i * .022, .92 + i * .022)); if (up <= 0) continue;
                d.PushTransform(new TranslateTransform(0, (1 - up) * line)); d.DrawGeometry(ink, null, letters[i]); d.Pop();
            }
            d.Pop(); d.Pop(); d.Pop();
        }
        /// Pavio: some por onde a faisca ja passou.
        void Burn(DrawingContext d, double p, double cy, double t)
        {
            double x = Mix(0, Button.Left, p); var cord = new Pen(Fuse, 3); d.DrawGeometry(Charge, null, Shape_.Cut(Button, 14));
            if (x < Button.Left) d.DrawLine(cord, new Point(x, cy), new Point(Button.Left, cy));
            var ray = new Pen(Ember, 3); d.DrawEllipse(Bone, null, new Point(x, cy), 5, 5);
            for (int i = 0; i < 7; i++) { double a = i * Math.PI * 2 / 7 + t * 9, r = 13 + 9 * Math.Abs(Math.Sin(t * 40 + i * 2.1)); d.DrawLine(ray, new Point(x + Math.Cos(a) * 9, cy + Math.Sin(a) * 9), new Point(x + Math.Cos(a) * r, cy + Math.Sin(a) * r)); }
        }
        void Flecks(DrawingContext d, double p, double cy)
        {
            double q = Move.Out.Of(p), cx = Button.Left + Button.Width / 2;
            for (int i = 0; i < 16; i++)
            {
                double a = Math.PI + Math.PI * (i + .5) / 16 * .98, r = (260 + 95 * (i * 7 % 9)) * q, k = (5 + i * 5 % 9) * (1 - p); if (k < .4) continue;
                double x = cx + Math.Cos(a) * r, y = cy + Math.Sin(a) * r, c = Math.Cos(a), n = Math.Sin(a);
                d.DrawGeometry(i % 3 == 0 ? Bone : i % 3 == 1 ? Dark : Ember, null, Shape_.Poly(x + c * k * 2.4, y + n * k * 2.4, x - n * k * .7, y + c * k * .7, x - c * k * 1.6, y - n * k * 1.6, x + n * k * .7, y - c * k * .7));
            }
        }
    }
}
