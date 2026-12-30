using System;
using System.Runtime.InteropServices;

namespace GlassPen
{
    static class Native
    {
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x08000000;
        public const uint MOD_ALT = 1, MOD_CONTROL = 2, MOD_SHIFT = 4, MOD_WIN = 8, MOD_NOREPEAT = 0x4000;
        public const int WM_HOTKEY = 0x0312;
        public const uint WDA_EXCLUDEFROMCAPTURE = 0x11;   // Windows 10 2004+ : hidden from screen capture / screen sharing

        [DllImport("user32.dll", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint modifiers, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr hWnd, int index);
        [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr hWnd, int index, int value);
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr hWnd, uint affinity);
        [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] public static extern IntPtr GetShellWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder name, int max);
        [StructLayout(LayoutKind.Sequential)]
        public struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string className, string title);
        [DllImport("user32.dll")] public static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        public static readonly IntPtr HWND_MESSAGE = new IntPtr(-3);

        [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr hWnd, IntPtr hdc);
        [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, int rop);
        const int SRCCOPY = 0x00CC0020, CAPTUREBLT = 0x40000000;

        // ------------------------------------------------------------------ raw input : sees the mouse wheel of any
        // application without a low-level hook (a hook would add latency to every mouse move, bad for games)
        [StructLayout(LayoutKind.Sequential)]
        struct RAWINPUTDEVICE { public ushort UsagePage, Usage; public uint Flags; public IntPtr Target; }
        [DllImport("user32.dll", SetLastError = true)] static extern bool RegisterRawInputDevices(RAWINPUTDEVICE[] devices, uint count, uint size);
        [DllImport("user32.dll")] static extern uint GetRawInputData(IntPtr hRawInput, uint command, IntPtr data, ref uint size, uint headerSize);
        public const int WM_INPUT = 0x00FF;
        const uint RID_INPUT = 0x10000003, RIDEV_INPUTSINK = 0x100, RIDEV_REMOVE = 0x1;
        const ushort RI_MOUSE_WHEEL = 0x0400;

        public static bool WatchMouse(IntPtr hwnd, bool on)
        {
            RAWINPUTDEVICE[] d = { new RAWINPUTDEVICE { UsagePage = 1, Usage = 2, Flags = on ? RIDEV_INPUTSINK : RIDEV_REMOVE, Target = on ? hwnd : IntPtr.Zero } };
            return RegisterRawInputDevices(d, 1, (uint)Marshal.SizeOf(typeof(RAWINPUTDEVICE)));
        }

        // wheel delta carried by a WM_INPUT message, 0 when it is not a wheel event
        public static short RawWheelDelta(IntPtr lParam)
        {
            uint headerSize = (uint)(8 + 2 * IntPtr.Size), size = 0;
            GetRawInputData(lParam, RID_INPUT, IntPtr.Zero, ref size, headerSize);
            if (size == 0)
                return 0;
            IntPtr buf = Marshal.AllocHGlobal((int)size);
            try
            {
                if (GetRawInputData(lParam, RID_INPUT, buf, ref size, headerSize) != size || Marshal.ReadInt32(buf) != 0)   // 0 = RIM_TYPEMOUSE
                    return 0;
                ushort flags = (ushort)Marshal.ReadInt16(buf, (int)headerSize + 4);
                return (flags & RI_MOUSE_WHEEL) != 0 ? Marshal.ReadInt16(buf, (int)headerSize + 6) : (short)0;
            }
            finally { Marshal.FreeHGlobal(buf); }
        }

        [StructLayout(LayoutKind.Sequential)]
        struct MOUSEINPUT { public int dx, dy, mouseData; public uint flags, time; public IntPtr extraInfo; }
        [StructLayout(LayoutKind.Sequential)]
        struct INPUT { public uint type; public MOUSEINPUT mi; }
        [DllImport("user32.dll")] static extern uint SendInput(uint count, INPUT[] inputs, int size);

        public static void SendWheel(int delta)
        {
            INPUT[] i = { new INPUT { type = 0, mi = new MOUSEINPUT { mouseData = delta, flags = 0x0800 } } };   // MOUSEEVENTF_WHEEL
            SendInput(1, i, Marshal.SizeOf(typeof(INPUT)));
        }

        // screen copy ; includeLayered also copies layered (transparent) windows such as the drawing overlay
        public static System.Drawing.Bitmap CaptureScreen(System.Drawing.Rectangle r, bool includeLayered = true)
        {
            System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(r.Width, r.Height, System.Drawing.Imaging.PixelFormat.Format32bppRgb);
            IntPtr screen = GetDC(IntPtr.Zero);
            try
            {
                using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(bmp))
                {
                    IntPtr hdc = g.GetHdc();
                    BitBlt(hdc, 0, 0, r.Width, r.Height, screen, r.Left, r.Top, includeLayered ? SRCCOPY | CAPTUREBLT : SRCCOPY);
                    g.ReleaseHdc(hdc);
                }
            }
            finally { ReleaseDC(IntPtr.Zero, screen); }
            return bmp;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X, Y; }

        public static void SetExStyle(IntPtr hwnd, int style, bool on)
        {
            int s = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, on ? (s | style) : (s & ~style));
        }
    }
}
