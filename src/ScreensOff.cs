using System;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Softbox
{
    // Turns every screen off while the computer keeps working. Any key or mouse movement brings them back.
    // Asking Windows to switch the screens off directly counts as pressing the sleep button on many laptops and pauses
    // everything, so this shortens the normal "turn off the screen after" time to a second, then puts it back.
    class ScreensOff : NativeWindow
    {
        static Guid DisplayState = new Guid("6fe69556-704a-47a0-8f24-c28d936fda47");
        const string Ac = "screen-timeout-ac", Dc = "screen-timeout-dc";
        readonly Timer timer = new Timer();
        readonly Settings settings;
        readonly Action ready;
        DateTime asked, sent;
        bool wentDark;
        public bool Active { get; private set; } // true from the click until a screen is back on
        public bool Dark { get; private set; }
        public event Action Changed, Blocked;

        // ready runs just before the screens go dark
        public ScreensOff(Settings s, Action ready)
        {
            settings = s;
            this.ready = ready;
            PutBack(); // left over from a crash
            CreateHandle(new CreateParams());
            Native.RegisterPowerSettingNotification(Handle, ref DisplayState, 0);
            timer.Interval = 100;
            timer.Tick += delegate { Tick(); };
        }

        public void Start()
        {
            asked = DateTime.UtcNow;
            sent = DateTime.MinValue;
            wentDark = false;
            timer.Start();
            Set(true);
        }

        void Tick()
        {
            DateTime now = DateTime.UtcNow;
            if (sent == DateTime.MinValue)
            {
                if ((now - asked).TotalSeconds < 0.5) return; // let the panel close
                ready();
                sent = DateTime.UtcNow;
                Shorten();
            }
            else if (wentDark) { timer.Stop(); PutBack(); }
            else if ((now - sent).TotalSeconds > 20)
            {
                // A playing video, for example, holds the screens on
                timer.Stop(); PutBack(); Set(false);
                if (Blocked != null) Blocked();
            }
        }

        void Shorten()
        {
            uint ac, dc;
            if (!Native.ReadScreenTimeout(out ac, out dc)) return;
            // Written down first, so a crash cannot lose it
            lock (settings.Restore) { settings.Restore[Ac] = ac; settings.Restore[Dc] = dc; }
            settings.Save();
            Native.WriteScreenTimeout(1, 1);
        }

        public void PutBack()
        {
            uint ac, dc;
            lock (settings.Restore) if (!settings.Restore.TryGetValue(Ac, out ac) || !settings.Restore.TryGetValue(Dc, out dc)) return;
            if (!Native.WriteScreenTimeout(ac, dc)) return;
            lock (settings.Restore) { settings.Restore.Remove(Ac); settings.Restore.Remove(Dc); }
            settings.Save();
        }

        void Set(bool on)
        {
            Active = on;
            if (Changed != null) Changed();
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0218 && m.WParam.ToInt64() == 0x8013)
            {
                Guid g = (Guid)Marshal.PtrToStructure(m.LParam, typeof(Guid));
                if (g == DisplayState)
                {
                    int state = Marshal.ReadInt32(m.LParam, 20); // 0 off, 1 on, 2 dimmed
                    Dark = state == 0;
                    if (Active && Dark) wentDark = true;
                    else if (Active && wentDark && state == 1) { timer.Stop(); PutBack(); Set(false); }
                }
            }
            base.WndProc(ref m);
        }
    }
}
