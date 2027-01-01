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
        readonly Slider bright, ringWidth;
        readonly Button hotkey;
        readonly TextBlock hotkeyLabel;
        readonly Panel screens, saved, marks;
        readonly UserControl field;
        readonly FrameworkElement puck;
        internal readonly List<Unit> units = new List<Unit>();
        string built;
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
            bright = Get<Slider>("Bright"); ringWidth = Get<Slider>("RingWidth");
            hotkey = Get<Button>("HotkeyButton"); hotkeyLabel = Get<TextBlock>("HotkeyLabel");
            screens = Get<Panel>("Screens"); marks = Get<Panel>("Marks"); field = Get<UserControl>("Field"); puck = Get<FrameworkElement>("Puck"); saved = Get<Panel>("Saved"); hex = Get<TextBox>("Hex"); save = Get<Button>("SaveColor");

            power.Click += delegate { app.SetOn(power.IsChecked == true); };
            together.Click += delegate
            {
                app.Settings.Together = together.IsChecked == true;
                if (app.Settings.Together) Edit(delegate { }); else Refresh();
            };
            mouseOff.Click += delegate { app.Settings.MouseOff = mouseOff.IsChecked == true; };
            boost.Click += delegate { app.Settings.Boost = boost.IsChecked == true; app.Apply(); };
            hide.Click += delegate { app.Settings.HideFromCapture = hide.IsChecked == true; app.Apply(); };
            Get<Button>("ScreensOff").Click += delegate { app.TurnScreensOff(); };
            startup.Click += delegate { app.StartsWithWindows = startup.IsChecked == true; };
            white.Checked += delegate { Edit(delegate(ScreenSettings s) { s.UseColor = false; }); };
            tint.Checked += delegate { Edit(delegate(ScreenSettings s) { s.UseColor = true; }); };
            full.Checked += delegate { Edit(delegate(ScreenSettings s) { s.Ring = false; }); };
            ring.Checked += delegate { Edit(delegate(ScreenSettings s) { s.Ring = true; }); };
            Wire(bright, 1, delegate(ScreenSettings s, double v) { s.Brightness = v; });
            Wire(ringWidth, 1, delegate(ScreenSettings s, double v) { s.RingWidth = v; });
            foreach (int k in new int[] { 2700, 3200, 4300, 5600 })
            {
                int kk = k;
                Button b = new Button();
                b.Style = (Style)Window.FindResource("Mark");
                b.Content = k.ToString(); b.Width = 40;
                System.Windows.Automation.AutomationProperties.SetName(b, k + "K");
                b.Click += delegate { Wake(); Edit(delegate(ScreenSettings s) { s.Kelvin = kk; s.UseColor = false; }); };
                marks.Children.Add(b);
            }
            field.MouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { field.Focus(); field.CaptureMouse(); Aim(e.GetPosition(field)); e.Handled = true; };
            field.MouseMove += delegate(object o, MouseEventArgs e) { if (field.IsMouseCaptured) Aim(e.GetPosition(field)); };
            field.MouseLeftButtonUp += delegate { field.ReleaseMouseCapture(); };
            field.KeyDown += Nudge;
            field.SizeChanged += delegate { PlacePuck(); };
            Get<Button>("More").Click += delegate { Page(true); };
            Get<Button>("Done").Click += delegate { Page(false); };
            Version ver = Assembly.GetExecutingAssembly().GetName().Version;
            Get<TextBlock>("VersionText").Text = "Softbox " + ver.Major + "." + ver.Minor;
            // Applies as soon as a full code is typed or pasted
            hex.TextChanged += delegate { if (!loading && hex.Text.Trim().TrimStart('#').Length == 6) UseHex(hex.Text); };
            hex.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Enter) { UseTone(hex.Text); ShowTone(); hex.SelectAll(); } };
            hex.LostKeyboardFocus += delegate { if (IsOpen) { UseTone(hex.Text); ShowTone(); } };
            hex.GotKeyboardFocus += delegate { hex.Dispatcher.BeginInvoke(new Action(hex.SelectAll)); };
            save.Click += delegate
            {
                string c = LightColor.HexOf(Current);
                if (app.Settings.Colors.Count < Settings.MaxColors && !app.Settings.Colors.Contains(c)) app.Settings.Colors.Add(c);
                app.Settings.Save();
                Refresh();
            };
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

        // White light is laid out the way lighting people measure it, so warm tones get the room they need
        const double Warm = 1e6 / 2000, Cool = 1e6 / 9000;
        static double KelvinToX(double k) { return (Warm - 1e6 / k) / (Warm - Cool); }
        static double XToKelvin(double x) { return 1e6 / (Warm - x * (Warm - Cool)); }

        // Point at the light you want: white runs warm to cool, color runs around the wheel with pale tones at the bottom
        internal void Aim(Point p)
        {
            double x = Clamp(p.X / field.ActualWidth, 0, 1), y = Clamp(p.Y / field.ActualHeight, 0, 1);
            Wake();
            if (!Current.UseColor) Edit(delegate(ScreenSettings s) { s.Kelvin = Clamp(Math.Round(XToKelvin(x) / 50) * 50, 2000, 9000); });
            else Edit(delegate(ScreenSettings s) { s.Hue = Math.Round(x * 359.9, 1); s.Saturation = Math.Round(100 * (1 - y), 1); });
        }

        void Nudge(object sender, KeyEventArgs e)
        {
            int x = e.Key == Key.Right ? 1 : e.Key == Key.Left ? -1 : 0, y = e.Key == Key.Up ? 1 : e.Key == Key.Down ? -1 : 0;
            if (x == 0 && y == 0) return;
            e.Handled = true;
            if (!Current.UseColor) Edit(delegate(ScreenSettings s) { s.Kelvin = Clamp(s.Kelvin + (x + y) * 100, 2000, 9000); });
            else Edit(delegate(ScreenSettings s) { s.Hue = Clamp(s.Hue + 3 * x, 0, 359.9); s.Saturation = Clamp(s.Saturation + 3 * y, 0, 100); });
        }

        static double Clamp(double v, double lo, double hi) { return Math.Max(lo, Math.Min(hi, v)); }

        // Choosing a light while everything is off turns it on
        void Wake()
        {
            if (app.On || app.Displays.Count == 0) return;
            if (!app.Settings.Together) Current.Enabled = true;
            app.SetOn(true);
        }

        void PlacePuck()
        {
            if (app.Displays.Count == 0) return;
            ScreenSettings s = Current;
            Canvas.SetLeft(puck, field.ActualWidth * (s.UseColor ? s.Hue / 360 : KelvinToX(s.Kelvin)));
            Canvas.SetTop(puck, field.ActualHeight * (s.UseColor ? 1 - s.Saturation / 100 : 0.4));
            foreach (Button b in marks.Children) Canvas.SetLeft(b, field.ActualWidth * KelvinToX(int.Parse((string)b.Content)) - 20);
        }

        void Page(bool settings)
        {
            Get<Panel>("MainPage").Visibility = Show(!settings);
            Get<Panel>("SettingsPage").Visibility = Show(settings);
        }

        // The box takes a hex code, or a warmth such as 2700K when the light is white
        void UseTone(string text)
        {
            double k;
            if (!Current.UseColor && double.TryParse(text.Trim().TrimEnd('k', 'K'), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out k))
            {
                if (k != Current.Kelvin) Edit(delegate(ScreenSettings s) { s.Kelvin = Clamp(k, 2000, 9000); });
            }
            else UseHex(text);
        }

        string Tone(ScreenSettings s) { return s.UseColor ? LightColor.HexOf(s) : s.Kelvin.ToString("0") + "K"; }

        void UseHex(string text)
        {
            if (!LightColor.SetHex(new ScreenSettings(), text)) return;
            if (Current.UseColor && string.Equals("#" + text.Trim().TrimStart('#'), LightColor.HexOf(Current), StringComparison.OrdinalIgnoreCase)) return;
            Edit(delegate(ScreenSettings s) { LightColor.SetHex(s, text); });
        }

        void ShowTone()
        {
            bool was = loading;
            loading = true;
            hex.Text = Tone(Current);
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
                b.Click += delegate { Wake(); UseHex(c); ShowTone(); };
                b.MouseRightButtonUp += delegate { remove(); };
                b.KeyDown += delegate(object o, KeyEventArgs e) { if (e.Key == Key.Delete) remove(); };
                saved.Children.Add(b);
            }
            save.Visibility = !s.UseColor || app.Settings.Colors.Contains(now) || app.Settings.Colors.Count >= Settings.MaxColors ? Visibility.Hidden : Visibility.Visible;
        }

        ScreenSettings Current
        {
            get { selected = Math.Max(0, Math.Min(selected, app.Displays.Count - 1)); return app.For(app.Displays[selected]); }
        }

        // One picture per monitor, drawn to its real shape
        internal class Unit
        {
            public Display Display;
            public Button Pick;
            public Border Outline, Frame, Face;
            public TextBlock Name;
            public CheckBox Switch;
            public double Short;
            public System.Windows.Media.Effects.DropShadowEffect Glow;
        }

        void BuildScreens()
        {
            string key = "";
            foreach (Display d in app.Displays) key += d.Id + d.Name + d.Bounds + "|";
            if (key == built) return;
            built = key;
            units.Clear();
            screens.Children.Clear();
            int count = app.Displays.Count;
            double wide = 0, tall = 0, room = 328.0 / count;
            foreach (Display d in app.Displays) { wide = Math.Max(wide, d.Bounds.Width); tall = Math.Max(tall, d.Bounds.Height); }
            double k = Math.Min(Math.Min(150, room - 18) / wide, 104 / tall);
            foreach (Display each in app.Displays)
            {
                Display d = each;
                Unit u = new Unit();
                int n = units.Count;
                u.Display = d;
                u.Short = Math.Min(d.Bounds.Width, d.Bounds.Height) * k;
                u.Face = new Border();
                u.Face.Width = d.Bounds.Width * k; u.Face.Height = d.Bounds.Height * k; u.Face.CornerRadius = new CornerRadius(2);
                u.Glow = new System.Windows.Media.Effects.DropShadowEffect();
                u.Glow.ShadowDepth = 0;
                u.Frame = new Border();
                u.Frame.BorderThickness = new Thickness(3); u.Frame.CornerRadius = new CornerRadius(4); u.Frame.Child = u.Face;
                u.Frame.SetResourceReference(Border.BorderBrushProperty, "Frame");
                u.Frame.SetResourceReference(Border.BackgroundProperty, "Glass");
                u.Outline = new Border();
                u.Outline.BorderThickness = new Thickness(2); u.Outline.CornerRadius = new CornerRadius(8);
                u.Frame.Margin = new Thickness(5);
                Grid picture = new Grid();
                picture.Children.Add(u.Frame); picture.Children.Add(u.Outline); // the outline stays crisp on top of the glow
                u.Pick = new Button();
                u.Pick.Style = (Style)Window.FindResource("Picture");
                u.Pick.Content = picture;
                System.Windows.Automation.AutomationProperties.SetName(u.Pick, "Choose " + d.Name);
                u.Pick.Click += delegate { if (app.Settings.Together) return; selected = n; Refresh(); };

                u.Name = new TextBlock();
                u.Name.Text = d.Name; u.Name.FontSize = 12; u.Name.VerticalAlignment = VerticalAlignment.Center;
                u.Name.TextTrimming = TextTrimming.CharacterEllipsis; u.Name.ToolTip = d.Name;
                u.Name.MaxWidth = count > 2 ? room - 8 : room - 50;
                StackPanel caption = new StackPanel();
                caption.Orientation = count > 2 ? Orientation.Vertical : Orientation.Horizontal;
                caption.HorizontalAlignment = HorizontalAlignment.Center;
                caption.Children.Add(u.Name);
                if (count > 1)
                {
                    u.Switch = new CheckBox();
                    u.Switch.Style = (Style)Window.FindResource("Switch");
                    u.Switch.Margin = new Thickness(0, 4, 0, 4);
                    System.Windows.Automation.AutomationProperties.SetName(u.Switch, d.Name);
                    u.Switch.Click += delegate { Flip(d); };
                    caption.Children.Add(u.Switch);
                }
                StackPanel all = new StackPanel();
                all.MinWidth = Math.Min(room, 150); all.VerticalAlignment = VerticalAlignment.Bottom;
                all.Children.Add(u.Pick); all.Children.Add(caption);
                screens.Children.Add(all);
                units.Add(u);
            }
        }

        // The switch under one monitor
        void Flip(Display d)
        {
            if (!app.On)
            {
                foreach (Display o in app.Displays) app.For(o).Enabled = o.Id == d.Id;
                app.SetOn(true);
                return;
            }
            bool others = app.Displays.Exists(delegate(Display o) { return o.Id != d.Id && app.For(o).Enabled; });
            if (app.For(d).Enabled && !others) { app.SetOn(false); return; } // stays chosen, so the main switch brings it back
            app.For(d).Enabled = !app.For(d).Enabled;
            app.Apply();
        }

        public void Refresh()
        {
            if (app.Displays.Count == 0) return;
            loading = true;
            BuildScreens();
            ScreenSettings s = Current;
            bool many = units.Count > 1, sync = app.Settings.Together;
            Color spill = Colors.Transparent;
            for (int i = 0; i < units.Count; i++)
            {
                Unit u = units[i];
                ScreenSettings x = app.For(u.Display);
                bool on = app.On && x.Enabled, picked = many && !sync && i == selected;
                Color c = ToWpf(LightColor.Shown(x));
                u.Face.BorderThickness = new Thickness(x.Ring ? Math.Round(u.Short * x.RingWidth / 100) : 0);
                u.Face.BorderBrush = on ? new SolidColorBrush(c) : Brushes.Transparent;
                u.Face.Background = on && !x.Ring ? new SolidColorBrush(c) : Brushes.Transparent;
                u.Glow.Color = Color.FromRgb((byte)(c.R + (255 - c.R) * 0.3), (byte)(c.G + (255 - c.G) * 0.3), (byte)(c.B + (255 - c.B) * 0.3)); u.Glow.BlurRadius = 14 + x.Brightness * 0.26; u.Glow.Opacity = 0.85;
                u.Frame.Effect = on ? u.Glow : null;
                if (picked) u.Outline.SetResourceReference(Border.BorderBrushProperty, "Accent"); else u.Outline.BorderBrush = Brushes.Transparent;
                u.Name.SetResourceReference(TextBlock.ForegroundProperty, picked || sync || !many ? "Ink" : "Soft");
                u.Pick.IsEnabled = many && !sync;
                if (u.Switch != null) u.Switch.IsChecked = on;
                if (on && spill.A == 0) spill = Color.FromArgb((byte)(26 + x.Brightness * 0.4), c.R, c.G, c.B);
            }
            RadialGradientBrush wash = new RadialGradientBrush(spill, Color.FromArgb(0, spill.R, spill.G, spill.B));
            wash.Center = wash.GradientOrigin = new Point(0.5, 0.4); wash.RadiusX = 0.7; wash.RadiusY = 0.6;
            Get<System.Windows.Shapes.Rectangle>("Spill").Fill = wash;

            together.Visibility = Show(many);
            power.IsChecked = app.On; together.IsChecked = sync; mouseOff.IsChecked = app.Settings.MouseOff;
            boost.IsChecked = app.Settings.Boost; hide.IsChecked = app.Settings.HideFromCapture; startup.IsChecked = app.StartsWithWindows;
            white.IsChecked = !s.UseColor; tint.IsChecked = s.UseColor; full.IsChecked = !s.Ring; ring.IsChecked = s.Ring;
            Get<Panel>("RingPanel").Visibility = Show(s.Ring);
            saved.Visibility = Show(s.UseColor);
            marks.Visibility = Show(!s.UseColor);
            Get<Border>("FieldPale").Visibility = Show(s.UseColor);
            Get<Border>("FieldBack").Background = s.UseColor ? wheel : whites;
            System.Windows.Automation.AutomationProperties.SetName(field, s.UseColor ? "Color" : "Warmth");
            System.Windows.Automation.AutomationProperties.SetHelpText(field, Tone(s));
            Get<System.Windows.Shapes.Ellipse>("PuckFill").Fill = new SolidColorBrush(ToWpf(s.UseColor ? LightColor.FromHue(s.Hue, s.Saturation) : LightColor.FromKelvin(s.Kelvin)));
            PlacePuck();
            bright.Value = s.Brightness; ringWidth.Value = s.RingWidth;
            Get<TextBlock>("BrightText").Text = s.Brightness.ToString("0") + "%";
            Get<TextBlock>("RingText").Text = s.RingWidth.ToString("0") + "%";
            Get<TextBlock>("ToneLabel").Text = s.UseColor ? "Hex code" : "Warmth";
            System.Windows.Automation.AutomationProperties.SetName(hex, s.UseColor ? "Hex code" : "Warmth");
            Get<Border>("Chip").Background = new SolidColorBrush(ToWpf(LightColor.Shown(s)));
            if (!hex.IsKeyboardFocused) hex.Text = Tone(s); // never rewrite what is being typed
            ShowSaved(s);
            bright.Background = Gradient(6, delegate(double t) { return LightColor.Dim(LightColor.Of(s), 100 * t); });
            if (!capturing) hotkey.Content = app.Settings.Hotkey.Length > 0 ? app.Settings.Hotkey.Replace("+", " + ") : "None";
            hotkeyLabel.Text = app.HotkeyTaken ? "Shortcut (used by another app)" : "Shortcut";
            loading = false;
        }

        readonly Brush whites = Gradient(24, delegate(double t) { return LightColor.FromKelvin(XToKelvin(t)); });
        readonly Brush wheel = Gradient(12, delegate(double t) { return LightColor.FromHue(360 * t, 100); });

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
            Page(false);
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
            Window.MaxHeight = a.Height / scale - 24;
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
            string[] names = { "Back", "Ink", "Soft", "Line", "Accent", "Off", "Frame", "Glass" };
            string[] dark = { "#1D1E21", "#F2F3F5", "#A3A7AE", "#33353A", "#5AA2FF", "#55585F", "#3B3E46", "#0C0D10" };
            string[] day = { "#FBFBFC", "#1B1C1F", "#5E636B", "#E1E3E7", "#1666D8", "#A9AEB6", "#22252B", "#3A3E46" };
            for (int i = 0; i < names.Length; i++)
                w.Resources[names[i]] = new SolidColorBrush((Color)ColorConverter.ConvertFromString((light ? day : dark)[i]));
            int d = light ? 0 : 1;
            Native.DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref d, 4);
        }
    }
}
