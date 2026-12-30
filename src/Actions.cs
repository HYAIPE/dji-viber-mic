using System;
using System.Threading;
using System.Runtime.InteropServices;

partial class Widget
{
    readonly object actions = new object();
    readonly SubmissionIntent intent = new SubmissionIntent();
    Target armedTarget, pendingTarget;
    int generation, armedGeneration;
    bool confirmPower = true;
    string[] allowedApps = new string[0];
    long toggled = -10000, voiceAtArm;
    bool listeningAtArm;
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
            Dictate(target);
        }
    }

    void Dictate(Target target)
    {
        Cancel();
        long seen = mic.LastVoice;
        bool listening = mic.VoiceTyping;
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
        }
    }

    internal Func<string> FindReceiver = Driver.Device; // the tests have their own

    // Returns whether the tap was meant for the widget, so that noise cancelling has to be put back.
    bool SendNow()
    {
        var target = Target.Current();
        int atEvent;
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
        }
        try { if (FindReceiver() == null) return false; }
        catch (Exception) { Say("check receiver connection"); return false; }
        lock (actions)
        {
            if (atEvent != generation) return false;
            if (intent.Armed && WindowsDictation && (!mic.State.Present || mic.State.Other != null ||
                (!listeningAtArm && mic.LastVoice == voiceAtArm)))
            { Say("check Windows voice typing"); return true; }
            if (paused || hookFailed || sending || stopping || !receiver.Attached || !power.Ready ||
                armedGeneration != generation || target.Left || !target.Matches(armedTarget) || !target.Permitted(allowedApps) ||
                !intent.Power(Now(), confirmPower)) return false;
            if (confirmPower) Show(delegate { Confirming = AwaitingConfirmation(); });
            else BeginSend(target, true);
            return true;
        }
    }

    void BeginSend(Target target, bool physical)
    {
        if (!FocusAvailable) { Say("focus monitor unavailable"); return; }
        if (paused || sending || stopping) return;
        string unsuitable = Unsuitable(target);
        if (unsuitable != null) { Say("not sent: " + unsuitable); return; }
        Cancel();
        int token = generation;
        bool windows = WindowsDictation;
        bool on = windows && mic.VoiceTyping;
        int rest = windows ? Send.Rest(on, mic.SinceVoice) : 0;
        bool ending = Now() - Interlocked.Read(ref toggled) < 450;
        pendingTarget = target;
        sending = true;
        Show(delegate { Sending = true; });
        ThreadPool.QueueUserWorkItem(delegate
        {
            Func<string> changed = delegate
            {
                if (token != Volatile.Read(ref generation) || paused || hookFailed) return "cancelled";
                if (physical && (!receiver.Attached || !power.Ready || power.Closed)) return "receiver changed";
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
                string reason = Send.Sequence(on, ending, rest, listening, delegate { return mic.SinceLoud; },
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
