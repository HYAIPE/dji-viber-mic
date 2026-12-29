// Lets the widget read the receiver's status channel, which is how it notices the power button.
// Windows has no driver for that channel (interface 6). This selects WinUSB for it, the general driver by Microsoft that comes with Windows.
// The sound and the pairing button belong to other interfaces and are not touched.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

static class Driver
{
    public static readonly Guid Channel = new Guid("6E3A5E0B-2F0D-4E0C-9A52-8C1D0B7F4A11"); // made up for this widget
    const string Hardware = @"USB\VID_2CA3&PID_4011&MI_06";
    static readonly IntPtr Bad = new IntPtr(-1);

    // The channel as Windows knows it, or null when no receiver is plugged in.
    public static string Device()
    {
        var none = Guid.Empty;
        var set = SetupDiGetClassDevs(ref none, "USB", IntPtr.Zero, 6); // present devices of any class
        if (set == Bad) return null;
        try
        {
            var device = new DeviceInfo { Size = Marshal.SizeOf(typeof(DeviceInfo)) };
            for (int i = 0; SetupDiEnumDeviceInfo(set, i, ref device); i++)
            {
                var id = new StringBuilder(300);
                if (SetupDiGetDeviceInstanceId(set, ref device, id, id.Capacity, IntPtr.Zero) && id.ToString().StartsWith(Hardware + "\\", StringComparison.OrdinalIgnoreCase)) return id.ToString();
            }
            return null;
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    // Needs administrator rights. Returns what went wrong, or null.
    public static string Install()
    {
        string id = Device();
        if (id == null) return "The receiver was not found.";
        var set = SetupDiCreateDeviceInfoList(IntPtr.Zero, IntPtr.Zero); // no class, since the channel has none yet
        if (set == Bad) return Error("prepare");
        try
        {
            var device = new DeviceInfo { Size = Marshal.SizeOf(typeof(DeviceInfo)) };
            if (!SetupDiOpenDeviceInfo(set, id, IntPtr.Zero, 0, ref device)) return Error("open the device");
            // Only look in Windows' own WinUSB file.
            var options = new Options { Size = Marshal.SizeOf(typeof(Options)) };
            if (!SetupDiGetDeviceInstallParams(set, ref device, ref options)) return Error("read the options");
            options.Flags |= 0x10000; // DI_ENUMSINGLEINF
            options.FlagsEx |= 0x800; // DI_FLAGSEX_ALLOWEXCLUDEDDRVS
            options.Path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), @"INF\winusb.inf");
            if (!SetupDiSetDeviceInstallParams(set, ref device, ref options)) return Error("set the options");
            if (!SetupDiBuildDriverInfoList(set, ref device, 1)) return Error("list the drivers");
            var driver = new DriverInfo { Size = Marshal.SizeOf(typeof(DriverInfo)) };
            bool found = false;
            for (int i = 0; !found && SetupDiEnumDriverInfo(set, ref device, 1, i, ref driver); i++) found = Section(set, ref device, ref driver) == "WINUSB";
            if (!found) return "Windows' WinUSB driver was not found.";

            // The name under which the widget finds the channel.
            var key = SetupDiCreateDevRegKey(set, ref device, 1, 0, 1, IntPtr.Zero, IntPtr.Zero);
            if (key == Bad) return Error("name the channel");
            var name = Encoding.Unicode.GetBytes(Channel.ToString("B") + "\0\0");
            int failed = RegSetValueEx(key, "DeviceInterfaceGUIDs", 0, 7, name, name.Length);
            RegCloseKey(key);
            if (failed != 0) return "Could not name the channel (error " + failed + ").";
            bool restart;
            if (!SetupDiSetSelectedDriver(set, ref device, ref driver)) return Error("select the driver");
            if (!DiInstallDevice(IntPtr.Zero, set, ref device, ref driver, 0, out restart)) return Error("install the driver");
            return restart ? "Installed. Restart Windows to finish." : null;
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    // Back to how it was: no driver for the channel. Needs administrator rights.
    public static string Remove()
    {
        string id = Device();
        if (id == null) return "The receiver was not found.";
        int code = Run("/remove-device \"" + id + "\"");
        Run("/scan-devices");
        if (code == 3010) return "Removed. Restart Windows to finish.";
        return code == 0 ? null : "Windows could not remove it (error " + code + ").";
    }

    static int Run(string arguments)
    {
        using (var p = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "pnputil.exe"), arguments) { UseShellExecute = false, CreateNoWindow = true }))
        {
            p.WaitForExit();
            return p.ExitCode;
        }
    }

    // Two drivers in the file have the same name, but not the same section.
    static string Section(IntPtr set, ref DeviceInfo device, ref DriverInfo driver)
    {
        const int Room = 16384;
        var detail = Marshal.AllocHGlobal(Room);
        try
        {
            int need;
            Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 1584 : 1570);
            if (!SetupDiGetDriverInfoDetail(set, ref device, ref driver, detail, Room, out need)) return null;
            return Marshal.PtrToStringUni(new IntPtr(detail.ToInt64() + (IntPtr.Size == 8 ? 32 : 24)));
        }
        finally { Marshal.FreeHGlobal(detail); }
    }

    static string Error(string what)
    {
        int code = Marshal.GetLastWin32Error();
        return "Could not " + what + " (error 0x" + code.ToString("X") + ").";
    }

    [StructLayout(LayoutKind.Sequential)] struct DeviceInfo { public int Size; public Guid Class; public int Instance; public IntPtr Reserved; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Options { public int Size, Flags, FlagsEx; public IntPtr Parent, Handler, Context, Queue, Class; public int Reserved; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Path; }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DriverInfo
    {
        public int Size, Type; public IntPtr Reserved;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Description;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Maker;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string Provider;
        public int DateLow, DateHigh; public long Version;
    }
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr SetupDiGetClassDevs(ref Guid type, string bus, IntPtr window, int flags);
    [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiEnumDeviceInfo(IntPtr set, int i, ref DeviceInfo device);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiGetDeviceInstanceId(IntPtr set, ref DeviceInfo device, StringBuilder id, int size, IntPtr need);
    [DllImport("setupapi.dll", SetLastError = true)] static extern IntPtr SetupDiCreateDeviceInfoList(IntPtr type, IntPtr window);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiOpenDeviceInfo(IntPtr set, string id, IntPtr window, int flags, ref DeviceInfo device);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiGetDeviceInstallParams(IntPtr set, ref DeviceInfo device, ref Options options);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiSetDeviceInstallParams(IntPtr set, ref DeviceInfo device, ref Options options);
    [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiBuildDriverInfoList(IntPtr set, ref DeviceInfo device, int type);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiEnumDriverInfo(IntPtr set, ref DeviceInfo device, int type, int i, ref DriverInfo driver);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiGetDriverInfoDetail(IntPtr set, ref DeviceInfo device, ref DriverInfo driver, IntPtr detail, int size, out int need);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool SetupDiSetSelectedDriver(IntPtr set, ref DeviceInfo device, ref DriverInfo driver);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "SetupDiCreateDevRegKeyW")] static extern IntPtr SetupDiCreateDevRegKey(IntPtr set, ref DeviceInfo device, int scope, int profile, int type, IntPtr inf, IntPtr section);
    [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int RegSetValueEx(IntPtr key, string name, int reserved, int type, byte[] data, int size);
    [DllImport("advapi32.dll")] static extern int RegCloseKey(IntPtr key);
    [DllImport("newdev.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern bool DiInstallDevice(IntPtr window, IntPtr set, ref DeviceInfo device, ref DriverInfo driver, int flags, out bool restart);
}
