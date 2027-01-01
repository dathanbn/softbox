using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Softbox
{
    // Developer helper: draws the app icon, renders the real panel to a picture, runs the checks.
    static class Studio
    {
        [STAThread]
        static int Main(string[] a)
        {
            if (a[0] == "icon") { Icon(a[1]); return 0; }
            if (a[0] == "panel") { Panel(a); return 0; }
            if (a[0] == "brightness")
            {
                foreach (Display d in Display.All())
                {
                    uint c, m;
                    bool ok = Booster.Access(d, null, out c, out m);
                    Console.WriteLine(d.Name + " " + d.Bounds + " " + (ok ? c + "/" + m : "no brightness control"));
                }
                return 0;
            }
            if (a[0] == "windows") return Windows();
            if (a[0] == "screensoff") return Dark(int.Parse(a[1]));
            return Checks();
        }

        static Bitmap AppIcon(int n)
        {
            Bitmap b = new Bitmap(n, n);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                float u = n / 64f;
                using (GraphicsPath back = Round(2 * u, 2 * u, 60 * u, 60 * u, 14 * u))
                using (SolidBrush br = new SolidBrush(System.Drawing.Color.FromArgb(23, 62, 122))) g.FillPath(br, back);
                using (GraphicsPath s = Round(12 * u, 16 * u, 40 * u, 27 * u, 4 * u))
                using (SolidBrush br = new SolidBrush(System.Drawing.Color.FromArgb(255, 246, 232))) g.FillPath(br, s);
                using (System.Drawing.Pen p = new System.Drawing.Pen(System.Drawing.Color.FromArgb(255, 246, 232), 4 * u))
                {
                    p.StartCap = p.EndCap = LineCap.Round;
                    g.DrawLine(p, 25 * u, 50 * u, 39 * u, 50 * u);
                }
            }
            return b;
        }

        static GraphicsPath Round(float x, float y, float w, float h, float r)
        {
            GraphicsPath p = new GraphicsPath();
            p.AddArc(x, y, 2 * r, 2 * r, 180, 90); p.AddArc(x + w - 2 * r, y, 2 * r, 2 * r, 270, 90);
            p.AddArc(x + w - 2 * r, y + h - 2 * r, 2 * r, 2 * r, 0, 90); p.AddArc(x, y + h - 2 * r, 2 * r, 2 * r, 90, 90);
            p.CloseFigure();
            return p;
        }

        static void Icon(string path)
        {
            int[] sizes = { 16, 20, 24, 32, 48, 64, 256 };
            using (BinaryWriter w = new BinaryWriter(File.Create(path)))
            {
                List<byte[]> png = new List<byte[]>();
                foreach (int n in sizes) using (MemoryStream m = new MemoryStream()) using (Bitmap b = AppIcon(n)) { b.Save(m, ImageFormat.Png); png.Add(m.ToArray()); }
                w.Write((short)0); w.Write((short)1); w.Write((short)sizes.Length);
                int at = 6 + 16 * sizes.Length;
                for (int i = 0; i < sizes.Length; i++)
                {
                    byte s = (byte)(sizes[i] == 256 ? 0 : sizes[i]);
                    w.Write(s); w.Write(s); w.Write((short)0); w.Write((short)1); w.Write((short)32); w.Write(png[i].Length); w.Write(at);
                    at += png[i].Length;
                }
                foreach (byte[] p in png) w.Write(p);
            }
        }

        // panel out.png scale dark|light command...   uses made-up monitors and a throwaway settings file
        static void Panel(string[] a)
        {
            string tmp = Path.Combine(Path.GetTempPath(), "softbox-panel-" + Guid.NewGuid().ToString("N") + ".txt");
            Settings s = new Settings(tmp);
            s.Boost = false; s.Hotkey = "";
            App app = new App(s);
            app.Displays = new List<Display>();
            app.Displays.Add(Fake("a", "Main monitor", new Rectangle(0, 0, 2560, 1440)));
            app.Displays.Add(Fake("b", "Side monitor", new Rectangle(2560, 0, 1080, 1920)));
            string[] rest = new string[a.Length - 4];
            Array.Copy(a, 4, rest, 0, rest.Length);
            bool on = Array.IndexOf(rest, "lit") >= 0;
            if (Array.IndexOf(rest, "apart") >= 0) s.Together = false;
            Command c = Command.Parse(Array.FindAll(rest, delegate(string t) { return t != "lit" && t != "apart"; }));
            app.Run(c);
            s.Hotkey = "Ctrl+Alt+L";
            Flyout f = new Flyout(app);
            if (on) app.Pretend(); // looks lit without lighting the real monitors
            ((System.Windows.Controls.CheckBox)f.Window.FindName("Boost")).IsChecked = true;
            ((System.Windows.Controls.CheckBox)f.Window.FindName("Startup")).IsChecked = true;
            Flyout.Theme(f.Window, a[3] == "light");
            System.Windows.FrameworkElement root = (System.Windows.FrameworkElement)f.Window.Content;
            f.Window.Left = -5000; f.Window.Show(); f.Window.UpdateLayout();
            double k = double.Parse(a[2]), w = f.Window.ActualWidth, h = f.Window.ActualHeight;
            DrawingVisual v = new DrawingVisual();
            using (DrawingContext dc = v.RenderOpen())
            {
                dc.DrawRectangle(f.Window.Background, null, new System.Windows.Rect(0, 0, w, h));
                dc.DrawRectangle(new VisualBrush(root), null, new System.Windows.Rect(root.Margin.Left, root.Margin.Top, root.ActualWidth, root.ActualHeight));
            }
            RenderTargetBitmap r = new RenderTargetBitmap((int)(w * k), (int)(h * k), 96 * k, 96 * k, PixelFormats.Pbgra32);
            r.Render(v);
            PngBitmapEncoder e = new PngBitmapEncoder();
            e.Frames.Add(BitmapFrame.Create(r));
            using (FileStream o = File.Create(a[1])) e.Save(o);
            app.Shutdown();
            File.Delete(tmp);
        }

        static Display Fake(string id, string name, Rectangle r)
        {
            Display d = new Display();
            d.Id = id; d.Name = name; d.Bounds = r;
            return d;
        }

        static void Wait(int ms)
        {
            DateTime end = DateTime.UtcNow.AddMilliseconds(ms);
            while (DateTime.UtcNow < end) { System.Windows.Forms.Application.DoEvents(); System.Threading.Thread.Sleep(5); }
        }

        // Opens real lights on the real monitors, with a pretend mouse. Works on a locked computer too.
        static int Windows()
        {
            Settings s = new Settings(Path.Combine(Path.GetTempPath(), "softbox-check-" + Guid.NewGuid().ToString("N") + ".txt"));
            s.Boost = false; s.Hotkey = "";
            Point mouse = new Point(-9000, -9000);
            App app = new App(s);
            app.Mouse = delegate { return mouse; };
            List<Display> ds = app.Displays;
            app.Run(Command.Parse(new string[] { "on", "--kelvin", "2700" }));
            Wait(500);
            bool fit = app.lights.Count == ds.Count;
            foreach (Display d in ds)
            {
                LightWindow w = app.lights[d.Id];
                fit &= w.Bounds == d.Bounds && w.Opacity == 1 && w.BackColor.ToArgb() == LightColor.FromKelvin(2700).ToArgb();
                using (Bitmap b = new Bitmap(w.Width, w.Height))
                {
                    w.DrawToBitmap(b, new Rectangle(Point.Empty, w.Size));
                    fit &= b.GetPixel(w.Width / 2, w.Height / 2).ToArgb() == w.BackColor.ToArgb() && b.GetPixel(w.Width - 1, w.Height - 1).ToArgb() == w.BackColor.ToArgb();
                }
            }
            Check("a 2700K light fills every monitor exactly", fit);
            app.Run(Command.Parse(new string[] { "--ring", "15" }));
            Display f = ds[0];
            LightWindow one = app.lights[f.Id];
            Point mid = new Point(f.Bounds.X + f.Bounds.Width / 2, f.Bounds.Y + f.Bounds.Height / 2), edge = new Point(f.Bounds.X + 20, mid.Y);
            Check("ring has an open middle", one.Region != null && !one.Region.IsVisible(f.Bounds.Width / 2, f.Bounds.Height / 2) && one.Region.IsVisible(20, 20) && !one.Covers(mid) && one.Covers(edge));
            mouse = mid; Wait(1700); mouse = new Point(mid.X + 60, mid.Y); Wait(100);
            Check("mouse inside the ring is ignored", app.On);
            mouse = edge; Wait(100);
            Check("mouse on the ring turns it off", !app.On);
            Wait(400);
            Check("windows are gone after the fade", app.lights.Count == 0);
            app.Run(Command.Parse(new string[] { "on", "--full" }));
            Wait(1000); mouse = mid; Wait(100);
            Check("grace period", app.On);
            Wait(600); mouse = new Point(mid.X + 3, mid.Y + 2); Wait(100);
            Check("a tiny bump is ignored", app.On);
            mouse = new Point(mid.X + 30, mid.Y); Wait(100);
            Check("movement turns it off", !app.On);
            if (ds.Count > 1)
            {
                app.Run(Command.Parse(new string[] { "on", "--screen", "2" }));
                mouse = mid; Wait(1700); mouse = new Point(mid.X + 400, mid.Y); Wait(100);
                Check("mouse on an unlit monitor is ignored", app.On && app.lights.Count == 1);
                mouse = new Point(ds[1].Bounds.X + 50, ds[1].Bounds.Y + 300); Wait(100);
                Check("mouse on the lit monitor turns it off", !app.On);
            }
            app.Run(Command.Parse(new string[] { "on", "--stay", "--screen", "all" }));
            Wait(1700); mouse = new Point(mid.X - 300, mid.Y); Wait(100);
            Check("--stay ignores the mouse", app.On);
            System.Windows.Controls.TextBox box = (System.Windows.Controls.TextBox)app.flyout.Window.FindName("Hex");
            box.Text = "#8A2BE2"; Wait(50);
            bool same = true;
            foreach (LightWindow w in app.lights.Values) same &= w.BackColor.ToArgb() == unchecked((int)0xFF8A2BE2);
            Check("typing a hex code lights the screens in that exact color", same && app.lights.Count == ds.Count);
            box.Text = "#8A2"; Wait(50);
            Check("half-typed codes wait", app.lights[f.Id].BackColor.ToArgb() == unchecked((int)0xFF8A2BE2));
            System.Windows.Controls.Button sv = (System.Windows.Controls.Button)app.flyout.Window.FindName("SaveColor");
            System.Windows.Controls.Panel list = (System.Windows.Controls.Panel)app.flyout.Window.FindName("Saved");
            sv.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            Check("Save adds it", s.Colors.Contains("#8A2BE2") && list.Children.Count == 7);
            ((System.Windows.Controls.RadioButton)list.Children[3]).RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Wait(50);
            Check("clicking a saved color uses it", app.lights[f.Id].BackColor.ToArgb() == unchecked((int)0xFF3478F6) && box.Text == "#3478F6");
            System.Windows.Input.MouseButtonEventArgs rc = new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Right);
            rc.RoutedEvent = System.Windows.UIElement.MouseRightButtonUpEvent;
            ((System.Windows.UIElement)list.Children[6]).RaiseEvent(rc);
            Check("right-click removes a saved color", !s.Colors.Contains("#8A2BE2") && list.Children.Count == 6 && app.lights[f.Id].BackColor.ToArgb() == unchecked((int)0xFF3478F6));
            // The panel's own controls
            Flyout p = app.flyout;
            p.Window.Left = -5000; p.Window.Show(); p.Window.UpdateLayout();
            System.Windows.Controls.UserControl field = (System.Windows.Controls.UserControl)p.Window.FindName("Field");
            Func<int, int> lit = delegate(int i) { return app.lights[ds[i].Id].BackColor.ToArgb(); };
            p.Aim(new System.Windows.Point(field.ActualWidth / 3, 0)); Wait(50);
            Check("a third of the way along the color box is pure green", (lit(0) & 0xFF00) >> 8 > 200 && (lit(0) & 0xFF00FF) < 0x080008);
            p.Aim(new System.Windows.Point(field.ActualWidth / 3, field.ActualHeight)); Wait(50);
            Check("its bottom edge is white", (lit(0) & 0xFF) == (lit(0) >> 8 & 0xFF) && (lit(0) & 0xFF) > 200);
            Press(p, "White");
            System.Windows.Controls.Panel marks = (System.Windows.Controls.Panel)p.Window.FindName("Marks");
            foreach (System.Windows.Controls.Button b in marks.Children)
            {
                Click(b); Wait(30);
                Check("the " + b.Content + " mark", s.For(f.Id).Kelvin == int.Parse((string)b.Content) && box.Text == b.Content + "K");
                p.Aim(new System.Windows.Point(System.Windows.Controls.Canvas.GetLeft(b) + 20, 50));
                Check("  sits on the right warmth", s.For(f.Id).Kelvin == int.Parse((string)b.Content));
            }
            if (ds.Count > 1)
            {
                Check("monitors show their real names", p.units[0].Name.Text == ds[0].Name && p.units[1].Name.Text == ds[1].Name);
                Check("synced: both match", lit(0) == lit(1));
                Press(p, "Together"); Wait(30);
                Click(p.units[1].Pick); Press(p, "Tint"); box.Text = "#FF5FA2"; Wait(50);
                Check("sync off: only the chosen monitor changes", lit(1) == unchecked((int)0xFFFF5FA2) && lit(0) == LightColor.Shown(s.For(f.Id)).ToArgb() && !s.For(f.Id).UseColor);
                Press(p, "Ring"); Wait(50);
                Check("shape is separate too", app.lights[ds[1].Id].Region != null && !s.For(f.Id).Ring);
                Press(p, "Together"); Wait(50);
                Check("sync on: both match the chosen one", lit(0) == unchecked((int)0xFFFF5FA2) && lit(1) == lit(0) && s.For(f.Id).Ring);
                Press(p.units[1].Switch); Wait(400);
                Check("one monitor off", app.On && app.lights.Count == 1);
                Press(p.units[0].Switch); Wait(400);
                Check("last monitor off turns the light off", !app.On && app.lights.Count == 0);
                Press(p, "Power"); Wait(100);
                Check("the main switch brings back what was lit", app.On && app.lights.Count == 1 && app.lights.ContainsKey(f.Id));
                app.SetOn(false); Wait(400);
                Press(p.units[1].Switch); Wait(100);
                Check("one switch lights just that monitor", app.On && app.lights.Count == 1 && app.lights.ContainsKey(ds[1].Id));
                app.SetOn(false); Wait(400);
                p.Aim(new System.Windows.Point(10, 10)); Wait(100);
                Check("picking a color turns the light on", app.On);
            }
            Click((System.Windows.Controls.Button)p.Window.FindName("More"));
            Check("Settings opens", ((System.Windows.UIElement)p.Window.FindName("SettingsPage")).IsVisible && !((System.Windows.UIElement)p.Window.FindName("MainPage")).IsVisible);
            Click((System.Windows.Controls.Button)p.Window.FindName("Done"));
            Check("and closes", ((System.Windows.UIElement)p.Window.FindName("MainPage")).IsVisible);
            app.Shutdown();
            return failed;
        }

        static void Click(System.Windows.Controls.Button b) { b.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); }
        static void Press(Flyout p, string name) { Press((System.Windows.Controls.Primitives.ToggleButton)p.Window.FindName(name)); }
        static void Press(System.Windows.Controls.Primitives.ToggleButton b)
        {
            b.IsChecked = b is System.Windows.Controls.RadioButton || b.IsChecked != true;
            b.RaiseEvent(new System.Windows.RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, UIntPtr e);

        // Really turns the screens off for a while, then wakes them with a nudge of the mouse
        static int Dark(int seconds)
        {
            Settings s = new Settings(Path.Combine(Path.GetTempPath(), "softbox-check-" + Guid.NewGuid().ToString("N") + ".txt"));
            s.Boost = false; s.Hotkey = "";
            uint ac0, dc0;
            Native.ReadScreenTimeout(out ac0, out dc0);
            App app = new App(s);
            app.screensOff.Changed += delegate { Console.WriteLine(DateTime.Now.ToString("HH:mm:ss.f") + (app.screensOff.Active ? " asked" : " screens back on")); };
            app.Run(Command.Parse(new string[] { "on" }));
            Wait(500);
            app.Run(Command.Parse(new string[] { "screens-off" }));
            Check("the light goes out first", !app.On);
            DateTime t = DateTime.UtcNow;
            while (!app.screensOff.Dark && (DateTime.UtcNow - t).TotalSeconds < 20) Wait(100);
            Check("screens go dark (" + DateTime.Now.ToString("HH:mm:ss.f") + ")", app.screensOff.Dark);
            Wait(500);
            uint ac, dc;
            Native.ReadScreenTimeout(out ac, out dc);
            Check("your screen timer is put back (" + ac + "/" + dc + " s)", ac == ac0 && dc == dc0 && s.Restore.Count == 0);
            DateTime dark = DateTime.UtcNow, last = dark;
            double gap = 0;
            while ((DateTime.UtcNow - dark).TotalSeconds < seconds && app.screensOff.Active)
            {
                Wait(100);
                gap = Math.Max(gap, (DateTime.UtcNow - last).TotalSeconds);
                last = DateTime.UtcNow;
            }
            Check("stayed dark for " + (int)(DateTime.UtcNow - dark).TotalSeconds + " s", app.screensOff.Dark && app.screensOff.Active);
            Check("never paused (longest gap " + gap.ToString("0.00") + " s)", gap < 2);
            mouse_event(1, 2, 0, 0, UIntPtr.Zero); Wait(100); mouse_event(1, -2, 0, 0, UIntPtr.Zero);
            t = DateTime.UtcNow;
            while (app.screensOff.Active && (DateTime.UtcNow - t).TotalSeconds < 10) Wait(100);
            Check("moving the mouse brings them back", !app.screensOff.Dark && !app.screensOff.Active);
            app.Shutdown();
            return failed;
        }

        static int failed;
        static void Check(string what, bool ok) { Console.WriteLine((ok ? "ok    " : "FAIL  ") + what); if (!ok) failed++; }
        static bool Throws(params string[] a) { try { Command.Parse(a); return false; } catch (FormatException) { return true; } }

        static int Checks()
        {
            System.Drawing.Color c = LightColor.FromKelvin(2700);
            Check("2700K is warm " + c, c.R == 255 && Math.Abs(c.G - 167) < 4 && Math.Abs(c.B - 87) < 4);
            c = LightColor.FromKelvin(6600);
            Check("6600K is white " + c, c.R == 255 && c.G > 250 && c.B > 250);
            bool smooth = true;
            for (int k = 2000; k < 9000; k += 50)
            {
                System.Drawing.Color p = LightColor.FromKelvin(k), q = LightColor.FromKelvin(k + 50);
                smooth &= Math.Abs(p.R - q.R) < 8 && Math.Abs(p.G - q.G) < 8 && Math.Abs(p.B - q.B) < 8;
            }
            Check("warmth slider has no jumps", smooth);
            c = LightColor.Dim(System.Drawing.Color.White, 50);
            Check("50% gives half the light " + c.R, Math.Abs(Math.Pow(c.R / 255.0, 2.2) - 0.5) < 0.01);
            Command m = Command.Parse(new string[] { "on", "--kelvin", "2700K", "--brightness", "80%", "--screen", "1,2", "--stay" });
            Check("command line", m.Verb == "on" && m.Kelvin == 2700 && m.Brightness == 80 && m.Screens.Count == 2 && m.MouseOff == false && Command.Parse(new string[] { "screens-off" }).Verb == "screens-off");
            string tf = Path.GetTempFileName();
            Settings ts = new Settings(tf);
            int wrong = 0;
            Random rnd = new Random(1);
            for (int i = 0; i < 3000; i++)
            {
                string code = "#" + rnd.Next(1, 0x1000000).ToString("X6");
                LightColor.SetHex(ts.For("s" + i), code);
                ts.Colors.Clear();
            }
            ts.Colors.Add("#123456"); ts.Save();
            Settings tr = new Settings(tf);
            rnd = new Random(1);
            for (int i = 0; i < 3000; i++) if (LightColor.HexOf(tr.For("s" + i)) != "#" + rnd.Next(1, 0x1000000).ToString("X6")) wrong++;
            Check("3000 hex codes show exactly, after saving too (" + wrong + " wrong)", wrong == 0);
            Check("saved colors are kept", tr.Colors.Count == 1 && tr.Colors[0] == "#123456");
            File.Delete(tf);
            ScreenSettings one = new ScreenSettings();
            Check("short and bare codes", LightColor.SetHex(one, "#38F") && LightColor.HexOf(one) == "#3388FF" && LightColor.SetHex(one, " 3478f6 ") && LightColor.HexOf(one) == "#3478F6");
            Check("bad codes are refused", !LightColor.SetHex(one, "#12") && !LightColor.SetHex(one, "GGGGGG") && !LightColor.SetHex(one, "") && !LightColor.SetHex(one, "000000") && LightColor.HexOf(one) == "#3478F6");
            Check("bad input is refused", Throws("--kelvin", "99") && Throws("--color", "blue") && Throws("--nope") && Throws("--kelvin"));
            uint mods, vk;
            Check("shortcut", Hotkey.Parse("Ctrl+Alt+L", out mods, out vk) && mods == 3 && vk == 0x4C);
            string f = Path.GetTempFileName();
            Settings s = new Settings(f);
            s.Hotkey = "Ctrl+Shift+5"; s.MouseOff = false; s.For("x#1").Kelvin = 4300; s.For("x#1").Ring = true; s.Restore["x#1"] = 42;
            s.Save();
            Settings t = new Settings(f);
            Check("settings survive a restart", t.Hotkey == "Ctrl+Shift+5" && !t.MouseOff && t.For("x#1").Kelvin == 4300 && t.For("x#1").Ring && t.Restore["x#1"] == 42);
            File.WriteAllText(f, "garbage\n=\nscreen|a=1,2\nscreen|b=1,0,nan,999,x,5,0,9\nrestore|q=-4\n");
            t = new Settings(f);
            Check("a damaged settings file is harmless", t.For("b").Brightness == 100 && t.For("b").Kelvin == 2700 && t.Restore.Count == 0);
            File.Delete(f);
            return failed;
        }
    }
}
