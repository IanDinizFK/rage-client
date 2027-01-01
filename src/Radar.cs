using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Rage
{
    /// Radar de granadas. Mostra onde cada uma cai. Da escolhida, mostra de onde se joga e o caminho.
    /// Mini: recorte em volta da queda, para os cards. T vai de 0 a 1 uma vez, como nas cenas.
    public class Radar : FrameworkElement
    {
        public static readonly DependencyProperty TProperty = DependencyProperty.Register("T", typeof(double), typeof(Radar), new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender));
        public class Pictures { public Chart Chart; public ImageSource Top, Low; public Rect Box; } // Box: a parte desenhada da imagem
        public Pictures Map; public List<Nades.Target> Targets = new List<Nades.Target>(), Chosen = new List<Nades.Target>(); public Nades.Nade Way; public bool Mini { get; set; } public bool Under;
        public event Action<Nades.Target> Picked; public event Action<Nades.Target, Nades.Nade> Aimed; Nades.Target over; Nades.Nade overWay;
        public Radar() { ClipToBounds = true; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality); }

        static Brush B(string hex, double a = 1) { var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex)) { Opacity = a }; b.Freeze(); return b; }
        static readonly Brush S950 = B("#0E1417"), S900 = B("#151E22"), Bone = B("#E8E4DA"), C4 = B("#FF6B1A"), Ember = B("#FFB347"), Blood = B("#FF6472"), Gain = B("#4ADE80"), Cloud = B("#DDE5E7", .3), Fire = B("#FF6472", .28), Flash = B("#FFB347", .2), Blast = B("#4ADE80", .2), Dark = B("#0E1417", .35);
        static readonly Typeface Face = new Typeface(new FontFamily(new Uri("pack://application:,,,/"), "./fonts/#Archivo"), FontStyles.Normal, FontWeights.SemiBold, FontStretches.Normal);
        public static Brush Hue(string type) { return type == "smoke" ? Bone : type == "flash" ? Ember : type == "molotov" ? Blood : Gain; }
        static Pen Line(Brush b, double w) { var p = new Pen(b, w) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }; p.Freeze(); return p; }
        static readonly Dictionary<string, Geometry> Shapes = new Dictionary<string, Geometry> {
            { "smoke", Shape("M4.2,12.5 A3.2,3.2 0 0 1 3.6,6.3 A4,4 0 0 1 10.8,4.6 A3.4,3.4 0 0 1 12.6,10.9 A3,3 0 0 1 9.6,12.5 Z") }, { "flash", Shape("M8,1 L9.6,5.6 L14.2,4 L11.2,8 L14.2,12 L9.6,10.4 L8,15 L6.4,10.4 L1.8,12 L4.8,8 L1.8,4 L6.4,5.6 Z") },
            { "molotov", Shape("M8.4,0.8 C8.8,4 13,5.6 13,10.2 A5,5 0 0 1 3,10.2 C3,8 4,6.6 5,5.6 C5.2,7 5.8,7.8 6.6,7.8 C7.6,5.8 6.9,3.2 8.4,0.8 Z") }, { "he", Shape("M6.4,1.6 L9.6,1.6 L9.6,4 A5.2,5.2 0 1 1 6.4,4 Z") } };
        static Geometry Shape(string s) { var g = Geometry.Parse(s); g.Freeze(); return g; }
        /// Simbolo de um tipo, tambem usado nos filtros.
        public static void Symbol(DrawingContext d, string type, Point p, double size, Brush b) { double k = size / 16; d.PushTransform(new MatrixTransform(k, 0, 0, k, p.X - 8 * k, p.Y - 8 * k)); d.DrawGeometry(b, null, Shapes[type]); d.Pop(); }

        /// A imagem do jogo, com a area desenhada medida pela transparencia.
        public static Pictures Paint(Chart c)
        {
            if (c == null) return null; var p = new Pictures { Chart = c, Top = Picture(c.Top), Low = c.Low == null ? null : Picture(c.Low) }; int x0 = 1024, y0 = 1024, x1 = 0, y1 = 0;
            foreach (var px in new[] { c.Top, c.Low }) if (px != null) for (int y = 24; y < 1000; y += 4) for (int x = 24; x < 1000; x += 4) if (px[(y * 1024 + x) * 4 + 3] > 40) { x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y); }
            p.Box = x1 > x0 && y1 > y0 ? new Rect(x0, y0, x1 - x0, y1 - y0) : new Rect(0, 0, 1024, 1024); p.Box = Rect.Intersect(Rect.Inflate(p.Box, 14, 14), new Rect(0, 0, 1024, 1024)); return p;
        }
        static ImageSource Picture(byte[] px) { var b = BitmapSource.Create(1024, 1024, 96, 96, PixelFormats.Bgra32, null, px, 4096); b.Freeze(); return b; }

        double k; Vector move; // imagem -> tela
        Point On(double[] p) { var a = Map.Chart.At(p); return new Point(a[0] * k + move.X, a[1] * k + move.Y); }
        bool Here(double[] p) { return Map.Chart.Under(p) == Under; }
        void Fit()
        {
            double W = ActualWidth, H = ActualHeight; if (!Mini) { var b = Map.Box; k = Math.Min(W / b.Width, H / b.Height); move = new Vector((W - b.Width * k) / 2 - b.X * k, (H - b.Height * k) / 2 - b.Y * k); return; }
            // Recorte: a queda e de onde se joga cabem os dois, com folga para o texto embaixo
            var pts = Targets.Select(t => t.To).Concat(Targets.Select(t => t.Ways[0].Pos)).Select(Map.Chart.At).ToList(); double x0 = pts.Min(p => p[0]), x1 = pts.Max(p => p[0]), y0 = pts.Min(p => p[1]), y1 = pts.Max(p => p[1]);
            k = Math.Min(1.5, Math.Min((W - 50) / Math.Max(1, x1 - x0), (H - 74) / Math.Max(1, y1 - y0))); k = Math.Max(k, W / 1024); move = new Vector(W / 2 - (x0 + x1) / 2 * k, (H - 42) / 2 - (y0 + y1) / 2 * k);
        }
        protected override void OnRender(DrawingContext d)
        {
            double W = ActualWidth, H = ActualHeight, t = (double)GetValue(TProperty); if (W < 1 || H < 1) return; var round = new RectangleGeometry(new Rect(RenderSize), Mini ? 10 : 14, Mini ? 10 : 14); round.Freeze(); d.PushClip(round); d.DrawRectangle(Mini ? S900 : S950, null, new Rect(RenderSize));
            if (Map == null) { d.Pop(); return; } Fit(); bool low = Mini ? Map.Chart.Under(Targets[0].To) : Under; d.PushClip(new RectangleGeometry(new Rect(move.X + 20 * k, move.Y + 20 * k, 984 * k, 984 * k))); d.DrawImage(low ? Map.Low : Map.Top, new Rect(move.X, move.Y, 1024 * k, 1024 * k)); d.Pop(); if (Mini) d.DrawRectangle(Dark, null, new Rect(RenderSize));
            if (Mini) { foreach (var x in Targets) { Throw(d, x, x.Ways[0], t, 2); Mark(d, x, t, 9, true); } d.DrawRectangle(Shade, null, new Rect(RenderSize)); d.Pop(); return; }
            foreach (var x in Targets.Where(x => !Chosen.Contains(x) && Here(x.To))) Mark(d, x, 1, x == over ? 13 : 10, Chosen.Count == 0 || x == over);
            foreach (var x in Chosen)
            {
                if (Chosen.Count == 1) foreach (var w in x.Ways.Where(w => w != Way)) { d.DrawLine(Line(B("#E8E4DA", w == overWay ? .7 : .22), 1.4), On(w.Pos), On(x.To)); Foot(d, w, w == overWay ? Bone : B("#8FA3AB"), 6); }
                var way = Chosen.Count == 1 ? Way ?? x.Ways[0] : Mine(x); Throw(d, x, way, t, 3); Foot(d, way, C4, 9); Mark(d, x, t, 14, true);
            }
            if (over != null && (!Chosen.Contains(over) || Chosen.Count > 1)) Tip(d, On(over.To), over.Name + (over.Ways.Count > 1 && Chosen.Count <= 1 ? ", " + over.Ways.Count + " jeitos" : "")); if (overWay != null) Tip(d, On(overWay.Pos), overWay.From == "" ? overWay.How : overWay.From);
            d.Pop();
        }
        static readonly Brush Shade = Fade(); static Brush Fade() { var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) }; g.GradientStops.Add(new GradientStop(Color.FromArgb(0, 14, 20, 23), .3)); g.GradientStops.Add(new GradientStop(Color.FromArgb(245, 14, 20, 23), .95)); g.Freeze(); return g; }
        /// Num exec, cada alvo tem uma granada certa.
        public Func<Nades.Target, Nades.Nade> Mine = t => t.Ways[0];
        void Throw(DrawingContext d, Nades.Target x, Nades.Nade w, double t, double width)
        {
            Point a = On(w.Pos), b = On(x.To); var v = b - a; var c = a + v / 2 + new Vector(v.Y, -v.X) * (v.X >= 0 ? .16 : -.16); double end = Math.Min(1, t / .7); var g = new StreamGeometry(); var last = a;
            using (var o = g.Open()) { o.BeginFigure(a, false, false); for (int i = 1; i <= 24; i++) { double u = end * i / 24; last = new Point((1 - u) * (1 - u) * a.X + 2 * u * (1 - u) * c.X + u * u * b.X, (1 - u) * (1 - u) * a.Y + 2 * u * (1 - u) * c.Y + u * u * b.Y); o.LineTo(last, true, true); } }
            g.Freeze(); d.DrawGeometry(null, Line(S950, width + 2.4), g); d.DrawGeometry(null, Line(C4, width), g); if (Mini) { d.DrawEllipse(C4, Line(S950, 1.4), a, 4, 4); } if (t < .7) d.DrawEllipse(Bone, Line(S950, 1.4), last, 4, 4);
        }
        /// Pes do jogador: a ponta mostra para onde olhar.
        void Foot(DrawingContext d, Nades.Nade w, Brush b, double r)
        {
            var p = On(w.Pos); double a = w.Look[1] * Math.PI / 180; var f = new Vector(Math.Cos(a), -Math.Sin(a)); var n = new Vector(-f.Y, f.X); var g = new StreamGeometry(); using (var o = g.Open()) { o.BeginFigure(p + f * r * 1.5, true, true); o.LineTo(p - f * r * .8 + n * r, true, true); o.LineTo(p - f * r * .3, true, true); o.LineTo(p - f * r * .8 - n * r, true, true); } g.Freeze(); d.DrawGeometry(b, Line(S950, 1.8), g);
        }
        void Mark(DrawingContext d, Nades.Target x, double t, double r, bool strong)
        {
            var p = On(x.To); double grow = t < .7 ? 0 : Move.Out.Of((t - .7) / .3), area = (x.Type == "smoke" ? 144 : x.Type == "molotov" ? 130 : x.Type == "he" ? 180 : 110) / Map.Chart.Scale * k; if (Mini || Chosen.Contains(x)) d.DrawEllipse(x.Type == "smoke" ? Cloud : x.Type == "molotov" ? Fire : x.Type == "flash" ? Flash : Blast, null, p, area * grow, area * grow);
            d.PushOpacity(strong ? 1 : .62); d.DrawEllipse(S950, Line(Hue(x.Type), strong ? 2 : 1.4), p, r, r); Symbol(d, x.Type, p, r * 1.25, Hue(x.Type)); d.Pop();
        }
        void Tip(DrawingContext d, Point p, string s)
        {
            var f = new FormattedText(s, CultureInfo.InvariantCulture, FlowDirection.LeftToRight, Face, 13, Bone, 1.0); double x = Math.Max(6, Math.Min(ActualWidth - f.Width - 22, p.X - f.Width / 2 - 8)), y = p.Y - 42 < 4 ? p.Y + 18 : p.Y - 42; d.DrawRoundedRectangle(S950, Line(S900, 1), new Rect(x, y, f.Width + 16, f.Height + 8), 6, 6); d.DrawText(f, new Point(x + 8, y + 4));
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (Mini || Map == null) return; var p = e.GetPosition(this); var w = Chosen.Count != 1 ? null : Chosen[0].Ways.Where(x => x != Way).OrderBy(x => (On(x.Pos) - p).Length).FirstOrDefault(x => (On(x.Pos) - p).Length < 13); var t = w != null ? null : Targets.Where(x => Here(x.To)).OrderBy(x => (On(x.To) - p).Length).FirstOrDefault(x => (On(x.To) - p).Length < 16);
            Cursor = w != null || t != null ? Cursors.Hand : Cursors.Arrow; if (w == overWay && t == over) return; overWay = w; over = t; InvalidateVisual();
        }
        protected override void OnMouseLeave(MouseEventArgs e) { if (over == null && overWay == null) return; over = null; overWay = null; InvalidateVisual(); }
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) { if (Mini) return; if (overWay != null) { var w = overWay; overWay = null; if (Aimed != null) Aimed(Chosen[0], w); } else if (over != null) { var t = over; over = null; if (Picked != null) Picked(t); } }
        public void Play(int ms = 900) { BeginAnimation(TProperty, null); Move.Play(this, TProperty, 0, 1, ms, null); }
    }
    /// Simbolo de granada sozinho, para os filtros.
    public class NadeIcon : FrameworkElement { public string Type = "smoke"; protected override void OnRender(DrawingContext d) { Radar.Symbol(d, Type, new Point(ActualWidth / 2, ActualHeight / 2), Math.Min(ActualWidth, ActualHeight), Radar.Hue(Type)); } }
}
