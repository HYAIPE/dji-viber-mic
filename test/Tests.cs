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
            var w = new Widget { Attached = true };
            set(w);
            Save(w.Picture(), Path.Combine(folder, name + ".png"));
        };
        var speaking = new MicState { Present = true, Listener = "voice typing", Peak = 0.16 };
        shot("ready", delegate { });
        shot("listening", delegate(Widget w) { w.Sound = speaking; });
        shot("sent", delegate(Widget w) { w.Done = 1; });
        shot("entered", delegate(Widget w) { w.Done = 1; w.Sound = new MicState { Present = true, Listener = "voice typing", Peak = 0.004 }; });
        shot("not-sent", delegate(Widget w) { w.Message = "not sent: window changed"; });
        shot("unplugged", delegate(Widget w) { w.Attached = false; });
        shot("other-mic", delegate(Widget w) { w.Sound = new MicState { Present = true, Other = "Voicemeeter Out B1 (VB-Audio Voicemeeter VAIO)" }; });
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
