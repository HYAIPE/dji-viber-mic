// Watches the DJI microphone: is it the one Windows uses, is something listening, and how loud is it.
// It only reads what Windows already knows. It never records.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

class MicState
{
    public bool Present;     // Windows has the DJI microphone
    public string Other;     // name of the default microphone when that is another one
    public string Listener;  // what is listening: "voice typing", a program name, or null
    public double Peak;      // 0 to 1, only while something listens
}

class Mic
{
    const string Id = "VID_2CA3&PID_4011";
    const int Old = 1000000;
    volatile MicState state = new MicState();
    public MicState State { get { return state; } }
    public bool VoiceTyping { get { return state.Listener == "voice typing"; } }
    // Milliseconds since voice typing was last seen listening.
    public long LastVoice { get { return Interlocked.Read(ref lastVoice); } }
    public long SinceVoice { get { return Watch.ElapsedMilliseconds - Interlocked.Read(ref lastVoice); } }
    static readonly Stopwatch Watch = Stopwatch.StartNew();
    long lastVoice = -Old, lastLoud = -Old;
    // Milliseconds since something was heard that is as loud as speech.
    public long SinceLoud { get { return Watch.ElapsedMilliseconds - Interlocked.Read(ref lastLoud); } }
    const double Loud = 0.04;
    // With Bluetooth, Windows listens to the end of a virtual cable, and the widget knows itself how loud the voice is.
    public Func<double> Wireless;
    public volatile bool Cabled;

    public void Start()
    {
        new Thread(Run) { IsBackground = true, Name = "Microphone state" }.Start();
    }

    void Run()
    {
        IDevices devices = null;
        IDevice mic = null, standard = null;
        string other = null, listener = null;
        int devicesAge = Old, listenerAge = Old; // milliseconds since they were looked up
        bool cabled = false;
        while (true)
        {
            try
            {
                if (devices == null) devices = (IDevices)(object)new DeviceEnumerator();
                if (cabled != Cabled) { cabled = !cabled; devicesAge = listenerAge = Old; }
                if (devicesAge >= 3000)
                {
                    devicesAge = 0;
                    Release(mic); mic = null; Release(standard); standard = null;
                    mic = cabled ? Cable.Find(devices, 1) : Find(devices, 1, delegate(IDevice d) { string path = Property(d, PathKey, 2); return path != null && path.IndexOf(Id, StringComparison.OrdinalIgnoreCase) >= 0; });
                    standard = null;
                    devices.GetDefault(1, 0, out standard);
                    other = standard == null || (mic != null && IdOf(mic) == IdOf(standard)) ? null : Property(standard, NameKey, 14);
                }
                if (listenerAge >= (listener == null ? 400 : 80)) // the end of listening has to be noticed quickly
                {
                    listenerAge = 0;
                    listener = mic == null ? null : ListenerOf(mic);
                    if (listener == null && other != null) listener = ListenerOf(standard);
                }
                if (listener == "voice typing") Interlocked.Exchange(ref lastVoice, Watch.ElapsedMilliseconds);
                state = new MicState { Present = mic != null, Other = other, Listener = listener, Peak = listener == null || mic == null ? 0 : cabled ? Wireless() : PeakOf(mic) };
                if (state.Peak > Loud) Interlocked.Exchange(ref lastLoud, Watch.ElapsedMilliseconds);
            }
            catch (Exception) { listener = other = null; Release(devices); devices = null; state = new MicState(); devicesAge = listenerAge = Old; Thread.Sleep(1000); } // unplugged at the wrong moment
            // The level only has to move while something listens.
            int pause = listener == null ? 400 : 80;
            Thread.Sleep(pause);
            devicesAge += pause;
            listenerAge += pause;
        }
    }

    internal static IDevice Find(IDevices devices, int flow, Func<IDevice, bool> wanted)
    {
        IDeviceList list;
        if (devices.List(flow, 1, out list) != 0) return null;
        try
        {
            int count;
            list.Count(out count);
            for (int i = 0; i < count; i++)
            {
                IDevice d;
                if (list.Item(i, out d) != 0) continue;
                if (wanted(d)) return d;
                Release(d);
            }
            return null;
        }
        finally { Release(list); }
    }

    static string IdOf(IDevice d) { string id; d.GetId(out id); return id; }

    static string ListenerOf(IDevice d)
    {
        var manager = Activate<ISessionManager>(d);
        ISessionList list = null;
        string found = null;
        try
        {
            int count;
            if (manager.GetSessions(out list) != 0 || list.Count(out count) != 0) return null;
            for (int i = 0; i < count && found != "voice typing"; i++)
            {
                ISession s;
                if (list.Get(i, out s) != 0) continue;
                int active, process;
                if (s.GetState(out active) == 0 && active == 1 && s.GetProcess(out process) >= 0 && process != 0) found = Program(process) ?? found;
                Release(s);
            }
            return found;
        }
        finally { Release(list); Release(manager); }
    }

    // Voice typing runs inside the Windows program that also shows the touch keyboard.
    static string Program(int id)
    {
        try { using (var p = Process.GetProcessById(id)) return p.ProcessName == "TextInputHost" ? "voice typing" : p.ProcessName.ToLowerInvariant(); }
        catch (ArgumentException) { return null; }
        catch (InvalidOperationException) { return null; }
    }

    static double PeakOf(IDevice d)
    {
        var meter = Activate<IMeter>(d);
        try { float peak; return meter.Peak(out peak) == 0 ? peak : 0; }
        finally { Release(meter); }
    }

    internal static T Activate<T>(IDevice d)
    {
        var id = typeof(T).GUID;
        object o;
        Marshal.ThrowExceptionForHR(d.Activate(ref id, 23, IntPtr.Zero, out o));
        return (T)o;
    }

    static readonly Guid NameKey = new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"), PathKey = new Guid("b3f8fa53-0004-438e-9003-51a46e139bfc"),
        DriverKey = new Guid("026e516e-b814-414b-83cd-856d6fef4822");
    internal static string Name(IDevice d) { return Property(d, NameKey, 14); }
    internal static string Driver(IDevice d) { return Property(d, DriverKey, 2); }

    static string Property(IDevice d, Guid set, int id)
    {
        IStore store;
        if (d.OpenProperties(0, out store) != 0) return null;
        var key = new PropertyKey { Set = set, Id = id };
        Variant v;
        try
        {
            if (store.GetValue(ref key, out v) != 0) return null;
            string text = v.Type == 31 ? Marshal.PtrToStringUni(v.Value) : null;
            PropVariantClear(ref v);
            return text;
        }
        finally { Release(store); }
    }

    internal static void Release(object o) { if (o != null) Marshal.ReleaseComObject(o); }

    [DllImport("ole32.dll")] static extern int PropVariantClear(ref Variant v);
}

// ---- The parts of Windows' Core Audio used above. Unused methods only hold their place. ----

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }
[StructLayout(LayoutKind.Sequential)] struct PropertyKey { public Guid Set; public int Id; }
[StructLayout(LayoutKind.Explicit, Size = 24)] struct Variant { [FieldOffset(0)] public short Type; [FieldOffset(8)] public IntPtr Value; }

[ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevices
{
    [PreserveSig] int List(int flow, int states, out IDeviceList list);
    [PreserveSig] int GetDefault(int flow, int role, out IDevice device);
}
[ComImport, Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDeviceList
{
    [PreserveSig] int Count(out int count);
    [PreserveSig] int Item(int i, out IDevice device);
}
[ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevice
{
    [PreserveSig] int Activate(ref Guid type, int context, IntPtr options, [MarshalAs(UnmanagedType.IUnknown)] out object result);
    [PreserveSig] int OpenProperties(int access, out IStore store);
    [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
}
[ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IStore
{
    [PreserveSig] int Count(out int count);
    [PreserveSig] int GetAt(int i, out PropertyKey key);
    [PreserveSig] int GetValue(ref PropertyKey key, out Variant value);
}
[ComImport, Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IMeter { [PreserveSig] int Peak(out float peak); }
[ComImport, Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISessionManager
{
    void Unused1(); void Unused2();
    [PreserveSig] int GetSessions(out ISessionList list);
}
[ComImport, Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISessionList
{
    [PreserveSig] int Count(out int count);
    [PreserveSig] int Get(int i, out ISession session);
}
[ComImport, Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface ISession
{
    [PreserveSig] int GetState(out int state);
    void Unused1(); void Unused2(); void Unused3(); void Unused4(); void Unused5(); void Unused6(); void Unused7(); void Unused8(); void Unused9(); void Unused10();
    [PreserveSig] int GetProcess(out int id);
}
