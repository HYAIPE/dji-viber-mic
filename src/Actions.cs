using System;
using System.Threading;
using System.Runtime.InteropServices;

partial class Widget
{
    readonly object actions = new object();
    readonly SubmissionIntent intent = new SubmissionIntent();
    Target armedTarget, pendingTarget;
    int generation, armedGeneration;
    bool confirmPower; // off, since the mic button then means two things, depending on the moment
    string[] allowedApps = new string[0];
    long toggled = -10000, voiceAtArm;
    bool listeningAtArm;
    // The receiver reports the mic button right away, but the power button only by its effect. So a mic tap that confirms
    // can arrive before the power tap it belongs to, and turns voice typing on. This is when that may have happened.
    long resumed = -10000;
    const int Overtake = 1000;
    string dropped; // why the power button has nothing to send, for as long as the user has not been told
    bool WindowsDictation { get { return shortcuts[0].ToString() == Defaults[0]; } }
    const string Refused = "Windows refused it";

    delegate void FocusEvent(IntPtr hook, uint kind, IntPtr window, int objectId, int child, uint thread, uint time);
    FocusEvent focusCallback;
    IntPtr foregroundHook, controlHook;
    bool FocusAvailable { get { return foregroundHook != IntPtr.Zero && controlHook != IntPtr.Zero; } }

    void WatchFocus()
    {
        focusCallback = delegate(IntPtr hook, uint kind, IntPtr window, int objectId, int child, uint thread, uint time)
        {
            lock (actions)
            {
                if (intent.Armed && armedTarget.ChangedBy(kind, window)) Lose("window changed");
                if (pendingTarget != null && pendingTarget.ChangedBy(kind, window)) Cancel();
            }
        };
        foregroundHook = SetWinEventHook(3, 3, IntPtr.Zero, focusCallback, 0, 0, 0);
        controlHook = SetWinEventHook(0x8005, 0x8005, IntPtr.Zero, focusCallback, 0, 0, 0);
        if (!FocusAvailable) Say("focus monitor unavailable");
    }

    void StopFocus()
    {
        if (foregroundHook != IntPtr.Zero) UnhookWinEvent(foregroundHook);
        if (controlHook != IntPtr.Zero) UnhookWinEvent(controlHook);
    }
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, FocusEvent callback, uint process, uint thread, uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);

    void Cancel()
    {
        Interlocked.Increment(ref generation);
        intent.Reset();
        armedTarget = null;
        dropped = null;
        resumed = -10000;
    }

    void Lose(string why) { Cancel(); dropped = why; }

    void CheckFocus()
    {
        lock (actions)
        {
            if (intent.Armed)
            {
                if (WindowsDictation && mic.VoiceTyping) intent.Extend(Now());
                if (!intent.Live(Now())) Lose("dictate again");
                else if (armedGeneration != generation) Cancel(); // Enter was pressed by hand
                else if (armedTarget.Left) Lose("window changed");
            }
            if (pendingTarget != null && pendingTarget.Left) Cancel();
        }
    }

    // Why nothing can be sent there, or null.
    string Unsuitable(Target target) { return !target.Valid ? "no text box found" : target.Permitted(allowedApps) ? null : "app not allowed"; }

    // Whether a tap of the mic button would send right now.
    bool AwaitingConfirmation() { lock (actions) return intent.Live(Now()) && intent.Confirming; }

    void Press()
    {
        var target = Target.Current();
        lock (actions)
        {
            if (paused || hookFailed || stopping) return;
            if (sending) { Cancel(); return; }
            if (intent.Confirm(Now()))
            {
                if (armedGeneration == generation && target.Matches(armedTarget)) BeginSend(target, true);
                else Say("window changed");
                return;
            }
            // Meant to confirm, but too late. It must not turn the microphone on instead.
            if (!mic.VoiceTyping && intent.Missed(Now())) { Say("not sent: tap power again"); return; }
            Dictate(target);
        }
    }

    void Dictate(Target target)
    {
        long seen = mic.LastVoice;
        bool listening = mic.VoiceTyping;
        bool again = WindowsDictation && !listening && intent.Live(Now()) && armedGeneration == generation && target.Matches(armedTarget);
        Cancel();
        // The same keys turn voice typing off, so they have to work everywhere. Only sending needs a text box.
        string problem = Shortcut.Problem() ?? (target.Valid && target.Left ? "window changed" : null);
        if (problem == null && !Toggle()) problem = Refused;
        if (problem != null) { Say(problem); return; }
        Flash(0);
        dropped = Unsuitable(target);
        if (dropped == null)
        {
            voiceAtArm = seen;
            listeningAtArm = listening;
            armedTarget = target;
            armedGeneration = generation;
            intent.Arm(Now());
            if (again) resumed = Now();
        }
    }

    internal Func<string> FindReceiver = Driver.Device; // the tests have their own
    // Whether both buttons can be seen, through the receiver or over Bluetooth.
    bool Linked { get { return bluetooth.Ready || (receiver.Attached && power.Ready && !power.Closed); } }

    // Returns whether the tap was meant for the widget, so that noise cancelling has to be put back.
    bool SendNow()
    {
        var target = Target.Current();
        int atEvent;
        bool overtaken;
        lock (actions)
        {
            if (paused || hookFailed || stopping) return false;
            if (sending || AwaitingConfirmation()) return true; // tapped once more
            if (!intent.Live(Now()))
            {
                if (dropped != null) Say("not sent: " + dropped);
                dropped = null;
                return false;
            }
            atEvent = generation;
            overtaken = Now() - resumed < Overtake;
        }
        try { if (!bluetooth.Ready && FindReceiver() == null) return false; }
        catch (Exception) { Say("check receiver connection"); return false; }
        lock (actions)
        {
            if (atEvent != generation) return false;
            if (intent.Armed && WindowsDictation && (!mic.State.Present || mic.State.Other != null ||
                (!overtaken && !listeningAtArm && mic.LastVoice == voiceAtArm)))
            { Say("check Windows voice typing"); return true; }
            if (paused || hookFailed || sending || stopping || !Linked ||
                armedGeneration != generation || target.Left || !target.Matches(armedTarget) || !target.Permitted(allowedApps) ||
                !intent.Power(Now(), confirmPower && !overtaken)) return false;
            if (confirmPower && !overtaken) Show(delegate { Confirming = AwaitingConfirmation(); });
            else BeginSend(target, true, overtaken);
            return true;
        }
    }

    // starting: voice typing has just been turned on by a tap that was meant to send.
    void BeginSend(Target target, bool physical, bool starting = false)
    {
        if (!FocusAvailable) { Say("focus monitor unavailable"); return; }
        if (paused || sending || stopping) return;
        string unsuitable = Unsuitable(target);
        if (unsuitable != null) { Say("not sent: " + unsuitable); return; }
        Cancel();
        int token = generation;
        bool windows = WindowsDictation;
        bool on = windows && (starting || mic.VoiceTyping);
        int rest = windows ? Send.Rest(on, mic.SinceVoice) : 0;
        bool ending = !starting && Now() - Interlocked.Read(ref toggled) < 450;
        pendingTarget = target;
        sending = true;
        Show(delegate { Sending = true; });
        ThreadPool.QueueUserWorkItem(delegate
        {
            Func<string> changed = delegate
            {
                if (token != Volatile.Read(ref generation) || paused || hookFailed) return "cancelled";
                if (physical && !Linked) return "receiver changed";
                if (physical && windows && (!mic.State.Present || mic.State.Other != null)) return "mic changed";
                return target.Left ? "window changed" : null;
            };
            Func<bool> listening = delegate { return windows && mic.VoiceTyping; };
            try
            {
                Func<string> guardedStop = delegate
                {
                    lock (actions) return Send.Inject(delegate { return Shortcut.Problem() ?? changed(); },
                        delegate { return !listening() || Toggle(); });
                };
                Func<string> guardedSend = delegate
                {
                    lock (actions) return Send.Inject(delegate { return Shortcut.Problem() ?? changed(); }, shortcuts[1].Send);
                };
                string reason = starting ? Send.Started(listening, changed, Thread.Sleep) : null;
                reason = reason ?? Send.Sequence(on, ending, rest, listening, delegate { return mic.SinceLoud; },
                    changed, guardedStop, guardedSend, Thread.Sleep);
                if (reason == null) Flash(1); else Say("not sent: " + reason);
            }
            catch (Exception) { Say("shortcut unavailable"); }
            finally { lock (actions) { sending = false; pendingTarget = null; Show(delegate { Sending = false; }); } }
        });
    }

    // The hook must never wait for a worker that is inside SendInput.
    void AfterEnter()
    {
        int token = Interlocked.Increment(ref generation);
        if (!FocusAvailable || !WindowsDictation || sending || !stopAfterEnter || paused || !mic.VoiceTyping) return;
        var target = Target.Current();
        ThreadPool.QueueUserWorkItem(delegate
        {
            lock (actions)
            {
                if (!Stop.Turn(actions, delegate { return stopping; }, delegate { return token == generation; }) || sending || !target.Valid) return;
                stopping = true;
                pendingTarget = target;
            }
            try
            {
                Func<string> problem = delegate { return token != Volatile.Read(ref generation) || paused || target.Left ? "cancelled" : Shortcut.Problem(); };
                string reason = Stop.Wait(delegate { return mic.VoiceTyping && token == Volatile.Read(ref generation); }, problem, Thread.Sleep);
                lock (actions) { if (reason == null && mic.VoiceTyping && problem() == null && !Toggle()) Say(Refused); }
            }
            finally { lock (actions) { stopping = false; pendingTarget = null; Monitor.PulseAll(actions); } }
        });
    }

    bool Toggle()
    {
        Interlocked.Exchange(ref toggled, Now());
        return shortcuts[0].Send();
    }

    void Do(int i)
    {
        var target = Target.Current();
        lock (actions)
        {
            if (paused || stopping || hookFailed) return;
            if (sending) { Cancel(); return; }
            if (i == 0) Dictate(target); else BeginSend(target, false);
        }
    }
}
