using System;
using System.Collections.Generic;

using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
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
    enum Tool { Pen, Highlighter, Eraser, Line, Arrow, Rect, Ellipse, Triangle, Note }

    // Full-screen transparent window holding the drawings. Two states :
    //  - drawing : captures the mouse, glass toolbar shown
    //  - pass-through : drawings stay visible, mouse and keyboard go to the game (WS_EX_TRANSPARENT)
    class OverlayWindow : Window
    {
        public ToolbarWindow Toolbar;
        public Tool Tool { get; private set; }
        public Color Color { get; private set; }
        public double Thickness { get; private set; }
        public bool Fill { get; private set; }      // rectangles and circles drawn solid, a background to draw on

        readonly Grid root = new Grid { Focusable = true, FocusVisualStyle = null };
        readonly InkCanvas ink = new InkCanvas();
        readonly Canvas items = new Canvas();
        readonly Canvas preview = new Canvas { IsHitTestVisible = false };
        readonly Canvas handles = new Canvas();
        readonly BoardHandle boardHandle;
        readonly Border toast;
        readonly TextBlock toastText;
        readonly UndoStack undo = new UndoStack();
        bool replaying;
        bool passThrough;
        Tool toolBeforeNote = Tool.Pen;
        IntPtr hwnd, previousForeground;
        System.Drawing.Rectangle monitorPx;
        readonly double scale;     // physical pixels per DIP
        readonly Settings settings;
        readonly ScrollFollower follower;
        readonly DispatcherTimer wheelRestore = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };

        bool shaping;
        Point shapeStart;
        Path shapePreview;

        public OverlayWindow(Settings settings)
        {
            this.settings = settings;
            Title = "GlassPen";
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));   // alpha 1 : invisible but receives the mouse

            using (System.Drawing.Graphics g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
                scale = g.DpiX / 96.0;

            Tool = Tool.Pen;
            Color = ToolbarWindow.Colors[0];
            Thickness = ToolbarWindow.Thicknesses[1];

            ink.Background = Brushes.Transparent;
            root.Children.Add(ink);
            root.Children.Add(items);
            root.Children.Add(preview);
            boardHandle = new BoardHandle(this, ink, items);
            handles.Children.Add(boardHandle);
            root.Children.Add(handles);

            toastText = new TextBlock { Foreground = Brushes.White, FontSize = 14, FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI"), Margin = new System.Windows.Thickness(18, 9, 18, 10) };
            toast = new Border
            {
                CornerRadius = new CornerRadius(20), Background = new SolidColorBrush(Color.FromArgb(225, 28, 28, 32)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(50, 255, 255, 255)), BorderThickness = new System.Windows.Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Top,
                Margin = new System.Windows.Thickness(0, 96, 0, 0), Opacity = 0, IsHitTestVisible = false, Child = toastText,
                Effect = new DropShadowEffect { BlurRadius = 24, ShadowDepth = 6, Direction = 270, Opacity = 0.35 },
            };
            root.Children.Add(toast);
            Content = root;

            ink.Strokes.StrokesChanged += Strokes_Changed;
            root.PreviewMouseLeftButtonDown += Root_MouseDown;
            root.PreviewMouseMove += Root_MouseMove;
            root.PreviewMouseLeftButtonUp += Root_MouseUp;
            root.PreviewMouseWheel += Root_MouseWheel;
            root.MouseLeave += (s, e) => boardHandle.Hide();
            PreviewKeyDown += Overlay_KeyDown;
            SourceInitialized += (s, e) =>
            {
                hwnd = new WindowInteropHelper(this).Handle;
                Native.SetExStyle(hwnd, Native.WS_EX_TOOLWINDOW, true);
            };
            follower = new ScrollFollower(this, settings.FollowScroll);
            IsVisibleChanged += (s, e) => follower.Update();
            wheelRestore.Tick += (s, e) =>
            {
                wheelRestore.Stop();
                if (!passThrough)
                    Native.SetExStyle(hwnd, Native.WS_EX_TRANSPARENT, false);
            };
            ApplyTool();
        }

        public bool IsDrawing { get { return IsVisible && !passThrough; } }
        bool HasDrawings { get { return ink.Strokes.Count > 0 || items.Children.Count > 0; } }

        // ------------------------------------------------------------------ states
        public void Prewarm()
        {
            PlaceOnCursorMonitor();
            Opacity = 0;
            Show();
            UpdateLayout();
            Hide();
            Opacity = 1;
        }

        public void Toggle()
        {
            if (IsDrawing)
                EnterPassThrough();
            else
                EnterDraw();
        }

        public void EnterDraw()
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg != hwnd && (Toolbar == null || fg != Toolbar.Handle))
                previousForeground = fg;
            if (!IsVisible)
            {
                PlaceOnCursorMonitor();
                Show();
            }
            SetPassThrough(false);
            Activate();
            root.Focus();
            Toolbar.ShowOn(this);
        }

        public void EnterPassThrough()
        {
            Toolbar.HideAnimated();
            EndShape();
            boardHandle.Hide();
            root.Focus();
            if (HasDrawings)
                SetPassThrough(true);
            else
                Hide();
            GiveFocusBack();
        }

        public void CloseAll()
        {
            Toolbar.HideAnimated();
            EndShape();
            boardHandle.Hide();
            replaying = true;
            ink.Strokes.Clear();
            replaying = false;
            items.Children.Clear();
            undo.Clear();
            Hide();
            GiveFocusBack();
        }

        void GiveFocusBack()
        {
            if (previousForeground != IntPtr.Zero)
                Native.SetForegroundWindow(previousForeground);
        }

        void SetPassThrough(bool on)
        {
            passThrough = on;
            if (hwnd != IntPtr.Zero)
                Native.SetExStyle(hwnd, Native.WS_EX_TRANSPARENT, on);
        }

        void PlaceOnCursorMonitor()
        {
            Native.POINT p;
            Native.GetCursorPos(out p);
            monitorPx = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point(p.X, p.Y)).Bounds;
            Left = monitorPx.Left / scale;
            Top = monitorPx.Top / scale;
            Width = monitorPx.Width / scale;
            Height = monitorPx.Height / scale;
        }

        // ------------------------------------------------------------------ tools
        public void SetTool(Tool t)
        {
            if (t == Tool.Note && Tool != Tool.Note)
                toolBeforeNote = Tool;
            Tool = t;
            ApplyTool();
        }

        public void SetColor(Color c)
        {
            Color = c;
            if (Tool == Tool.Eraser || Tool == Tool.Note)
                Tool = Tool.Pen;
            ApplyTool();
        }

        public void SetThickness(double t)
        {
            Thickness = t;
            ApplyTool();
        }

        public bool FillActive { get { return Fill && IsFillable(Tool); } }

        // from any other tool it switches straight to a solid rectangle
        public void ToggleFill()
        {
            if (!IsFillable(Tool))
            {
                Fill = true;
                Tool = Tool.Rect;
            }
            else
                Fill = !Fill;
            ApplyTool();
            ShowToast(Fill ? "شكل مليان: اختر اللون واسحب، ارسم فوقه، وانقله من مقبضه العلوي" : "الشكل المليان: متوقف");
        }

        void ApplyTool()
        {
            DrawingAttributes da = new DrawingAttributes
            {
                Color = Color, Width = Thickness, Height = Thickness, FitToCurve = true, IgnorePressure = true, StylusTip = StylusTip.Ellipse,
            };
            switch (Tool)
            {
                case Tool.Pen:
                    ink.EditingMode = InkCanvasEditingMode.Ink;
                    break;
                case Tool.Highlighter:
                    da.IsHighlighter = true;
                    da.Width = da.Height = Thickness * 4;
                    ink.EditingMode = InkCanvasEditingMode.Ink;
                    break;
                case Tool.Eraser:
                    ink.EditingMode = InkCanvasEditingMode.EraseByStroke;
                    break;
                default:
                    ink.EditingMode = InkCanvasEditingMode.None;
                    break;
            }
            ink.DefaultDrawingAttributes = da;
            root.Cursor = (Tool == Tool.Pen || Tool == Tool.Highlighter || Tool == Tool.Eraser) ? null : Cursors.Cross;
            if (Toolbar != null)
                Toolbar.Refresh();
        }

        static bool IsShape(Tool t)
        {
            return t == Tool.Line || t == Tool.Arrow || t == Tool.Rect || t == Tool.Ellipse || t == Tool.Triangle;
        }

        static bool IsFillable(Tool t)
        {
            return t == Tool.Rect || t == Tool.Ellipse;
        }

        // ------------------------------------------------------------------ mouse : shapes and items
        static bool IsInsideItem(DependencyObject d)
        {
            while (d != null)
            {
                if (d is StickyNote || d is PastedImage || d is BoardHandle)
                    return true;
                d = (d is Visual) ? VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d);
            }
            return false;
        }

        void Root_MouseDown(object sender, MouseButtonEventArgs e)
        {
            if (IsInsideItem(e.OriginalSource as DependencyObject))
                return;
            if (Keyboard.FocusedElement is TextBox)
                root.Focus();                           // clicking outside a note leaves the text
            if (Tool == Tool.Note)
            {
                AddNote(e.GetPosition(items));
                e.Handled = true;
            }
            else if (IsShape(Tool))
            {
                shaping = true;
                shapeStart = e.GetPosition(root);
                shapePreview = new Path
                {
                    Stroke = FillActive ? null : new SolidColorBrush(Color), Fill = FillActive ? new SolidColorBrush(Color) : null,
                    StrokeThickness = Thickness, StrokeLineJoin = PenLineJoin.Round,
                    StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                };
                preview.Children.Add(shapePreview);
                root.CaptureMouse();
                e.Handled = true;
            }
        }

        void Root_MouseMove(object sender, MouseEventArgs e)
        {
            if (!shaping)
            {
                if (IsInsideItem(e.OriginalSource as DependencyObject))
                    return;
                if (e.LeftButton == MouseButtonState.Pressed)
                    boardHandle.Hide();                 // out of the way while drawing
                else
                    boardHandle.Track(e.GetPosition(root));
                return;
            }
            shapePreview.Data = Polyline(ShapePoints(Tool, shapeStart, e.GetPosition(root)), FillActive);
        }

        void Root_MouseUp(object sender, MouseButtonEventArgs e)
        {
            if (!shaping)
                return;
            Point end = e.GetPosition(root);
            EndShape();
            if ((end - shapeStart).Length < 4)
                return;
            if (FillActive)
            {
                ink.Strokes.Add(SolidShape(shapeStart, end));
                return;
            }
            List<Point> pts = ShapePoints(Tool, shapeStart, end);
            DrawingAttributes da = new DrawingAttributes
            {
                Color = Color, Width = Thickness, Height = Thickness, FitToCurve = false, IgnorePressure = true, StylusTip = StylusTip.Ellipse,
            };
            ink.Strokes.Add(new Stroke(new StylusPointCollection(pts.Select(p => new StylusPoint(p.X, p.Y))), da));
        }

        void EndShape()
        {
            if (!shaping)
                return;
            shaping = false;
            root.ReleaseMouseCapture();
            preview.Children.Clear();
            shapePreview = null;
        }

        List<Point> ShapePoints(Tool t, Point a, Point b)
        {
            double l = Math.Min(a.X, b.X), r = Math.Max(a.X, b.X), tp = Math.Min(a.Y, b.Y), bt = Math.Max(a.Y, b.Y);
            List<Point> pts = new List<Point>();
            switch (t)
            {
                case Tool.Line:
                    pts.Add(a); pts.Add(b);
                    break;
                case Tool.Arrow:
                    double ang = Math.Atan2(b.Y - a.Y, b.X - a.X), len = Math.Max(16, Thickness * 4.5), spread = 0.5;
                    pts.Add(a); pts.Add(b);
                    pts.Add(new Point(b.X - len * Math.Cos(ang - spread), b.Y - len * Math.Sin(ang - spread)));
                    pts.Add(b);
                    pts.Add(new Point(b.X - len * Math.Cos(ang + spread), b.Y - len * Math.Sin(ang + spread)));
                    break;
                case Tool.Rect:
                    pts.Add(new Point(l, tp)); pts.Add(new Point(r, tp)); pts.Add(new Point(r, bt)); pts.Add(new Point(l, bt)); pts.Add(new Point(l, tp));
                    break;
                case Tool.Ellipse:
                    double cx = (l + r) / 2, cy = (tp + bt) / 2, rx = (r - l) / 2, ry = (bt - tp) / 2;
                    for (int i = 0; i <= 96; i++)
                        pts.Add(new Point(cx + rx * Math.Cos(i * Math.PI / 48), cy + ry * Math.Sin(i * Math.PI / 48)));
                    break;
                case Tool.Triangle:
                    pts.Add(new Point((l + r) / 2, tp)); pts.Add(new Point(r, bt)); pts.Add(new Point(l, bt)); pts.Add(new Point((l + r) / 2, tp));
                    break;
            }
            return pts;
        }

        // a single ink point whose tip is the whole shape : erased, undone and scrolled like any stroke,
        // and the strokes drawn afterwards stay on top of it
        Stroke SolidShape(Point a, Point b)
        {
            DrawingAttributes da = new DrawingAttributes
            {
                Color = Color, Width = Math.Max(1, Math.Abs(b.X - a.X)), Height = Math.Max(1, Math.Abs(b.Y - a.Y)),
                FitToCurve = false, IgnorePressure = true, StylusTip = Tool == Tool.Rect ? StylusTip.Rectangle : StylusTip.Ellipse,
            };
            Stroke s = new Stroke(new StylusPointCollection(new[] { new StylusPoint((a.X + b.X) / 2, (a.Y + b.Y) / 2) }), da);
            s.AddPropertyData(BoardHandle.BoardProperty, true);
            return s;
        }

        static Geometry Polyline(List<Point> pts, bool filled = false)
        {
            StreamGeometry g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                c.BeginFigure(pts[0], filled, filled);
                c.PolyLineTo(pts.Skip(1).ToList(), true, true);
            }
            g.Freeze();
            return g;
        }

        // ------------------------------------------------------------------ items
        void AddNote(Point p)
        {
            int colorIndex = Array.IndexOf(ToolbarWindow.Colors, Color);
            int[] noteColorForPen = { 1, 0, 2, 3, 4, 0, 0 };   // red->pink, yellow, green->mint, blue, purple->lavender, white and black->yellow
            StickyNote n = new StickyNote(this, colorIndex >= 0 ? noteColorForPen[colorIndex] : 0);
            Canvas.SetLeft(n, Math.Max(8, Math.Min(p.X - 24, ActualWidth - 258)));
            Canvas.SetTop(n, Math.Max(8, Math.Min(p.Y - 15, ActualHeight - 170)));
            items.Children.Add(n);
            n.Appear();
            n.FocusText();
            undo.Push(() =>
            {
                if (!items.Children.Contains(n))
                    return false;
                items.Children.Remove(n);
                return true;
            });
            SetTool(toolBeforeNote);
        }

        public void RemoveItem(UIElement n, bool recordUndo)
        {
            if (!items.Children.Contains(n))
                return;
            items.Children.Remove(n);
            if (recordUndo)
                undo.Push(() => { items.Children.Add(n); return true; });
            root.Focus();
        }

        public void ItemMoved(UIElement n, double oldLeft, double oldTop)
        {
            undo.Push(() =>
            {
                if (!items.Children.Contains(n))
                    return false;
                Canvas.SetLeft(n, oldLeft);
                Canvas.SetTop(n, oldTop);
                return true;
            });
        }

        public void BoardMoved(List<Stroke> strokes, List<UIElement> carried, Vector moved)
        {
            undo.Push(() =>
            {
                if (!ink.Strokes.Contains(strokes[0]))
                    return false;
                BoardHandle.MoveBy(strokes.Where(s => ink.Strokes.Contains(s)), carried.Where(n => items.Children.Contains(n)), -moved);
                boardHandle.Hide();
                return true;
            });
        }

        public void ItemResized(FrameworkElement n, double oldWidth, double aspect)
        {
            undo.Push(() =>
            {
                if (!items.Children.Contains(n))
                    return false;
                n.Width = oldWidth;
                n.Height = oldWidth * aspect;
                return true;
            });
        }

        // ------------------------------------------------------------------ pasted images
        public void PasteImage()
        {
            BitmapSource src = ClipboardImage();
            if (src == null)
            {
                ShowToast("لا توجد صورة منسوخة — انسخ صورة أو خذ لقطة بـ ‪Win+Shift+S‬ ثم ‪Ctrl+V‬");
                return;
            }
            double w = src.PixelWidth / scale, h = src.PixelHeight / scale;
            double k = Math.Min(1, Math.Min(ActualWidth * 0.6 / w, ActualHeight * 0.6 / h));
            PastedImage img = new PastedImage(this, src, w * k);
            Point p = Mouse.GetPosition(items);
            if (p.X < 0 || p.Y < 0 || p.X > ActualWidth || p.Y > ActualHeight)
                p = new Point(ActualWidth / 2, ActualHeight / 2);
            Canvas.SetLeft(img, Math.Max(8, Math.Min(p.X - img.Width / 2, ActualWidth - img.Width - 8)));
            Canvas.SetTop(img, Math.Max(8, Math.Min(p.Y - img.Height / 2, ActualHeight - img.Height - 8)));
            items.Children.Add(img);
            img.Appear();
            undo.Push(() =>
            {
                if (!items.Children.Contains(img))
                    return false;
                items.Children.Remove(img);
                return true;
            });
        }

        // PNG (Snipping Tool, browsers), image files copied in the Explorer, or any bitmap
        static BitmapSource ClipboardImage()
        {
            try
            {
                IDataObject data = Clipboard.GetDataObject();
                if (data == null)
                    return null;
                if (data.GetDataPresent("PNG"))
                {
                    System.IO.MemoryStream png = data.GetData("PNG") as System.IO.MemoryStream;
                    if (png != null)
                        return Decode(png);
                }
                if (data.GetDataPresent(DataFormats.FileDrop))
                    foreach (string f in (string[])data.GetData(DataFormats.FileDrop))
                        if (new[] { ".png", ".jpg", ".jpeg", ".bmp", ".gif", ".webp" }.Contains(System.IO.Path.GetExtension(f).ToLowerInvariant()))
                            using (System.IO.FileStream s = System.IO.File.OpenRead(f))
                                return Decode(s);
                if (System.Windows.Forms.Clipboard.ContainsImage())
                    using (System.Drawing.Image img = System.Windows.Forms.Clipboard.GetImage())
                    {
                        System.IO.MemoryStream ms = new System.IO.MemoryStream();
                        img.Save(ms, System.Drawing.Imaging.ImageFormat.Png);
                        return Decode(ms);
                    }
            }
            catch { }
            return null;
        }

        static BitmapSource Decode(System.IO.Stream s)
        {
            s.Position = 0;
            BitmapImage bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.StreamSource = s;
            bi.EndInit();
            bi.Freeze();
            return bi;
        }

        // ------------------------------------------------------------------ follow the scrolled page
        public System.Drawing.Rectangle MonitorPx { get { return monitorPx; } }
        public IntPtr Handle { get { return hwnd; } }

        // True when the window under the drawings covers the whole monitor : a game or a fullscreen video.
        // GlassPen then never reads the screen nor sends mouse input, so that anti-cheat systems looking for
        // "screen reader + input" bots have nothing to see ; it is only a window drawn over the game.
        public bool UnderlyingIsFullscreen()
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == hwnd || (Toolbar != null && fg == Toolbar.Handle))
                fg = previousForeground;
            if (fg == IntPtr.Zero || fg == Native.GetShellWindow())
                return false;
            System.Text.StringBuilder cls = new System.Text.StringBuilder(64);
            Native.GetClassName(fg, cls, cls.Capacity);
            if (cls.ToString() == "WorkerW" || cls.ToString() == "Progman")    // the desktop
                return false;
            Native.RECT r;
            if (!Native.GetWindowRect(fg, out r))
                return false;
            return r.Left <= monitorPx.Left && r.Top <= monitorPx.Top && r.Right >= monitorPx.Right && r.Bottom >= monitorPx.Bottom;
        }

        public bool FollowScroll { get { return follower.Enabled; } }

        public void ToggleFollowScroll()
        {
            follower.Enabled = !follower.Enabled;
            follower.Update();
            settings.FollowScroll = follower.Enabled;
            settings.Save();
            ShowToast(follower.Enabled ? "الرسم يتبع التمرير: مفعّل" : "الرسم يتبع التمرير: متوقف");
            if (Toolbar != null)
                Toolbar.Refresh();
        }

        // the content under the drawings moved by dyPx physical pixels
        public void ShiftDrawings(int dyPx)
        {
            double dy = dyPx / scale;
            Matrix m = Matrix.Identity;
            m.Translate(0, dy);
            ink.Strokes.Transform(m, false);
            foreach (UIElement n in items.Children)
                Canvas.SetTop(n, Canvas.GetTop(n) + dy);
            boardHandle.Hide();
        }

        // while drawing the overlay receives the wheel : let it through to the page below
        void Root_MouseWheel(object sender, MouseWheelEventArgs e)
        {
            if (IsInsideItem(e.OriginalSource as DependencyObject) || passThrough)
                return;
            e.Handled = true;
            if (UnderlyingIsFullscreen())
                return;                         // over a game : never inject input
            follower.BeforeWheel();
            Native.SetExStyle(hwnd, Native.WS_EX_TRANSPARENT, true);
            Native.SendWheel(e.Delta);
            wheelRestore.Stop();
            wheelRestore.Start();
        }

        public void NoteLostFocus(StickyNote n)
        {
            if (n.Text.Text.Trim().Length == 0)
                RemoveItem(n, false);           // an empty note is just discarded
        }

        // ------------------------------------------------------------------ undo / clear / snapshot
        void Strokes_Changed(object sender, StrokeCollectionChangedEventArgs e)
        {
            boardHandle.Hide();
            if (replaying)
                return;
            StrokeCollection added = new StrokeCollection(e.Added), removed = new StrokeCollection(e.Removed);
            undo.Push(() =>
            {
                replaying = true;
                try
                {
                    foreach (Stroke s in added)
                        if (ink.Strokes.Contains(s))
                            ink.Strokes.Remove(s);
                    foreach (Stroke s in removed)
                        if (!ink.Strokes.Contains(s))
                            ink.Strokes.Add(s);
                }
                finally { replaying = false; }
                return true;
            });
        }

        public void Undo()
        {
            undo.Undo();
        }

        public void ClearAll()
        {
            if (!HasDrawings)
                return;
            StrokeCollection strokes = new StrokeCollection(ink.Strokes);
            List<UIElement> oldNotes = items.Children.Cast<UIElement>().ToList();
            replaying = true;
            ink.Strokes.Clear();
            replaying = false;
            items.Children.Clear();
            undo.Push(() =>
            {
                replaying = true;
                ink.Strokes.Add(strokes);
                replaying = false;
                foreach (UIElement n in oldNotes)
                    items.Children.Add(n);
                return true;
            });
        }

        public void Snapshot()
        {
            if (boardHandle.IsVisible)
            {
                boardHandle.Hide();                 // keep the grabber out of the picture : let the screen repaint first
                DispatcherTimer t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
                t.Tick += (s, e) => { t.Stop(); Snapshot(); };
                t.Start();
                return;
            }
            try
            {
                using (System.Drawing.Bitmap bmp = Native.CaptureScreen(monitorPx))
                {
                    string dir = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "GlassPen");
                    System.IO.Directory.CreateDirectory(dir);
                    bmp.Save(System.IO.Path.Combine(dir, "GlassPen_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".png"), System.Drawing.Imaging.ImageFormat.Png);
                    System.Windows.Forms.Clipboard.SetImage(bmp);
                }
                ShowToast("✓  تم حفظ اللقطة ونسخها — الصقها في ديسكورد بـ ‪Ctrl+V‬");
            }
            catch (Exception ex)
            {
                ShowToast("تعذّر أخذ اللقطة: " + ex.Message);
            }
        }

        public void ShowToast(string message)
        {
            toastText.Text = message;
            toast.FlowDirection = StickyNote.HasRtl(message) ? FlowDirection.RightToLeft : FlowDirection.LeftToRight;
            DoubleAnimationUsingKeyFrames a = new DoubleAnimationUsingKeyFrames();
            a.KeyFrames.Add(new EasingDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(160))));
            a.KeyFrames.Add(new LinearDoubleKeyFrame(1, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(2400))));
            a.KeyFrames.Add(new EasingDoubleKeyFrame(0, KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(2800))));
            toast.BeginAnimation(OpacityProperty, a);
        }

        // ------------------------------------------------------------------ keyboard
        void Overlay_KeyDown(object sender, KeyEventArgs e)
        {
            bool inText = Keyboard.FocusedElement is TextBox;
            bool ctrl = (Keyboard.Modifiers & ModifierKeys.Control) != 0;
            if (e.Key == Key.Escape)
            {
                if (inText)
                    root.Focus();
                else
                    EnterPassThrough();
                e.Handled = true;
                return;
            }
            if (inText)
                return;
            e.Handled = true;
            if (ctrl && e.Key == Key.Z) Undo();
            else if (ctrl && e.Key == Key.S) Snapshot();
            else if (ctrl && e.Key == Key.V) PasteImage();
            else if (e.Key == Key.Delete) ClearAll();
            else if (e.Key == Key.P) SetTool(Tool.Pen);
            else if (e.Key == Key.H) SetTool(Tool.Highlighter);
            else if (e.Key == Key.E) SetTool(Tool.Eraser);
            else if (e.Key == Key.L) SetTool(Tool.Line);
            else if (e.Key == Key.A) SetTool(Tool.Arrow);
            else if (e.Key == Key.R) SetTool(Tool.Rect);
            else if (e.Key == Key.O) SetTool(Tool.Ellipse);
            else if (e.Key == Key.T) SetTool(Tool.Triangle);
            else if (e.Key == Key.F) ToggleFill();
            else if (e.Key == Key.N) SetTool(Tool.Note);
            else if (e.Key >= Key.D1 && e.Key < Key.D1 + ToolbarWindow.Colors.Length) SetColor(ToolbarWindow.Colors[e.Key - Key.D1]);
            else e.Handled = false;
        }
    }
}
