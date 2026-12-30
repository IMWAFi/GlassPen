using System;
using System.IO;
using System.Windows.Input;

namespace GlassPen
{
    // settings.ini next to the executable, e.g.  Hotkey = Alt+Q
    class Settings
    {
        public string Hotkey = "Alt+Q";
        public bool FollowScroll = true;     // drawings follow the page when it is scrolled
        public uint Modifiers;
        public uint VirtualKey;

        public static string FilePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini"); }
        }

        public static Settings Load()
        {
            Settings s = new Settings();
            try
            {
                if (File.Exists(FilePath))
                {
                    foreach (string line in File.ReadAllLines(FilePath))
                    {
                        string[] kv = line.Split(new[] { '=' }, 2);
                        if (kv.Length != 2)
                            continue;
                        string key = kv[0].Trim();
                        if (key.Equals("Hotkey", StringComparison.OrdinalIgnoreCase))
                            s.Hotkey = kv[1].Trim();
                        else if (key.Equals("FollowScroll", StringComparison.OrdinalIgnoreCase))
                            s.FollowScroll = !kv[1].Trim().Equals("false", StringComparison.OrdinalIgnoreCase);
                    }
                }
                else
                    s.Save();
            }
            catch { }
            if (!s.ParseHotkey())
            {
                s.Hotkey = "Alt+Q";
                s.ParseHotkey();
            }
            return s;
        }

        public void Save()
        {
            try
            {
                File.WriteAllText(FilePath,
                    "# GlassPen settings\r\n" +
                    "# Hotkey examples : Alt+Q   Ctrl+Alt+G   Ctrl+Shift+D   Alt+Oem3 (the key left of 1)\r\n" +
                    "Hotkey = " + Hotkey + "\r\n" +
                    "# Drawings follow the page when it is scrolled (true / false)\r\n" +
                    "FollowScroll = " + (FollowScroll ? "true" : "false") + "\r\n");
            }
            catch { }
        }

        bool ParseHotkey()
        {
            Modifiers = 0;
            VirtualKey = 0;
            foreach (string part in Hotkey.Split('+'))
            {
                string p = part.Trim().ToLowerInvariant();
                if (p == "ctrl" || p == "control") Modifiers |= Native.MOD_CONTROL;
                else if (p == "alt") Modifiers |= Native.MOD_ALT;
                else if (p == "shift") Modifiers |= Native.MOD_SHIFT;
                else if (p == "win") Modifiers |= Native.MOD_WIN;
                else
                {
                    try
                    {
                        Key k = (Key)new KeyConverter().ConvertFromInvariantString(part.Trim());
                        VirtualKey = (uint)KeyInterop.VirtualKeyFromKey(k);
                    }
                    catch { return false; }
                }
            }
            return VirtualKey != 0 && Modifiers != 0;
        }
    }
}
