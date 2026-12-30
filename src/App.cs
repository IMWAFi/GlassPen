using System;
using System.Diagnostics;
using System.Threading;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace GlassPen
{
    // Lives in the tray ; the windows are created once and pre-rendered so the hotkey shows them instantly.
    class App : Application
    {
        const int HotkeyId = 1;
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        Settings settings;
        OverlayWindow overlay;
        ToolbarWindow toolbar;
        HwndSource messageWindow;
        Forms.NotifyIcon tray;

        [STAThread]
        public static void Main()
        {
            bool created;
            using (Mutex single = new Mutex(true, "GlassPen.SingleInstance", out created))
            {
                if (!created)
                {
                    // already running : launching it again opens the drawing mode of the running instance
                    IntPtr other = Native.FindWindowEx(Native.HWND_MESSAGE, IntPtr.Zero, null, "GlassPenHotkey");
                    if (other != IntPtr.Zero)
                        Native.PostMessage(other, Native.WM_HOTKEY, new IntPtr(HotkeyId), IntPtr.Zero);
                    return;
                }
                App app = new App { ShutdownMode = ShutdownMode.OnExplicitShutdown };
                app.Run();
            }
        }

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            settings = Settings.Load();

            overlay = new OverlayWindow(settings);
            toolbar = new ToolbarWindow(overlay);
            overlay.Toolbar = toolbar;
            overlay.Prewarm();
            toolbar.Prewarm();

            HwndSourceParameters p = new HwndSourceParameters("GlassPenHotkey") { Width = 0, Height = 0, WindowStyle = 0, ParentWindow = Native.HWND_MESSAGE };
            messageWindow = new HwndSource(p);
            messageWindow.AddHook(WndProc);
            bool hotkeyOk = Native.RegisterHotKey(messageWindow.Handle, HotkeyId, settings.Modifiers | Native.MOD_NOREPEAT, settings.VirtualKey);

            CreateTray();
            if (!hotkeyOk)
                tray.ShowBalloonTip(6000, "GlassPen", "الاختصار " + settings.Hotkey + " مستخدم في برنامج آخر. غيّره من الإعدادات (settings.ini)", Forms.ToolTipIcon.Warning);
            else if (Array.IndexOf(e.Args, "--draw") < 0)
                tray.ShowBalloonTip(3000, "GlassPen", "جاهز — اضغط " + settings.Hotkey + " للرسم على الشاشة", Forms.ToolTipIcon.None);
            if (Array.IndexOf(e.Args, "--draw") >= 0)
                overlay.EnterDraw();
        }

        IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_HOTKEY && wParam.ToInt32() == HotkeyId)
            {
                overlay.Toggle();
                handled = true;
            }
            return IntPtr.Zero;
        }

        void CreateTray()
        {
            Forms.ContextMenuStrip menu = new Forms.ContextMenuStrip { RightToLeft = Forms.RightToLeft.Yes, ShowImageMargin = false };
            menu.Items.Add("ارسم على الشاشة   " + settings.Hotkey, null, (s, e) => overlay.EnterDraw());
            Forms.ToolStripMenuItem startup = new Forms.ToolStripMenuItem("التشغيل مع ويندوز") { Checked = IsStartupEnabled() };
            startup.Click += (s, e) => { SetStartup(!startup.Checked); startup.Checked = IsStartupEnabled(); };
            menu.Items.Add(startup);
            menu.Items.Add("تغيير الاختصار (settings.ini)", null, (s, e) => Process.Start("notepad.exe", "\"" + Settings.FilePath + "\""));
            menu.Items.Add(new Forms.ToolStripSeparator());
            menu.Items.Add("خروج", null, (s, e) => ExitApp());

            tray = new Forms.NotifyIcon
            {
                Icon = System.Drawing.Icon.ExtractAssociatedIcon(Process.GetCurrentProcess().MainModule.FileName),
                Text = "GlassPen — " + settings.Hotkey,
                ContextMenuStrip = menu,
                Visible = true,
            };
            tray.MouseClick += (s, e) => { if (e.Button == Forms.MouseButtons.Left) overlay.EnterDraw(); };
        }

        static bool IsStartupEnabled()
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey))
                return k != null && k.GetValue("GlassPen") != null;
        }

        static void SetStartup(bool on)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (k == null)
                    return;
                if (on)
                    k.SetValue("GlassPen", "\"" + Process.GetCurrentProcess().MainModule.FileName + "\"");
                else
                    k.DeleteValue("GlassPen", false);
            }
        }

        void ExitApp()
        {
            Native.UnregisterHotKey(messageWindow.Handle, HotkeyId);
            tray.Visible = false;
            tray.Dispose();
            Shutdown();
        }
    }
}
