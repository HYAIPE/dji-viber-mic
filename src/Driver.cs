// Lets the widget read the receiver's status channel, which is how it notices the power button.
// Windows has no driver for that channel (interface 6). This selects WinUSB for it, the general driver by Microsoft that comes with Windows.
// The sound and the pairing button belong to other interfaces and are not touched.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using System.Linq;
using System.Threading;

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
        if (set == Bad) throw new IOException(Error("enumerate USB devices"));
        try
        {
            var device = new DeviceInfo { Size = Marshal.SizeOf(typeof(DeviceInfo)) };
            string match = null;
            for (int i = 0; SetupDiEnumDeviceInfo(set, i, ref device); i++)
            {
                var id = new StringBuilder(300);
                if (!SetupDiGetDeviceInstanceId(set, ref device, id, id.Capacity, IntPtr.Zero)) throw new IOException(Error("identify the device"));
                if (!IsReceiver(id.ToString())) continue;
                if (match != null) throw new IOException("Connect only one supported receiver and try again.");
                match = id.ToString();
            }
            if (Marshal.GetLastWin32Error() != 259) throw new IOException(Error("finish USB enumeration"));
            return match;
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    const string Journal = @"SOFTWARE\DJI Vibe Mic\Driver recovery\";
    internal static bool IsReceiver(string id)
    {
        if (id == null || !id.StartsWith(Hardware + "\\", StringComparison.OrdinalIgnoreCase)) return false;
        string suffix = id.Substring(Hardware.Length + 1);
        return suffix.Length > 0 && suffix.All(c => char.IsLetterOrDigit(c) || c == '&' || c == '_' || c == '-');
    }

    internal static bool HasRecovery(string id)
    {
        if (!IsReceiver(id)) return false;
        using (var key = Registry.LocalMachine.OpenSubKey(Journal + id))
            return key != null && Equals(key.GetValue("Original"), "unbound");
    }

    internal enum Binding { Unbound, Ours, Other }

    internal static string Preflight(Binding binding, bool named, bool recorded, bool remove)
    {
        if (binding == Binding.Other) return "Existing driver or interface settings found. Setup made no changes.";
        if (remove) return recorded ? null : "No previous binding recorded. Review this receiver in Device Manager.";
        if (binding == Binding.Ours) return "Receiver already uses WinUSB.";
        if (recorded || named) return "Previous setup detected. Use recovery before installing.";
        return null;
    }

    internal static bool Restored(bool present, Binding binding, bool named)
    {
        return present && binding == Binding.Unbound && !named;
    }

    internal static Binding Inspect(string id, out bool named)
    {
        using (var device = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + id))
        {
            if (device == null || !((device.GetValue("HardwareID") as string[]) ?? new string[0]).Contains(Hardware, StringComparer.OrdinalIgnoreCase))
                throw new IOException("Receiver identity could not be verified. Reconnect it to the same USB port.");
            using (var parameters = device.OpenSubKey("Device Parameters"))
            {
                object value = parameters == null ? null : parameters.GetValue("DeviceInterfaceGUIDs");
                var names = value as string[];
                named = names != null && names.Length == 1 && string.Equals(names[0], Channel.ToString("B"), StringComparison.OrdinalIgnoreCase);
                if (value != null && !named) return Binding.Other;
            }
            string service = device.GetValue("Service") as string, driver = device.GetValue("Driver") as string;
            if (device.GetValue("Service") == null && device.GetValue("Driver") == null) return Binding.Unbound;
            if (!string.Equals(service, "WinUSB", StringComparison.OrdinalIgnoreCase) || driver == null || !named) return Binding.Other;
            using (var software = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\" + driver))
                return software != null && string.Equals(software.GetValue("InfPath") as string, "winusb.inf", StringComparison.OrdinalIgnoreCase) ? Binding.Ours : Binding.Other;
        }
    }

    public static string Change(string id, bool remove)
    {
        try
        {
            using (var mutex = new Mutex(false, @"Global\DjiVibeMicDriverChange"))
            {
                try { if (!mutex.WaitOne(0)) return "Another driver change is running."; }
                catch (AbandonedMutexException) { }
                try
                {
                    if (!IsReceiver(id) || !string.Equals(Device(), id, StringComparison.OrdinalIgnoreCase)) return "Receiver changed. Reopen setup.";
                    bool named;
                    var binding = Inspect(id, out named);
                    string problem = Preflight(binding, named, HasRecovery(id), remove);
                    if (problem != null) return problem;
                    if (remove) return Remove(id, binding, named);
                    using (var key = Registry.LocalMachine.CreateSubKey(Journal + id)) { key.SetValue("Original", "unbound"); key.Flush(); }
                    return Install(id);
                }
                finally { mutex.ReleaseMutex(); }
            }
        }
        catch (Exception e) { return "Driver change incomplete. " + e.Message; }
    }

    static string Install(string id)
    {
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

            if (!SetupDiSetSelectedDriver(set, ref device, ref driver)) return Error("select the driver");
            bool previousName;
            if (Device() != id || Inspect(id, out previousName) != Binding.Unbound || previousName)
                return "Receiver configuration changed during setup.";
            // The name under which the widget finds the channel.
            var key = SetupDiCreateDevRegKey(set, ref device, 1, 0, 1, IntPtr.Zero, IntPtr.Zero);
            if (key == Bad) return Error("name the channel");
            var name = Encoding.Unicode.GetBytes(Channel.ToString("B") + "\0\0");
            int failed = RegSetValueEx(key, "DeviceInterfaceGUIDs", 0, 7, name, name.Length);
            int close = RegCloseKey(key);
            if (close != 0) return "Could not close the device registry key (error " + close + ").";
            if (failed != 0) return "Could not name the channel (error " + failed + ").";
            bool restart;
            if (!DiInstallDevice(IntPtr.Zero, set, ref device, ref driver, 0, out restart)) return Error("install the driver");
            if (restart) return "Restart requested. Reconnect and verify the status channel before use.";
            bool named;
            return Device() == id && Inspect(id, out named) == Binding.Ours ? null : "WinUSB binding unverified. Reconnect and check setup.";
        }
        finally { SetupDiDestroyDeviceInfoList(set); }
    }

    static string Remove(string id, Binding binding, bool named)
    {
        // Remove only a devnode that this version recorded as unbound before setup.
        if (binding != Binding.Unbound || named)
        {
            int removed = Run("/remove-device \"" + id + "\"");
            if (removed == 3010) return "Restart requested. Run recovery again after restart.";
            if (removed != 0) return "Receiver removal failed (error " + removed + "). Recovery record retained.";
            int scan = Run("/scan-devices");
            if (scan != 0) return "Rescan returned " + scan + ". Reconnect the receiver and retry recovery.";
        }
        for (int i = 0; i < 10; i++)
        {
            if (Device() == id && Restored(true, Inspect(id, out named), named))
            {
                Registry.LocalMachine.DeleteSubKey(Journal + id);
                return null;
            }
            Thread.Sleep(250);
        }
        return "Original unbound interface has not been verified. Reconnect to the same port and retry recovery.";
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
