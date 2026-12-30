using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Rage
{
    /// Curva de Bezier igual a do CSS: (0,0) e (1,1) fixos, dois pontos no meio.
    public class Curve : EasingFunctionBase
    {
        public double X1, Y1, X2, Y2;
        public Curve() { EasingMode = EasingMode.EaseIn; }
        public Curve(double x1, double y1, double x2, double y2) : this() { X1 = x1; Y1 = y1; X2 = x2; Y2 = y2; }
        static double At(double a, double b, double t) { double u = 1 - t; return 3 * u * u * t * a + 3 * u * t * t * b + t * t * t; }
        public double Of(double x)
        {
            if (x <= 0) return 0; if (x >= 1) return 1;
            double lo = 0, hi = 1, t = x; for (int i = 0; i < 24; i++) { if (At(X1, X2, t) < x) lo = t; else hi = t; t = (lo + hi) / 2; }
            return At(Y1, Y2, t);
        }
        protected override double EaseInCore(double x) { return Of(x); }
        protected override Freezable CreateInstanceCore() { return new Curve(X1, Y1, X2, Y2); }
    }

    /// Todo o movimento do app passa por aqui. O valor final ja esta no elemento antes da animacao: se ela nao rodar, nada muda.
    /// Nao existe animacao que se repete. Com o jogo aberto ou a janela minimizada, nada anima.
    public static class Move
    {
        public static readonly Curve Out = new Curve(.23, 1, .32, 1), InOut = new Curve(.77, 0, .175, 1), Panel = new Curve(.32, .72, 0, 1);
        public const int Fast = 140, Base = 220, Slow = 320, Count_ = 700;
        public static bool Quiet, Off; // Off = imagem parada, so o estado final
        public static double? Still; // segundos: congela tudo nesse instante, para revisar em imagem
        public static bool On { get { return Still != null || !Off && !Quiet && SystemParameters.ClientAreaAnimation; } }

        /// De from ate to. Durante a espera (delay) fica em from. No fim, o elemento volta a valer o que ja tinha.
        public static void Play(IAnimatable e, DependencyProperty p, double from, double to, int ms, IEasingFunction ease, int delay = 0, Action done = null)
        {
            if (!On) { if (done != null) done(); return; }
            var a = new DoubleAnimationUsingKeyFrames { FillBehavior = FillBehavior.Stop, Duration = TimeSpan.FromMilliseconds(delay + ms) };
            a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.Zero)));
            if (delay > 0) a.KeyFrames.Add(new DiscreteDoubleKeyFrame(from, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay))));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(to, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(delay + ms)), ease));
            if (Still != null)
            {
                if (Still.Value * 1000 >= delay + ms) { if (done != null) done(); return; }
                var c = a.CreateClock(); e.ApplyAnimationClock(p, c); c.Controller.Pause(); c.Controller.SeekAlignedToLastTick(TimeSpan.FromSeconds(Still.Value), TimeSeekOrigin.BeginTime); return;
            }
            if (done != null) a.Completed += delegate { done(); };
            e.BeginAnimation(p, a);
        }
        /// Entrada: vem de (dx, dy) e aparece.
        public static void Enter(FrameworkElement e, double dx, double dy, int ms = Base, int delay = 0)
        {
            if (!On || e == null) return;
            var t = new TranslateTransform(); e.RenderTransform = t;
            if (dx != 0) Play(t, TranslateTransform.XProperty, dx, 0, ms, Out, delay);
            if (dy != 0) Play(t, TranslateTransform.YProperty, dy, 0, ms, Out, delay);
            Play(e, UIElement.OpacityProperty, 0, e.Opacity, ms, Out, delay);
        }
        /// Confirma uma mudanca de estado no lugar.
        public static void Pop(FrameworkElement e, double from = 1.35, int ms = Slow, int delay = 0)
        {
            if (!On || e == null) return;
            var s = new ScaleTransform(1, 1); e.RenderTransformOrigin = new Point(.5, .5); e.RenderTransform = s;
            Play(s, ScaleTransform.ScaleXProperty, from, 1, ms, Out, delay); Play(s, ScaleTransform.ScaleYProperty, from, 1, ms, Out, delay);
        }
        /// Botao: afunda no clique e volta ao soltar.
        public static void Press(FrameworkElement e, bool down)
        {
            if (!On) return; var s = e.RenderTransform as ScaleTransform;
            if (s == null || s.IsFrozen) { s = new ScaleTransform(1, 1); e.RenderTransformOrigin = new Point(.5, .5); e.RenderTransform = s; }
            double now = s.ScaleX, to = down ? .97 : 1; s.ScaleX = s.ScaleY = to;
            Play(s, ScaleTransform.ScaleXProperty, now, to, Fast, Out); Play(s, ScaleTransform.ScaleYProperty, now, to, Fast, Out);
        }

        // ---------------------------------------------------------------- Numero que conta
        static readonly CultureInfo Br = new CultureInfo("pt-BR");
        static readonly DependencyProperty Number = DependencyProperty.RegisterAttached("Number", typeof(double), typeof(Move), new PropertyMetadata(0d, (d, a) => ((TextBlock)d).Text = Format((double)a.NewValue)));
        public static string Format(double v) { return Math.Round(v).ToString("N0", Br); }
        public static void Count(TextBlock t, double from, double to, int delay = 0)
        {
            t.Text = Format(to); if (!On) return;
            Play(t, Number, from, to, Count_, Out, delay, () => t.Text = Format(to));
        }
    }
}
