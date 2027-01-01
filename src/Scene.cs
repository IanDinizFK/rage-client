using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Rage
{
    /// Um treino em imagem: desenho do que se treina, ou a foto do mapa com o desenho por cima.
    /// T vai de 0 a 1 uma vez e para no quadro final, que e o que se ve quando nada anima. Tela de 320 x 180, cortada para caber.
    public class Scene : FrameworkElement
    {
        static DependencyProperty P(string n, double v) { return DependencyProperty.Register(n, typeof(double), typeof(Scene), new FrameworkPropertyMetadata(v, FrameworkPropertyMetadataOptions.AffectsRender)); }
        public static readonly DependencyProperty TProperty = P("T", 1), WipeProperty = P("Wipe", 1), ZoomProperty = P("Zoom", 1);
        public class Part { public string Kind; public double Weight; public string Label; public int State; } // State: 0 a fazer, 1 agora, 2 feito
        public string Kind = ""; public ImageSource Photo; public List<Part> Parts; public double ShiftX, ShiftY; public double Radius { get; set; } public bool Stage { get; set; } public bool Flag; // Flag: faixa de uma rede, com a cor dela no fundo e o desenho a direita
        // Stage: palco, com lugar para o texto embaixo
        public Scene() { Radius = 10; ClipToBounds = true; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); }

        static Brush B(string hex, double a = 1) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)) { Opacity = a }; b.Freeze(); return b; }
        static readonly Brush S950 = B("#0E1417"), S900 = B("#151E22"), S850 = B("#1C272C"), S800 = B("#233036"), S700 = B("#2A383E"), S600 = B("#3A4B52"), S500 = B("#56676E"), S400 = B("#8FA3AB"), Bone = B("#E8E4DA"), C4 = B("#FF6B1A"), Ember = B("#FFB347"), Dim = B("#0E1417", .28), Smoke = B("#AEBBC0", .82), Puff = B("#E8E4DA", .4), Soft = B("#FF6B1A", .16), Past = B("#0E1417", .55);
        static readonly Brush FlagIce = Tint("#1B4A5A", "#142A33"), FlagFade = Tint("#4C1D48", "#5A2A2A");
        static Brush Tint(string a, string b) { var g = new LinearGradientBrush((Color)ColorConverter.ConvertFromString(a), (Color)ColorConverter.ConvertFromString(b), 0); g.Freeze(); return g; }
        static readonly Brush Ice = B("#7CC9E0"), Fade_ = Paint_(), Streak = B("#E8E4DA", .09);
        static Brush Paint_() { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(300, 0), MappingMode = BrushMappingMode.Absolute }; g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#8E5BFF"), .5)); g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#FF4F93"), .72)); g.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString("#FFC247"), .95)); g.Freeze(); return g; }
        static readonly Brush Shade = Fade(.0, .96), ShadeStage = Fade(.42, .97), Side = Across();
        static Brush Across() { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) }; g.GradientStops.Add(new GradientStop(Color.FromArgb(225, 14, 20, 23), .06)); g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 14, 20, 23), .58)); g.Freeze(); return g; }
        static Brush Fade(double from, double a) { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 14, 20, 23), from)); g.GradientStops.Add(new GradientStop(Color.FromArgb((byte)(255 * a), 14, 20, 23), .98)); g.Freeze(); return g; }
        static readonly Typeface Face = new Typeface(new FontFamily(new Uri("pack://application:,,,/"), "./fonts/#Big Shoulders Display"), FontStyles.Normal, FontWeights.Black, FontStretches.Normal);

        /// Roda a cena uma vez.
        public void Play(int delay = 0, int ms = 1200) { BeginAnimation(TProperty, null); Move.Play(this, TProperty, 0, 1, ms, null, delay); }
        /// Aparece por cima da anterior, varrendo na diagonal como o placar.
        public void Reveal() { BeginAnimation(WipeProperty, null); Move.Play(this, WipeProperty, 0, 1, 420, Move.InOut); Play(180); }
        public void ZoomTo(double z) { double now = (double)GetValue(ZoomProperty); BeginAnimation(ZoomProperty, null); SetValue(ZoomProperty, z); Move.Play(this, ZoomProperty, now, z, Move.Slow, Move.Out); }
        public void Take(Scene o) { Kind = o.Kind; Photo = o.Photo; Parts = o.Parts; ShiftX = o.ShiftX; ShiftY = o.ShiftY; SetValue(ZoomProperty, o.GetValue(ZoomProperty)); InvalidateVisual(); }

        protected override void OnRender(DrawingContext d)
        {
            double W = ActualWidth, H = ActualHeight, t = (double)GetValue(TProperty), wipe = (double)GetValue(WipeProperty); if (W < 1 || H < 1) return;
            var round = new RectangleGeometry(new Rect(RenderSize), Radius, Radius); round.Freeze(); d.PushClip(round);
            if (wipe < 1) { double k = H * .2, e = W + k - (W + k * 2) * wipe; d.PushClip(Shape_.Poly(e + k, 0, W + k * 2, 0, W + k * 2, H, e - k, H)); }
            if (Flag) { var c = Focus(Kind); double z = H / 118; d.DrawRectangle(Kind == "fps" ? FlagIce : FlagFade, null, new Rect(RenderSize)); At(d, Kind, t, z, W - c[2] * z * .56, H * .5); d.Pop(); return; }
            d.DrawRectangle(S900, null, new Rect(RenderSize));
            if (Photo != null)
            {
                double z = Math.Max(W / Photo.Width, H / Photo.Height) * (double)GetValue(ZoomProperty), pw = Photo.Width * z, ph = Photo.Height * z;
                d.DrawImage(Photo, new Rect((W - pw) / 2 + ShiftX, (H - ph) / 2 + ShiftY, pw, ph)); d.DrawRectangle(Dim, null, new Rect(RenderSize));
            }
            if (Parts != null) Slices(d, W, H, t);
            else if (Photo == null || Stage || t < 1) { var f = Focus(Kind); if (Stage) At(d, Kind, t, Math.Min(W / (f[2] * 1.16), H / 140), W * .5, H * .4); else At(d, Kind, t, Math.Min(H / 112, W * .6 / f[2]), W * .7, H * .46); } // card com foto: o desenho so aparece enquanto roda
            d.DrawRectangle(Stage ? ShadeStage : Shade, null, new Rect(RenderSize)); if (!Stage && Photo == null && (Parts == null || Kind == "all")) d.DrawRectangle(Side, null, new Rect(RenderSize));
            if (Parts != null) Labels(d, W, H);
            if (wipe < 1) d.Pop(); d.Pop();
        }
        /// Centro do desenho (x, y) e a largura que ele ocupa. O fundo de cada um passa muito disso, para nunca aparecer a borda.
        static double[] Focus(string kind)
        {
            switch (kind)
            {
                case "aim": return new[] { 186.0, 84, 180 }; case "rush": return new[] { 198.0, 78, 140 }; case "spray": return new[] { 198.0, 84, 110 }; case "prefire": case "util": return new[] { 190.0, 78, 180 }; case "move": return new[] { 166.0, 92, 214 };
                case "mix": return new[] { 198.0, 82, 180 }; case "peek": return new[] { 198.0, 86, 150 }; case "cross": return new[] { 196.0, 82, 126 }; case "nade": return new[] { 168.0, 66, 236 }; case "fps": return new[] { 190.0, 84, 120 }; case "skins": return new[] { 190.0, 82, 170 }; default: return new[] { 190.0, 82, 190 };
            }
        }
        /// Desenha com o centro da cena em (x, y).
        static void At(DrawingContext d, string kind, double t, double k, double x, double y) { var f = Focus(kind); d.PushTransform(new MatrixTransform(k, 0, 0, k, x - f[0] * k, y - f[1] * k)); Paint(d, kind, t); d.Pop(); }
        /// Partes lado a lado, com corte na diagonal. A largura e o tempo de cada uma.
        void Slices(DrawingContext d, double W, double H, double t)
        {
            double sum = Parts.Sum(p => p.Weight), at = 0, k = H * .1; int i = 0;
            foreach (var p in Parts)
            {
                double w = W * p.Weight / sum, a = i == 0 ? -k * 2 : at, b = i == Parts.Count - 1 ? W + k * 2 : at + w;
                d.PushClip(Shape_.Poly(a + k, 0, b + k, 0, b - k, H, a - k, H)); At(d, p.Kind, Math.Max(0, Math.Min(1, t * 1.5 - i * .5 / Math.Max(1, Parts.Count - 1))), Math.Min(H / 175, w / (Focus(p.Kind)[2] * .7)), at + w / 2, H * (Stage ? .42 : .5)); if (p.State == 2) d.DrawRectangle(Past, null, new Rect(0, 0, W, H)); d.Pop();
                if (i > 0) d.DrawLine(Pen(S950, 4), new Point(at + k, 0), new Point(at - k, H)); at += w; i++;
            }
        }
        void Labels(DrawingContext d, double W, double H)
        {
            double sum = Parts.Sum(p => p.Weight), at = 0, k = H * .1;
            foreach (var p in Parts)
            {
                double w = W * p.Weight / sum; if (p.Label != null)
                {
                    var f = new FormattedText(p.Label, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, Stage ? 32 : 17, p.State == 1 ? C4 : p.State == 2 ? S400 : Bone, 1.0); d.DrawText(f, new Point(Math.Min(at + (at == 0 ? 0 : k * .8) + (Stage ? 20 : 10), W - f.Width - (Stage ? 14 : 8)), Stage ? 14 : 7));
                    if (p.State == 1) d.DrawGeometry(C4, null, Shape_.Poly(at + (at == 0 ? 0 : k), 0, at + w + k, 0, at + w + k - 1, 4, at + (at == 0 ? 0 : k) - 1, 4));
                }
                at += w;
            }
        }

        // ------------------------------------------------------------ Desenhos
        static Pen Pen(Brush b, double w, bool dash = false) { var p = new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; if (dash) p.DashStyle = new DashStyle(new double[] { 2, 2.4 }, 0); p.Freeze(); return p; }
        static double In(double t, double a, double b) { return Move.Out.Of(Math.Max(0, Math.Min(1, (t - a) / (b - a)))); }
        static Point Mix(Point a, Point b, double t) { return new Point(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t); }
        static void Bot(DrawingContext d, double x, double y, double s, Brush b, bool hit = false)
        {
            var g = new StreamGeometry(); using (var c = g.Open()) { c.BeginFigure(new Point(x - 15 * s, y + 34 * s), true, true); c.BezierTo(new Point(x - 15 * s, y + 16 * s), new Point(x - 11 * s, y + 11 * s), new Point(x, y + 11 * s), true, true); c.BezierTo(new Point(x + 11 * s, y + 11 * s), new Point(x + 15 * s, y + 16 * s), new Point(x + 15 * s, y + 34 * s), true, true); }
            g.Freeze(); d.DrawGeometry(b, null, g); d.DrawEllipse(hit ? C4 : b, null, new Point(x, y), 8 * s, 9 * s);
        }
        static void Cross(DrawingContext d, Point p, double s, Brush b)
        {
            foreach (var pen in new[] { Pen(S950, 4.2 * s), Pen(b, 2.2 * s) }) { d.DrawLine(pen, new Point(p.X - 13 * s, p.Y), new Point(p.X - 5 * s, p.Y)); d.DrawLine(pen, new Point(p.X + 5 * s, p.Y), new Point(p.X + 13 * s, p.Y)); d.DrawLine(pen, new Point(p.X, p.Y - 13 * s), new Point(p.X, p.Y - 5 * s)); d.DrawLine(pen, new Point(p.X, p.Y + 5 * s), new Point(p.X, p.Y + 13 * s)); }
        }
        /// Anel do acerto: abre e some.
        static void Hit(DrawingContext d, Point p, double t, double r = 20) { if (t <= 0 || t >= 1) return; d.PushOpacity(1 - t); d.DrawEllipse(null, Pen(Ember, 2.4), p, 6 + r * t, 6 + r * t); d.Pop(); }
        /// A mira pula de alvo em alvo. Devolve onde ela esta e quantos ja acertou.
        static int Flick(DrawingContext d, double t, Point start, Point[] to, Action<int> body)
        {
            double step = 1.0 / to.Length; int done = 0; var at = start;
            for (int i = 0; i < to.Length; i++) { double u = In(t, i * step, i * step + step * .55); if (u <= 0) break; at = Mix(i == 0 ? start : to[i - 1], to[i], u); if (u >= .97) done = i + 1; }
            body(done); for (int i = 0; i < done; i++) Hit(d, to[i], (t - (i + .55) * step) / (step * .9)); Cross(d, at, 1, Bone); return done;
        }
        static readonly double[] Ak = { 0, 0, 0, -7, -1, -15, 1, -24, 3, -34, 4, -44, 5, -53, 3, -61, 9, -67, 17, -70, 24, -72, 17, -76, 22, -79, 9, -81, -4, -82, -15, -81, -24, -80, -31, -82, -24, -86, -30, -88, -20, -90, -8, -91, 4, -90, 13, -88, 20, -90, 26, -88, 15, -93, 6, -95, -4, -96, -13, -94 };

        static void Paint(DrawingContext d, string kind, double t)
        {
            switch (kind)
            {
                case "aim":
                    d.DrawRectangle(S850, null, new Rect(-600, 112, 1600, 600)); for (int i = -16; i < 34; i++) d.DrawLine(Pen(S800, 1.4), new Point(40 + i * 30, -200), new Point(40 + i * 30, 112)); d.DrawLine(Pen(S700, 2), new Point(-600, 112), new Point(1000, 112));
                    var aim = new[] { new Point(162, 66), new Point(256, 72), new Point(208, 58) }; Flick(d, t, new Point(118, 88), aim, n => { Bot(d, 112, 78, .82, S600); Bot(d, 162, 66, 1, S500, n > 0); Bot(d, 208, 58, 1.16, S400, n > 2); Bot(d, 256, 72, .9, S500, n > 1); }); break;
                case "rush":
                    var far = new Point(196, 58); foreach (double x in new[] { -1500.0, -700, -260, 0, 392, 652, 1100, 1900 }) d.DrawLine(Pen(S800, 1.6), far, new Point(x, 458)); d.DrawLine(Pen(S800, 1.6), new Point(-600, 70), new Point(1000, 70)); d.DrawRectangle(S850, null, new Rect(174, 36, 44, 34));
                    for (int i = 0; i < 3; i++) { double u = In(t, i * .16, .7 + i * .15), s = .25 + u * new[] { .3, .65, 1.35 }[i]; var p = Mix(far, new[] { new Point(174, 60), new Point(232, 64), new Point(196, 62) }[i], u); Bot(d, p.X, p.Y, s, new[] { S600, S500, S400 }[i], i == 2 && t >= .98); }
                    Cross(d, new Point(196, 62), 1.1, Bone); Hit(d, new Point(196, 62), (t - .86) / .14, 26); break;
                case "spray":
                    d.DrawRectangle(S850, null, new Rect(-600, -300, 1600, 900)); for (int i = -14; i < 26; i++) { d.DrawLine(Pen(S800, 1), new Point(i * 28, -300), new Point(i * 28, 600)); d.DrawLine(Pen(S800, 1), new Point(-600, i * 22), new Point(1000, i * 22)); }
                    int shots = (int)Math.Ceiling(Ak.Length / 2 * t); var from = new Point(196, 136); Point last = from;
                    for (int i = 0; i < shots; i++) { var p = new Point(from.X + Ak[i * 2] * 1.25, from.Y + Ak[i * 2 + 1] * 1.02); if (i > 0) d.DrawLine(Pen(S600, 1), last, p); last = p; }
                    for (int i = 0; i < shots; i++) { var p = new Point(from.X + Ak[i * 2] * 1.25, from.Y + Ak[i * 2 + 1] * 1.02); d.DrawEllipse(i == shots - 1 ? Ember : i < 10 ? C4 : Bone, Pen(S950, 1), p, 3.1, 3.1); }
                    if (t < 1) Cross(d, last, .9, Bone); break;
                case "prefire": case "util":
                    foreach (var r in new[] { new Rect(-300, 24, 448, 74), new Rect(188, -60, 500, 118), new Rect(188, 98, 500, 300), new Rect(-300, 138, 448, 300), new Rect(-300, -120, 448, 118) }) { d.DrawRoundedRectangle(S800, Pen(S700, 1.4), r, 3, 3); }
                    var way = new[] { new Point(112, 118), new Point(168, 118), new Point(168, 78), new Point(276, 78) }; var foes = new[] { new Point(168, 36), new Point(200, 68), new Point(258, 88) }; var when = new[] { .34, .58, .84 };
                    for (int i = 0; i < 3; i++) { bool hit = t >= when[i]; d.DrawGeometry(hit ? Soft : S850, null, i == 0 ? Shape_.Poly(168, 36, 156, 112, 180, 112) : i == 1 ? Shape_.Poly(200, 68, 156, 92, 156, 70) : Shape_.Poly(258, 88, 176, 90, 176, 68)); }
                    double len = Trail(d, way, t); for (int i = 0; i < 3; i++) { d.DrawEllipse(t >= when[i] ? C4 : S400, Pen(S950, 1.6), foes[i], 6, 6); Hit(d, foes[i], (t - when[i]) / .16, 16); }
                    if (kind == "util") { double u = In(t, .55, 1); Cloud(d, new Point(232, 76), 24 * u); } break;
                case "move":
                    d.DrawRectangle(S850, null, new Rect(-600, 150, 1600, 600)); var tops = new[] { new Point(70, 124), new Point(134, 104), new Point(196, 82), new Point(262, 58) }; foreach (var p in tops) { d.DrawRectangle(S800, null, new Rect(p.X - 21, p.Y, 42, 700)); d.DrawRectangle(S500, null, new Rect(p.X - 21, p.Y, 42, 4)); }
                    for (int i = 0; i < 3; i++) { double u = Math.Max(0, Math.Min(1, t * 3 - i)); if (u <= 0) continue; Point a = tops[i], b = tops[i + 1], c = new Point((a.X + b.X) / 2, Math.Min(a.Y, b.Y) - 44), tip = a; for (int j = 1; j <= 9; j++) { double v = u * j / 9; tip = Mix(Mix(new Point(a.X, a.Y - 7), c, v), Mix(c, new Point(b.X, b.Y - 7), v), v); d.DrawEllipse(j == 9 && (i == 2 || t * 3 < i + 1) ? C4 : S400, null, tip, j == 9 && (i == 2 || t * 3 < i + 1) ? 6.5 : 1.9, j == 9 && (i == 2 || t * 3 < i + 1) ? 6.5 : 1.9); } } break;
                case "mix":
                    var disc = new[] { new Point(122, 86), new Point(170, 58), new Point(206, 104), new Point(238, 58), new Point(274, 96) }; var size = new[] { 15.0, 11, 18, 14, 10 };
                    for (int i = 0; i < 5; i++) { double u = In(t, i * .12, i * .12 + .3); bool hit = t > .5 + i * .1; d.DrawEllipse(S800, Pen(hit ? C4 : S500, 2.4), disc[i], size[i] * u, size[i] * u); d.DrawEllipse(hit ? C4 : S400, null, disc[i], size[i] * .36 * u, size[i] * .36 * u); Hit(d, disc[i], (t - .5 - i * .1) / .1, 18); } break;
                case "peek":
                    d.DrawRectangle(S850, null, new Rect(-600, 126, 1600, 600)); double px = 150 + 44 * In(t, .25, .7); Bot(d, px, 66, 1.5, S400, t >= .8); d.DrawRectangle(S800, Pen(S700, 1.6), new Rect(-600, -200, 762, 348)); d.DrawRectangle(S800, Pen(S700, 1.6), new Rect(244, -200, 700, 348));
                    Cross(d, new Point(194, 66), 1.15, Bone); Hit(d, new Point(194, 66), (t - .8) / .2, 28); break;
                case "cross":
                    for (int i = -40; i < 70; i++) { d.DrawLine(Pen(S800, 1), new Point(i * 12 + 4, -300), new Point(i * 12 + 4, 600)); d.DrawLine(Pen(S800, 1), new Point(-600, i * 12 + 4), new Point(1000, i * 12 + 4)); }
                    double off = 46 * (1 - In(t, 0, .6)); foreach (var r in new[] { new Rect(150 - off, 77, 30, 9), new Rect(212 + off, 77, 30, 9), new Rect(191.5, 36 - off, 9, 30), new Rect(191.5, 97 + off, 9, 30) }) d.DrawRectangle(C4, Pen(S950, 2.4), r);
                    d.PushOpacity(In(t, .6, 1)); d.DrawLine(Pen(Ember, 1.6), new Point(212, 104), new Point(242, 104)); d.DrawLine(Pen(Ember, 1.6), new Point(212, 100), new Point(212, 108)); d.DrawLine(Pen(Ember, 1.6), new Point(242, 100), new Point(242, 108)); d.Pop(); break;
                case "fps": // velocimetro: os tracos acendem e o ponteiro sobe
                    for (int i = 0; i < 9; i++) { double y = 6 + i * 19, u = In(t, i * .05, .5 + i * .05), from2 = 420 - 560 * u; d.DrawLine(Pen(Streak, i % 3 == 0 ? 3 : 2), new Point(from2, y), new Point(from2 + 190 + i % 4 * 40, y)); }
                    var mid = new Point(190, 100); double swing = In(t, .1, .95); d.DrawEllipse(S900, Pen(S700, 2), mid, 66, 66);
                    for (int i = 0; i <= 16; i++) { double g = (150 + i * 15) * Math.PI / 180; var v = new Vector(Math.Cos(g), Math.Sin(g)); d.DrawLine(Pen(i / 16.0 <= swing * .9 ? Ice : S600, i % 4 == 0 ? 5 : 3), mid + v * (i % 4 == 0 ? 44 : 49), mid + v * 57); }
                    double ang = (150 + 240 * swing * .9) * Math.PI / 180; d.DrawLine(Pen(Bone, 4.5), mid, mid + new Vector(Math.Cos(ang), Math.Sin(ang)) * 38); d.DrawEllipse(Bone, Pen(S950, 2), mid, 7, 7); break;
                case "skins": // faca com a pintura entrando pela lamina
                    for (int i = 0; i < 7; i++) d.DrawLine(Pen(Streak, 9), new Point(40 + i * 52, 260), new Point(140 + i * 52, -100));
                    d.PushTransform(new RotateTransform(-24, 190, 82));
                    var blade = Geometry.Parse("M150,66 L252,66 C272,67 286,78 296,92 C276,99 262,100 246,100 L150,100 Z"); var steel = Pen(S950, 3); d.DrawGeometry(S400, steel, blade);
                    d.PushClip(blade); d.DrawRectangle(Fade_, null, new Rect(150, 60, 150 * In(t, .1, .8), 44)); d.DrawRectangle(Puff, null, new Rect(150, 91, 150, 9)); double shine = -40 + 230 * In(t, .55, 1); d.DrawGeometry(Puff, null, Shape_.Poly(150 + shine, 60, 164 + shine, 60, 150 + shine, 104, 136 + shine, 104)); d.Pop(); d.DrawGeometry(null, steel, blade);
                    d.DrawRoundedRectangle(S500, steel, new Rect(141, 56, 11, 54), 4, 4); d.DrawRoundedRectangle(S700, steel, new Rect(76, 68, 66, 30), 8, 8); for (int i = 0; i < 4; i++) d.DrawLine(Pen(S950, 2.4), new Point(90 + i * 13, 72), new Point(90 + i * 13, 94)); d.DrawEllipse(S500, steel, new Point(74, 83), 9, 13); d.Pop(); break;
                case "dm":
                    var spots = new[] { new Point(120, 74), new Point(238, 62), new Point(176, 88), new Point(262, 98) }; Flick(d, t, new Point(160, 110), spots, n => { for (int i = 0; i < 4; i++) { d.DrawEllipse(i < n ? C4 : null, Pen(S950, 4), spots[i], 5, 5); d.DrawEllipse(i < n ? C4 : null, Pen(i < n ? C4 : Bone, 1.8), spots[i], 5, 5); } }); break;
                case "nade":
                    Point s0 = new Point(64, 128), s1 = new Point(160, -34), s2 = new Point(246, 88); double go = Math.Min(1, t / .62), pop = In(t, .62, 1);
                    for (int j = 0; j <= 26; j++) { double v = j / 26.0; if (v > go) break; var p = Mix(Mix(s0, s1, v), Mix(s1, s2, v), v); d.DrawEllipse(S950, null, p, 3, 3); d.DrawEllipse(j % 2 == 0 ? C4 : Bone, null, p, 1.9, 1.9); }
                    if (pop <= 0) { var g = Mix(Mix(s0, s1, go), Mix(s1, s2, go), go); d.DrawEllipse(Ember, Pen(S950, 1.6), g, 5, 5); } Cloud(d, s2, 34 * pop); break;
            }
        }
        /// Caminho andado ate t, com a ponta de seta do radar. Devolve o quanto andou.
        static double Trail(DrawingContext d, Point[] w, double t)
        {
            double all = 0; for (int i = 1; i < w.Length; i++) all += (w[i] - w[i - 1]).Length; double left = all * t, gone = left; var at = w[0]; var dir = new Vector(1, 0);
            for (int i = 1; i < w.Length; i++) d.DrawLine(Pen(S600, 1.6, true), w[i - 1], w[i]);
            for (int i = 1; i < w.Length && left > 0; i++) { double l = (w[i] - w[i - 1]).Length; dir = (w[i] - w[i - 1]) / l; at = left >= l ? w[i] : w[i - 1] + dir * left; d.DrawLine(Pen(Bone, 2.6), w[i - 1], at); left -= l; }
            var n = new Vector(-dir.Y, dir.X); Point a = at + dir * 9, b = at - dir * 5 + n * 6, c = at - dir * 5 - n * 6; d.DrawGeometry(Bone, Pen(S950, 1.4), Shape_.Poly(a.X, a.Y, b.X, b.Y, c.X, c.Y)); return gone;
        }
        static void Cloud(DrawingContext d, Point p, double r) { if (r < 1) return; foreach (double size in new[] { 1, .62 }) { var g = new GeometryGroup { FillRule = FillRule.Nonzero }; foreach (var o in new[] { new Vector(-.72, .16), new Vector(.74, .14), new Vector(-.34, -.36), new Vector(.3, -.44), new Vector(0, .28), new Vector(-.95, .42), new Vector(.98, .42) }) g.Children.Add(new EllipseGeometry(p + new Vector(o.X * r * size - (1 - size) * r * .3, o.Y * r * size - (1 - size) * r * .4), r * .5 * size, r * .46 * size)); g.Freeze(); d.DrawGeometry(size == 1 ? Smoke : Puff, null, g); } }
    }

    /// Fotos dos mapas oficiais, lidas do CS2 instalado neste PC. Nada vem da internet e nenhuma vai dentro do app.
    public static class Photos
    {
        const string Folder = "panorama/images/map_icons/screenshots/720p";
        public static Dictionary<string, ImageSource> Load(string dir, IEnumerable<string> maps)
        {
            var got = new Dictionary<string, ImageSource>(); var want = new HashSet<string>(maps.Select(m => m + "_png")); if (!File.Exists(dir)) return got; byte[] b; long head;
            using (var s = Open(dir)) { var r = new BinaryReader(s); if (r.ReadUInt32() != 0x55aa1234) return got; uint v = r.ReadUInt32(); int tree = r.ReadInt32(); if (tree < 0 || tree > 200000000) return got; head = v == 2 ? 28 : 12; s.Position = head; b = r.ReadBytes(tree); head += tree; }
            int p = 0; Func<string> text = () => { int e = Array.IndexOf(b, (byte)0, p); var x = System.Text.Encoding.UTF8.GetString(b, p, e - p); p = e + 1; return x; };
            for (string ext; (ext = text()) != "";) for (string f; (f = text()) != "";)
            {
                bool here = ext == "vtex_c" && f == Folder;
                while (b[p] != 0)
                {
                    int e = Array.IndexOf(b, (byte)0, p); string name = here ? System.Text.Encoding.UTF8.GetString(b, p, e - p) : null; p = e + 1; int pre = BitConverter.ToUInt16(b, p + 4), pak = BitConverter.ToUInt16(b, p + 6); long at = BitConverter.ToUInt32(b, p + 8); int len = BitConverter.ToInt32(b, p + 12);
                    if (here && want.Contains(name) && len > 0 && len < 20000000) try { var i = Picture(dir, pak, at + (pak == 0x7fff ? head : 0), len, b, p + 18, pre); if (i != null) got[name.Substring(0, name.Length - 4)] = i; } catch { }
                    p += 18 + pre;
                }
                p++;
            }
            return got;
        }
        static FileStream Open(string f) { return new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete); }
        static ImageSource Picture(string dir, int pak, long at, int len, byte[] tree, int preAt, int pre)
        {
            var all = new byte[pre + len]; Buffer.BlockCopy(tree, preAt, all, 0, pre); using (var s = Open(pak == 0x7fff ? dir : dir.Replace("_dir.vpk", "_" + pak.ToString("000") + ".vpk"))) { s.Position = at; for (int n = pre, k; n < all.Length && (k = s.Read(all, n, all.Length - n)) > 0;) n += k; }
            int png = -1; for (int i = 0; i < Math.Min(all.Length - 8, 16384); i++) if (all[i] == 0x89 && all[i + 1] == 0x50 && all[i + 2] == 0x4e && all[i + 3] == 0x47) { png = i; break; } if (png < 0) return null;
            var m = new BitmapImage(); m.BeginInit(); m.CacheOption = BitmapCacheOption.OnLoad; m.DecodePixelWidth = 960; m.StreamSource = new MemoryStream(all, png, all.Length - png); m.EndInit(); m.Freeze(); return m;
        }
    }
}
