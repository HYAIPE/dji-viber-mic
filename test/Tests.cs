// Run with: powershell -ExecutionPolicy Bypass -File src/build.ps1 -Test
// Hardware-free. Shortcut tests inspect event arrays without installing a hook or injecting keys. The flow tests run the real widget
// with a pretended mic, text box and keyboard.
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
using System.Windows.Threading;
using Reflected = System.Reflection.BindingFlags;

static class Tests
{
    static int failed, passed;
    static void Check(bool ok, string what) { if (ok) passed++; else { failed++; Console.WriteLine("FAILED  " + what); } }

    [STAThread]
    static int Main(string[] args)
    {
        // Never press a real key and never touch the real settings.
        Shortcut.Insert = delegate { throw new InvalidOperationException("a test pressed a key"); };
        Environment.SetEnvironmentVariable("DJI_VIBE_MIC_DATA", Path.Combine(Path.GetTempPath(), "dji-vibe-mic-test-" + Process.GetCurrentProcess().Id));
        if (args.Length == 2 && args[0] == "shots") { Shots(args[1]); return 0; }
        if (args.Length == 1 && args[0] == "probe") return Probe();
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
        IntentAndRecovery();
        SubmissionSequence();
        var failedGuard = new VolumeGuard(delegate { return 0; });
        var failedHook = new KeyboardHook(failedGuard);
        Check(!failedHook.Start(delegate { return IntPtr.Zero; }) && !failedGuard.Swallow(0xAF, true), "hook installation failure leaves keyboard usable");
        foreach (string reason in new[] { "paused", "window changed", "target closed", "receiver disconnected", "hook unavailable" })
        {
            bool injected = false;
            Check(Send.Inject(delegate { return reason; }, delegate { injected = true; return true; }) == reason && !injected, "final validation: " + reason);
        }
        Check(Send.Inject(delegate { return null; }, delegate { return false; }) != null, "failed injection is reported");
        ConfirmPrompt();
        Pausing();
        FocusReports();
        Rights();
        DoubleEnter();
        Flows();
        LevelScale();
        Console.WriteLine(passed + " checks passed, " + failed + " failed");
        return failed == 0 ? 0 : 1;
    }

    // Read-only local diagnostics. Does not start any receiver, audio or hook threads.
    static int Probe()
    {
        var clock = Stopwatch.StartNew();
        var widget = new Widget();
        Console.WriteLine("Widget construction (ms): " + clock.ElapsedMilliseconds);
        var guard = new VolumeGuard(delegate { return clock.ElapsedMilliseconds; });
        guard.SetActive(true);
        long start = clock.ElapsedTicks;
        for (int i = 0; i < 100000; i++) guard.Swallow(0xAF, true);
        Console.WriteLine("100000 unmatched volume policy calls (ms): " + (clock.ElapsedTicks - start) * 1000 / Stopwatch.Frequency);
        Console.WriteLine("Probe working set (bytes): " + Process.GetCurrentProcess().WorkingSet64);
        string device = Driver.Device();
        Console.WriteLine("Single supported receiver present: " + (device != null));
        bool named;
        if (device != null) Console.WriteLine("Status interface binding: " + Driver.Inspect(device, out named) + ", widget GUID: " + named + ", recovery journal: " + Driver.HasRecovery(device));
        GC.KeepAlive(widget);
        return 0;
    }

    static void DoublePress()
    {
        var once = new Once();
        Check(once.Allow(0), "the very first press");
        Check(!once.Allow(150) && !once.Allow(400), "a double or triple press counts once");
        Check(once.Allow(1200), "pressing again to stop");
        Check(!once.Allow(1300), "and only once");
        // Measured on a DJI Mic Mini receiver (2CA3:4011): it reported the release 1 ms after the press.
        foreach (int late in new[] { 1, 35, 36 })
        {
            var guard = new VolumeGuard(delegate { return 5001 + late; });
            guard.SetActive(true);
            guard.Button(Receiver.Up, 5000); guard.Button(0, 5001);
            Check(guard.Swallow(0xAF, true) == (late <= 35) && guard.Swallow(0xAF, false) == (late <= 35), "the volume key that follows such a short press by " + late + " ms");
        }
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
            foreach (bool saved in new[] { true, false })
            {
                File.WriteAllText(Path.Combine(folder, "widget.json"), "{\"confirmPower\":" + (saved ? "true" : "false") + "}");
                Check((bool)Field(new Widget(), "confirmPower") == saved, "a saved choice about confirming is kept: " + saved);
            }
            File.WriteAllText(Path.Combine(folder, "widget.json"), "{\"view\":0}");
            Check(!(bool)Field(new Widget(), "confirmPower"), "without one, power sends directly");
            File.WriteAllText(Path.Combine(folder, "widget.json"), "{broken");
            Check(new Widget().View == 1, "a broken file means the defaults");
            // A missing comma, as after editing by hand. Sending to every app would be the wrong guess.
            string typo = "{\"allowedApps\":[\"notepad\"] \"view\":0}";
            foreach (string json in new[] { typo, "{broken", "[1]", "{\"allowedApps\":\"notepad\"}", "{\"allowedApps\":[\"\"]}" })
            {
                File.WriteAllText(Path.Combine(folder, "widget.json"), json);
                var broken = new Widget();
                Check(broken.SettingsBroken && Apps(broken).Length == 1 && Apps(broken)[0] == "<unreadable>", "nothing is sent with " + json);
                Call(broken, "SaveSettings");
                Pump(50);
                Check(File.ReadAllText(Path.Combine(folder, "widget.json")) == json, "and the file is left alone: " + json);
            }
            File.WriteAllText(Path.Combine(folder, "widget.json"), "{\"allowedApps\":[\"notepad\"]}");
            Check(!new Widget().SettingsBroken && Apps(new Widget()).Single() == "notepad", "a good allowlist");
            // Written by hand. Not reading one of these as an allowlist would mean sending to every app.
            foreach (string json in new[] { "{\"allowedapps\":[\"notepad\"]}", "{\"AllowedApps\":[\" notepad.exe \"]}", "{\"allowedApps\":[\"notepad.EXE\"]}" })
            {
                File.WriteAllText(Path.Combine(folder, "widget.json"), json);
                Check(!new Widget().SettingsBroken && Apps(new Widget()).SequenceEqual(new[] { "notepad" }), "understands " + json);
            }
            foreach (string json in new[] { "{\"allowedApps\":null}", "{\"allowedApps\":[\"notepad\"],\"allowedapps\":[]}" })
            {
                File.WriteAllText(Path.Combine(folder, "widget.json"), json);
                Check(new Widget().SettingsBroken, "nothing is sent with " + json);
            }
            File.WriteAllText(Path.Combine(folder, "widget.json"), "");
            Check(!new Widget().SettingsBroken && Apps(new Widget()).Length == 0, "an empty file holds no allowlist");
            File.Delete(Path.Combine(folder, "widget.json"));
            Check(!new Widget().SettingsBroken && Apps(new Widget()).Length == 0, "the first start");
        }
        finally { Directory.Delete(folder, true); }
    }

    const Reflected Hidden = Reflected.Instance | Reflected.NonPublic;
    static object Field(Widget w, string name) { return typeof(Widget).GetField(name, Hidden).GetValue(w); }
    static void Set(object o, string name, object value) { o.GetType().GetField(name, Hidden | Reflected.Public).SetValue(o, value); }
    static object Call(Widget w, string name) { return typeof(Widget).GetMethod(name, Hidden).Invoke(w, null); }
    static string[] Apps(Widget w) { return (string[])Field(w, "allowedApps"); }

    // Lets the widget carry out what it has queued. These widgets never listen, so no hook is installed and no key is sent.
    static void Pump(int milliseconds)
    {
        var frame = new DispatcherFrame();
        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(milliseconds) };
        timer.Tick += delegate { timer.Stop(); frame.Continue = false; };
        timer.Start();
        Dispatcher.PushFrame(frame);
    }

    static string StatusOf(Widget w) { return (string)typeof(Widget).GetMethod("Status", Hidden).Invoke(w, new object[1]); }

    // The prompt has to show exactly as long as a tap of the mic button sends.
    static void ConfirmPrompt()
    {
        const string Prompt = "mic button to confirm";
        var w = new Widget { Attached = true };
        var intent = (SubmissionIntent)Field(w, "intent");
        Func<long> now = delegate { return (long)typeof(Widget).GetMethod("Now", Reflected.Static | Reflected.NonPublic).Invoke(null, null); };
        Check(StatusOf(w) != Prompt, "no prompt without a power tap");
        intent.Arm(now()); intent.Power(now(), true);
        Check((bool)Call(w, "AwaitingConfirmation"), "waiting for the mic button");
        w.Confirming = true; w.Message = "something else";
        Check(StatusOf(w) == Prompt, "no message hides the prompt");
        w.Message = null;
        // 3 seconds in: the old prompt was gone after 2.5, while a tap still sent.
        intent.Reset(); intent.Arm(now() - 3000); intent.Power(now() - 3000, true);
        Check((bool)Call(w, "AwaitingConfirmation"), "still asks shortly before the end");
        intent.Reset(); intent.Arm(now() - 4001); intent.Power(now() - 4001, true);
        Check(!(bool)Call(w, "AwaitingConfirmation") && !intent.Confirm(now()), "both end together");
        w.Confirming = true;
        Set(w, "armedTarget", new Target());
        Call(w, "Tick");
        Check(!w.Confirming && StatusOf(w) != Prompt, "the widget takes the prompt away");
        intent.Arm(now()); intent.Power(now(), true); Call(w, "Cancel");
        Check(!(bool)Call(w, "AwaitingConfirmation"), "nothing to confirm after a cancel");
    }

    static void Pausing()
    {
        var w = new Widget { Attached = true };
        var intent = (SubmissionIntent)Field(w, "intent");
        intent.Arm(0);
        int before = (int)Field(w, "generation");
        var pause = (System.Windows.Controls.MenuItem)w.ContextMenu.Items[0];
        pause.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
        Check((bool)Field(w, "paused") && !intent.Armed && (int)Field(w, "generation") != before, "pausing drops what was waiting to be sent");
        Check(StatusOf(w) == "paused", "and says so");
        Pump(50); // saves into the folder of the tests
        string folder = Environment.GetEnvironmentVariable("DJI_VIBE_MIC_DATA");
        if (Directory.Exists(folder)) Directory.Delete(folder, true);
    }

    static void FocusReports()
    {
        const uint Front = 3, Focus = 0x8005;
        IntPtr window = new IntPtr(10), box = new IntPtr(11), other = new IntPtr(20), bar = new IntPtr(30), gone = IntPtr.Zero;
        Check(Target.Changes(Front, other, window, box, other) && !Target.Changes(Front, window, window, box, window), "another window in front");
        Check(Target.Changes(Focus, new IntPtr(12), window, box, window), "another box in the same window");
        Check(!Target.Changes(Focus, box, window, box, window), "the box itself");
        Check(!Target.Changes(Focus, bar, window, box, bar), "a window that is not in front, like the voice typing bar");
        Check(Target.Changes(Focus, new IntPtr(13), window, box, gone), "a box that is gone already");
    }

    static void Rights()
    {
        int own = Process.GetCurrentProcess().Id;
        Check(Shortcut.Level(own) >= 0x1000 && !Shortcut.Above(own), "a program with the same rights");
        Check(Shortcut.Level(-4) == 0 && !Shortcut.Above(-4), "a program that cannot be asked");
    }

    // Two Enters in a row: the first one still waits when the second one comes.
    static void DoubleEnter()
    {
        var gate = new object();
        bool busy = true;
        int latest = 2;
        var results = new int[3]; // 1 is yes, 2 is no
        Func<int, Thread> ask = delegate(int n)
        {
            var t = new Thread(delegate() { lock (gate) { results[n] = Stop.Turn(gate, delegate { return busy; }, delegate { return latest == n; }) ? 1 : 2; } });
            t.Start();
            return t;
        };
        Check(ask(1).Join(2000) && results[1] == 2, "an Enter that is not the last one does nothing");
        var second = ask(2);
        Thread.Sleep(80);
        Check(results[2] == 0, "the last one waits for its turn");
        lock (gate) { busy = false; Monitor.PulseAll(gate); }
        Check(second.Join(2000) && results[2] == 1, "and gets it");
    }

    // The whole way from a tap to the keys, in the real widget. Only the mic, the text box and the keyboard are pretended.
    class Desk
    {
        public readonly Widget W = Fresh();
        public readonly List<string> Keys = new List<string>();
        public Target Box = Place(100, 101);
        readonly object mic;

        public static Target Place(int window, int control)
        {
            var t = new Target();
            if (window == 0) return t;
            Set(t, "window", new IntPtr(window)); Set(t, "control", new IntPtr(control));
            Set(t, "process", (uint)Process.GetCurrentProcess().Id); Set(t, "thread", 1u);
            return t;
        }

        // Without the settings of the one before.
        static Widget Fresh()
        {
            Pump(50);
            string folder = Environment.GetEnvironmentVariable("DJI_VIBE_MIC_DATA");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
            return new Widget { Attached = true };
        }

        public Desk(bool confirm = true)
        {
            mic = Field(W, "mic");
            Set(W, "confirmPower", confirm);
            Set(Field(W, "receiver"), "attached", true);
            ((PowerButton)Field(W, "power")).Ready = true;
            Set(W, "foregroundHook", new IntPtr(1)); Set(W, "controlHook", new IntPtr(1));
            W.FindReceiver = delegate { return "pretended"; };
            Listening(false);
            Target.Current = delegate { return Box; };
            Shortcut.Problem = delegate { return null; };
            Shortcut.Insert = delegate(Shortcut.Input[] events)
            {
                // Win+H switches voice typing on and off, like Windows does.
                string key = events[0].Key == 0x5B ? "Win+H" : events[0].Key == 0x0D ? "Enter" : "?";
                lock (Keys) Keys.Add(key);
                if (key == "Win+H") Listening(!((Mic)mic).VoiceTyping);
                return events.Length;
            };
        }

        public void Listening(bool on)
        {
            if (on || ((Mic)mic).VoiceTyping) Set(mic, "lastVoice", ((Mic)mic).LastVoice + ((Mic)mic).SinceVoice); // now
            Set(mic, "state", new MicState { Present = true, Listener = on ? "voice typing" : null });
        }

        // Someone is talking, so sending waits for a pause first. That leaves time to interfere, also on a busy computer.
        public void Talk() { Set(mic, "lastLoud", ((Mic)mic).LastVoice + ((Mic)mic).SinceVoice); }

        // A second goes by after every tap, since the button itself does not allow faster ones.
        public void Mic() { Call(W, "Press"); Set(W, "toggled", (long)Field(W, "toggled") - 1000); }
        public bool Power() { return (bool)Call(W, "SendNow"); }
        public string Status { get { Call(W, "Tick"); Pump(20); return StatusOf(W); } }
        public bool Waiting { get { return (bool)Call(W, "AwaitingConfirmation"); } }
        public string Typed { get { lock (Keys) return string.Join(" ", Keys); } }
        // Runs until nothing is on its way any more.
        public string Finish()
        {
            for (int i = 0; i < 100 && ((bool)Field(W, "sending") || (bool)Field(W, "stopping")); i++) { Call(W, "CheckFocus"); Pump(50); }
            return Typed;
        }
    }

    static long Now() { return (long)typeof(Widget).GetMethod("Now", Reflected.Static | Reflected.NonPublic).Invoke(null, null); }
    static bool Hears(Desk d) { return ((Mic)Field(d.W, "mic")).VoiceTyping; }

    // How it works unless the user wants to confirm.
    static void OneTap()
    {
        Check(!(bool)Field(new Widget(), "confirmPower"), "power sends without asking, unless told otherwise");
        var d = new Desk(false);
        d.Mic(); d.Mic();
        Check(d.Power() && d.Status == "sending\u2026" && !d.Waiting, "mic, talk, mic, power: no question");
        Check(d.Power(), "a second power tap while it sends is taken back too");
        Check(d.Finish() == "Win+H Win+H Enter" && !Hears(d), "one Enter: " + d.Typed);
        Check(!d.Power() && d.Finish() == "Win+H Win+H Enter", "and none after it: " + d.Typed);
        d = new Desk(false);
        d.Mic();
        Check(d.Power() && d.Finish() == "Win+H Win+H Enter" && !Hears(d), "mic, talk, power: turns voice typing off itself: " + d.Typed);
        d = new Desk(false);
        d.Mic(); d.Mic(); d.Box = Desk.Place(200, 201);
        Call(d.W, "CheckFocus");
        Check(!d.Power() && d.Finish() == "Win+H Win+H", "never into another window: " + d.Typed);
        d = new Desk(false);
        d.Mic(); Thread.Sleep(20); d.Listening(false); Thread.Sleep(20); d.Mic(); Thread.Sleep(20);
        Check(d.Power() && d.Finish() == "Win+H Win+H Win+H Enter" && !Hears(d), "Windows had stopped listening by itself: " + d.Typed);
    }

    // The mic tap after the power tap is reported before it, and turns voice typing on.
    static void ConfirmingTooFast()
    {
        foreach (bool confirm in new[] { true, false })
        {
            var d = new Desk(confirm);
            d.Mic(); d.Mic(); d.Mic();
            Check((long)Field(d.W, "resumed") >= 0, "a mic tap that may have been meant to send");
            Set(d.W, "resumed", Now()); // not longer ago on a busy computer
            Check(d.Power() && !d.Waiting && d.Finish() == "Win+H Win+H Win+H Win+H Enter" && !Hears(d), "sends, and the microphone is off again: " + d.Typed);
        }
        // The same with Windows taking a moment to listen, which the widget sees even later than the power tap.
        var slow = new Desk();
        slow.Mic(); slow.Mic(); slow.Mic();
        slow.Listening(false);
        Set(Field(slow.W, "mic"), "lastVoice", (long)Field(slow.W, "voiceAtArm"));
        Set(slow.W, "resumed", Now()); Set(slow.W, "toggled", Now());
        Check(slow.Power() && slow.Status == "sending\u2026", "sends, although voice typing does not show yet: " + StatusOf(slow.W));
        Pump(300);
        slow.Listening(true);
        Check(slow.Finish() == "Win+H Win+H Win+H Win+H Enter" && !Hears(slow), "and turns it off once it does: " + slow.Typed);
        var late = new Desk();
        late.Mic(); late.Mic(); late.Mic();
        Set(late.W, "resumed", Now() - 1000);
        Check(late.Power() && late.Waiting && late.Finish() == "Win+H Win+H Win+H", "a new dictation is not a confirmation: " + late.Typed);
        var first = new Desk();
        first.Mic();
        Check(first.Power() && first.Waiting, "neither is the first one");
        var off = new Desk();
        off.Mic(); off.Mic();
        Check(off.Power() && off.Waiting, "nor the tap that turns voice typing off");
        var moved = new Desk();
        moved.Mic(); moved.Mic(); moved.Box = Desk.Place(200, 201); moved.Mic();
        Check(moved.Power() && moved.Waiting && moved.Finish() == "Win+H Win+H Win+H", "nor one in another window: " + moved.Typed);

        // Windows shows voice typing a moment after its keys.
        int time = 0;
        Action<int> sleep = delegate(int ms) { time += ms; };
        Func<string> fine = delegate { return null; };
        Check(Send.Started(delegate { return time >= 600; }, fine, sleep) == null && time >= 600 && time < 700, "waits until voice typing shows, at " + time);
        time = 0;
        Check(Send.Started(delegate { return false; }, fine, sleep) == null && time >= 2000 && time < 2100, "but not for ever, at " + time);
        time = 0;
        Check(Send.Started(delegate { return false; }, delegate { return time >= 200 ? "window changed" : null; }, sleep) == "window changed" && time < 300, "a change of windows ends it");
    }

    static void ConfirmingTooLate()
    {
        Func<long> now = Now;
        var d = new Desk();
        d.Mic(); d.Mic(); d.Power();
        Set(Field(d.W, "intent"), "confirmUntil", now() - 1);
        d.Mic();
        Check(d.Typed == "Win+H Win+H" && !Hears(d) && d.Status == "not sent: tap power again", "a late tap does not turn the microphone on: " + d.Typed + ", " + StatusOf(d.W));
        Check(d.Power() && d.Waiting, "power asks again");
        d.Mic();
        Check(d.Finish() == "Win+H Win+H Enter", "and then it sends: " + d.Typed);

        d = new Desk();
        d.Mic(); d.Mic(); d.Power();
        Set(Field(d.W, "intent"), "confirmUntil", now() - 1);
        d.Mic(); d.Mic();
        Check(d.Typed == "Win+H Win+H Win+H" && Hears(d), "a second late tap dictates: " + d.Typed);

        d = new Desk();
        d.Mic(); d.Mic(); d.Power();
        Set(Field(d.W, "intent"), "confirmUntil", now() - 2001);
        d.Mic();
        Check(d.Typed == "Win+H Win+H Win+H" && Hears(d), "so does one long after the question: " + d.Typed);

        d = new Desk();
        d.Mic(); d.Power();
        Set(Field(d.W, "intent"), "confirmUntil", now() - 1);
        d.Mic();
        Check(d.Typed == "Win+H Win+H" && !Hears(d), "the microphone can always be turned off: " + d.Typed);
    }

    static void Flows()
    {
        var problem = Shortcut.Problem; var insert = Shortcut.Insert; var current = Target.Current;
        try
        {
            var d = new Desk();
            Check(!d.Power() && d.Typed == "", "power without dictation is the transmitter's own business");
            d.Mic();
            Check(d.Typed == "Win+H" && !d.Waiting, "the mic button starts voice typing");
            Check(d.Power() && d.Waiting && d.Status == "mic button to confirm" && d.Typed == "Win+H", "power asks first");
            Check(d.Power() && d.Waiting, "a second power tap is taken back too, and still only asks");
            d.Mic();
            Check(d.Status == "sending\u2026" && d.Power(), "so is one while it sends");
            Check(d.Finish() == "Win+H Win+H Enter", "voice typing off, then one Enter: " + d.Typed);
            Check(!d.Power() && !d.Waiting && d.Finish() == "Win+H Win+H Enter", "one dictation sends once: " + d.Typed);

            d = new Desk();
            d.Mic(); d.Power();
            var intent = (SubmissionIntent)Field(d.W, "intent");
            Set(intent, "confirmUntil", 0L); // the four seconds are over
            Check(!d.Waiting && intent.Armed, "not confirmed in time");
            Check(d.Power() && d.Waiting, "power asks again without a new dictation");
            d.Mic();
            Check(d.Finish() == "Win+H Win+H Enter", "and then it sends: " + d.Typed);

            OneTap();
            ConfirmingTooFast();
            ConfirmingTooLate();

            d = new Desk();
            d.Mic();
            d.Box = Desk.Place(200, 201);
            Call(d.W, "CheckFocus");
            Check(!d.Power() && d.Status == "not sent: window changed", "says why, after a change of windows: " + StatusOf(d.W));
            d.Box = Desk.Place(100, 101);
            Check(!d.Power() && d.Finish() == "Win+H", "and coming back does not send either");

            d = new Desk();
            d.Mic(); d.Power(); d.Talk(); d.Mic();
            d.Box = Desk.Place(100, 102);
            Check(d.Finish() == "Win+H", "another box in the middle of sending: " + d.Typed);

            d = new Desk();
            d.Mic(); d.Power(); d.Talk(); d.Mic(); d.Mic();
            Check(d.Finish() == "Win+H", "the mic button cancels: " + d.Typed);

            d = new Desk();
            d.Mic(); d.Power(); d.Talk(); d.Mic();
            ((System.Windows.Controls.MenuItem)d.W.ContextMenu.Items[0]).RaiseEvent(new RoutedEventArgs(System.Windows.Controls.MenuItem.ClickEvent));
            Check(d.Finish() == "Win+H", "so does a pause: " + d.Typed);
            d.Mic();
            Check(!d.Power() && d.Typed == "Win+H", "and nothing happens until it is over");

            d = new Desk { Box = Desk.Place(0, 0) };
            d.Mic();
            Check(d.Typed == "Win+H" && !d.Power() && d.Status == "not sent: no text box found", "no text box: only voice typing works");
            d.Mic();
            Check(d.Typed == "Win+H Win+H" && !((Mic)Field(d.W, "mic")).VoiceTyping, "and it can be turned off there");

            d = new Desk();
            Set(d.W, "allowedApps", new[] { "notepad" });
            d.Mic();
            Check(!d.Power() && d.Status == "not sent: app not allowed", "an app that is not on the list");
            typeof(Widget).GetMethod("Do", Hidden).Invoke(d.W, new object[] { 1 });
            Check(d.Finish() == "Win+H" && d.Status == "not sent: app not allowed", "not by a click either");

            d = new Desk();
            Shortcut.Problem = delegate { return "app runs as admin"; };
            d.Mic();
            Check(d.Typed == "" && d.Status == "app runs as admin", "keys that would not arrive are not sent");

            // A long dictation: the two minutes start at its end.
            d = new Desk();
            d.Mic();
            intent = (SubmissionIntent)Field(d.W, "intent");
            long now = (long)typeof(Widget).GetMethod("Now", Reflected.Static | Reflected.NonPublic).Invoke(null, null);
            Set(intent, "armedUntil", now + 60000); // a minute left, and still talking
            Call(d.W, "CheckFocus");
            Check((long)typeof(SubmissionIntent).GetField("armedUntil", Hidden).GetValue(intent) >= now + 120000 && d.Power() && d.Waiting, "still counts after a long dictation");
            d = new Desk();
            d.Mic(); d.Listening(false);
            Set(Field(d.W, "intent"), "armedUntil", 0L);
            Call(d.W, "CheckFocus");
            Check(!d.Power() && d.Status == "not sent: dictate again", "but not long after its end: " + StatusOf(d.W));

            // Enter by hand turns voice typing off, once, also when it is pressed twice.
            foreach (int gap in new[] { -1, 0, 150 })
            {
                d = new Desk();
                d.Mic();
                Call(d.W, "AfterEnter");
                if (gap >= 0) { Thread.Sleep(gap); Call(d.W, "AfterEnter"); }
                Pump(1000);
                Check(d.Finish() == "Win+H Win+H" && !((Mic)Field(d.W, "mic")).VoiceTyping, "voice typing is off after Enter, second one after " + gap + " ms: " + d.Typed);
                Check(!d.Power() && !d.Waiting, "and there is nothing left to send");
            }
        }
        finally
        {
            Shortcut.Problem = problem; Shortcut.Insert = insert; Target.Current = current;
            string folder = Environment.GetEnvironmentVariable("DJI_VIBE_MIC_DATA");
            if (Directory.Exists(folder)) Directory.Delete(folder, true);
        }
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
        Check(Receiver.Keys(new ushort[] { 0xE9, 0 }, 1) == Receiver.Up, "volume up is the button");
        Check(Receiver.Keys(new ushort[] { 0xCD, 0xEA }, 2) == Receiver.Down, "volume down is the button");
        Check(Receiver.Keys(new ushort[] { 0xEA, 0xE9 }, 2) == (Receiver.Up | Receiver.Down), "so are both, in any order");
        Check(Receiver.Keys(new ushort[] { 0xE2, 0xE9 }, 1) == 0, "mute is not, and old values do not count");
        Check(Receiver.Keys(new ushort[] { 0xE9 }, 0) == 0, "nothing pressed");
    }

    static void VolumeKeys()
    {
        const int Up = 0xAF, Down = 0xAE;
        const int up = Receiver.Up, both = Receiver.Up | Receiver.Down, none = 0;
        long now = 10000;
        Func<long> time = delegate { return now; }; // not the real time, so that a slow computer changes nothing
        var guard = new VolumeGuard(time);
        guard.SetActive(true);

        Check(!guard.Swallow(Up, true) && !guard.Swallow(Up, false), "a keyboard's volume key works");
        guard.Button(up, time());
        Check(guard.Swallow(Up, true), "key after the report");
        guard.Button(none, time());
        Check(guard.Swallow(Up, false), "its release");
        Check(!guard.Swallow(Up, false), "a release only once");
        now += 1000;
        guard.Button(up, time());
        guard.Swallow(Up, true);
        now += 600;
        Check(guard.Swallow(Up, true), "repeats while the button is held");
        guard.Button(none, time());
        guard.Swallow(Up, false);
        now += 1000;
        Check(!guard.Swallow(Down, true), "unattributed early key passes through");
        guard.Button(Receiver.Down, time());
        Check(guard.Swallow(Down, true), "first matching edge is consumed");
        Check(!guard.Swallow(Up, true), "simultaneous different volume key passes");
        guard.Button(none, time());
        guard.Swallow(Down, false);
        now += 1000;
        guard.Button(both, time());
        Check(guard.Swallow(Up, true) && guard.Swallow(Down, true), "a receiver that reports both");
        guard.Button(none, time());
        Check(guard.Swallow(Up, false) && guard.Swallow(Down, false), "and lets go of both");
        now += 1000;
        guard.Button(up, time()); guard.Button(both, time());
        Check(guard.Swallow(Up, true) && guard.Swallow(Down, true), "both, one report after the other");
        guard.Button(none, time());
        guard.Swallow(Up, false); guard.Swallow(Down, false);
        now += 1000;
        guard.Button(up, time());
        Check(!guard.Swallow(Down, true) && guard.Swallow(Up, true), "a keyboard key that the receiver did not report, even when it comes first");
        guard.Button(none, time());
        guard.Swallow(Up, false);
        now += 1000;
        guard.Button(both, time()); // but neither key comes
        guard.Button(none, time());
        now += 1000;
        guard.Button(up, time());
        Check(!guard.Swallow(Down, true) && guard.Swallow(Up, true), "a key left over from an earlier press does not count");
        guard.Button(none, time());
        guard.Swallow(Up, false);
        now += 1000;
        var wait = Stopwatch.StartNew();
        Check(!guard.Swallow(Up, true) && wait.ElapsedMilliseconds < 150, "a keyboard's volume key is not held up for long");
        guard.SetActive(false);
        guard.Button(up, time());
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
        foreach (var pair in new[] { new[] { "Win+H", "5B+ 48+ 48- 5B-" }, new[] { "Enter", "0D+ 0D-" }, new[] { "Ctrl+Z", "A2+ 5A+ 5A- A2-" } })
        {
            var events = Shortcut.Parse(pair[0]).Events();
            Check(events.All(e => e.Extra == Shortcut.Tag), "own events are tagged");
            Check(string.Join(" ", events.Select(e => e.Key.ToString("X2") + ((e.Flags & 2) == 0 ? "+" : "-"))) == pair[1], pair[0] + " event order");
        }
    }

    static void SubmissionSequence()
    {
        foreach (int changeAt in new[] { 0, 160, 400, 800, 1400, 3000 })
        {
            int time = 0, toggles = 0, enters = 0;
            bool listening = true;
            Func<string> problem = delegate { return time >= changeAt ? "focus changed" : null; };
            string reason = Send.Sequence(true, false, 1000, delegate { return listening; }, delegate { return time + 600; },
                problem, delegate { return Send.Inject(problem, delegate { toggles++; listening = false; return true; }); },
                delegate { return Send.Inject(problem, delegate { enters++; return true; }); }, delegate(int step) { time += step; });
            Check(enters == (changeAt > 1400 ? 1 : 0) && toggles == (changeAt > 400 ? 1 : 0) &&
                (reason == null) == (enters == 1), "focus change across submission at " + changeAt);
        }
        var ctrl = Shortcut.Parse("Ctrl+Enter").Events();
        Check(Shortcut.Releases(ctrl, 0).Length == 0 && Shortcut.Releases(ctrl, 1).Single().Key == 0xA2 &&
            Shortcut.Releases(ctrl, 3).Single().Key == 0xA2 && Shortcut.Releases(ctrl, 2).All(k => (k.Flags & 2) != 0),
            "partial injection releases only keys left down");
    }

    static void IntentAndRecovery()
    {
        Check(Driver.Preflight(Driver.Binding.Other, false, false, false) != null, "preserve existing driver");
        Check(Driver.Preflight(Driver.Binding.Ours, true, false, true) != null, "refuse unjournaled rollback");
        Check(Driver.Preflight(Driver.Binding.Unbound, true, true, false) != null, "interrupted setup cannot overwrite journal");
        Check(Driver.Preflight(Driver.Binding.Unbound, true, true, true) == null, "recover interrupted setup");
        Check(Driver.Preflight(Driver.Binding.Unbound, false, false, false) == null, "fresh unbound interface");
        Check(!Driver.Restored(false, Driver.Binding.Unbound, false) && !Driver.Restored(true, Driver.Binding.Ours, true) && !Driver.Restored(true, Driver.Binding.Unbound, true), "failed or partial rollback keeps journal");
        Check(Driver.Restored(true, Driver.Binding.Unbound, false), "original binding confirmed");
        var intent = new SubmissionIntent();
        Check(!intent.Power(0, true), "external NC change with no dictation gesture");
        intent.Arm(10);
        Check(intent.Power(20, true) && !intent.Power(21, true), "one confirmation per power candidate");
        Check(intent.Confirm(22) && !intent.Confirm(23), "separate HID gesture consumes confirmation once");
        intent.Arm(100);
        intent.Power(200, true);
        Check(!intent.Confirm(4200), "expired confirmation");
        Check(intent.Armed && intent.Power(4300, true) && intent.Confirm(4400), "power can be tapped again after that");
        intent.Arm(0);
        intent.Power(119000, true);
        Check(intent.Confirm(121000), "the four seconds are not cut short");
        intent.Arm(0);
        intent.Power(119000, true);
        Check(!intent.Live(123000) && !intent.Power(123001, true), "but nothing comes after them once the two minutes are over");
        intent.Arm(0); intent.Extend(100000);
        Check(intent.Live(219999) && !intent.Live(220000), "counted from the end of the dictation");
        intent.Extend(230000);
        Check(!intent.Live(230001), "which cannot bring it back");
        intent.Arm(0);
        Check(!intent.Power(120000, false), "stale arm expires");
        intent.Arm(1000);
        Check(intent.Power(1010, false) && !intent.Power(1011, false), "opt-in single press consumes arm");
        intent.Arm(1000); intent.Power(1050, true); intent.Reset();
        Check(!intent.Confirm(1100) && !intent.Power(1200, true), "disconnect or pause clears intent through reconnect");
        Check(!PowerButton.CompleteWrite(false, 22, 22) && !PowerButton.CompleteWrite(true, 21, 22) && PowerButton.CompleteWrite(true, 22, 22), "USB transfer completion");
        Check(Driver.IsReceiver(@"USB\VID_2CA3&PID_4011&MI_06\7&AA&0006") && !Driver.IsReceiver(@"USB\VID_2CA3&PID_4011&MI_05\7&AA&0005") && !Driver.IsReceiver(""), "scope of driver changes");
        var p = new Presses();
        p.See(new Dictionary<int, bool> { { 1, true }, { 2, false } }, 100);
        Check(p.See(new Dictionary<int, bool> { { 1, false }, { 2, false } }, 1000) == null, "mixed previous settings never cause a broadcast restore");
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
        shot("confirm", delegate(Widget w) { w.Confirming = true; });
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
