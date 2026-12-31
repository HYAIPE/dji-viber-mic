// Passes the voice from Bluetooth on to other programs. Windows lets no ordinary program be a microphone, so this needs a virtual cable:
// VB-CABLE by VB-Audio. What is played into its input comes out of its output, which Windows uses like a microphone.
using System;
using System.Runtime.InteropServices;

static class Cable
{
    const string Driver = "VB-Audio Virtual Cable";
    internal static bool Is(string driver) { return driver == Driver; }

    // One end of the cable: what programs play into (flow 0) or what they listen to (flow 1). Null without a cable.
    public static IDevice Find(IDevices devices, int flow)
    {
        return Mic.Find(devices, flow, delegate(IDevice d)
        {
            if (!Is(Mic.Driver(d))) return false;
            string name = Mic.Name(d);
            return name == null || name.IndexOf("16ch", StringComparison.OrdinalIgnoreCase) < 0; // the same cable once more, with 16 channels
        });
    }
}

// Decodes the voice and plays it into the cable. Used by one thread only.
class Speaker : IDisposable
{
    readonly Func<long> clock;
    readonly float[] pcm = new float[Voice.Samples];
    readonly float[] quiet = new float[Voice.Samples];
    Voice voice;
    IDevices devices;
    IDevice device;
    IAudio audio;
    IAudioOut output;
    bool playing;
    long retryAt;
    // The mic sends in bursts. This much waits in the cable, so that it never runs dry between two of them.
    const int Ahead = Voice.Rate * 100 / 1000, Most = Voice.Rate * 250 / 1000;

    public Speaker(Func<long> clock) { this.clock = clock; }

    // Returns how loud the frame is, from 0 to 1.
    public double Say(int lost, byte[] frame)
    {
        if (voice == null) voice = new Voice();
        else for (int i = 0; i < Math.Min(lost, 4); i++) { voice.Decode(null, pcm); Play(pcm); }
        voice.Decode(frame, pcm);
        Play(pcm);
        double peak = 0;
        foreach (float x in pcm) peak = Math.Max(peak, Math.Abs(x));
        return peak;
    }

    // Nobody listens, so nothing is decoded or played.
    public double Rest()
    {
        if (voice != null) { voice = null; Close(); }
        return 0;
    }

    void Play(float[] samples)
    {
        if (output == null && (clock() < retryAt || !Open())) return;
        int waiting;
        if (audio.Waiting(out waiting) != 0) { Close(); return; }
        if (waiting == 0) for (int i = 0; i < Ahead / Voice.Samples; i++) if (!Put(quiet)) return;
        if (waiting > Most) return; // the mic's clock is a little faster than the cable's
        if (!Put(samples)) return;
        if (!playing) { playing = true; if (audio.Start() != 0) Close(); }
    }

    bool Put(float[] samples)
    {
        IntPtr to;
        if (output.Take(samples.Length, out to) == 0)
        {
            Marshal.Copy(samples, 0, to, samples.Length);
            if (output.Give(samples.Length, 0) == 0) return true;
        }
        Close();
        return false;
    }

    bool Open()
    {
        retryAt = clock() + 2000;
        IntPtr format = IntPtr.Zero;
        try
        {
            devices = (IDevices)(object)new DeviceEnumerator();
            device = Cable.Find(devices, 0);
            if (device == null) { Close(); return false; }
            audio = Mic.Activate<IAudio>(device);
            // One channel of 48 kHz floating point. Windows converts it to what the cable uses.
            format = Marshal.AllocHGlobal(18);
            Marshal.Copy(new short[] { 3, 1, unchecked((short)48000), 0, unchecked((short)(192000 & 0xFFFF)), 192000 >> 16, 4, 32, 0 }, 0, format, 9);
            if (audio.Open(0, unchecked((int)0x88000000), 4000000, 0, format, IntPtr.Zero) != 0) { Close(); return false; }
            var type = typeof(IAudioOut).GUID;
            object service;
            if (audio.Service(ref type, out service) != 0) { Close(); return false; }
            output = (IAudioOut)service;
            return true;
        }
        catch (Exception) { Close(); return false; }
        finally { Marshal.FreeHGlobal(format); }
    }

    void Close()
    {
        if (playing && audio != null) audio.Stop();
        playing = false;
        Mic.Release(output); output = null;
        Mic.Release(audio); audio = null;
        Mic.Release(device); device = null;
        Mic.Release(devices); devices = null;
    }

    public void Dispose() { Close(); }
}

[ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudio
{
    [PreserveSig] int Open(int share, int flags, long duration, long period, IntPtr format, IntPtr session);
    void Unused1(); void Unused2();
    [PreserveSig] int Waiting(out int samples);
    void Unused3(); void Unused4(); void Unused5();
    [PreserveSig] int Start();
    [PreserveSig] int Stop();
    void Unused6(); void Unused7();
    [PreserveSig] int Service(ref Guid type, [MarshalAs(UnmanagedType.IUnknown)] out object service);
}
[ComImport, Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IAudioOut
{
    [PreserveSig] int Take(int samples, out IntPtr data);
    [PreserveSig] int Give(int samples, int flags);
}
