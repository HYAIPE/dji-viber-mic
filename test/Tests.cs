// Run with: powershell -ExecutionPolicy Bypass -File src/build.ps1 -Test
// Needs no microphone. The key tests catch their own keys, so nothing reaches your other programs.
// "Tests.exe shots <folder>" draws the widget into PNG files, without showing it.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

static class Tests
{
    static int failed, passed;
    static void Check(bool ok, string what) { if (ok) passed++; else { failed++; Console.WriteLine("FAILED  " + what); } }

    [STAThread]
    static int Main(string[] args)
    {
        // Never touch the real settings.
        Environment.SetEnvironmentVariable("DJI_VIBE_MIC_DATA", Path.Combine(Path.GetTempPath(), "dji-vibe-mic-test-" + Process.GetCurrentProcess().Id));
        if (args.Length == 2 && args[0] == "shots") { Shots(args[1]); return 0; }
        DoublePress();
        StopAfterEnter();
        WaitBeforeEnter();
        PauseBeforeStop();
        StatusPackets();
        PowerPresses();
        OldSettings();
        ReceiverButton();
        VolumeKeys();
        Shortcuts();
        SentKeys();
        LevelScale();
        Console.WriteLine(passed + " checks passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    static void DoublePress()
    {
        var once = new Once();
        Check(once.Allow(0), "the very first press");
        Check(!once.Allow(150) && !once.Allow(400), "a double or triple press counts once");
        Check(once.Allow(1200), "pressing again to stop");
        Check(!once.Allow(1300), "and only once");
        // Measured on a DJI Mic Mini receiver (2CA3:4011): it reported the release 1 ms after the press.
        var watch = Stopwatch.StartNew();
        var guard = new VolumeGuard(delegate { return 5000 + watch.ElapsedMilliseconds; });
        guard.SetActive(true);
        guard.Button(true, 5000); guard.Button(false, 5001);
        Check(guard.Swallow(0xAF, true) && guard.Swallow(0xAF, false), "the volume key that follows such a short press");
    }

    static void StopAfterEnter()
    {
        int time = 0;
        Action<int> sleep = delegate(int ms) { time += ms; };
        Func<bool> on = delegate { return true; };
        Func<string> fine = delegate { return null; };
        Check(Stop.Wait(on, fine, sleep) == null && time >= 200 && time <= 500, "turned off shortly after Enter, at " + time);
        time = 0;
        Check(Stop.Wait(delegate { return time < 100; }, fine, sleep) == "", "never turned on again when it has stopped by itself");
        time = 0;
        Check(Stop.Wait(on, delegate { return time < 900 ? "a key is held" : null; }, sleep) == null && time >= 900 && time < 1100, "waits for Ctrl to be let go after Ctrl+Enter, at " + time);
        time = 0;
        Check(Stop.Wait(delegate { return time < 600; }, delegate { return "a key is held"; }, sleep) == "", "stopped by itself while a key was held");
        time = 0;
        Check(Stop.Wait(on, delegate { return "a key is held"; }, sleep) == "a key is held" && time < 3000, "gives up when a key stays held");
    }

    // Times are those of a real stop: listening ends about 200 ms after the press.
    static void WaitBeforeEnter()
    {
        int time = 0;
        Action<int> sleep = delegate(int ms) { time += ms; };
        Func<bool> stops = delegate { return time < 200; };
        Func<string> fine = delegate { return null; };
        Check(Send.Wait(Send.Settle, stops, fine, sleep) == null && time >= 1200 && time < 1400, "Enter comes a second after the end, at " + time);
        time = 0;
        Check(Send.Wait(Send.Settle, delegate { return true; }, fine, sleep) == "still listening" && time <= 2100, "gives up when listening goes on");
        foreach (int at in new[] { 0, 80, 600, 1160 })
        {
            time = 0;
            Check(Send.Wait(Send.Settle, stops, delegate { return time >= at ? "window changed" : null; }, sleep) == "window changed", "a problem after " + at + " ms");
        }
        time = 0;
        Check(Send.Wait(Send.Settle, delegate { return time < 200 || time > 700; }, fine, sleep) == "listening again", "never while listening again");
        // The mic button first, then the power button: the last words may still be on their way.
        Check(Send.Rest(true, 0) == 1000 && Send.Rest(false, 300) == 700 && Send.Rest(false, 1000) == 0 && Send.Rest(false, 5000000) == 0, "only waits for what is left");
        time = 0;
        Check(Send.Wait(700, delegate { return false; }, fine, sleep) == null && time >= 700 && time < 800, "and then presses Enter, at " + time);
    }

    static void PauseBeforeStop()
    {
        int time = 0;
        Action<int> sleep = delegate(int ms) { time += ms; };
        Func<bool> on = delegate { return true; };
        Func<string> fine = delegate { return null; };
        Check(Send.Pause(on, delegate { return 100 + time; }, fine, sleep) == null && time >= 900 && time < 1000, "tapped 0.1 seconds after the last word, at " + time);
        time = 0;
        Check(Send.Pause(on, delegate { return 3000; }, fine, sleep) == null && time == 0, "no wait when it has been quiet for long");
        Check(Send.Pause(on, delegate { return time < 800 ? 0 : time - 800; }, fine, sleep) == null && time >= 1800 && time < 1900, "still talking for a moment, at " + time);
        time = 0;
        Check(Send.Pause(on, delegate { return 0; }, fine, sleep) == null && time >= 2500 && time < 2600, "a noisy room, at " + time);
        time = 0;
        Check(Send.Pause(delegate { return time < 200; }, delegate { return 0; }, fine, sleep) == null && time < 300, "voice typing stopped by itself");
        time = 0;
        Check(Send.Pause(on, delegate { return 0; }, delegate { return time >= 400 ? "stopped" : null; }, sleep) == "stopped" && time < 500, "the mic button in the meantime");
    }

    static void OldSettings()
    {
        string folder = Environment.GetEnvironmentVariable("DJI_VIBE_MIC_DATA");
        Directory.CreateDirectory(folder);
        try
        {
            File.WriteAllText(Path.Combine(folder, "widget.json"), "{\"command\":true,\"view\":0}");
            Check(new Widget().View == 0, "settings of another version still count");
            File.WriteAllText(Path.Combine(folder, "widget.json"), "{broken");
            Check(new Widget().View == 1, "a broken file means the defaults");
        }
        finally { Directory.Delete(folder, true); }
    }

    static byte[] Bytes(string hex) { return Enumerable.Range(0, hex.Length / 2).Select(i => Convert.ToByte(hex.Substring(i * 2, 2), 16)).ToArray(); }

    static void StatusPackets()
    {
        // Recorded from a receiver with two transmitters, noise cancelling off.
        var real = Bytes("557604a65a020000005b03036600030000000020002106000000000000000000000000000000000000000000030000001e00000002010000001a902400000000000000000000000000000000000000000000000002020000001a9024000000000000000000000000000000000000000000000000067e");
        var found = new List<byte[]>();
        var packets = new Packets();
        packets.Add(real, real.Length, found.Add);
        Check(found.Count == 1, "a real packet");
        var noise = Status.Noise(found[0]);
        Check(noise != null && noise.Count == 2 && !noise[1] && !noise[2], "both transmitters, noise cancelling off");
        found[0][41 + 32 + 7] |= 1;
        noise = Status.Noise(found[0]);
        Check(!noise[1] && noise[2], "noise cancelling on for the second one");
        found[0][3] = 5;
        Check(Status.Noise(found[0]) == null && Status.Noise(new byte[3]) == null, "packets about something else");

        found.Clear();
        var stream = new byte[] { 0x55, 1, 2, 0x55 }.Concat(real).Concat(new byte[] { 9, 0x55 }).Concat(real).ToArray();
        foreach (var b in stream) packets.Add(new[] { b }, 1, found.Add);
        Check(found.Count == 2, "byte by byte with junk in between, found " + found.Count);
        found.Clear();
        var broken = (byte[])real.Clone();
        broken[60] ^= 1;
        new Packets().Add(broken, broken.Length, found.Add);
        Check(found.Count == 0, "a damaged packet does not count");
        // The same command as dji-mic-mo makes it: number 300, noise cancelling on.
        Check(Packets.Command(300, 0x38, 1).SequenceEqual(Bytes("551604fc025a2c01405b0102ffff000038000101368a")), "the command for noise cancelling");
    }

    // The order of things is that of a recording with two transmitters.
    static void PowerPresses()
    {
        var p = new Presses();
        Func<int, bool, bool, bool?> see = delegate(int time, bool one, bool two) { return p.See(new Dictionary<int, bool> { { 1, one }, { 2, two } }, time); };
        Check(p.See(new Dictionary<int, bool>(), 0) == null, "no transmitter");
        Check(p.See(new Dictionary<int, bool> { { 1, false } }, 1000) == null, "a transmitter that is turned on is not a press");
        Check(see(2000, false, true) == null, "nor is a second one, even with another setting");
        see(2100, false, false); see(4000, false, false);
        Check(see(5000, true, true) == false, "a press");
        Check(see(5050, true, false) == null && see(5100, false, false) == null, "putting it back is not a press");
        Check(see(6000, false, false) == null, "nothing happened");
        Check(see(7000, true, true) == false && see(7100, false, false) == null, "the next press");
        Check(see(9000, true, false) == false && see(9100, false, false) == null, "a press that shows on one transmitter first");
        p = new Presses();
        see(0, true, true);
        Check(see(1000, false, false) == true && see(1100, true, true) == null, "a press when noise cancelling is on");
        Check(see(3000, false, false) == true && see(3500, false, false) == null && see(4600, false, false) == null, "it cannot be put back");
        Check(see(6000, true, true) == false, "and the button still works");
    }

    static void ReceiverButton()
    {
        Check(Receiver.IsButton(new ushort[] { 0xE9, 0 }, 1), "volume up is the button");
        Check(Receiver.IsButton(new ushort[] { 0xCD, 0xEA }, 2), "volume down is the button");
        Check(!Receiver.IsButton(new ushort[] { 0xE2, 0xE9 }, 1), "mute is not, and old values do not count");
        Check(!Receiver.IsButton(new ushort[] { 0xE9 }, 0), "nothing pressed");
    }

    static void VolumeKeys()
    {
        const int Up = 0xAF, Down = 0xAE;
        long now = 10000;
        var watch = Stopwatch.StartNew();
        var guard = new VolumeGuard(delegate { return now + watch.ElapsedMilliseconds; });
        Func<long> time = delegate { return now + watch.ElapsedMilliseconds; };
        guard.SetActive(true);

        Check(!guard.Swallow(Up, true) && !guard.Swallow(Up, false), "a keyboard's volume key works");
        guard.Button(true, time());
        Check(guard.Swallow(Up, true), "key after the report");
        guard.Button(false, time());
        Check(guard.Swallow(Up, false), "its release");
        Check(!guard.Swallow(Up, false), "a release only once");
        now += 1000;
        guard.Button(true, time());
        now += 600;
        Check(guard.Swallow(Up, true), "repeats while the button is held");
        guard.Button(false, time());
        guard.Swallow(Up, false);
        now += 1000;
        var late = new Thread(delegate() { Thread.Sleep(10); guard.Button(true, time()); });
        late.Start();
        Check(guard.Swallow(Down, true), "key just before the report");
        late.Join();
        guard.Button(false, time());
        guard.Swallow(Down, false);
        now += 1000;
        var wait = Stopwatch.StartNew();
        Check(!guard.Swallow(Up, true) && wait.ElapsedMilliseconds < 150, "a keyboard's volume key is not held up for long");
        guard.SetActive(false);
        guard.Button(true, time());
        Check(!guard.Swallow(Up, true), "a paused widget leaves the button alone");
    }

    static void Shortcuts()
    {
        foreach (var s in new[] { "Win+H", "Enter", "Ctrl+Z", "Ctrl+Shift+F13", "Win+Ctrl+Alt+Shift+Space", "Ctrl+=", "Alt+-", "Esc", "Key226" })
        {
            var parsed = Shortcut.Parse(s);
            Check(parsed != null && parsed.ToString() == s, "reads " + s);
        }
        Check(Shortcut.Parse("ctrl+z").ToString() == "Ctrl+Z", "upper and lower case");
        foreach (var s in new[] { null, "", "Ctrl+", "Foo+A", "Win", "Ctrl+Banana" }) Check(Shortcut.Parse(s) == null, "refuses " + (s ?? "null"));
        Check(Shortcut.Parse("Win+H").Meaning == "voice typing", "names voice typing");
    }

    static void SentKeys()
    {
        var hook = new KeyboardHook(new VolumeGuard(delegate { return 0; }));
        Check(hook.Start(), "the keyboard hook starts");
        var seen = new List<string>();
        hook.OwnKeys = delegate(int key, bool down) { lock (seen) seen.Add(key.ToString("X2") + (down ? "+" : "-")); return true; };
        foreach (var pair in new[] { new[] { "Win+H", "5B+ 48+ 48- 5B-" }, new[] { "Enter", "0D+ 0D-" }, new[] { "Ctrl+Z", "A2+ 5A+ 5A- A2-" } })
        {
            lock (seen) seen.Clear();
            Check(Shortcut.Parse(pair[0]).Send(), pair[0] + " is accepted");
            for (int i = 0; i < 50; i++) { Thread.Sleep(10); lock (seen) if (seen.Count == pair[1].Split(' ').Length) break; }
            lock (seen) Check(string.Join(" ", seen) == pair[1], pair[0] + " was sent as " + string.Join(" ", seen));
        }
    }

    static void LevelScale()
    {
        Check(Widget.Filled(0, 32) == 0 && Widget.Filled(0.001, 32) == 0, "silence is empty");
        Check(Widget.Filled(1, 32) == 32, "the loudest is full");
        Check(Widget.Filled(0.1, 32) > 10 && Widget.Filled(0.1, 32) < 28, "speech is in between");
    }

    // ---- Pictures ----

    static void Shots(string folder)
    {
        Directory.CreateDirectory(folder);
        Action<string, Action<Widget>> shot = delegate(string name, Action<Widget> set)
        {
            var w = new Widget { Attached = true, PowerReady = true };
            set(w);
            Save(w.Picture(), Path.Combine(folder, name + ".png"));
        };
        var speaking = new MicState { Present = true, Listener = "voice typing", Peak = 0.16 };
        shot("ready", delegate { });
        shot("listening", delegate(Widget w) { w.Sound = speaking; });
        shot("sent", delegate(Widget w) { w.Done = 1; });
        shot("entered", delegate(Widget w) { w.Done = 1; w.Sound = new MicState { Present = true, Listener = "voice typing", Peak = 0.004 }; });
        shot("sending", delegate(Widget w) { w.Sending = true; });
        shot("no-power", delegate(Widget w) { w.PowerReady = false; w.Sound = speaking; });
        shot("not-sent", delegate(Widget w) { w.Message = "not sent: window changed"; });
        shot("unplugged", delegate(Widget w) { w.Attached = false; });
        shot("other-mic", delegate(Widget w) { w.Sound = new MicState { Present = true, Other = "Headset Microphone (USB Audio Device)" }; });
        shot("line-ready", delegate(Widget w) { w.View = 0; });
        shot("line-listening", delegate(Widget w) { w.View = 0; w.Sound = speaking; });
    }

    static void Save(BitmapSource picture, string file)
    {
        var png = new PngBitmapEncoder();
        png.Frames.Add(BitmapFrame.Create(picture));
        using (var f = File.Create(file)) png.Save(f);
    }
}
