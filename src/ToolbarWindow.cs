using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace GlassPen
{
    // Apple-style frosted glass capsule at the top center of the screen.
    // The frost is a live, blurred copy of what is behind the toolbar : the toolbar excludes itself from
    // screen capture (WDA_EXCLUDEFROMCAPTURE), which also keeps it out of Discord streams and snapshots.
    class ToolbarWindow : Window
    {
        public static readonly Color[] Colors =
        {
            Color.FromRgb(255, 69, 58),     // red
            Color.FromRgb(255, 214, 10),    // yellow
            Color.FromRgb(48, 209, 88),     // green
            Color.FromRgb(10, 132, 255),    // blue
            Color.FromRgb(191, 90, 242),    // purple
            Color.FromRgb(255, 255, 255),   // white
            Color.FromRgb(0, 0, 0),         // black
        };
        public static readonly double[] Thicknesses = { 3, 5, 9 };

        const double Radius = 28, BarHeight = 56, Pad = 24, FrostMargin = 16;
        static readonly Brush Fg = Frozen(new SolidColorBrush(Color.FromRgb(245, 245, 247)));
        static readonly Brush HoverBg = Frozen(new SolidColorBrush(Color.FromArgb(30, 255, 255, 255)));
        static readonly Brush SelectedBg = Frozen(new SolidColorBrush(Color.FromArgb(62, 255, 255, 255)));

        readonly OverlayWindow overlay;
        readonly Border shell;
        readonly Grid glass;
        readonly Image frost;
        readonly StackPanel bar;
        readonly TranslateTransform slide = new TranslateTransform();
        readonly DispatcherTimer frostTimer;
        readonly Dictionary<Tool, Border> toolButtons = new Dictionary<Tool, Border>();
        readonly List<Border> colorButtons = new List<Border>();
        readonly List<Border> thicknessButtons = new List<Border>();
        readonly Border followButton;
        readonly Border fillButton;
        readonly Border tint;
        static readonly Brush GlassTint = Frozen(new SolidColorBrush(Color.FromArgb(140, 22, 22, 26)));
        static readonly Brush SafeTint = Frozen(new SolidColorBrush(Color.FromArgb(230, 26, 26, 30)));
        bool safeMode;      // over a game : no screen reading at all, plain tinted glass
        System.Drawing.Bitmap capture, small;
        IntPtr hwnd;
        bool hiding;

        public IntPtr Handle { get { return hwnd; } }

        public ToolbarWindow(OverlayWindow overlay)
        {
            this.overlay = overlay;
            Title = "GlassPen toolbar";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            Topmost = true;
            ShowInTaskbar = false;
            ShowActivated = false;
            ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight;
            FlowDirection = FlowDirection.LeftToRight;

            bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
            AddTool(Tool.Pen, Icons.Pen, false, "قلم  (P)");
            AddTool(Tool.Highlighter, Icons.Highlighter, false, "هايلايتر  (H)");
            AddTool(Tool.Eraser, Icons.Eraser, false, "ممحاة  (E)");
            AddSeparator();
            AddTool(Tool.Line, "M5,19 L19,5", true, "خط  (L)");
            AddTool(Tool.Arrow, Icons.Arrow, false, "سهم  (A)");
            AddTool(Tool.Rect, Icons.Rect, false, "مستطيل  (R)");
            AddTool(Tool.Ellipse, Icons.Ellipse, false, "دائرة  (O)");
            AddTool(Tool.Triangle, "M12,4.6 L20.4,19 L3.6,19 Z", true, "مثلث  (T)");
            fillButton = MakeButton(Glyph("M7,4 H17 A3,3 0 0 1 20,7 V17 A3,3 0 0 1 17,20 H7 A3,3 0 0 1 4,17 V7 A3,3 0 0 1 7,4 Z", false),
                                    "شكل مليان  (F) — مستطيل أو دائرة بلون كامل، ارسم فوقه وانقله من مقبضه العلوي", () => overlay.ToggleFill());
            bar.Children.Add(fillButton);
            AddSeparator();
            AddTool(Tool.Note, Icons.Note, false, "ملاحظة لاصقة  (N) — انقر في أي مكان واكتب");
            bar.Children.Add(MakeButton(Glyph(Icons.Paste, false), "لصق صورة منسوخة  (Ctrl+V) — اسحبها أينما تريد", () => overlay.PasteImage()));
            AddSeparator();
            for (int i = 0; i < Colors.Length; i++)
                AddColor(Colors[i], i);
            AddSeparator();
            for (int i = 0; i < Thicknesses.Length; i++)
                AddThickness(Thicknesses[i], new[] { 4.0, 7.0, 11.0 }[i]);
            AddSeparator();
            bar.Children.Add(MakeButton(Glyph(Icons.Undo, false), "تراجع  (Ctrl+Z)", () => overlay.Undo()));
            bar.Children.Add(MakeButton(Glyph(Icons.Clear, false), "مسح الكل  (Delete)", () => overlay.ClearAll()));
            bar.Children.Add(MakeButton(Glyph(Icons.Camera, false), "لقطة شاشة — تُحفظ وتُنسخ  (Ctrl+S)", () => overlay.Snapshot()));
            AddSeparator();
            followButton = MakeButton(Glyph(Icons.FollowScroll, false), "الرسم يتبع التمرير — التحديد يبقى على نفس الكلام (تشغيل/إيقاف)", () => overlay.ToggleFollowScroll());
            bar.Children.Add(followButton);
            bar.Children.Add(MakeButton(Glyph(Icons.Pointer, false), "رجوع للعبة — الرسم يبقى ظاهراً  (Esc)", () => overlay.EnterPassThrough()));
            bar.Children.Add(MakeButton(Glyph(Icons.Close, false), "إغلاق ومسح الرسم", () => overlay.CloseAll()));

            // the frost lives in a Canvas so that its bitmap size never feeds back into the toolbar layout
            frost = new Image { Stretch = Stretch.Fill, Effect = new BlurEffect { Radius = 14, KernelType = KernelType.Gaussian } };
            RenderOptions.SetBitmapScalingMode(frost, BitmapScalingMode.HighQuality);
            Canvas.SetLeft(frost, -FrostMargin);
            Canvas.SetTop(frost, -FrostMargin);
            Canvas frostHost = new Canvas();
            frostHost.Children.Add(frost);
            tint = new Border { Background = GlassTint };
            Border sheen = new Border
            {
                Background = new LinearGradientBrush(new GradientStopCollection
                {
                    new GradientStop(Color.FromArgb(46, 255, 255, 255), 0),
                    new GradientStop(Color.FromArgb(0, 255, 255, 255), 0.55),
                }, 90),
            };
            glass = new Grid { Height = BarHeight };
            glass.Children.Add(frostHost);
            glass.Children.Add(tint);
            glass.Children.Add(sheen);
            glass.Children.Add(bar);
            glass.SizeChanged += (s, e) =>
            {
                glass.Clip = new RectangleGeometry(new Rect(e.NewSize), Radius, Radius);
                frost.Width = e.NewSize.Width + 2 * FrostMargin;
                frost.Height = e.NewSize.Height + 2 * FrostMargin;
            };

            Border rim = new Border
            {
                CornerRadius = new CornerRadius(Radius), BorderThickness = new Thickness(1), IsHitTestVisible = false,
                BorderBrush = new LinearGradientBrush(Color.FromArgb(120, 255, 255, 255), Color.FromArgb(28, 255, 255, 255), 90),
            };
            Grid body = new Grid();
            body.Children.Add(glass);
            body.Children.Add(rim);

            shell = new Border
            {
                Child = body, Margin = new Thickness(Pad), Opacity = 0, RenderTransform = slide,
                Effect = new DropShadowEffect { BlurRadius = 34, ShadowDepth = 10, Direction = 270, Opacity = 0.38 },
            };
            Content = shell;

            SourceInitialized += (s, e) =>
            {
                hwnd = new WindowInteropHelper(this).Handle;
                Native.SetExStyle(hwnd, Native.WS_EX_NOACTIVATE | Native.WS_EX_TOOLWINDOW, true);
                Native.SetWindowDisplayAffinity(hwnd, Native.WDA_EXCLUDEFROMCAPTURE);
            };
            frostTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(66) };
            frostTimer.Tick += (s, e) => UpdateFrost();
        }

        static Brush Frozen(Brush b)
        {
            b.Freeze();
            return b;
        }

        // ------------------------------------------------------------------ show / hide
        public void Prewarm()
        {
            Show();
            UpdateLayout();
            Hide();
        }

        public void ShowOn(OverlayWindow o)
        {
            hiding = false;
            if (Owner != o)
                Owner = o;                  // an owned window always stays above its owner
            if (!IsVisible)
                Show();
            UpdateLayout();
            Left = o.Left + (o.Width - ActualWidth) / 2;
            Top = o.Top + 12 - Pad;
            Refresh();
            safeMode = o.UnderlyingIsFullscreen();
            tint.Background = safeMode ? SafeTint : GlassTint;
            if (safeMode)
            {
                frostTimer.Stop();
                frost.Source = null;
            }
            else
            {
                UpdateFrost();
                frostTimer.Start();
            }
            CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseOut };
            slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-22, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
            shell.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(200)));
            if (Environment.GetEnvironmentVariable("GLASSPEN_DEBUG") == "1")
                SaveDebugImage();
        }

        // The toolbar is invisible to screen capture, so for checking its look it can be rendered to a file.
        void SaveDebugImage()
        {
            DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(700) };
            t.Tick += (s, e) =>
            {
                t.Stop();
                RenderTargetBitmap rtb = new RenderTargetBitmap((int)ActualWidth, (int)ActualHeight, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(shell);
                PngBitmapEncoder enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using (System.IO.FileStream f = System.IO.File.Create(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "toolbar-debug.png")))
                    enc.Save(f);
            };
            t.Start();
        }

        public void HideAnimated()
        {
            if (!IsVisible || hiding)
                return;
            hiding = true;
            frostTimer.Stop();
            CubicEase ease = new CubicEase { EasingMode = EasingMode.EaseIn };
            slide.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(-16, TimeSpan.FromMilliseconds(150)) { EasingFunction = ease });
            DoubleAnimation fade = new DoubleAnimation(0, TimeSpan.FromMilliseconds(150));
            fade.Completed += (s, e) => { if (hiding) { Hide(); hiding = false; } };
            shell.BeginAnimation(OpacityProperty, fade);
        }

        // ------------------------------------------------------------------ frosted backdrop
        void UpdateFrost()
        {
            if (!IsVisible || glass.ActualWidth < 1 || safeMode)
                return;
            try
            {
                Point tl = glass.PointToScreen(new Point(-FrostMargin, -FrostMargin));
                Point br = glass.PointToScreen(new Point(glass.ActualWidth + FrostMargin, glass.ActualHeight + FrostMargin));
                int w = (int)(br.X - tl.X), h = (int)(br.Y - tl.Y);
                if (w <= 0 || h <= 0)
                    return;
                if (capture == null || capture.Width != w || capture.Height != h)
                {
                    if (capture != null) capture.Dispose();
                    if (small != null) small.Dispose();
                    capture = new System.Drawing.Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                    small = new System.Drawing.Bitmap(Math.Max(1, w / 4), Math.Max(1, h / 4), System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                }
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(capture))
                    g.CopyFromScreen((int)tl.X, (int)tl.Y, 0, 0, new System.Drawing.Size(w, h));
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(small))
                {
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                    g.DrawImage(capture, 0, 0, small.Width, small.Height);
                }
                System.Drawing.Imaging.BitmapData data = small.LockBits(new System.Drawing.Rectangle(0, 0, small.Width, small.Height),
                                                                        System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                try
                {
                    BitmapSource src = BitmapSource.Create(small.Width, small.Height, 96, 96, PixelFormats.Bgr32, null, data.Scan0, data.Stride * small.Height, data.Stride);
                    src.Freeze();
                    frost.Source = src;
                }
                finally { small.UnlockBits(data); }
            }
            catch { }
        }

        // ------------------------------------------------------------------ buttons
        public void Refresh()
        {
            foreach (KeyValuePair<Tool, Border> kv in toolButtons)
                SetSelected(kv.Value, kv.Key == overlay.Tool);
            for (int i = 0; i < colorButtons.Count; i++)
            {
                bool sel = Colors[i] == overlay.Color && overlay.Tool != Tool.Eraser;
                ((Ellipse)((Grid)colorButtons[i].Child).Children[0]).Opacity = sel ? 1 : 0;
            }
            for (int i = 0; i < thicknessButtons.Count; i++)
                SetSelected(thicknessButtons[i], Thicknesses[i] == overlay.Thickness);
            SetSelected(followButton, overlay.FollowScroll);
            SetSelected(fillButton, overlay.FillActive);
        }

        void AddTool(Tool t, string data, bool stroke, string tip)
        {
            Border b = MakeButton(Glyph(data, stroke), tip, () => overlay.SetTool(t));
            toolButtons[t] = b;
            bar.Children.Add(b);
        }

        void AddColor(Color c, int index)
        {
            Grid g = new Grid { Width = 26, Height = 26 };
            g.Children.Add(new Ellipse { Stroke = Fg, StrokeThickness = 2, Opacity = 0 });   // selection ring
            bool dark = c.R + c.G + c.B < 150;      // a light rim keeps black visible on the dark glass
            g.Children.Add(new Ellipse
            {
                Width = 17, Height = 17, Fill = new SolidColorBrush(c),
                Stroke = new SolidColorBrush(dark ? Color.FromArgb(150, 255, 255, 255) : Color.FromArgb(70, 0, 0, 0)), StrokeThickness = 1,
            });
            Border b = MakeButton(g, "لون " + (index + 1) + "  (" + (index + 1) + ")", () => overlay.SetColor(c), 32);
            colorButtons.Add(b);
            bar.Children.Add(b);
        }

        void AddThickness(double t, double dot)
        {
            Border b = MakeButton(new Ellipse { Width = dot, Height = dot, Fill = Fg }, "سُمك الخط", () => overlay.SetThickness(t), 32);
            thicknessButtons.Add(b);
            bar.Children.Add(b);
        }

        void AddSeparator()
        {
            bar.Children.Add(new Border { Width = 1, Height = 24, Background = new SolidColorBrush(Color.FromArgb(46, 255, 255, 255)), Margin = new Thickness(6, 0, 6, 0) });
        }

        static FrameworkElement Glyph(string data, bool stroke)
        {
            Path p = new Path { Data = Geometry.Parse(data) };
            if (stroke)
            {
                p.Stroke = Fg;
                p.StrokeThickness = 1.6;
                p.StrokeLineJoin = PenLineJoin.Round;
                p.StrokeStartLineCap = PenLineCap.Round;
                p.StrokeEndLineCap = PenLineCap.Round;
            }
            else
                p.Fill = Fg;
            Canvas c = new Canvas { Width = 24, Height = 24 };
            c.Children.Add(p);
            return new Viewbox { Width = 21, Height = 21, Child = c };
        }

        class ButtonState { public bool Hover, Selected; }

        static void SetSelected(Border b, bool selected)
        {
            ((ButtonState)b.Tag).Selected = selected;
            UpdateBackground(b);
        }

        static void UpdateBackground(Border b)
        {
            ButtonState st = (ButtonState)b.Tag;
            b.Background = st.Selected ? SelectedBg : st.Hover ? HoverBg : Brushes.Transparent;
        }

        static Border MakeButton(FrameworkElement content, string tip, Action click, double width = 40)
        {
            content.HorizontalAlignment = HorizontalAlignment.Center;
            content.VerticalAlignment = VerticalAlignment.Center;
            ScaleTransform press = new ScaleTransform(1, 1);
            Border b = new Border
            {
                Width = width, Height = 40, CornerRadius = new CornerRadius(13), Margin = new Thickness(1, 0, 1, 0),
                Background = Brushes.Transparent, Child = content, ToolTip = tip, Tag = new ButtonState(),
                RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = press, Cursor = Cursors.Hand,
            };
            ToolTipService.SetInitialShowDelay(b, 500);
            Action<double> scaleTo = v =>
            {
                press.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(v, TimeSpan.FromMilliseconds(90)));
                press.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(v, TimeSpan.FromMilliseconds(90)));
            };
            b.MouseEnter += (s, e) => { ((ButtonState)b.Tag).Hover = true; UpdateBackground(b); };
            b.MouseLeave += (s, e) => { ((ButtonState)b.Tag).Hover = false; UpdateBackground(b); scaleTo(1); };
            b.MouseLeftButtonDown += (s, e) => { scaleTo(0.88); b.CaptureMouse(); e.Handled = true; };
            b.MouseLeftButtonUp += (s, e) =>
            {
                scaleTo(1);
                b.ReleaseMouseCapture();
                if (b.IsMouseOver)
                    click();
                e.Handled = true;
            };
            return b;
        }
    }
}
