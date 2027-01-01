using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace Softbox
{
    class Display
    {
        public string Id, Name;
        public Rectangle Bounds;

        // Left to right, so the numbers match the desk
        public static List<Display> All()
        {
            Dictionary<string, string[]> info = new Dictionary<string, string[]>();
            try { info = Names(); } catch (Exception) { }
            List<Display> list = new List<Display>();
            foreach (Screen s in Screen.AllScreens)
            {
                Display d = new Display();
                d.Bounds = s.Bounds; d.Id = s.DeviceName; d.Name = "Display";
                string[] n;
                if (info.TryGetValue(s.DeviceName, out n))
                {
                    d.Id = n[1].Replace('=', '_');
                    d.Name = n[0].Length > 0 ? n[0] : "Built-in display";
                }
                // Mirrored or cloned outputs can share an id
                foreach (Display o in list) if (o.Id == d.Id) d.Id += s.DeviceName;
                list.Add(d);
            }
            list.Sort(delegate(Display a, Display b)
            {
                int c = a.Bounds.X.CompareTo(b.Bounds.X);
                return c != 0 ? c : a.Bounds.Y.CompareTo(b.Bounds.Y);
            });
            return list;
        }

        // \\.\DISPLAYn -> { friendly name, device path }
        static Dictionary<string, string[]> Names()
        {
            const uint Active = 2;
            const int PathSize = 72, ModeSize = 64;
            Dictionary<string, string[]> map = new Dictionary<string, string[]>();
            uint np, nm;
            if (Native.GetDisplayConfigBufferSizes(Active, out np, out nm) != 0) return map;
            byte[] paths = new byte[np * PathSize], modes = new byte[nm * ModeSize];
            if (Native.QueryDisplayConfig(Active, ref np, paths, ref nm, modes, IntPtr.Zero) != 0) return map;
            for (int i = 0; i < np; i++)
            {
                int o = i * PathSize;
                byte[] src = Packet(1, 84, paths, o), dst = Packet(2, 420, paths, o + 20);
                if (Native.DisplayConfigGetDeviceInfo(src) != 0 || Native.DisplayConfigGetDeviceInfo(dst) != 0) continue;
                map[Native.Str(src, 20, 64)] = new string[] { Native.Str(dst, 36, 128).Trim(), Native.Str(dst, 164, 256) };
            }
            return map;
        }

        static byte[] Packet(int type, int size, byte[] paths, int at)
        {
            byte[] p = new byte[size];
            BitConverter.GetBytes(type).CopyTo(p, 0);
            BitConverter.GetBytes(size).CopyTo(p, 4);
            Array.Copy(paths, at, p, 8, 12); // adapter and id
            return p;
        }
    }
}
