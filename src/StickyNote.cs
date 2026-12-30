using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace GlassPen
{
    // Apple-Notes-like card : pastel paper, soft shadow, drag handle on top, text typed in place.
    class StickyNote : Border
    {
        public static readonly Color[] Palette =
        {
            Color.FromRgb(255, 231, 128),   // yellow
            Color.FromRgb(255, 184, 199),   // pink
            Color.FromRgb(172, 232, 196),   // mint
            Color.FromRgb(166, 212, 255),   // blue
            Color.FromRgb(214, 196, 255),   // lavender
        };

        public readonly TextBox Text;
        readonly OverlayWindow owner;
        readonly Border header;
        readonly StackPanel headerButtons;
        readonly ScaleTransform pop = new ScaleTransform(1, 1);
        int colorIndex;
        bool dragging;
        Point dragOffset;
        double dragStartLeft, dragStartTop;

        public StickyNote(OverlayWindow owner, int colorIndex)
        {
            this.owner = owner;
            this.colorIndex = colorIndex;
            Width = 250;
            MinHeight = 150;
            CornerRadius = new CornerRadius(16);
            BorderThickness = new Thickness(1);
            RenderTransformOrigin = new Point(0.5, 0.5);
            RenderTransform = pop;
            Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 8, Direction = 270, Opacity = 0.32, Color = Colors.Black };

            Grid grid = new Grid();
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(30) });
            grid.RowDefinitions.Add(new RowDefinition());

            header = new Border { Background = Brushes.Transparent, Cursor = Cursors.SizeAll, CornerRadius = new CornerRadius(16, 16, 0, 0) };
            Grid headerGrid = new Grid();
            headerGrid.Children.Add(new Border
            {
                Width = 36, Height = 5, CornerRadius = new CornerRadius(2.5),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Background = new SolidColorBrush(Color.FromArgb(55, 0, 0, 0)),
            });
            headerButtons = new StackPanel
            {
                Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0), Opacity = 0,
            };
            headerButtons.Children.Add(SmallButton(new Ellipse { Width = 10, Height = 10, Fill = new LinearGradientBrush(Color.FromRgb(255, 200, 87), Color.FromRgb(160, 120, 255), 45) },
                                                   "تغيير اللون", NextColor));
            headerButtons.Children.Add(SmallButton(new Path
            {
                Data = Geometry.Parse("M0,0 L8,8 M8,0 L0,8"), Stroke = new SolidColorBrush(Color.FromRgb(40, 40, 44)),
                StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            }, "حذف", () => owner.RemoveItem(this, true)));
            headerGrid.Children.Add(headerButtons);
            header.Child = headerGrid;
            header.MouseLeftButtonDown += Header_MouseDown;
            header.MouseMove += Header_MouseMove;
            header.MouseLeftButtonUp += Header_MouseUp;

            Text = new TextBox
            {
                Background = Brushes.Transparent, BorderThickness = new Thickness(0), TextWrapping = TextWrapping.Wrap,
                AcceptsReturn = true, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"), FontSize = 17,
                Foreground = new SolidColorBrush(Color.FromRgb(28, 28, 30)), CaretBrush = new SolidColorBrush(Color.FromRgb(10, 132, 255)),
                Padding = new Thickness(12, 0, 12, 14), FocusVisualStyle = null, MinHeight = 100,
            };
            Text.TextChanged += (s, e) => Text.FlowDirection = HasRtl(Text.Text) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            Text.LostKeyboardFocus += (s, e) => owner.NoteLostFocus(this);
            Grid.SetRow(Text, 1);

            grid.Children.Add(header);
            grid.Children.Add(Text);
            Child = grid;

            MouseEnter += (s, e) => headerButtons.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(120)));
            MouseLeave += (s, e) => headerButtons.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(200)));
            ApplyColor();
        }

        public static bool HasRtl(string s)
        {
            foreach (char c in s)
                if ((c >= '֐' && c <= 'ࣿ') || (c >= 'יִ' && c <= '﷿') || (c >= 'ﹰ' && c <= '﻿'))
                    return true;
            return false;
        }

        public void Appear()
        {
            CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            pop.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(0.85, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            pop.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(0.85, 1, TimeSpan.FromMilliseconds(180)) { EasingFunction = ease });
            BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(140)));
        }

        public void FocusText()
        {
            Dispatcher.BeginInvoke(new Action(() => { Text.Focus(); Keyboard.Focus(Text); }), System.Windows.Threading.DispatcherPriority.Input);
        }

        void NextColor()
        {
            colorIndex = (colorIndex + 1) % Palette.Length;
            ApplyColor();
        }

        void ApplyColor()
        {
            Color c = Palette[colorIndex];
            Color top = Color.FromRgb((byte)Math.Min(255, c.R + 14), (byte)Math.Min(255, c.G + 14), (byte)Math.Min(255, c.B + 14));
            Background = new LinearGradientBrush(top, c, 90);
            BorderBrush = new SolidColorBrush(Color.FromArgb(40, 0, 0, 0));
        }

        Border SmallButton(UIElement content, string tip, Action click)
        {
            Border b = new Border
            {
                Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Margin = new Thickness(3, 0, 0, 0),
                Background = new SolidColorBrush(Color.FromArgb(28, 0, 0, 0)), Cursor = Cursors.Hand, ToolTip = tip,
                Child = content,
            };
            FrameworkElement fe = content as FrameworkElement;
            if (fe != null)
            {
                fe.HorizontalAlignment = HorizontalAlignment.Center;
                fe.VerticalAlignment = VerticalAlignment.Center;
            }
            b.MouseEnter += (s, e) => b.Background = new SolidColorBrush(Color.FromArgb(56, 0, 0, 0));
            b.MouseLeave += (s, e) => b.Background = new SolidColorBrush(Color.FromArgb(28, 0, 0, 0));
            b.MouseLeftButtonDown += (s, e) => e.Handled = true;
            b.MouseLeftButtonUp += (s, e) => { e.Handled = true; click(); };
            return b;
        }

        void Header_MouseDown(object sender, MouseButtonEventArgs e)
        {
            dragging = true;
            dragOffset = e.GetPosition(this);
            dragStartLeft = Canvas.GetLeft(this);
            dragStartTop = Canvas.GetTop(this);
            header.CaptureMouse();
            e.Handled = true;
        }

        void Header_MouseMove(object sender, MouseEventArgs e)
        {
            if (!dragging)
                return;
            Point p = e.GetPosition((UIElement)Parent);
            Canvas.SetLeft(this, p.X - dragOffset.X);
            Canvas.SetTop(this, p.Y - dragOffset.Y);
        }

        void Header_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!dragging)
                return;
            dragging = false;
            header.ReleaseMouseCapture();
            if (Canvas.GetLeft(this) != dragStartLeft || Canvas.GetTop(this) != dragStartTop)
                owner.ItemMoved(this, dragStartLeft, dragStartTop);
            e.Handled = true;
        }
    }
}
