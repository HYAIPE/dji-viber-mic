// The mic connected straight to the computer, without the receiver. Its voice and its buttons come through one serial channel.
// Reads only: nothing is ever sent to the mic. The channel falls silent while Windows uses the mic as a headset,
// so the voice is taken from the channel too and passed on through a virtual cable, see Cable.cs.
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Threading;

class Bluetooth
{
    public Action Pressed = delegate { }, Power = delegate { }, Changed = delegate { };
    public Func<bool> Wanted = delegate { return false; };   // whether to connect at all
    public Func<bool> Speaking = delegate { return false; }; // whether anything should hear the voice
    public volatile bool Ready;  // reports are coming in
    public volatile bool Silent; // connected, but nothing comes: Windows uses it as a headset
    public double Peak { get { return Volatile.Read(ref peak); } }
    double peak;
    readonly Func<long> clock;

    public Bluetooth(Func<long> clock) { this.clock = clock; }

    public void Start()
    {
        new Thread(delegate()
        {
            int failures = 0;
            while (true)
            {
                bool worked = false;
                try
                {
                    ulong address = Wanted() ? Find() : 0;
                    if (address != 0 && HasChannel(address)) worked = Listen(address);
                    else if (address == 0) worked = true; // not there, so there is no reason to wait longer each time
                }
                catch (SocketException) { }
                catch (Exception) { }
                finally { Set(false, false); }
                failures = worked ? 0 : Math.Min(failures + 1, 5);
                Thread.Sleep(1000 + 1500 * failures);
            }
        }) { IsBackground = true, Priority = ThreadPriority.AboveNormal, Name = "Bluetooth" }.Start();
    }

    void Set(bool ready, bool silent)
    {
        if (Ready == ready && Silent == silent) return;
        Ready = ready;
        Silent = silent;
        if (!ready) Volatile.Write(ref peak, 0);
        Changed();
    }

    // Returns whether there were any reports.
    bool Listen(ulong address)
    {
        bool worked = false;
        var buffer = new byte[8192];
        var radio = new Radio();
        var taps = new Taps();
        using (var speaker = new Speaker(clock))
        using (var socket = new Socket((AddressFamily)32, SocketType.Stream, (ProtocolType)3)) // Bluetooth, RFCOMM
        {
            socket.Connect(new Address(address));
            long heard = clock();
            radio.Gap = taps.Lose;
            radio.Report = delegate(byte[] report)
            {
                heard = clock();
                worked = true;
                Set(true, false);
                int seen = taps.See(report, heard, radio.Elapsed);
                if ((seen & Taps.Mic) != 0) Pressed();
                if ((seen & Taps.Power) != 0) Power();
            };
            radio.Sound = delegate(int lost, byte[] frame) { Volatile.Write(ref peak, Ready && Speaking() ? Math.Max(speaker.Say(lost, frame), peak * 0.95) : speaker.Rest()); };
            while (Wanted())
            {
                if (socket.Poll(100000, SelectMode.SelectRead))
                {
                    int count = socket.Receive(buffer);
                    if (count == 0) return worked;
                    radio.Feed(buffer, count);
                }
                long quiet = clock() - heard;
                if (quiet > (Ready ? 850 : 2000)) { taps.Lose(); Set(false, true); }
                if (quiet > 6000) return worked;
            }
        }
        return worked;
    }

    // The one first-generation Mic Mini that is connected right now, or 0. With two there is no telling which one is meant.
    static ulong Find()
    {
        ulong found = 0;
        var search = new Search { Size = Marshal.SizeOf(typeof(Search)), Connected = true };
        var item = new Device { Size = Marshal.SizeOf(typeof(Device)) };
        IntPtr handle = BluetoothFindFirstDevice(ref search, ref item);
        if (handle == IntPtr.Zero) return 0;
        try
        {
            do
            {
                if (!item.Connected || !IsMini(item.Name)) continue;
                if (found != 0) return 0;
                found = item.Address;
            }
            while (BluetoothFindNextDevice(handle, ref item));
        }
        finally { BluetoothFindDeviceClose(handle); }
        return found;
    }

    internal static bool IsMini(string name) { return System.Text.RegularExpressions.Regex.IsMatch(name ?? "", @"\ADJI Mic Mini-[0-9A-Z]{4,8}\z"); }

    // Whether the mic offers the one serial service we know, on the channel we know. It has others that can make it hang, so nothing else is tried.
    static bool HasChannel(ulong address)
    {
        var a = BitConverter.GetBytes(address);
        IntPtr context = Marshal.StringToHGlobalUni(string.Format("({0:X2}:{1:X2}:{2:X2}:{3:X2}:{4:X2}:{5:X2})", a[5], a[4], a[3], a[2], a[1], a[0]));
        IntPtr buffer = Marshal.AllocHGlobal(16384), lookup;
        var service = GCHandle.Alloc(Serial, GCHandleType.Pinned);
        var ports = new List<int>();
        try
        {
            using (new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp)) { } // starts Windows' socket library
            var query = new Query { Size = Marshal.SizeOf(typeof(Query)), Service = service.AddrOfPinnedObject(), Context = context, Space = 16 };
            const int flags = 0x1100; // ask the mic itself, and return addresses
            if (WSALookupServiceBeginW(ref query, flags, out lookup) != 0) return false;
            try
            {
                for (int size = 16384; WSALookupServiceNextW(lookup, flags, ref size, buffer) == 0; size = 16384)
                {
                    var found = (Query)Marshal.PtrToStructure(buffer, typeof(Query));
                    IntPtr remote = found.Addresses > 0 ? Marshal.ReadIntPtr(found.AddressList, IntPtr.Size * 2) : IntPtr.Zero;
                    ports.Add(remote == IntPtr.Zero ? 0 : Marshal.ReadInt32(remote, 26));
                }
            }
            finally { WSALookupServiceEnd(lookup); }
            return ports.Count == 1 && ports[0] == Channel;
        }
        finally { service.Free(); Marshal.FreeHGlobal(buffer); Marshal.FreeHGlobal(context); }
    }

    const int Channel = 12;
    static readonly Guid Serial = new Guid("00001101-0000-1000-8000-00805F9B34FB");

    // Windows' SOCKADDR_BTH: family, address, service, channel.
    class Address : EndPoint
    {
        readonly ulong address;
        public Address(ulong address) { this.address = address; }
        public override AddressFamily AddressFamily { get { return (AddressFamily)32; } }
        public override EndPoint Create(SocketAddress other) { return this; }
        public override SocketAddress Serialize()
        {
            var all = new SocketAddress(AddressFamily, 30);
            var a = BitConverter.GetBytes(address);
            for (int i = 0; i < 8; i++) all[2 + i] = a[i];
            all[26] = Channel;
            return all;
        }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct Device
    {
        public int Size; public ulong Address; public uint Kind; public bool Connected, Remembered, Authenticated;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)] public short[] Times;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 248)] public string Name;
    }
    [StructLayout(LayoutKind.Sequential)] struct Search { public int Size; public bool Authenticated, Remembered, Unknown, Connected, Inquire; public byte Timeout; public IntPtr Radio; }
    [StructLayout(LayoutKind.Sequential)]
    struct Query
    {
        public int Size; public IntPtr Name, Service, Version, Comment; public int Space; public IntPtr Provider, Context;
        public int Protocols; public IntPtr ProtocolList, Text; public int Addresses; public IntPtr AddressList; public int Flags; public IntPtr Blob;
    }
    [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)] static extern IntPtr BluetoothFindFirstDevice(ref Search search, ref Device device);
    [DllImport("bthprops.cpl", CharSet = CharSet.Unicode)] static extern bool BluetoothFindNextDevice(IntPtr handle, ref Device device);
    [DllImport("bthprops.cpl")] static extern bool BluetoothFindDeviceClose(IntPtr handle);
    [DllImport("ws2_32.dll", CharSet = CharSet.Unicode)] static extern int WSALookupServiceBeginW(ref Query query, int flags, out IntPtr lookup);
    [DllImport("ws2_32.dll", CharSet = CharSet.Unicode)] static extern int WSALookupServiceNextW(IntPtr lookup, int flags, ref int size, IntPtr buffer);
    [DllImport("ws2_32.dll")] static extern int WSALookupServiceEnd(IntPtr lookup);
}
