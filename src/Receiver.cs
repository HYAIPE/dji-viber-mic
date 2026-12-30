// Reads the button from the DJI USB receiver. The receiver reports it as a volume key of a "consumer control" device.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

class Receiver
{
    const string Id = "vid_2ca3&pid_4011";
    const ushort ConsumerPage = 0x0C, VolumeUp = 0xE9, VolumeDown = 0xEA;

    public Action Pressed = delegate { };
    public Action Changed = delegate { }; // plugged in or out
    public bool Attached { get { return attached; } }
    volatile bool attached;
    readonly VolumeGuard guard;
    readonly Func<long> clock;

    public Receiver(VolumeGuard guard, Func<long> clock) { this.guard = guard; this.clock = clock; }

    public void Start()
    {
        new Thread(Run) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "DJI receiver" }.Start();
    }

    void Run()
    {
        while (true)
        {
            IntPtr device = Bad, parsed = IntPtr.Zero;
            try
            {
                device = Open(out parsed);
                if (device == Bad) { Thread.Sleep(1000); continue; }
                Set(true);
                Read(device, parsed);
            }
            catch (Exception) { /* Windows can retire a device while it is being opened. */ }
            finally
            {
                if (device != Bad) { HidD_FreePreparsedData(parsed); CloseHandle(device); }
                if (attached) Set(false);
            }
            Thread.Sleep(300);
        }
    }

    void Set(bool value) { attached = value; Changed(); }

    void Read(IntPtr device, IntPtr parsed)
    {
        var report = new byte[64];
        var usages = new ushort[16];
        var down = new int[0];
        var once = new Once();
        int size;
        while (ReadFile(device, report, report.Length, out size, IntPtr.Zero))
        {
            long now = clock();
            int count = usages.Length;
            if (HidP_GetUsages(0, ConsumerPage, 0, usages, ref count, parsed, report, size) != 0x110000) continue;
            var keys = Keys(usages, count);
            if (keys.SequenceEqual(down)) continue;
            bool pressed = down.Length == 0;
            down = keys;
            guard.Button(keys, now); // first, because the volume keys are on their way to the hook
            if (pressed && once.Allow(now)) Pressed();
        }
    }

    // Some receivers report volume up, some volume down, some both. Together they are one button.
    // Returns the volume keys that Windows makes of them, none when the button is up.
    internal static int[] Keys(ushort[] usages, int count)
    {
        var on = usages.Take(count);
        return new[] { on.Contains(VolumeUp) ? 0xAF : 0, on.Contains(VolumeDown) ? 0xAE : 0 }.Where(key => key != 0).ToArray();
    }

    static IntPtr Open(out IntPtr parsed)
    {
        parsed = IntPtr.Zero;
        foreach (var path in Paths())
        {
            // Windows keeps this device open itself, so it can only be shared. VolumeGuard deals with the volume.
            var h = CreateFile(path, 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);
            if (h == Bad) continue;
            var caps = new ushort[32];
            if (HidD_GetPreparsedData(h, out parsed))
            {
                if (HidP_GetCaps(parsed, caps) == 0x110000 && caps[1] == ConsumerPage && caps[0] == 1) return h;
                HidD_FreePreparsedData(parsed);
            }
            CloseHandle(h);
        }
        return Bad;
    }

    static List<string> Paths()
    {
        var found = new List<string>();
        Guid hid;
        HidD_GetHidGuid(out hid);
        var set = SetupDiGetClassDevs(ref hid, IntPtr.Zero, IntPtr.Zero, 0x12); // present devices
        if (set == Bad) return found;
        var item = new Interface { Size = Marshal.SizeOf(typeof(Interface)) };
        for (int i = 0; SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref hid, i, ref item); i++)
        {
            int size;
            SetupDiGetDeviceInterfaceDetail(set, ref item, IntPtr.Zero, 0, out size, IntPtr.Zero);
            if (size <= 0) continue;
            var detail = Marshal.AllocHGlobal(size);
            Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
            if (SetupDiGetDeviceInterfaceDetail(set, ref item, detail, size, out size, IntPtr.Zero))
            {
                var path = Marshal.PtrToStringUni(new IntPtr(detail.ToInt64() + 4));
                if (path.IndexOf(Id, StringComparison.OrdinalIgnoreCase) >= 0) found.Add(path);
            }
            Marshal.FreeHGlobal(detail);
        }
        SetupDiDestroyDeviceInfoList(set);
        return found;
    }

    static readonly IntPtr Bad = new IntPtr(-1);
    [StructLayout(LayoutKind.Sequential)] struct Interface { public int Size; public Guid Class; public int Flags; public IntPtr Reserved; }
    [DllImport("hid.dll")] static extern void HidD_GetHidGuid(out Guid g);
    [DllImport("hid.dll")] static extern bool HidD_GetPreparsedData(IntPtr h, out IntPtr parsed);
    [DllImport("hid.dll")] static extern bool HidD_FreePreparsedData(IntPtr parsed);
    [DllImport("hid.dll")] static extern int HidP_GetCaps(IntPtr parsed, [Out] ushort[] caps);
    [DllImport("hid.dll")] static extern int HidP_GetUsages(int type, ushort page, ushort link, [Out] ushort[] usages, ref int count, IntPtr parsed, byte[] report, int size);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid g, IntPtr e, IntPtr w, int flags);
    [DllImport("setupapi.dll")] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr d, ref Guid g, int i, ref Interface o);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref Interface i, IntPtr d, int n, out int need, IntPtr x);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] static extern IntPtr CreateFile(string p, uint access, int share, IntPtr s, int c, int f, IntPtr t);
    [DllImport("kernel32.dll", SetLastError = true)] static extern bool ReadFile(IntPtr h, byte[] b, int n, out int got, IntPtr o);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
}

// A double press counts as one, since dictation would start and stop right away. DJI's own firmware may use it for pairing.
class Once
{
    const int Pause = 700; // milliseconds
    long last = -Pause;

    public bool Allow(long now)
    {
        if (now - last < Pause) return false;
        last = now;
        return true;
    }
}

// Windows turns the button into a volume key. This tells those apart from the volume keys of a keyboard.
class VolumeGuard
{
    const int Near = 35;
    readonly object gate = new object();
    readonly HashSet<int> swallowed = new HashSet<int>();
    readonly HashSet<int> due = new HashSet<int>(); // reported by the receiver, not seen as a key yet
    readonly Func<long> clock;
    int[] down = new int[0];
    bool active;
    long lastEdge;
    public VolumeGuard(Func<long> clock) { this.clock = clock; }
    public void SetActive(bool value)
    {
        lock (gate) { active = value; down = new int[0]; due.Clear(); swallowed.Clear(); }
    }
    // Takes the volume keys that the receiver holds down now.
    public void Button(int[] keys, long now)
    {
        lock (gate)
        {
            if (down.Length == 0) due.Clear(); // a new press, so forget keys that never came
            due.UnionWith(keys.Except(down));
            down = keys;
            lastEdge = now;
        }
    }

    // A low-level hook has no device identifier. Pass ambiguous or early events immediately.
    public bool Swallow(int key, bool keyDown)
    {
        lock (gate)
        {
            if (!keyDown) return swallowed.Remove(key);
            if (!active) return false;
            if (down.Contains(key) && swallowed.Contains(key)) return true;
            if (clock() - lastEdge > Near || !due.Remove(key)) return false;
            swallowed.Add(key);
            return true;
        }
    }
}
