using System;
using System.Collections.Generic;
using System.Management;
using System.Threading;

namespace Softbox
{
    // Turns the monitor's own backlight up while it is a light, then puts it back.
    // External monitors answer over DDC/CI, laptop panels through WMI. Both are slow, so this runs on its own thread.
    class Booster
    {
        readonly Settings settings;
        readonly object gate = new object();
        List<Display> wanted = new List<Display>(), known = new List<Display>();
        bool dirty, busy;

        public Booster(Settings s)
        {
            settings = s;
            Thread t = new Thread(Run);
            t.IsBackground = true;
            t.Start();
        }

        public void Set(List<Display> boosted, List<Display> all)
        {
            lock (gate) { wanted = boosted; known = all; dirty = true; Monitor.PulseAll(gate); }
        }

        public void Finish(int ms)
        {
            DateTime end = DateTime.UtcNow.AddMilliseconds(ms);
            lock (gate)
                while ((dirty || busy) && DateTime.UtcNow < end) Monitor.Wait(gate, 100);
        }

        void Run()
        {
            int tries = 0;
            while (true)
            {
                List<Display> want, all;
                lock (gate)
                {
                    busy = false;
                    Monitor.PulseAll(gate);
                    while (!dirty) Monitor.Wait(gate);
                    dirty = false; busy = true; want = wanted; all = known;
                }
                bool done = false;
                try { done = Update(want, all); } catch (Exception) { }
                tries = done ? 0 : tries + 1;
                if (!done && tries < 10)
                    lock (gate) { if (!dirty) Monitor.Wait(gate, 1000); dirty = true; } // a monitor missed it, so try again shortly
            }
        }

        // False if a monitor did not take its new brightness
        bool Update(List<Display> want, List<Display> all)
        {
            bool good = true;
            foreach (Display d in all)
            {
                bool on = want.Exists(delegate(Display w) { return w.Id == d.Id; });
                uint before;
                bool boosted;
                lock (settings.Restore) boosted = settings.Restore.TryGetValue(d.Id, out before);
                if (on && !boosted)
                {
                    uint cur, max;
                    if (!Access(d, null, out cur, out max) || cur >= max) continue;
                    // Written down first, so a crash cannot lose it
                    lock (settings.Restore) settings.Restore[d.Id] = cur;
                    settings.Save();
                    good &= Write(d, max);
                }
                else if (!on && boosted)
                {
                    if (!Write(d, before)) { good = false; continue; }
                    lock (settings.Restore) settings.Restore.Remove(d.Id);
                    settings.Save();
                }
            }
            return good;
        }

        // Some monitors accept a change and then ignore it, so read it back
        static bool Write(Display d, uint value)
        {
            uint cur, max;
            for (int i = 0; i < 3; i++)
            {
                if (!Access(d, value, out cur, out max)) return false;
                Thread.Sleep(60);
                if (Access(d, null, out cur, out max) && cur == value) return true;
            }
            return false;
        }

        public static bool Access(Display d, uint? set, out uint cur, out uint max)
        {
            return Ddc(d, set, out cur, out max) || Wmi(d, set, out cur, out max);
        }

        static bool Ddc(Display d, uint? set, out uint cur, out uint max)
        {
            cur = max = 0;
            IntPtr mon = Native.MonitorFromPoint(new Native.POINT(d.Bounds.X + d.Bounds.Width / 2, d.Bounds.Y + d.Bounds.Height / 2), 2);
            uint n;
            if (!Native.GetNumberOfPhysicalMonitorsFromHMONITOR(mon, out n) || n == 0) return false;
            Native.PHYSICAL_MONITOR[] p = new Native.PHYSICAL_MONITOR[n];
            if (!Native.GetPhysicalMonitorsFromHMONITOR(mon, n, p)) return false;
            try
            {
                for (int attempt = 0; attempt < 4; attempt++) // monitors drop the odd message
                {
                    if (attempt > 0) Thread.Sleep(80);
                    uint min;
                    bool ok = set.HasValue ? Native.SetMonitorBrightness(p[0].Handle, set.Value)
                                           : Native.GetMonitorBrightness(p[0].Handle, out min, out cur, out max) && max > 0;
                    if (ok) return true;
                }
                return false;
            }
            finally { Native.DestroyPhysicalMonitors(n, p); }
        }

        static bool Wmi(Display d, uint? set, out uint cur, out uint max)
        {
            cur = 0; max = 100;
            string id = d.Id.ToUpperInvariant().Replace('#', '\\');
            try
            {
                string cls = set.HasValue ? "WmiMonitorBrightnessMethods" : "WmiMonitorBrightness";
                using (ManagementObjectSearcher q = new ManagementObjectSearcher("root\\wmi", "SELECT * FROM " + cls + " WHERE Active=TRUE"))
                    foreach (ManagementObject o in q.Get())
                    {
                        string name = ((string)o["InstanceName"]).ToUpperInvariant();
                        int u = name.LastIndexOf('_');
                        if (u > 0) name = name.Substring(0, u);
                        if (!id.Contains(name)) continue;
                        if (set.HasValue) o.InvokeMethod("WmiSetBrightness", new object[] { (uint)0, (byte)set.Value });
                        else cur = (byte)o["CurrentBrightness"];
                        return true;
                    }
            }
            catch (ManagementException) { }
            return false;
        }
    }
}
