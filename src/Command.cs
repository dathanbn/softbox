using System;
using System.Collections.Generic;
using System.Globalization;

namespace Softbox
{
    // softbox.exe on --kelvin 2700 --brightness 80 --screen 2
    class Command
    {
        public string Verb = "";
        public double? Kelvin, Brightness, Ring;
        public double[] Color; // hue, saturation
        public bool Full;
        public bool? MouseOff;
        public List<int> Screens;

        public static Command Parse(string[] a)
        {
            Command c = new Command();
            for (int i = 0; i < a.Length; i++)
            {
                string k = a[i].ToLowerInvariant(), next = i + 1 < a.Length ? a[i + 1] : "";
                switch (k)
                {
                    case "on": case "off": case "toggle": case "open": case "quit": case "background": c.Verb = k; break;
                    case "--kelvin": c.Kelvin = Number(k, next.TrimEnd('k', 'K'), 2000, 9000); i++; break;
                    case "--brightness": c.Brightness = Number(k, next.TrimEnd('%'), 1, 100); i++; break;
                    case "--ring": c.Ring = Number(k, next.TrimEnd('%'), 5, 45); i++; break;
                    case "--full": c.Full = true; break;
                    case "--until-mouse": c.MouseOff = true; break;
                    case "--stay": c.MouseOff = false; break;
                    case "--color": c.Color = Hex(next); i++; break;
                    case "--screen":
                        c.Screens = new List<int>();
                        if (next != "all") foreach (string n in next.Split(',')) c.Screens.Add((int)Number(k, n, 1, 99));
                        i++; break;
                    default: throw new FormatException("Unknown option: " + a[i]);
                }
            }
            return c;
        }

        static double Number(string name, string text, double lo, double hi)
        {
            double d;
            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out d) || d < lo || d > hi)
                throw new FormatException(name + " needs a number from " + lo + " to " + hi);
            return d;
        }

        static double[] Hex(string t)
        {
            t = t.TrimStart('#');
            int v;
            if (t.Length != 6 || !int.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out v))
                throw new FormatException("--color needs a color like #3478F6");
            double r = (v >> 16 & 255) / 255.0, g = (v >> 8 & 255) / 255.0, b = (v & 255) / 255.0;
            double max = Math.Max(r, Math.Max(g, b)), d = max - Math.Min(r, Math.Min(g, b)), h = 0;
            if (d > 0)
            {
                if (max == r) h = (g - b) / d + (g < b ? 6 : 0);
                else if (max == g) h = (b - r) / d + 2;
                else h = (r - g) / d + 4;
            }
            return new double[] { h * 60, max == 0 ? 0 : d / max * 100 };
        }
    }
}
