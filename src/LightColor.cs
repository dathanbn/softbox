using System;
using System.Drawing;
using System.Globalization;

namespace Softbox
{
    static class LightColor
    {
        // Tanner Helland's fit to blackbody colour, 1000-40000 K
        public static Color FromKelvin(double k)
        {
            double t = k / 100.0, r, g, b;
            if (t <= 66)
            {
                r = 255;
                g = 99.4708025861 * Math.Log(t) - 161.1195681661;
                b = t <= 19 ? 0 : 138.5177312231 * Math.Log(t - 10) - 305.0447927307;
            }
            else
            {
                r = 329.698727446 * Math.Pow(t - 60, -0.1332047592);
                g = 288.1221695283 * Math.Pow(t - 60, -0.0755148492);
                b = 255;
            }
            return Color.FromArgb(Byte(r), Byte(g), Byte(b));
        }

        public static Color FromHue(double hue, double sat, double level = 1)
        {
            double h = (hue % 360) / 60, s = sat / 100;
            double x = 1 - Math.Abs(h % 2 - 1), r = 0, g = 0, b = 0;
            if (h < 1) { r = 1; g = x; }
            else if (h < 2) { r = x; g = 1; }
            else if (h < 3) { g = 1; b = x; }
            else if (h < 4) { g = x; b = 1; }
            else if (h < 5) { r = x; b = 1; }
            else { r = 1; b = x; }
            return Color.FromArgb(Byte(255 * level * (1 - s + s * r)), Byte(255 * level * (1 - s + s * g)), Byte(255 * level * (1 - s + s * b)));
        }

        // Gamma-corrected, so 50% really gives off about half the light
        public static Color Dim(Color c, double percent)
        {
            double f = Level(percent);
            return Color.FromArgb(Byte(c.R * f), Byte(c.G * f), Byte(c.B * f));
        }

        static double Level(double percent) { return Math.Pow(Math.Max(0, Math.Min(100, percent)) / 100, 1 / 2.2); }

        // What the screen actually shows, brightness included. Rounded once, so hex codes come out exact.
        public static Color Shown(ScreenSettings s)
        {
            return s.UseColor ? FromHue(s.Hue, s.Saturation, Level(s.Brightness)) : Dim(FromKelvin(s.Kelvin), s.Brightness);
        }

        public static Color Of(ScreenSettings s)
        {
            return s.UseColor ? FromHue(s.Hue, s.Saturation) : FromKelvin(s.Kelvin);
        }

        public static string HexOf(ScreenSettings s)
        {
            Color c = Shown(s);
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        // Accepts 3478F6, #3478F6 and #38F. Sets hue, strength and brightness so the screen shows exactly that color.
        public static bool SetHex(ScreenSettings s, string text)
        {
            string t = text.Trim().TrimStart('#');
            if (t.Length == 3) t = "" + t[0] + t[0] + t[1] + t[1] + t[2] + t[2];
            int v;
            if (t.Length != 6 || !int.TryParse(t, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out v)) return false;
            double r = (v >> 16 & 255) / 255.0, g = (v >> 8 & 255) / 255.0, b = (v & 255) / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), d = max - Math.Min(r, Math.Min(g, b)), h = 0;
            if (max == 0) return false; // black is not a light
            if (d > 0)
            {
                if (max == r) h = (g - b) / d + (g < b ? 6 : 0);
                else if (max == g) h = (b - r) / d + 2;
                else h = (r - g) / d + 4;
            }
            s.UseColor = true; s.Hue = h * 60; s.Saturation = d / max * 100; s.Brightness = Math.Pow(max, 2.2) * 100;
            return true;
        }

        static int Byte(double v) { return (int)Math.Round(Math.Max(0, Math.Min(255, v))); }
    }
}
