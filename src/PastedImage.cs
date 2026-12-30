using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace GlassPen
{
    // Image pasted from the clipboard : drag it anywhere, resize it from the corner handle, delete it with ×.
    class PastedImage : Border
    {
        readonly OverlayWindow owner;
        readonly double aspect;
        readonly ScaleTransform pop = new ScaleTransform(1, 1);
        readonly Border closeButton, grip;
        bool dragging, resizing;
        Point dragOffset, resizeStart;
        double startLeft, startTop, startWidth;

        public PastedImage(OverlayWindow owner, BitmapSource source, double width)
        {
            this.owner = owner;
            aspect = source.PixelHeight / (double)source.PixelWidth;
            Width = width;
            Height = width * aspect;
            CornerRadius = new CornerRadius(12);
            BorderThickness = new Thickness(1);
            BorderBrush = new SolidColorBrush(Color.FromArgb(80, 255, 255, 255));
            Background = new ImageBrush(source) { Stretch = Stretch.Fill };
            RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.HighQuality);
            Effect = new DropShadowEffect { BlurRadius = 30, ShadowDepth = 8, Direction = 270, Opacity = 0.4 };
            Cursor = Cursors.SizeAll;
            RenderTransformOrigin = new Point(0.5, 0.5);
            RenderTransform = pop;

            closeButton = new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Margin = new Thickness(0, 8, 8, 0),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top,
                Background = new SolidColorBrush(Color.FromArgb(190, 20, 20, 24)), Cursor = Cursors.Hand, Opacity = 0, ToolTip = "حذف الصورة",
                Child = new Path
                {
                    Data = Geometry.Parse("M0,0 L9,9 M9,0 L0,9"), Stroke = Brushes.White, StrokeThickness = 1.8,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                    HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                },
            };
            closeButton.MouseLeftButtonDown += (s, e) => e.Handled = true;
            closeButton.MouseLeftButtonUp += (s, e) => { e.Handled = true; owner.RemoveItem(this, true); };

            grip = new Border
            {
                Width = 18, Height = 18, CornerRadius = new CornerRadius(9), Margin = new Thickness(0, 0, -6, -6),
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
                Background = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromRgb(10, 132, 255)), BorderThickness = new Thickness(3),
                Cursor = Cursors.SizeNWSE, Opacity = 0, ToolTip = "تكبير / تصغير",
                Effect = new DropShadowEffect { BlurRadius = 6, ShadowDepth = 1, Opacity = 0.4 },
            };
            grip.MouseLeftButtonDown += Grip_MouseDown;
            grip.MouseMove += Grip_MouseMove;
            grip.MouseLeftButtonUp += Grip_MouseUp;

            Grid g = new Grid();
            g.Children.Add(closeButton);
            g.Children.Add(grip);
            Child = g;

            MouseEnter += (s, e) => FadeControls(1);
            MouseLeave += (s, e) => { if (!resizing) FadeControls(0); };
            MouseLeftButtonDown += Image_MouseDown;
            MouseMove += Image_MouseMove;
            MouseLeftButtonUp += Image_MouseUp;
        }

        public void Appear()
        {
            CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            pop.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.9, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            pop.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.9, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
        }

        void FadeControls(double to)
        {
            closeButton.BeginAnimation(OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(140)));
            grip.BeginAnimation(OpacityProperty, new DoubleAnimation(to, TimeSpan.FromMilliseconds(140)));
        }

        void Image_MouseDown(object sender, MouseButtonEventArgs e)
        {
            dragging = true;
            dragOffset = e.GetPosition(this);
            startLeft = Canvas.GetLeft(this);
            startTop = Canvas.GetTop(this);
            CaptureMouse();
            e.Handled = true;
        }

        void Image_MouseMove(object sender, MouseEventArgs e)
        {
            if (!dragging)
                return;
            Point p = e.GetPosition((UIElement)Parent);
            Canvas.SetLeft(this, p.X - dragOffset.X);
            Canvas.SetTop(this, p.Y - dragOffset.Y);
        }

        void Image_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!dragging)
                return;
            dragging = false;
            ReleaseMouseCapture();
            if (Canvas.GetLeft(this) != startLeft || Canvas.GetTop(this) != startTop)
                owner.ItemMoved(this, startLeft, startTop);
            e.Handled = true;
        }

        void Grip_MouseDown(object sender, MouseButtonEventArgs e)
        {
            resizing = true;
            resizeStart = e.GetPosition((UIElement)Parent);
            startWidth = Width;
            grip.CaptureMouse();
            e.Handled = true;
        }

        void Grip_MouseMove(object sender, MouseEventArgs e)
        {
            if (!resizing)
                return;
            Point p = e.GetPosition((UIElement)Parent);
            double w = Math.Max(60, startWidth + Math.Max(p.X - resizeStart.X, (p.Y - resizeStart.Y) / aspect));
            Width = w;
            Height = w * aspect;
            e.Handled = true;
        }

        void Grip_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!resizing)
                return;
            resizing = false;
            grip.ReleaseMouseCapture();
            if (!IsMouseOver)
                FadeControls(0);
            double oldWidth = startWidth;
            if (Width != oldWidth)
                owner.ItemResized(this, oldWidth, aspect);
            e.Handled = true;
        }
    }
}
