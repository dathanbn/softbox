using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Softbox
{
    class App
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        public readonly Settings Settings;
        public List<Display> Displays = Display.All();
        public bool On { get; private set; }
        public bool HotkeyTaken { get; private set; }
        public event Action Changed;

        // Replaceable so the checks can move a pretend mouse
        public Func<Point> Mouse = delegate { return Cursor.Position; };
        internal readonly Dictionary<string, LightWindow> lights = new Dictionary<string, LightWindow>();
        readonly Booster booster;
        readonly Hotkey hotkey = new Hotkey();
        readonly Timer timer = new Timer();
        readonly Tray tray;
        internal readonly ScreensOff screensOff;
        internal readonly Flyout flyout;
        Point lastMouse, anchor;
        DateTime lastMove, armAt;
        bool anchored;

        public App(Settings s)
        {
            Settings = s;
            booster = new Booster(s);
            booster.Set(new List<Display>(), Displays); // puts back anything left over from a crash
            flyout = new Flyout(this);
            flyout.Dismissed += delegate { Settings.Save(); Arm(); RaiseLights(); };
            tray = new Tray(this, flyout);
            screensOff = new ScreensOff(s, delegate { booster.Finish(4000); }); // a dark monitor can't take its brightness back
            screensOff.Changed += KeepAwake;
            screensOff.Blocked += delegate { tray.Say("The screens stayed on", "Another app is keeping them on. Pause any video, then try again."); };
            hotkey.Pressed += Toggle;
            HotkeyTaken = !hotkey.Set(s.Hotkey);
            timer.Interval = 15;
            timer.Tick += delegate { Tick(); };
            SystemEvents.DisplaySettingsChanged += delegate { Displays = Display.All(); Apply(); };
        }

        public ScreenSettings For(Display d) { return Settings.For(d.Id); }
        internal void Pretend() { On = true; if (Changed != null) Changed(); } // for drawing the panel
        public void OpenFlyout() { flyout.Open(Cursor.Position); }
        public void Toggle() { SetOn(!On); }

        public void TurnScreensOff()
        {
            flyout.Close();
            if (On) SetOn(false);
            screensOff.Start();
        }

        // Lit screens stay on. Screens turned off here stay dark, but the computer may not sleep.
        void KeepAwake()
        {
            bool lit = On && Displays.Exists(delegate(Display d) { return For(d).Enabled; });
            Native.SetThreadExecutionState(0x80000000u | (lit ? 3u : screensOff.Active ? 1u : 0u));
        }

        public void SetOn(bool on)
        {
            if (on && !Displays.Exists(delegate(Display d) { return For(d).Enabled; }))
                foreach (Display d in Displays) For(d).Enabled = true;
            On = on;
            Arm();
            Apply();
        }

        // Pushes the current settings to every screen
        public void Apply()
        {
            List<Display> lit = new List<Display>();
            foreach (Display d in Displays) if (On && For(d).Enabled) lit.Add(d);

            foreach (KeyValuePair<string, LightWindow> p in lights)
                if (!lit.Exists(delegate(Display d) { return d.Id == p.Key; })) p.Value.FadeOut();
            foreach (Display d in lit)
            {
                LightWindow w;
                bool isNew = !lights.TryGetValue(d.Id, out w);
                if (isNew)
                {
                    w = lights[d.Id] = new LightWindow();
                    w.Click += delegate { OpenFlyout(); };
                }
                w.Apply(d, For(d), Settings.HideFromCapture);
                if (isNew) RaiseLights();
            }
            booster.Set(Settings.Boost ? lit : new List<Display>(), Displays);
            KeepAwake();
            if (lights.Count > 0) timer.Start();
            if (Changed != null) Changed();
        }

        void RaiseLights()
        {
            IntPtr after = flyout.IsOpen ? flyout.Handle : Native.HWND_TOPMOST;
            foreach (LightWindow w in lights.Values)
                Native.SetWindowPos(w.Handle, after, 0, 0, 0, 0, Native.SWP_NOMOVE | Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        // Gives you a moment to let go of the mouse before movement counts
        void Arm()
        {
            armAt = DateTime.UtcNow.AddSeconds(1.5);
            anchored = false;
        }

        void Tick()
        {
            List<string> gone = new List<string>();
            foreach (KeyValuePair<string, LightWindow> p in lights)
            {
                p.Value.Step();
                if (p.Value.Gone) gone.Add(p.Key);
            }
            foreach (string id in gone) { lights[id].Dispose(); lights.Remove(id); }
            if (lights.Count == 0) { timer.Stop(); return; }

            Point m = Mouse();
            DateTime now = DateTime.UtcNow;
            if (m != lastMouse) { lastMouse = m; lastMove = now; }
            bool show = flyout.IsOpen || (now - lastMove).TotalSeconds < 1.5;
            foreach (LightWindow w in lights.Values) w.PointerVisible = show;

            if (!On || !Settings.MouseOff || flyout.IsOpen || tray.MenuOpen || now < armAt) return;
            if (!anchored) { anchor = m; anchored = true; return; }
            bool touching = false;
            foreach (LightWindow w in lights.Values) touching |= w.Covers(m);
            if (!touching) anchor = m; // moving on an unlit screen is fine
            else if (Math.Abs(m.X - anchor.X) + Math.Abs(m.Y - anchor.Y) > 8) SetOn(false);
        }

        public bool SetHotkey(string text)
        {
            Settings.Hotkey = text;
            HotkeyTaken = !hotkey.Set(text);
            Settings.Save();
            return !HotkeyTaken;
        }

        public void PauseHotkey() { hotkey.Set(""); }

        public bool StartsWithWindows
        {
            get { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Softbox") != null; }
            set
            {
                using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
                    if (value) k.SetValue("Softbox", "\"" + Application.ExecutablePath + "\" background");
                    else k.DeleteValue("Softbox", false);
            }
        }

        public void Run(Command c)
        {
            if (c.Verb == "quit") { Quit(); return; }
            for (int i = 0; i < Displays.Count; i++)
            {
                ScreenSettings s = For(Displays[i]);
                bool named = c.Screens != null && c.Screens.Count > 0;
                if (c.Screens != null) s.Enabled = !named || c.Screens.Contains(i + 1);
                if (named && !s.Enabled && !Settings.Together) continue;
                if (c.Kelvin.HasValue) { s.Kelvin = c.Kelvin.Value; s.UseColor = false; }
                if (c.Color != null) LightColor.SetHex(s, c.Color);
                if (c.Brightness.HasValue) s.Brightness = c.Brightness.Value;
                if (c.Ring.HasValue) { s.Ring = true; s.RingWidth = c.Ring.Value; }
                if (c.Full) s.Ring = false;
            }
            if (c.MouseOff.HasValue) Settings.MouseOff = c.MouseOff.Value;
            if (c.Verb == "on") SetOn(true);
            else if (c.Verb == "off") SetOn(false);
            else if (c.Verb == "toggle") Toggle();
            else if (c.Verb == "screens-off") TurnScreensOff();
            else Apply();
            if (c.Verb == "open") OpenFlyout();
            Settings.Save();
        }

        public void Shutdown()
        {
            On = false;
            screensOff.PutBack();
            Settings.Save();
            booster.Set(new List<Display>(), Displays);
            booster.Finish(4000);
            tray.Dispose();
        }

        public void Quit()
        {
            Shutdown();
            System.Windows.Application.Current.Shutdown();
        }
    }
}
