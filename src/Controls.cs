using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Rage
{
    /// Desenhos usados em mais de um lugar.
    static class Shape_
    {
        /// Retangulo com dois cantos cortados (em cima a esquerda, embaixo a direita), como o M do MIXRAGE.
        public static StreamGeometry Cut(Rect r, double c)
        {
            c = Math.Max(0, Math.Min(c, Math.Min(r.Width, r.Height) / 2)); var g = new StreamGeometry();
            using (var x = g.Open())
            {
                x.BeginFigure(new Point(r.Left + c, r.Top), true, true);
                x.PolyLineTo(new[] { new Point(r.Right, r.Top), new Point(r.Right, r.Bottom - c), new Point(r.Right - c, r.Bottom), new Point(r.Left, r.Bottom), new Point(r.Left, r.Top + c) }, true, false);
            }
            g.Freeze(); return g;
        }
        public static StreamGeometry Poly(params double[] v)
        {
            var g = new StreamGeometry();
            using (var x = g.Open()) { x.BeginFigure(new Point(v[0], v[1]), true, true); for (int i = 2; i < v.Length; i += 2) x.LineTo(new Point(v[i], v[i + 1]), true, false); }
            g.Freeze(); return g;
        }
    }

    /// Fundo do botao principal.
    public class Cut : Decorator
    {
        public static readonly DependencyProperty FillProperty = DependencyProperty.Register("Fill", typeof(Brush), typeof(Cut), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush Fill { get { return (Brush)GetValue(FillProperty); } set { SetValue(FillProperty, value); } }
        public double Corner { get; set; }
        protected override void OnRender(DrawingContext d) { d.DrawGeometry(Fill, null, Shape_.Cut(new Rect(RenderSize), Corner)); }
    }

    /// Grupo de opcoes. O marcador desliza ate a escolhida.
    public class Seg : Panel
    {
        static DependencyProperty P(string n) { return DependencyProperty.Register(n, typeof(double), typeof(Seg), new FrameworkPropertyMetadata(0d, FrameworkPropertyMetadataOptions.AffectsRender)); }
        static readonly DependencyProperty XProperty = P("ThumbX"), WProperty = P("ThumbW");
        public Brush Thumb { get; set; } public Brush Mark { get; set; }
        public double Radius { get; set; } public double Inset { get; set; }
        double x = -1, w;
        public Seg() { AddHandler(ToggleButton.CheckedEvent, new RoutedEventHandler((s, e) => { if (IsArrangeValid) Place(true); })); }
        protected override Size MeasureOverride(Size a)
        {
            double W = 0, H = 0; foreach (UIElement c in InternalChildren) { c.Measure(new Size(double.PositiveInfinity, a.Height)); W += c.DesiredSize.Width; H = Math.Max(H, c.DesiredSize.Height); }
            return new Size(W + Inset * 2, H + Inset * 2);
        }
        protected override Size ArrangeOverride(Size f)
        {
            double at = Inset; foreach (UIElement c in InternalChildren) { c.Arrange(new Rect(at, Inset, c.DesiredSize.Width, Math.Max(0, f.Height - Inset * 2))); at += c.DesiredSize.Width; }
            Place(false); return f;
        }
        void Place(bool move)
        {
            var c = InternalChildren.OfType<RadioButton>().FirstOrDefault(r => r.IsChecked == true); if (c == null) { w = 0; x = -1; SetValue(WProperty, 0d); return; }
            var s = LayoutInformation.GetLayoutSlot(c); if (s.X == x && s.Width == w) return;
            double fromX = (double)GetValue(XProperty), fromW = (double)GetValue(WProperty); bool first = x < 0; x = s.X; w = s.Width;
            BeginAnimation(XProperty, null); BeginAnimation(WProperty, null); SetValue(XProperty, x); SetValue(WProperty, w);
            if (!move || first || !IsVisible) return;
            Move.Play(this, XProperty, fromX, x, Move.Base, Move.Out); Move.Play(this, WProperty, fromW, w, Move.Base, Move.Out);
        }
        protected override void OnRender(DrawingContext d)
        {
            d.DrawRoundedRectangle(Background ?? Brushes.Transparent, null, new Rect(RenderSize), Radius, Radius);
            double tx = (double)GetValue(XProperty), tw = (double)GetValue(WProperty); if (tw <= 0) return; double r = Math.Max(0, Radius - Inset);
            d.DrawRoundedRectangle(Thumb, null, new Rect(tx, Inset, tw, Math.Max(0, ActualHeight - Inset * 2)), r, r);
            if (Mark != null) d.DrawRectangle(Mark, null, new Rect(tx + 14, ActualHeight - Inset - 2, Math.Max(0, tw - 28), 2));
        }
    }

    /// Fundo do placar: dois lados cortados na diagonal. O lado que venceu acende. Side: -1 esquerda, 0 ninguem, 1 direita.
    public class Duel : Decorator
    {
        static readonly DependencyProperty SweepProperty = DependencyProperty.Register("Sweep", typeof(double), typeof(Duel), new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender, (o, e) => { var d = (Duel)o; if ((double)e.NewValue > .4 && (double)e.OldValue <= .4) d.Ink(); }));
        public Brush Base { get; set; } public Brush Right { get; set; } public Brush Left { get; set; } public double Split { get; set; } public double Radius { get; set; }
        int side; Action ink;
        void Ink() { var a = ink; ink = null; if (a != null) a(); }
        /// Acende varrendo da borda ate a diagonal. paint troca a cor dos textos, e so roda quando a luz ja passou por eles.
        public void Light(int s, Action paint)
        {
            if (s == side) { if (ink == null) paint(); else ink = paint; return; }
            side = s; InvalidateVisual(); if (s == 0 || !IsVisible || !Move.On) { ink = null; BeginAnimation(SweepProperty, null); paint(); return; }
            ink = paint; Move.Play(this, SweepProperty, 0, 1, 420, Move.InOut, 0, Ink); if (Move.Still > .2) Ink();
        }
        protected override void OnRender(DrawingContext d)
        {
            double W = ActualWidth, H = ActualHeight, k = H * .2, m = W * Split, t = (double)GetValue(SweepProperty);
            var clip = new RectangleGeometry(new Rect(RenderSize), Radius, Radius); clip.Freeze(); d.PushClip(clip);
            d.DrawRectangle(Base, null, new Rect(RenderSize));
            if (side > 0) { double e = W + k - (W + k - m) * t; d.DrawGeometry(Right, null, Shape_.Poly(e + k, 0, W + k * 2, 0, W + k * 2, H, e - k, H)); }
            else if (side < 0) { double e = -k + (m + k) * t; d.DrawGeometry(Left, null, Shape_.Poly(-k * 2, 0, e + k, 0, e - k, H, -k * 2, H)); }
            else { var p = new Pen(Right, 2); p.Freeze(); d.PushOpacity(.35); d.DrawLine(p, new Point(m + k, 0), new Point(m - k, H)); d.Pop(); }
            d.Pop();
        }
    }

    /// Diferenca em % a partir do zero. A faixa cinza e a variacao normal: dentro dela, nada mudou.
    public class Gauge : FrameworkElement
    {
        static readonly DependencyProperty SweepProperty = DependencyProperty.Register("Sweep", typeof(double), typeof(Gauge), new FrameworkPropertyMetadata(1d, FrameworkPropertyMetadataOptions.AffectsRender));
        public double Value, Margin_, Max; public Brush Fill, Band, Zero;
        public void Grow(int delay) { Move.Play(this, SweepProperty, 0, 1, 420, Move.Out, delay); }
        protected override void OnRender(DrawingContext d)
        {
            double W = ActualWidth, H = ActualHeight, mid = Math.Round(W / 2), k = (W / 2 - 2) / Max, v = Value * (double)GetValue(SweepProperty);
            d.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
            d.DrawRectangle(Band, null, new Rect(mid - Margin_ * k, 0, Margin_ * k * 2, H));
            double len = Math.Abs(v) * k; const double h = 10; double y = Math.Round((H - h) / 2);
            if (len > .5) // ponta redonda so no fim da barra
            {
                double r = Math.Min(4, len); var g = new StreamGeometry(); int s = v > 0 ? 1 : -1; double e = mid + s * len; var dir = s > 0 ? SweepDirection.Clockwise : SweepDirection.Counterclockwise;
                using (var x = g.Open()) { x.BeginFigure(new Point(mid, y), true, true); x.LineTo(new Point(e - s * r, y), false, false); x.ArcTo(new Point(e, y + r), new Size(r, r), 0, false, dir, false, false); x.LineTo(new Point(e, y + h - r), false, false); x.ArcTo(new Point(e - s * r, y + h), new Size(r, r), 0, false, dir, false, false); x.LineTo(new Point(mid, y + h), false, false); }
                g.Freeze(); d.DrawGeometry(Fill, null, g);
            }
            d.DrawRectangle(Zero, null, new Rect(mid, 0, 1, H));
        }
    }

    /// Linha de textos que ocupa a largura toda e quebra quando falta espaco: colunas de mesma largura.
    public class Columns : Panel
    {
        public double Gap { get; set; } public double MinColumn { get; set; }
        int Count(double w) { return double.IsInfinity(w) ? InternalChildren.Count : Math.Max(1, Math.Min(InternalChildren.Count, (int)((w + Gap) / (MinColumn + Gap)))); }
        protected override Size MeasureOverride(Size a)
        {
            int n = Count(a.Width); double cw = Math.Max(0, (a.Width - Gap * (n - 1)) / n), H = 0, row = 0; int i = 0;
            foreach (UIElement c in InternalChildren) { c.Measure(new Size(cw, double.PositiveInfinity)); row = Math.Max(row, c.DesiredSize.Height); if (++i % n == 0 || i == InternalChildren.Count) { H += row + (i < InternalChildren.Count ? Gap : 0); row = 0; } }
            return new Size(a.Width, H);
        }
        protected override Size ArrangeOverride(Size f)
        {
            int n = Count(f.Width); double cw = Math.Max(0, (f.Width - Gap * (n - 1)) / n), y = 0; var l = InternalChildren.Cast<UIElement>().ToList();
            for (int i = 0; i < l.Count; i += n) { var r = l.Skip(i).Take(n).ToList(); double h = r.Max(c => c.DesiredSize.Height); for (int j = 0; j < r.Count; j++) r[j].Arrange(new Rect(j * (cw + Gap), y, cw, h)); y += h + Gap; }
            return f;
        }
    }
}
