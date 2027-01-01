using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Softbox
{
    class ScreenSettings
    {
        public bool Enabled = true;
        public bool UseColor;
        public double Kelvin = 2700, Brightness = 100, Hue = 215, Saturation = 80;
        public bool Ring;
        public double RingWidth = 20; // percent of the screen's shorter side

        public void CopyLookFrom(ScreenSettings o)
        {
            UseColor = o.UseColor; Kelvin = o.Kelvin; Brightness = o.Brightness;
            Hue = o.Hue; Saturation = o.Saturation; Ring = o.Ring; RingWidth = o.RingWidth;
        }
    }

    // Plain key=value file in %APPDATA%\Softbox
    class Settings
    {
        public bool Together = true, MouseOff = true, Boost = true, HideFromCapture = true;
        public string Hotkey = "Ctrl+Alt+L";
        public bool FirstRun = true;
        public const int MaxColors = 16;
        // Your colors; these six are only a starting point
        public readonly List<string> Colors = new List<string> { "#FF3B4E", "#FF5FA2", "#9B5CFF", "#3478F6", "#19C8C8", "#35D07F" };
        public readonly Dictionary<string, ScreenSettings> Screens = new Dictionary<string, ScreenSettings>();
        // Brightness to put back if Softbox was closed abruptly while boosting
        public readonly Dictionary<string, uint> Restore = new Dictionary<string, uint>();
        readonly string path;

        public Settings(string file) { path = file; Load(); }

        public static string DefaultPath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Softbox", "settings.txt"); }
        }

        public ScreenSettings For(string id)
        {
            ScreenSettings s;
            if (!Screens.TryGetValue(id, out s))
            {
                s = new ScreenSettings();
                if (Together) foreach (ScreenSettings o in Screens.Values) { s.CopyLookFrom(o); break; }
                Screens[id] = s;
            }
            return s;
        }

        void Load()
        {
            if (!File.Exists(path)) return;
            FirstRun = false;
            string[] lines;
            try { lines = File.ReadAllLines(path, Encoding.UTF8); } catch (IOException) { return; }
            foreach (string line in lines)
            {
                int eq = line.IndexOf('=');
                if (eq < 1) continue;
                string k = line.Substring(0, eq), v = line.Substring(eq + 1);
                if (k == "together") Together = v == "1";
                else if (k == "mouseoff") MouseOff = v == "1";
                else if (k == "boost") Boost = v == "1";
                else if (k == "hide") HideFromCapture = v == "1";
                else if (k == "hotkey") Hotkey = v;
                else if (k == "colors")
                {
                    Colors.Clear();
                    foreach (string c in v.Split(','))
                        if (Colors.Count < MaxColors && LightColor.SetHex(new ScreenSettings(), c)) Colors.Add(c);
                }
                else if (k.StartsWith("restore|"))
                {
                    uint n;
                    if (uint.TryParse(v, out n)) Restore[k.Substring(8)] = n;
                }
                else if (k.StartsWith("screen|"))
                {
                    string[] p = v.Split(',');
                    if (p.Length != 8) continue;
                    ScreenSettings s = new ScreenSettings();
                    s.Enabled = p[0] == "1"; s.UseColor = p[1] == "1";
                    s.Kelvin = Num(p[2], 2000, 9000, 2700); s.Brightness = Num(p[3], 0, 100, 100);
                    s.Hue = Num(p[4], 0, 360, 215); s.Saturation = Num(p[5], 0, 100, 80);
                    s.Ring = p[6] == "1"; s.RingWidth = Num(p[7], 5, 45, 20);
                    Screens[k.Substring(7)] = s;
                }
            }
        }

        public static double Num(string t, double lo, double hi, double fallback)
        {
            double d;
            if (!double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out d) || double.IsNaN(d)) return fallback;
            return Math.Max(lo, Math.Min(hi, d));
        }

        public void Save()
        {
            StringBuilder b = new StringBuilder();
            b.AppendLine("together=" + (Together ? 1 : 0)).AppendLine("mouseoff=" + (MouseOff ? 1 : 0));
            b.AppendLine("boost=" + (Boost ? 1 : 0)).AppendLine("hide=" + (HideFromCapture ? 1 : 0));
            b.AppendLine("hotkey=" + Hotkey).AppendLine("colors=" + string.Join(",", Colors));
            foreach (KeyValuePair<string, ScreenSettings> p in Screens)
            {
                ScreenSettings s = p.Value;
                b.AppendLine(string.Format(CultureInfo.InvariantCulture, "screen|{0}={1},{2},{3:0},{4:0.####},{5:0.####},{6:0.####},{7},{8:0}",
                    p.Key, s.Enabled ? 1 : 0, s.UseColor ? 1 : 0, s.Kelvin, s.Brightness, s.Hue, s.Saturation, s.Ring ? 1 : 0, s.RingWidth));
            }
            lock (Restore) foreach (KeyValuePair<string, uint> r in Restore) b.AppendLine("restore|" + r.Key + "=" + r.Value);
            lock (path)
            {
                try
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(path));
                    File.WriteAllText(path, b.ToString(), new UTF8Encoding(false));
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
