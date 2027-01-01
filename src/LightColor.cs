using System;
using System.Drawing;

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

        public static Color FromHue(double hue, double sat)
        {
            double h = (hue % 360) / 60, s = sat / 100;
            double x = 1 - Math.Abs(h % 2 - 1), r = 0, g = 0, b = 0;
            if (h < 1) { r = 1; g = x; }
            else if (h < 2) { r = x; g = 1; }
            else if (h < 3) { g = 1; b = x; }
            else if (h < 4) { g = x; b = 1; }
            else if (h < 5) { r = x; b = 1; }
            else { r = 1; b = x; }
            return Color.FromArgb(Byte(255 * (1 - s + s * r)), Byte(255 * (1 - s + s * g)), Byte(255 * (1 - s + s * b)));
        }

        // Gamma-corrected, so 50% really gives off about half the light
        public static Color Dim(Color c, double percent)
        {
            double f = Math.Pow(Math.Max(0, Math.Min(100, percent)) / 100, 1 / 2.2);
            return Color.FromArgb(Byte(c.R * f), Byte(c.G * f), Byte(c.B * f));
        }

        public static Color Of(ScreenSettings s)
        {
            return s.UseColor ? FromHue(s.Hue, s.Saturation) : FromKelvin(s.Kelvin);
        }

        static int Byte(double v) { return (int)Math.Round(Math.Max(0, Math.Min(255, v))); }
    }
}
