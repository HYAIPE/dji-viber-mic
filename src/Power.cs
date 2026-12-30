// Notices the transmitter's power button. The receiver does not report it as a key, only as a side effect: a short press switches noise
// cancelling, which shows in the receiver's status. So this reads the status, and switches noise cancelling back after each press.
// Needs a driver for that channel, see Driver.cs. The format was worked out by github.com/usokawa/dji-mic-mo.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

class PowerButton
{
    public Func<bool> Pressed = delegate { return false; };
    public Action<string> Warning = delegate { };
    public Action Changed = delegate { };
    public volatile bool Ready;   // the channel can be read
    volatile bool paused;
    int revision;
    public bool Paused { get { return paused; } set { paused = value; Interlocked.Increment(ref revision); } }
    public volatile bool Closed;  // lets go of the channel, so that its driver can be removed
    readonly Func<long> clock;

    public PowerButton(Func<long> clock) { this.clock = clock; }

    public void Start()
    {
        new Thread(delegate()
        {
            while (true)
            {
                var file = Bad;
                IntPtr usb = IntPtr.Zero;
                try
                {
                    file = Closed ? Bad : Open();
                    if (file != Bad && WinUsb_Initialize(file, out usb))
                    {
                        int second = 1000;
                        if (WinUsb_SetPipePolicy(usb, 0x86, 3, 4, ref second) &&
                            WinUsb_SetPipePolicy(usb, 0x06, 3, 4, ref second))
                        { Set(true); Read(usb); }
                    }
                }
                catch (Exception) { Warning("receiver status unavailable"); }
                finally
                {
                    if (usb != IntPtr.Zero) WinUsb_Free(usb);
                    if (file != Bad) CloseHandle(file);
                    if (Ready) Set(false);
                }
                Thread.Sleep(1000);
            }
        }) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Power button" }.Start();
    }

    void Set(bool value) { Ready = value; Changed(); }

    void Read(IntPtr usb)
    {
        var data = new byte[1024];
        var packets = new Packets();
        var presses = new Presses();
        int size, number = 0;
        int baseline = Volatile.Read(ref revision);
        long verifyBy = 0;
        bool expected = false;
        int[] transmitters = null;
        int[] previousSet = null;
        while (!Closed)
        {
            if (transmitters != null && clock() >= verifyBy)
            {
                Warning("noise restore unverified");
                return;
            }
            if (!WinUsb_ReadPipe(usb, 0x86, data, data.Length, out size, IntPtr.Zero))
            {
                if (Marshal.GetLastWin32Error() == 121) continue; // no data for a second
                if (transmitters != null) Warning("noise restore unverified");
                return;
            }
            packets.Add(data, size, delegate(byte[] content)
            {
                var noise = Status.Noise(content);
                if (noise == null) return;
                if (previousSet == null || noise.Count != previousSet.Length || !previousSet.All(noise.ContainsKey))
                {
                    if (transmitters != null) Warning("noise restore unverified");
                    previousSet = noise.Keys.ToArray();
                    transmitters = null;
                    presses = new Presses();
                    Changed();
                }
                int current = Volatile.Read(ref revision);
                if (baseline != current) { presses = new Presses(); transmitters = null; baseline = current; }
                if (Paused || Closed) { presses = new Presses(); transmitters = null; return; }
                if (transmitters != null && noise.Count == transmitters.Length &&
                    transmitters.All(id => noise.ContainsKey(id) && noise[id] == expected)) transmitters = null;
                bool? before = presses.See(noise, clock());
                if (before == null || transmitters != null || !Pressed()) return;
                var command = Packets.Command(number++, 0x38, (byte)(before.Value ? 1 : 0));
                int sent;
                bool ok = WinUsb_WritePipe(usb, 0x06, command, command.Length, out sent, IntPtr.Zero);
                if (!CompleteWrite(ok, sent, command.Length)) { Warning("noise restore write failed"); return; }
                transmitters = noise.Keys.ToArray();
                expected = before.Value;
                verifyBy = clock() + 1500;
            });
        }
    }

    internal static bool CompleteWrite(bool ok, int sent, int requested) { return ok && sent == requested; }

    static IntPtr Open()
    {
        var channel = Driver.Channel;
        var set = SetupDiGetClassDevs(ref channel, IntPtr.Zero, IntPtr.Zero, 0x12); // present devices
        if (set == Bad) return Bad;
        var detail = IntPtr.Zero;
        try
        {
            var item = new Interface { Size = Marshal.SizeOf(typeof(Interface)) };
            int size;
            if (!SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref channel, 0, ref item)) return Bad;
            SetupDiGetDeviceInterfaceDetail(set, ref item, IntPtr.Zero, 0, out size, IntPtr.Zero);
            if (size <= 0) return Bad;
            detail = Marshal.AllocHGlobal(size);
            Marshal.WriteInt32(detail, IntPtr.Size == 8 ? 8 : 6);
            if (!SetupDiGetDeviceInterfaceDetail(set, ref item, detail, size, out size, IntPtr.Zero)) return Bad;
            string path = Marshal.PtrToStringUni(new IntPtr(detail.ToInt64() + 4));
            if (!path.StartsWith(@"\\?\usb#vid_2ca3&pid_4011&mi_06#", StringComparison.OrdinalIgnoreCase)) return Bad;
            if (SetupDiEnumDeviceInterfaces(set, IntPtr.Zero, ref channel, 1, ref item) || Marshal.GetLastWin32Error() != 259) return Bad;
            return CreateFile(path, 0xC0000000, 3, IntPtr.Zero, 3, 0x40000000, IntPtr.Zero);
        }
        finally { if (detail != IntPtr.Zero) Marshal.FreeHGlobal(detail); SetupDiDestroyDeviceInfoList(set); }
    }

    static readonly IntPtr Bad = new IntPtr(-1);
    [StructLayout(LayoutKind.Sequential)] struct Interface { public int Size; public Guid Class; public int Flags; public IntPtr Reserved; }
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern IntPtr SetupDiGetClassDevs(ref Guid type, IntPtr bus, IntPtr window, int flags);
    [DllImport("setupapi.dll", SetLastError = true)] static extern bool SetupDiEnumDeviceInterfaces(IntPtr set, IntPtr device, ref Guid type, int i, ref Interface item);
    [DllImport("setupapi.dll", CharSet = CharSet.Unicode)] static extern bool SetupDiGetDeviceInterfaceDetail(IntPtr set, ref Interface item, IntPtr detail, int size, out int need, IntPtr device);
    [DllImport("setupapi.dll")] static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr CreateFile(string path, uint access, int share, IntPtr security, int create, int flags, IntPtr template);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    [DllImport("winusb.dll")] static extern bool WinUsb_Initialize(IntPtr file, out IntPtr usb);
    [DllImport("winusb.dll")] static extern bool WinUsb_Free(IntPtr usb);
    [DllImport("winusb.dll")] static extern bool WinUsb_SetPipePolicy(IntPtr usb, byte pipe, int policy, int size, ref int value);
    [DllImport("winusb.dll", SetLastError = true)] static extern bool WinUsb_ReadPipe(IntPtr usb, byte pipe, byte[] data, int size, out int got, IntPtr overlapped);
    [DllImport("winusb.dll")] static extern bool WinUsb_WritePipe(IntPtr usb, byte pipe, byte[] data, int size, out int sent, IntPtr overlapped);
}

// Tells a press from everything else that changes in the status.
class Presses
{
    Dictionary<int, bool> last = new Dictionary<int, bool>();
    bool? restoring;
    long since = -1500;

    // Takes noise cancelling per transmitter. After a press, returns how it was before, so that it can be put back. Otherwise null.
    public bool? See(Dictionary<int, bool> noise, long now)
    {
        // A transmitter that has just been turned on is not a press. With two of them, one press switches both.
        bool? before = null;
        foreach (var t in noise) if (last.ContainsKey(t.Key) && last[t.Key] != t.Value) before = last[t.Key];
        bool compatible = last.Count == noise.Count && last.Keys.All(noise.ContainsKey) && last.Values.Distinct().Count() == 1;
        last = noise;
        if (restoring != null)
        {
            // It takes about 0.1 seconds. If it does not work, go on with how it is now.
            if (noise.Values.All(x => x == restoring.Value) || now - since > 1500) restoring = null;
            return null;
        }
        if (!compatible || before == null || now - since < 350) return null;
        restoring = before;
        since = now;
        return before;
    }
}

static class Status
{
    // Noise cancelling per transmitter, or null when the packet is about something else.
    public static Dictionary<int, bool> Noise(byte[] d)
    {
        if (d.Length < 41 || d[3] != 3) return null;
        var found = new Dictionary<int, bool>();
        for (int i = 41; i + 31 < d.Length; i += 32)
            if (d[i] == 2 && (d[i + 1] == 1 || d[i + 1] == 2 || d[i + 1] == 4 || d[i + 1] == 8)) found[d[i + 1]] = (d[i + 7] & 1) != 0;
        return found;
    }
}

// Cuts the stream into packets: 55, length and version, CRC-8, 5 bytes of addresses and number, type, command, content, CRC-16.
class Packets
{
    readonly List<byte> buffer = new List<byte>();

    // Calls found with the content of every complete status packet.
    public void Add(byte[] data, int count, Action<byte[]> found)
    {
        for (int i = 0; i < count; i++) buffer.Add(data[i]);
        int at = 0;
        while (buffer.Count - at >= 4)
        {
            if (buffer[at] != 0x55 || Crc8(buffer, at, 3) != buffer[at + 3]) { at++; continue; }
            int size = (buffer[at + 1] | buffer[at + 2] << 8) & 0x3FF;
            if (size < 13) { at++; continue; }
            if (buffer.Count - at < size) break;
            if (Crc16(buffer, at, size - 2) != (buffer[at + size - 2] | buffer[at + size - 1] << 8)) { at++; continue; }
            if (buffer[at + 9] == 0x5B && buffer[at + 10] == 0x03) found(buffer.GetRange(at + 11, size - 13).ToArray());
            at += size;
        }
        buffer.RemoveRange(0, at);
    }

    // Changes one setting on all transmitters.
    public static byte[] Command(int number, byte setting, byte value)
    {
        var p = new byte[] { 0x55, 0x16, 0x04, 0, 0x02, 0x5A, (byte)number, (byte)(number >> 8), 0x40, 0x5B, 0x01, 0x02, 0xFF, 0xFF, 0, 0, setting, 0, 1, value, 0, 0 };
        p[3] = (byte)Crc8(p, 0, 3);
        int crc = Crc16(p, 0, 20);
        p[20] = (byte)crc;
        p[21] = (byte)(crc >> 8);
        return p;
    }

    static int Crc8(IList<byte> data, int from, int count) { return Crc(data, from, count, 0x77, 0x8C); }
    static int Crc16(IList<byte> data, int from, int count) { return Crc(data, from, count, 0x3692, 0x8408); }
    static int Crc(IList<byte> data, int from, int count, int crc, int polynomial)
    {
        for (int i = from; i < from + count; i++)
        {
            crc ^= data[i];
            for (int k = 0; k < 8; k++) crc = crc >> 1 ^ ((crc & 1) != 0 ? polynomial : 0);
        }
        return crc;
    }
}
