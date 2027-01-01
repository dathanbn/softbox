using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;

namespace Softbox
{
    // The panel that opens from the tray. Layout is in Flyout.xaml.
    class Flyout
    {
        readonly App app;
        public readonly Window Window;
        public IntPtr Handle { get; private set; }
        public bool IsOpen { get; private set; }
        public event Action Dismissed;
        DateTime closedAt;
        bool loading, capturing;
        int selected;
        System.Drawing.Point corner;

        readonly CheckBox power, together, mouseOff, boost, hide, startup;
        readonly RadioButton white, tint, full, ring;
        readonly Slider kelvin, hue, sat, bright, ringWidth;
        readonly Button hotkey;
        readonly TextBlock hotkeyLabel;
        readonly Panel screens, which, saved;
        readonly TextBox hex;
        readonly Button save;

        public Flyout(App a)
        {
            app = a;
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Flyout.xaml"))
                Window = (Window)XamlReader.Load(s);
            Handle = new WindowInteropHelper(Window).EnsureHandle();
            int round = 2;
            Native.DwmSetWindowAttribute(Handle, 33, ref round, 4);

            power = Get<CheckBox>("Power"); together = Get<CheckBox>("Together"); mouseOff = Get<CheckBox>("MouseOff");
            boost = Get<CheckBox>("Boost"); hide = Get<CheckBox>("Hide"); startup = Get<CheckBox>("Startup");
            white = Get<RadioButton>("White"); tint = Get<RadioButton>("Tint"); full = Get<RadioButton>("Full"); ring = Get<RadioButton>("Ring");
            kelvin = Get<Slider>("Kelvin"); hue = Get<Slider>("Hue"); sat = Get<Slider>("Sat"); bright = Get<Slider>("Bright"); ringWidth = Get<Slider>("RingWidth");
            hotkey = Get<Button>("HotkeyButton"); hotkeyLabel = Get<TextBlock>("HotkeyLabel");
            screens = Get<Panel>("Screens"); which = Get<Panel>("Which"); saved = Get<Panel>("Saved"); hex = Get<TextBox>("Hex"); save = Get<Button>("SaveColor");

            power.Click += delegate { app.SetOn(power.IsChecked == true); };
            together.Click += delegate
            {
                app.Settings.Together = together.IsChecked == true;
                if (app.Settings.Together) Edit(delegate { }); else Refresh();
            };
            mouseOff.Click += delegate { app.Settings.MouseOff = mouseOff.IsChecked == true; };
            boost.Click += delegate { app.Settings.Boost = boost.IsChecked == true; app.Apply(); };
            hide.Click += delegate { app.Settings.HideFromCapture = hide.IsChecked == true; app.Apply(); };
            startup.Click += delegate { app.StartsWithWindows = startup.IsChecked == true; };
            white.Checked += delegate { Edit(delegate(ScreenSettings s) { s.UseColor = false; }); };
            tint.Checked += delegate { Edit(delegate(ScreenSettings s) { s.UseColor = true; }); };
            full.Checked += delegate { Edit(delegate(ScreenSettings s) { s.Ring = false; }); };
            ring.Checked += delegate { Edit(delegate(ScreenSettings s) { s.Ring = true; }); };
            Wire(kelvin, 50, delegate(ScreenSettings s, double v) { s.Kelvin = v; });
            Wire(hue, 1, delegate(ScreenSettings s, double v) { s.Hue = v; });
            Wire(sat, 1, delegate(ScreenSettings s, double v) { s.Saturation = v; });
            Wire(bright, 1, delegate(ScreenSettings s, double v) { s.Brightness = v; });
            Wire(ringWidth, 1, delegate(ScreenSettings s, double v) { s.RingWidth = v; });
            foreach (int k in new int[] { 2700, 3200, 4300, 5600 })
            {
                int kk = k;
                Button b = new Button();
                b.Style = (Style)Window.FindResource("Link");
                b.Content = k.ToString(); b.Margin = new Thickness(0, 0, 14, 0);
                b.Click += delegate { Edit(delegate(ScreenSettings s) { s.Kelvin = kk; }); };
                Get<Panel>("Presets").Children.Add(b);
            }
            // Applies as soon as a full code is typed or pasted
            hex.TextChanged += delegate { if (!loading && hex.Text.Trim().TrimStart('#').Length == 6) UseHex(hex.Text); };
            hex.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter) { UseHex(hex.Text); ShowHex(); hex.SelectAll(); } };
            hex.LostKeyboardFocus += delegate { if (IsOpen) { UseHex(hex.Text); ShowHex(); } };
            hex.GotKeyboardFocus += delegate { hex.Dispatcher.BeginInvoke(new Action(hex.SelectAll)); };
            save.Click += delegate
            {
                string c = LightColor.HexOf(Current);
                if (app.Settings.Colors.Count < Settings.MaxColors && !app.Settings.Colors.Contains(c)) app.Settings.Colors.Add(c);
                app.Settings.Save();
                Refresh();
            };
            kelvin.Background = Gradient(8, delegate(double t) { return LightColor.FromKelvin(2000 + 7000 * t); });
            hue.Background = Gradient(12, delegate(double t) { return LightColor.FromHue(360 * t, 100); });

            hotkey.Click += delegate { capturing = true; app.PauseHotkey(); hotkey.Content = "Press keys"; };
            Window.PreviewKeyDown += KeyDown;
            Window.Deactivated += delegate { Close(); };
            Window.Closing += delegate(object s, System.ComponentModel.CancelEventArgs e) { e.Cancel = true; Close(); };
            Window.SizeChanged += delegate { if (IsOpen) Place(); };
            app.Changed += Refresh;
            Refresh();
        }

        T Get<T>(string name) where T : class { return (T)Window.FindName(name); }

        static Brush Gradient(int steps, Func<double, System.Drawing.Color> at)
        {
            LinearGradientBrush g = new LinearGradientBrush();
            g.EndPoint = new Point(1, 0);
            for (int i = 0; i <= steps; i++) g.GradientStops.Add(new GradientStop(ToWpf(at((double)i / steps)), (double)i / steps));
            return g;
        }

        static Color ToWpf(System.Drawing.Color c) { return Color.FromRgb(c.R, c.G, c.B); }

        void Wire(Slider s, double step, Action<ScreenSettings, double> set)
        {
            s.ValueChanged += delegate
            {
                double v = Math.Round(s.Value / step) * step;
                Edit(delegate(ScreenSettings x) { set(x, v); });
            };
            // Press anywhere on the bar and keep dragging
            s.PreviewMouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { s.Focus(); s.CaptureMouse(); Drag(s, e); e.Handled = true; };
            s.PreviewMouseMove += delegate(object o, MouseEventArgs e) { if (s.IsMouseCaptured) Drag(s, e); };
            s.PreviewMouseLeftButtonUp += delegate { s.ReleaseMouseCapture(); };
            s.MouseWheel += delegate(object o, MouseWheelEventArgs e) { s.Value += Math.Sign(e.Delta) * (s.LargeChange / 2); e.Handled = true; };
        }

        static void Drag(Slider s, MouseEventArgs e)
        {
            double t = (e.GetPosition(s).X - 8) / (s.ActualWidth - 16);
            s.Value = s.Minimum + Math.Max(0, Math.Min(1, t)) * (s.Maximum - s.Minimum);
        }

        // Changes the chosen screen, or all of them when they are adjusted together
        void Edit(Action<ScreenSettings> change)
        {
            if (loading || app.Displays.Count == 0) return;
            ScreenSettings cur = Current;
            change(cur);
            if (app.Settings.Together) foreach (Display d in app.Displays) app.For(d).CopyLookFrom(cur);
            app.Apply();
        }

        void UseHex(string text)
        {
            if (!LightColor.SetHex(new ScreenSettings(), text)) return;
            if (string.Equals("#" + text.Trim().TrimStart('#'), LightColor.HexOf(Current), StringComparison.OrdinalIgnoreCase)) return;
            Edit(delegate(ScreenSettings s) { LightColor.SetHex(s, text); });
        }

        void ShowHex()
        {
            bool was = loading;
            loading = true;
            hex.Text = LightColor.HexOf(Current);
            loading = was;
        }

        void ShowSaved(ScreenSettings s)
        {
            string now = LightColor.HexOf(s);
            saved.Children.Clear();
            foreach (string code in app.Settings.Colors)
            {
                string c = code;
                RadioButton b = new RadioButton();
                b.Style = (Style)Window.FindResource("Swatch");
                b.Background = new SolidColorBrush((Color)ColorConverter.ConvertFromString(c));
                b.GroupName = "saved"; b.IsChecked = c == now;
                b.ToolTip = c + "\nRight-click to remove";
                System.Windows.Automation.AutomationProperties.SetName(b, c);
                Action remove = delegate { app.Settings.Colors.Remove(c); app.Settings.Save(); Refresh(); };
                b.Click += delegate { UseHex(c); ShowHex(); };
                b.MouseRightButtonUp += delegate { remove(); };
                b.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Delete) remove(); };
                saved.Children.Add(b);
            }
            save.Visibility = app.Settings.Colors.Contains(now) || app.Settings.Colors.Count >= Settings.MaxColors ? Visibility.Hidden : Visibility.Visible;
        }

        ScreenSettings Current
        {
            get { selected = Math.Max(0, Math.Min(selected, app.Displays.Count - 1)); return app.For(app.Displays[selected]); }
        }

        public void Refresh()
        {
            if (app.Displays.Count == 0) return;
            loading = true;
            bool many = app.Displays.Count > 1;
            screens.Children.Clear();
            which.Children.Clear();
            for (int i = 0; i < app.Displays.Count; i++)
            {
                int n = i;
                Display d = app.Displays[i];
                string label = (i + 1) + "   " + d.Name;
                if (many)
                {
                    CheckBox c = new CheckBox();
                    c.Style = (Style)Window.FindResource("Switch");
                    c.Content = label; c.IsChecked = app.For(d).Enabled;
                    c.Click += delegate { app.For(d).Enabled = c.IsChecked == true; app.Apply(); };
                    screens.Children.Add(c);
                    if (!app.Settings.Together)
                    {
                        RadioButton r = new RadioButton();
                        r.Style = (Style)Window.FindResource("Tab");
                        r.GroupName = "which"; r.Content = "Screen " + (i + 1); r.IsChecked = i == selected;
                        r.Click += delegate { selected = n; Refresh(); };
                        which.Children.Add(r);
                    }
                }
                else
                {
                    TextBlock t = new TextBlock();
                    t.Text = d.Name; t.Margin = new Thickness(0, 4, 0, 4);
                    screens.Children.Add(t);
                }
            }
            together.Visibility = Show(many);

            ScreenSettings s = Current;
            power.IsChecked = app.On; together.IsChecked = app.Settings.Together; mouseOff.IsChecked = app.Settings.MouseOff;
            boost.IsChecked = app.Settings.Boost; hide.IsChecked = app.Settings.HideFromCapture; startup.IsChecked = app.StartsWithWindows;
            white.IsChecked = !s.UseColor; tint.IsChecked = s.UseColor; full.IsChecked = !s.Ring; ring.IsChecked = s.Ring;
            Get<Panel>("WhitePanel").Visibility = Show(!s.UseColor);
            Get<Panel>("TintPanel").Visibility = Show(s.UseColor);
            Get<Panel>("RingPanel").Visibility = Show(s.Ring);
            kelvin.Value = s.Kelvin; hue.Value = s.Hue; sat.Value = s.Saturation; bright.Value = s.Brightness; ringWidth.Value = s.RingWidth;
            Get<TextBlock>("KelvinText").Text = s.Kelvin.ToString("0") + "K";
            Get<TextBlock>("HueText").Text = s.Hue.ToString("0") + "°";
            Get<TextBlock>("SatText").Text = s.Saturation.ToString("0") + "%";
            Get<TextBlock>("BrightText").Text = s.Brightness.ToString("0") + "%";
            Get<TextBlock>("RingText").Text = s.RingWidth.ToString("0") + "%";
            if (!hex.IsKeyboardFocused) hex.Text = LightColor.HexOf(s); // never rewrite what is being typed
            ShowSaved(s);
            sat.Background = Gradient(4, delegate(double t) { return LightColor.FromHue(s.Hue, 100 * t); });
            bright.Background = Gradient(6, delegate(double t) { return LightColor.Dim(LightColor.Of(s), 100 * t); });
            if (!capturing) hotkey.Content = app.Settings.Hotkey.Length > 0 ? app.Settings.Hotkey.Replace("+", " + ") : "None";
            hotkeyLabel.Text = app.HotkeyTaken ? "Shortcut (used by another app)" : "Shortcut";
            loading = false;
        }

        static Visibility Show(bool b) { return b ? Visibility.Visible : Visibility.Collapsed; }

        void KeyDown(object sender, KeyEventArgs e)
        {
            Key k = e.Key == Key.System ? e.SystemKey : e.Key;
            if (!capturing) { if (k == Key.Escape) Close(); return; }
            e.Handled = true;
            if (k >= Key.LeftShift && k <= Key.RightAlt || k == Key.LWin || k == Key.RWin) return;
            string text = "";
            ModifierKeys m = Keyboard.Modifiers;
            if ((m & ModifierKeys.Control) != 0) text += "Ctrl+";
            if ((m & ModifierKeys.Alt) != 0) text += "Alt+";
            if ((m & ModifierKeys.Shift) != 0) text += "Shift+";
            if (k == Key.Escape) text = app.Settings.Hotkey;
            else if (k == Key.Back || k == Key.Delete) text = "";
            else
            {
                // A bare letter would stop you typing it anywhere else
                bool functionKey = k >= Key.F1 && k <= Key.F24;
                if (!functionKey && (m & (ModifierKeys.Control | ModifierKeys.Alt)) == 0) return;
                string name = ((System.Windows.Forms.Keys)KeyInterop.VirtualKeyFromKey(k)).ToString();
                text += name.Length == 2 && name[0] == 'D' ? name.Substring(1) : name;
            }
            capturing = false;
            app.SetHotkey(text);
            Refresh();
        }

        public void Toggle(System.Drawing.Point near)
        {
            // Clicking the tray icon closes the panel first, so don't reopen it with the same click
            if (!IsOpen && (DateTime.UtcNow - closedAt).TotalMilliseconds > 300) Open(near);
        }

        public void Open(System.Drawing.Point near)
        {
            Theme(Window, Tray.LightTheme("AppsUseLightTheme"));
            corner = near;
            IsOpen = true;
            Refresh();
            Window.Show();
            Place();
            Window.Activate();
            Native.SetForegroundWindow(Handle);
        }

        // Bottom right of the screen the pointer is on, next to the clock
        void Place()
        {
            System.Drawing.Rectangle a = System.Windows.Forms.Screen.FromPoint(corner).WorkingArea;
            double scale = Native.DpiAt(corner.X, corner.Y) / 96.0;
            int w = (int)(Window.ActualWidth * scale), h = (int)(Window.ActualHeight * scale), gap = (int)(12 * scale);
            Native.SetWindowPos(Handle, Native.HWND_TOPMOST, a.Right - w - gap, Math.Max(a.Top, a.Bottom - h - gap), 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
        }

        public void Close()
        {
            if (!IsOpen) return;
            IsOpen = false;
            if (capturing) { capturing = false; app.SetHotkey(app.Settings.Hotkey); }
            closedAt = DateTime.UtcNow;
            Window.Hide();
            if (Dismissed != null) Dismissed();
        }

        public static void Theme(Window w, bool light)
        {
            string[] names = { "Back", "Ink", "Soft", "Line", "Accent", "Off" };
            string[] dark = { "#1D1E21", "#F2F3F5", "#A3A7AE", "#33353A", "#5AA2FF", "#55585F" };
            string[] day = { "#FBFBFC", "#1B1C1F", "#5E636B", "#E1E3E7", "#1666D8", "#A9AEB6" };
            for (int i = 0; i < names.Length; i++)
                w.Resources[names[i]] = new SolidColorBrush((Color)ColorConverter.ConvertFromString((light ? day : dark)[i]));
            int d = light ? 0 : 1;
            Native.DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref d, 4);
        }
    }
}
