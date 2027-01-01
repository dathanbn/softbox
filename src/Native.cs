using System;
using System.Runtime.InteropServices;
using System.Text;

namespace Softbox
{
    static class Native
    {
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10;
        public const int WM_HOTKEY = 0x0312;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }

        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hgt, uint flags);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool SetWindowDisplayAffinity(IntPtr h, uint affinity);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr MonitorFromPoint(POINT p, uint flags);
        [DllImport("shcore.dll")] public static extern int GetDpiForMonitor(IntPtr mon, int type, out uint x, out uint y);
        [DllImport("kernel32.dll")] public static extern uint SetThreadExecutionState(uint f);
        [DllImport("user32.dll")] public static extern IntPtr RegisterPowerSettingNotification(IntPtr h, ref Guid setting, int flags);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);

        // Monitor brightness over the video cable (DDC/CI)
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct PHYSICAL_MONITOR
        {
            public IntPtr Handle;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string Description;
        }
        [DllImport("dxva2.dll", SetLastError = true)] public static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr mon, out uint n);
        [DllImport("dxva2.dll", SetLastError = true)] public static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr mon, uint n, [Out] PHYSICAL_MONITOR[] arr);
        [DllImport("dxva2.dll", SetLastError = true)] public static extern bool DestroyPhysicalMonitors(uint n, PHYSICAL_MONITOR[] arr);
        [DllImport("dxva2.dll", SetLastError = true)] public static extern bool GetMonitorBrightness(IntPtr h, out uint min, out uint cur, out uint max);
        [DllImport("dxva2.dll", SetLastError = true)] public static extern bool SetMonitorBrightness(IntPtr h, uint v);

        // Real monitor names
        [DllImport("user32.dll")] public static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
        [DllImport("user32.dll")] public static extern int QueryDisplayConfig(uint flags, ref uint np, byte[] paths, ref uint nm, byte[] modes, IntPtr topo);
        [DllImport("user32.dll")] public static extern int DisplayConfigGetDeviceInfo(byte[] packet);

        // "Turn off the screen after", in seconds, plugged in and on battery
        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, IntPtr scheme);
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root, IntPtr scheme, ref Guid sub, ref Guid setting, out uint v);
        [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr root, IntPtr scheme, ref Guid sub, ref Guid setting, out uint v);
        [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr root, IntPtr scheme, ref Guid sub, ref Guid setting, uint v);
        [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr root, IntPtr scheme, ref Guid sub, ref Guid setting, uint v);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);
        static Guid Video = new Guid("7516b95f-f776-4464-8c53-06167f40cc99"), VideoIdle = new Guid("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e");

        public static bool ReadScreenTimeout(out uint ac, out uint dc)
        {
            ac = dc = 0;
            IntPtr p;
            if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return false;
            try { return PowerReadACValueIndex(IntPtr.Zero, p, ref Video, ref VideoIdle, out ac) == 0 && PowerReadDCValueIndex(IntPtr.Zero, p, ref Video, ref VideoIdle, out dc) == 0; }
            finally { LocalFree(p); }
        }

        public static bool WriteScreenTimeout(uint ac, uint dc)
        {
            IntPtr p;
            if (PowerGetActiveScheme(IntPtr.Zero, out p) != 0) return false;
            try
            {
                return PowerWriteACValueIndex(IntPtr.Zero, p, ref Video, ref VideoIdle, ac) == 0
                    && PowerWriteDCValueIndex(IntPtr.Zero, p, ref Video, ref VideoIdle, dc) == 0
                    && PowerSetActiveScheme(IntPtr.Zero, p) == 0;
            }
            finally { LocalFree(p); }
        }

        public static uint DpiAt(int x, int y)
        {
            uint dx = 96, dy;
            try { GetDpiForMonitor(MonitorFromPoint(new POINT(x, y), 2), 0, out dx, out dy); } catch { }
            return dx == 0 ? 96 : dx;
        }

        public static string Str(byte[] b, int offset, int bytes)
        {
            string s = Encoding.Unicode.GetString(b, offset, bytes);
            int z = s.IndexOf('\0');
            return z < 0 ? s : s.Substring(0, z);
        }
    }
}
