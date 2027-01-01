using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Softbox
{
    // One plain, borderless window per monitor. It never takes focus.
    class LightWindow : Form
    {
        static readonly Cursor Blank = MakeBlank();
        Rectangle area, hole;
        string shape;
        double target;
        bool pointer = true;

        public LightWindow()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            AutoScaleMode = AutoScaleMode.None;
            Text = "Softbox light";
            Opacity = 0;
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                p.ExStyle |= 0x08000000 | 0x80 | 0x8; // no-activate, tool window, topmost
                return p;
            }
        }

        public bool Gone { get { return target == 0 && Opacity <= 0; } }

        public void Apply(Display d, ScreenSettings s, bool hideFromCapture)
        {
            area = d.Bounds;
            BackColor = LightColor.Dim(LightColor.Of(s), s.Brightness);
            target = 1;
            if (!Visible) Show();
            if (Bounds != area) Native.SetWindowPos(Handle, IntPtr.Zero, area.X, area.Y, area.Width, area.Height, 0x4 | Native.SWP_NOACTIVATE);
            Native.SetWindowDisplayAffinity(Handle, hideFromCapture ? 0x11u : 0u);
            SetShape(s);
        }

        void SetShape(ScreenSettings s)
        {
            string key = area.Size + (s.Ring ? s.RingWidth.ToString("0") : "full");
            if (key == shape) return;
            shape = key;
            Region old = Region;
            if (!s.Ring) { hole = Rectangle.Empty; Region = null; }
            else
            {
                int w = (int)(Math.Min(area.Width, area.Height) * s.RingWidth / 100), r = Math.Max(8, w / 2);
                hole = new Rectangle(w, w, area.Width - 2 * w, area.Height - 2 * w);
                r = Math.Min(r, Math.Min(hole.Width, hole.Height) / 2);
                Region region = new Region(new Rectangle(Point.Empty, area.Size));
                using (GraphicsPath p = new GraphicsPath())
                {
                    p.AddArc(hole.X, hole.Y, 2 * r, 2 * r, 180, 90);
                    p.AddArc(hole.Right - 2 * r, hole.Y, 2 * r, 2 * r, 270, 90);
                    p.AddArc(hole.Right - 2 * r, hole.Bottom - 2 * r, 2 * r, 2 * r, 0, 90);
                    p.AddArc(hole.X, hole.Bottom - 2 * r, 2 * r, 2 * r, 90, 90);
                    p.CloseFigure();
                    region.Exclude(p);
                }
                Region = region;
            }
            if (old != null) old.Dispose();
        }

        public void FadeOut() { target = 0; }

        // Called about 60 times a second while anything is lit
        public void Step()
        {
            double o = Opacity;
            if (o < target) Opacity = Math.Min(target, o + 0.1);
            else if (o > target) Opacity = Math.Max(target, o - 0.2);
        }

        public bool Covers(Point p)
        {
            return target > 0 && area.Contains(p) && !hole.Contains(p.X - area.X, p.Y - area.Y);
        }

        public bool PointerVisible
        {
            set { if (pointer != value) { pointer = value; Cursor = value ? Cursors.Default : Blank; } }
        }

        static Cursor MakeBlank()
        {
            using (Bitmap b = new Bitmap(32, 32)) return new Cursor(b.GetHicon());
        }
    }
}
