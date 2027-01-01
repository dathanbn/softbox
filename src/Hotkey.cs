using System;
using System.Collections.Generic;
using System.Windows.Forms;

namespace Softbox
{
    class Hotkey : NativeWindow
    {
        public event Action Pressed;
        bool active;

        public Hotkey() { CreateHandle(new CreateParams()); }

        // Empty text means no shortcut. False means another app already owns it.
        public bool Set(string text)
        {
            if (active) { Native.UnregisterHotKey(Handle, 1); active = false; }
            if (text.Length == 0) return true;
            uint mods, vk;
            if (!Parse(text, out mods, out vk)) return false;
            active = Native.RegisterHotKey(Handle, 1, mods | 0x4000, vk); // no auto-repeat
            return active;
        }

        public static bool Parse(string text, out uint mods, out uint vk)
        {
            mods = vk = 0;
            foreach (string part in text.Split('+'))
            {
                if (part == "Alt") mods |= 1;
                else if (part == "Ctrl") mods |= 2;
                else if (part == "Shift") mods |= 4;
                else if (part == "Win") mods |= 8;
                else
                {
                    string n = part.Length == 1 && char.IsDigit(part[0]) ? "D" + part : part;
                    Keys k;
                    if (!Enum.TryParse<Keys>(n, out k)) return false;
                    vk = (uint)k;
                }
            }
            return vk != 0;
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY && Pressed != null) Pressed();
            base.WndProc(ref m);
        }
    }
}
