using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Softbox
{
    class Tray : IDisposable
    {
        readonly App app;
        readonly NotifyIcon icon = new NotifyIcon();
        readonly MenuItem power;
        string drawn;
        public bool MenuOpen { get; private set; }

        public Tray(App a, Flyout flyout)
        {
            app = a;
            power = new MenuItem("Turn on", delegate { app.Toggle(); });
            MenuItem startup = new MenuItem("Start with Windows", delegate { app.StartsWithWindows = !app.StartsWithWindows; });
            ContextMenu menu = new ContextMenu(new MenuItem[] {
                power, new MenuItem("Turn screens off", delegate { app.TurnScreensOff(); }), new MenuItem("Settings", delegate { app.OpenFlyout(); }), new MenuItem("-"),
                startup, new MenuItem("Quit Softbox", delegate { app.Quit(); }) });
            menu.Popup += delegate { MenuOpen = true; power.Text = app.On ? "Turn off" : "Turn on"; startup.Checked = app.StartsWithWindows; };
            menu.Collapse += delegate { MenuOpen = false; };
            icon.ContextMenu = menu;
            icon.MouseUp += delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left) flyout.Toggle(Cursor.Position);
                else if (e.Button == MouseButtons.Middle) app.Toggle();
            };
            app.Changed += Draw;
            SystemEvents.UserPreferenceChanged += delegate { Draw(); };
            Draw();
            icon.Visible = true;
        }

        public static bool LightTheme(string value)
        {
            using (RegistryKey k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize"))
                return k != null && Convert.ToInt32(k.GetValue(value, 0)) == 1;
        }

        // A little monitor: outlined when off, filled with the light's own color when on
        void Draw()
        {
            bool light = LightTheme("SystemUsesLightTheme");
            Color fill = Color.Empty;
            if (app.On) foreach (Display d in app.Displays) if (app.For(d).Enabled) { fill = LightColor.Of(app.For(d)); break; }
            int size = SystemInformation.SmallIconSize.Width;
            string key = light + "|" + fill + size;
            if (key == drawn) return;
            drawn = key;
            icon.Text = app.On ? "Softbox: on" : "Softbox: off";
            using (Bitmap b = Glyph(size, light ? Color.Black : Color.White, fill))
            {
                IntPtr h = b.GetHicon();
                Icon old = icon.Icon;
                using (Icon tmp = Icon.FromHandle(h)) icon.Icon = (Icon)tmp.Clone();
                Native.DestroyIcon(h);
                if (old != null) old.Dispose();
            }
        }

        public static Bitmap Glyph(int size, Color ink, Color fill)
        {
            Bitmap b = new Bitmap(size, size);
            using (Graphics g = Graphics.FromImage(b))
            using (GraphicsPath p = new GraphicsPath())
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float u = size / 16f, r = 2.4f * u;
                RectangleF q = new RectangleF(1.5f * u, 2.5f * u, 13 * u, 9 * u);
                p.AddArc(q.X, q.Y, r, r, 180, 90); p.AddArc(q.Right - r, q.Y, r, r, 270, 90);
                p.AddArc(q.Right - r, q.Bottom - r, r, r, 0, 90); p.AddArc(q.X, q.Bottom - r, r, r, 90, 90);
                p.CloseFigure();
                if (!fill.IsEmpty) using (SolidBrush f = new SolidBrush(fill)) g.FillPath(f, p);
                using (Pen pen = new Pen(ink, 1.15f * u))
                {
                    pen.StartCap = pen.EndCap = LineCap.Round;
                    g.DrawPath(pen, p);
                    g.DrawLine(pen, 5.5f * u, 14.2f * u, 10.5f * u, 14.2f * u);
                }
            }
            return b;
        }

        public void Say(string title, string text) { icon.ShowBalloonTip(8000, title, text, ToolTipIcon.None); }

        public void Dispose() { icon.Visible = false; icon.Dispose(); }
    }
}
