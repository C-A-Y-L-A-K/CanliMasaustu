using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace LiveDesktop.Core
{
    /// <summary>Shared open/close effects for the panels.</summary>
    static class Animations
    {
        static TimeSpan Ms(double ms) { return TimeSpan.FromMilliseconds(ms); }

        static void Prepare(FrameworkElement e, Point origin, out ScaleTransform scale, out TranslateTransform shift, out RotateTransform rotate)
        {
            scale = new ScaleTransform(1, 1);
            shift = new TranslateTransform();
            rotate = new RotateTransform();
            var group = new TransformGroup();
            group.Children.Add(scale); group.Children.Add(rotate); group.Children.Add(shift);
            e.RenderTransformOrigin = origin;
            e.RenderTransform = group;
        }

        /// <summary>The panel grows from the given corner (e.g. where the cat is), sharpening from a blur with a slight bounce.</summary>
        public static void PopIn(FrameworkElement e, Point origin)
        {
            ScaleTransform scale; TranslateTransform shift; RotateTransform rotate;
            Prepare(e, origin, out scale, out shift, out rotate);
            var blur = new BlurEffect { Radius = 20 };
            e.Effect = blur;

            var bounce = new BackEase { Amplitude = 0.4, EasingMode = EasingMode.EaseOut };
            var smooth = new CubicEase { EasingMode = EasingMode.EaseOut };
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.25, 1, Ms(480)) { EasingFunction = bounce });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.15, 1, Ms(520)) { EasingFunction = bounce });
            shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(40, 0, Ms(480)) { EasingFunction = smooth });
            rotate.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(origin.X < 0.5 ? -6 : 6, 0, Ms(520)) { EasingFunction = bounce });
            e.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Ms(260)));
            var sharpen = new DoubleAnimation(20, 0, Ms(340)) { EasingFunction = smooth };
            sharpen.Completed += (s, a) => e.Effect = null;
            blur.BeginAnimation(BlurEffect.RadiusProperty, sharpen);
        }

        /// <summary>The panel shrinks back toward its corner and blurs away.</summary>
        public static void PopOut(FrameworkElement e, Point origin, Action done)
        {
            ScaleTransform scale; TranslateTransform shift; RotateTransform rotate;
            Prepare(e, origin, out scale, out shift, out rotate);
            var blur = new BlurEffect { Radius = 0 };
            e.Effect = blur;

            var accelerate = new CubicEase { EasingMode = EasingMode.EaseIn };
            var duration = Ms(260);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1, 0.3, duration) { EasingFunction = accelerate });
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1, 0.2, duration) { EasingFunction = accelerate });
            shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(0, 30, duration) { EasingFunction = accelerate });
            blur.BeginAnimation(BlurEffect.RadiusProperty, new DoubleAnimation(0, 16, duration));
            var fade = new DoubleAnimation(1, 0, duration);
            fade.Completed += (s, a) => { e.Effect = null; if (done != null) done(); };
            e.BeginAnimation(UIElement.OpacityProperty, fade);
        }

        /// <summary>Appears/disappears in place, starting from the current opacity.</summary>
        public static void Fade(UIElement e, bool show, double ms, Action done = null)
        {
            var a = new DoubleAnimation(show ? 1 : 0, Ms(ms));
            if (done != null) a.Completed += (s, ev) => done();
            e.BeginAnimation(UIElement.OpacityProperty, a);
        }

        /// <summary>List items float in from below, one after another.</summary>
        public static void Stagger(ItemsControl list)
        {
            list.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() =>
            {
                for (int i = 0; i < list.Items.Count; i++)
                {
                    var container = list.ItemContainerGenerator.ContainerFromIndex(i) as FrameworkElement;
                    if (container == null) continue;
                    var shift = new TranslateTransform();
                    container.RenderTransform = shift;
                    var delay = Ms(120 + Math.Min(i, 20) * 35);
                    container.Opacity = 0;
                    container.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, Ms(260)) { BeginTime = delay });
                    shift.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(18, 0, Ms(380))
                    { BeginTime = delay, EasingFunction = new BackEase { Amplitude = 0.5, EasingMode = EasingMode.EaseOut } });
                }
            }));
        }

        /// <summary>Wrong password: shake left and right.</summary>
        public static void Shake(FrameworkElement e)
        {
            var shift = new TranslateTransform();
            e.RenderTransform = shift;
            var a = new DoubleAnimationUsingKeyFrames { Duration = Ms(420) };
            double[] d = { 0, -14, 12, -9, 7, -4, 2, 0 };
            for (int i = 0; i < d.Length; i++)
                a.KeyFrames.Add(new EasingDoubleKeyFrame(d[i], KeyTime.FromTimeSpan(Ms(i * 60))));
            shift.BeginAnimation(TranslateTransform.XProperty, a);
        }

        /// <summary>
        /// Places the panel next to the area WITHOUT covering it (so the same spot can be clicked again to close).
        /// Preference: above → below → right → left. Returns the animation origin (the edge closest to the area).
        /// </summary>
        public static Point PlaceNear(Window w, Rect area)
        {
            var e = SystemParameters.WorkArea;
            const double gap = 8;
            bool onRight = area.Left + area.Width / 2 > e.Left + e.Width / 2;
            double x = Math.Max(e.Left, Math.Min(onRight ? area.Right - w.Width : area.Left, e.Right - w.Width));
            double y = Math.Max(e.Top, Math.Min(area.Top + area.Height / 2 - w.Height / 2, e.Bottom - w.Height));

            if (area.Top - w.Height - gap >= e.Top)              { w.Left = x; w.Top = area.Top - w.Height - gap; }
            else if (area.Bottom + w.Height + gap <= e.Bottom)   { w.Left = x; w.Top = area.Bottom + gap; }
            else if (area.Right + w.Width + gap <= e.Right)      { w.Left = area.Right + gap; w.Top = y; }
            else                                                 { w.Left = Math.Max(e.Left, area.Left - w.Width - gap); w.Top = y; }

            // Start the animation from where the object is
            double mx = (area.Left + area.Width / 2 - w.Left) / w.Width;
            double my = (area.Top + area.Height / 2 - w.Top) / w.Height;
            return new Point(Math.Max(0, Math.Min(1, mx)), Math.Max(0, Math.Min(1, my)));
        }
    }
}
