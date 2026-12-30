using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Ink;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace GlassPen
{
    // Grabber shown on the top edge of the solid rectangle / circle under the mouse : dragging it moves the shape
    // with everything drawn on it (the strokes drawn after it, and the notes and images whose center is inside).
    class BoardHandle : Border
    {
        // set on the strokes made by OverlayWindow.SolidShape
        public static readonly Guid BoardProperty = new Guid("5d0f3c8e-2b7a-4c1e-9a64-3f1b8e7d2a90");

        readonly OverlayWindow owner;
        readonly InkCanvas ink;
        readonly Canvas items;
        Stroke board;
        bool dragging;
        Point last;
        Vector moved;
        List<Stroke> carriedStrokes;
        List<UIElement> carriedItems;

        public BoardHandle(OverlayWindow owner, InkCanvas ink, Canvas items)
        {
            this.owner = owner;
            this.ink = ink;
            this.items = items;
            Width = 52;
            Height = 18;
            CornerRadius = new CornerRadius(9);
            Background = new SolidColorBrush(Color.FromArgb(215, 28, 28, 32));
            BorderBrush = new SolidColorBrush(Color.FromArgb(70, 255, 255, 255));
            BorderThickness = new Thickness(1);
            Effect = new DropShadowEffect { BlurRadius = 10, ShadowDepth = 2, Direction = 270, Opacity = 0.35 };
            Cursor = Cursors.SizeAll;
            ToolTip = "اسحب لنقل الشكل مع الرسم اللي فوقه";
            Visibility = Visibility.Collapsed;
            Child = new Border
            {
                Width = 24, Height = 4, CornerRadius = new CornerRadius(2), Background = new SolidColorBrush(Color.FromArgb(220, 255, 255, 255)),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            MouseLeftButtonDown += Handle_MouseDown;
            MouseMove += Handle_MouseMove;
            MouseLeftButtonUp += (s, e) => { EndDrag(); e.Handled = true; };
            LostMouseCapture += (s, e) => EndDrag();
        }

        public static bool IsBoard(Stroke s)
        {
            return s.ContainsPropertyData(BoardProperty);
        }

        // on every mouse move over the drawings : follow the solid shape under the cursor
        public void Track(Point p)
        {
            if (!dragging && !IsMouseOver)
                ShowOn(ink.Strokes.LastOrDefault(s => IsBoard(s) && s.GetBounds().Contains(p)));
        }

        public void Hide()
        {
            if (!dragging)
                ShowOn(null);
        }

        void ShowOn(Stroke s)
        {
            board = s;
            if (s == null)
            {
                Visibility = Visibility.Collapsed;
                return;
            }
            Rect b = s.GetBounds();
            Canvas.SetLeft(this, b.Left + (b.Width - Width) / 2);
            Canvas.SetTop(this, Math.Max(2, b.Top - Height / 2));
            Visibility = Visibility.Visible;
        }

        // the board, the strokes drawn on it afterwards and the notes / images lying on it
        public static void Collect(StrokeCollection strokes, UIElementCollection children, Stroke board,
                                   out List<Stroke> carriedStrokes, out List<UIElement> carriedItems)
        {
            Rect area = board.GetBounds();
            carriedStrokes = strokes.Skip(strokes.IndexOf(board)).Where(s => s == board || area.Contains(Center(s.GetBounds()))).ToList();
            carriedItems = children.OfType<FrameworkElement>()
                                   .Where(n => area.Contains(new Point(Canvas.GetLeft(n) + n.ActualWidth / 2, Canvas.GetTop(n) + n.ActualHeight / 2)))
                                   .Cast<UIElement>().ToList();
        }

        static Point Center(Rect r)
        {
            return new Point(r.Left + r.Width / 2, r.Top + r.Height / 2);
        }

        public static void MoveBy(IEnumerable<Stroke> strokes, IEnumerable<UIElement> children, Vector d)
        {
            Matrix m = Matrix.Identity;
            m.Translate(d.X, d.Y);
            foreach (Stroke s in strokes)
                s.Transform(m, false);
            foreach (UIElement n in children)
            {
                Canvas.SetLeft(n, Canvas.GetLeft(n) + d.X);
                Canvas.SetTop(n, Canvas.GetTop(n) + d.Y);
            }
        }

        void Handle_MouseDown(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (board == null || !ink.Strokes.Contains(board))
                return;
            Collect(ink.Strokes, items.Children, board, out carriedStrokes, out carriedItems);
            dragging = true;
            last = e.GetPosition((UIElement)Parent);
            moved = new Vector();
            CaptureMouse();
        }

        void Handle_MouseMove(object sender, MouseEventArgs e)
        {
            if (!dragging)
                return;
            Point p = e.GetPosition((UIElement)Parent);
            MoveBy(carriedStrokes, carriedItems, p - last);
            moved += p - last;
            last = p;
            ShowOn(board);
            e.Handled = true;
        }

        void EndDrag()
        {
            if (!dragging)
                return;
            dragging = false;
            ReleaseMouseCapture();
            if (moved.Length > 0)
                owner.BoardMoved(carriedStrokes, carriedItems, moved);
        }
    }
}
