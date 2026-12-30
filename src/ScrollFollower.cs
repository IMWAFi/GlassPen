using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Threading;

namespace GlassPen
{
    // Keeps the drawings on the same content when the page under them is scrolled.
    // A vertical band of the screen around the mouse is captured and every pixel row is hashed ; after a wheel event
    // the rows of the new capture are matched with the previous one and the most voted offset is the scroll amount.
    // Only exact row matches vote, so games and videos (never identical rows) do not move the drawings.
    class ScrollFollower
    {
        const int BandWidth = 384, BandGrid = 128, MinVotes = 12;

        public bool Enabled;
        readonly OverlayWindow overlay;
        readonly HwndSource sink;
        readonly DispatcherTimer idle = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(300) };
        readonly DispatcherTimer tracking = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
        ulong[] last;
        int lastBand = int.MinValue;
        DateTime lastWheel;
        bool watching;
        byte[] pixels = new byte[0];

        public ScrollFollower(OverlayWindow overlay, bool enabled)
        {
            this.overlay = overlay;
            Enabled = enabled;
            sink = new HwndSource(new HwndSourceParameters("GlassPenScroll") { Width = 0, Height = 0, WindowStyle = 0, ParentWindow = Native.HWND_MESSAGE });
            sink.AddHook(WndProc);
            idle.Tick += (s, e) => last = Suspended() ? null : Capture(out lastBand);
            tracking.Tick += (s, e) => Track();
        }

        // a window covering the whole monitor is a game or a fullscreen video : nothing to follow there, and reading
        // the screen back while a game renders could cost frames (the wheel often switches weapons)
        bool Suspended()
        {
            return overlay.UnderlyingIsFullscreen();
        }

        // watch the wheel only while drawings can be seen and the option is on
        public void Update()
        {
            bool want = Enabled && overlay.IsVisible;
            if (want == watching)
                return;
            watching = want;
            Native.WatchMouse(sink.Handle, want);
            tracking.Stop();
            if (want)
            {
                last = Capture(out lastBand);
                idle.Start();
            }
            else
            {
                idle.Stop();
                last = null;
            }
        }

        // the overlay calls this just before forwarding a wheel event it received itself
        public void BeforeWheel()
        {
            if (Suspended())
                return;
            if (watching && !tracking.IsEnabled)
                last = Capture(out lastBand);
            OnWheel();
        }

        IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_INPUT && watching && Native.RawWheelDelta(lParam) != 0)
                OnWheel();
            return IntPtr.Zero;
        }

        void OnWheel()
        {
            if (!watching || Suspended())
                return;
            lastWheel = DateTime.Now;
            if (!tracking.IsEnabled)
            {
                idle.Stop();
                tracking.Start();
            }
        }

        void Track()
        {
            int band;
            ulong[] cur = Capture(out band);
            if (cur != null && last != null && band == lastBand)
            {
                int dy = FindShift(last, cur);
                if (dy != 0)
                    overlay.ShiftDrawings(dy);
            }
            last = cur;
            lastBand = band;
            if ((DateTime.Now - lastWheel).TotalMilliseconds > 700)     // smooth scrolling has settled
            {
                tracking.Stop();
                if (watching)
                    idle.Start();
            }
        }

        ulong[] Capture(out int band)
        {
            band = int.MinValue;
            try { return CaptureBand(out band); }
            catch { return null; }      // e.g. secure desktop (UAC prompt) : just skip this frame
        }

        ulong[] CaptureBand(out int band)
        {
            System.Drawing.Rectangle mon = overlay.MonitorPx;
            Native.POINT p;
            Native.GetCursorPos(out p);
            int cx = Math.Max(mon.Left, Math.Min(mon.Right - 1, p.X));
            band = cx / BandGrid * BandGrid;
            int w = Math.Min(BandWidth, mon.Width);
            if (w <= 0 || mon.Height <= 0)
                return null;
            int x0 = Math.Max(mon.Left, Math.Min(band - w / 2, mon.Right - w));
            ulong[] hashes = new ulong[mon.Height];
            using (System.Drawing.Bitmap bmp = Native.CaptureScreen(new System.Drawing.Rectangle(x0, mon.Top, w, mon.Height), false))
            {
                System.Drawing.Imaging.BitmapData data = bmp.LockBits(new System.Drawing.Rectangle(0, 0, w, mon.Height),
                                                                      System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
                try
                {
                    int stride = data.Stride, n = stride * mon.Height;
                    if (pixels.Length < n)
                        pixels = new byte[n];
                    Marshal.Copy(data.Scan0, pixels, 0, n);
                    for (int y = 0; y < mon.Height; y++)
                        hashes[y] = HashRow(pixels, y * stride, w);
                }
                finally { bmp.UnlockBits(data); }
            }
            return hashes;
        }

        // FNV-1a of the row ; 0 for a uniform row (blank lines match everywhere and would only add noise)
        static ulong HashRow(byte[] px, int start, int width)
        {
            int first = BitConverter.ToInt32(px, start) & 0xFFFFFF;
            bool uniform = true;
            ulong h = 14695981039346656037UL;
            for (int x = 0; x < width; x++)
            {
                int i = start + x * 4;
                int v = (px[i] | (px[i + 1] << 8) | (px[i + 2] << 16));
                if (v != first)
                    uniform = false;
                h = (h ^ (ulong)v) * 1099511628211UL;
            }
            return uniform || h == 0 ? 0 : h;
        }

        static int FindShift(ulong[] before, ulong[] after)
        {
            Dictionary<ulong, int> row = new Dictionary<ulong, int>();      // hash -> row, -1 when the hash is not unique
            for (int y = 0; y < before.Length; y++)
            {
                if (before[y] == 0)
                    continue;
                row[before[y]] = row.ContainsKey(before[y]) ? -1 : y;
            }
            Dictionary<int, int> votes = new Dictionary<int, int>();
            int informative = 0;
            for (int y = 0; y < after.Length; y++)
            {
                int y0;
                if (after[y] == 0)
                    continue;
                informative++;
                if (row.TryGetValue(after[y], out y0) && y0 >= 0)
                {
                    int c;
                    votes.TryGetValue(y - y0, out c);
                    votes[y - y0] = c + 1;
                }
            }
            int best = 0, bestVotes = 0;
            foreach (KeyValuePair<int, int> kv in votes)
                if (kv.Value > bestVotes)
                {
                    best = kv.Key;
                    bestVotes = kv.Value;
                }
            return bestVotes >= Math.Max(MinVotes, informative / 5) ? best : 0;
        }
    }
}
