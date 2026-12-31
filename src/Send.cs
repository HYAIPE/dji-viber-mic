// Decides when it is safe to press Enter during voice typing or right after it.
using System;
using System.Runtime.InteropServices;

static class Send
{
    public const int Settle = 1000; // milliseconds from the end of voice typing until its last words are in the text
    const int Quiet = 1000, Patience = 2500, Step = 40;

    // Waits for a pause before voice typing is turned off. In the middle of a sentence, Windows can put the text in twice.
    // In a noisy room it does not wait for ever. Returns why nothing should be sent, or null.
    public static string Pause(Func<bool> listening, Func<long> sinceLoud, Func<string> problem, Action<int> sleep)
    {
        for (int t = 0; t < Patience && listening() && sinceLoud() < Quiet; t += Step)
        {
            string reason = problem();
            if (reason != null) return reason;
            sleep(Step);
        }
        return problem();
    }

    // Voice typing takes a moment to start, and cannot be turned off before that. If it never starts, there is nothing to turn off.
    internal static string Started(Func<bool> listening, Func<string> problem, Action<int> sleep)
    {
        for (int t = 0; t < 2000 && !listening(); t += Step)
        {
            string reason = problem();
            if (reason != null) return reason;
            sleep(Step);
        }
        return problem();
    }

    // Serialize the final validation with pause, reconnect and other app-controlled state changes.
    internal static string Inject(Func<string> problem, Func<bool> inject)
    {
        string reason = problem();
        if (reason != null) return reason;
        return inject() ? null : "Windows refused it";
    }

    internal static string Sequence(bool on, bool ending, int rest, Func<bool> listening, Func<long> sinceLoud,
        Func<string> problem, Func<string> guardedStop, Func<string> guardedSend, Action<int> sleep)
    {
        string reason = on && !ending ? Pause(listening, sinceLoud, problem, sleep) : problem();
        if (reason == null && on && !ending && listening()) reason = guardedStop();
        return reason ?? Wait(rest, listening, problem, sleep) ?? guardedSend();
    }

    // How much of that is still to come.
    public static int Rest(bool listening, long sinceVoice) { return listening ? Settle : (int)Math.Max(0, Settle - sinceVoice); }

    // Waits until voice typing has stopped and its last words have had time to arrive. Returns why Enter must not be pressed, or null.
    public static string Wait(int rest, Func<bool> listening, Func<string> problem, Action<int> sleep)
    {
        for (int t = 0; listening(); t += Step)
        {
            if (t >= 2000) return "still listening";
            string reason = problem();
            if (reason != null) return reason;
            sleep(Step);
        }
        for (int t = 0; t < rest; t += Step)
        {
            if (listening()) return "listening again";
            string reason = problem();
            if (reason != null) return reason;
            sleep(Step);
        }
        return listening() ? "listening again" : problem();
    }
}

// The place that was dictated into. Only window handles, never what is in it.
class Target
{
    IntPtr window, control;
    uint process, thread;
    internal bool Valid { get { return window != IntPtr.Zero && control != IntPtr.Zero && process != 0; } }
    internal uint ProcessId { get { return process; } }

    internal static Func<Target> Current = Find; // the tests have their own

    static Target Find()
    {
        var target = new Target();
        var window = GetForegroundWindow();
        uint process;
        uint thread = GetWindowThreadProcessId(window, out process);
        var info = new ThreadInfo { Size = Marshal.SizeOf(typeof(ThreadInfo)) };
        // 0 means the thread in front. A console window names a thread of the program inside it, which knows nothing about the focus.
        if (thread != 0 && GetGUIThreadInfo(0, ref info) && info.Active == window &&
            IsWindow(info.Focus) && GetForegroundWindow() == window)
        {
            target.window = window; target.control = info.Focus;
            target.process = process; target.thread = thread;
        }
        return target;
    }

    internal bool Matches(Target other)
    {
        return Valid && other != null && window == other.window && control == other.control &&
            process == other.process && thread == other.thread;
    }
    internal bool ChangedBy(uint kind, IntPtr changedWindow)
    {
        return Changes(kind, changedWindow, window, control, GetAncestor(changedWindow, 2));
    }

    // Kind 3 is another window in front, the other one is the focus. The focus cannot get into another window without that window
    // coming to the front, so a report from there is only about that window itself. The voice typing bar is such a window.
    internal static bool Changes(uint kind, IntPtr changed, IntPtr window, IntPtr control, IntPtr top)
    {
        if (kind == 3) return changed != window;
        return changed != control && (top == window || top == IntPtr.Zero);
    }
    public bool Left { get { return !Matches(Current()); } }

    internal bool Permitted(string[] allowed)
    {
        if (!Valid) return false;
        try
        {
            using (var p = System.Diagnostics.Process.GetProcessById((int)process))
            {
                string name = p.ProcessName;
                if (name.StartsWith("DJI", StringComparison.OrdinalIgnoreCase)) return false;
                return allowed.Length == 0 || Array.Exists(allowed, app => string.Equals(app, name, StringComparison.OrdinalIgnoreCase));
            }
        }
        catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
        catch (System.ComponentModel.Win32Exception) { return false; }
    }

    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window, int which);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
    [StructLayout(LayoutKind.Sequential)]
    struct ThreadInfo { public int Size, Flags; public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret; public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(uint thread, ref ThreadInfo info);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
}

// One dictation gesture can authorize one submission. Calls are serialized by the widget.
class SubmissionIntent
{
    public const int ArmMilliseconds = 120000, ConfirmMilliseconds = 4000, LateMilliseconds = 2000;
    long armedUntil, confirmUntil;
    public bool Confirming { get; private set; }
    public bool Armed { get; private set; }
    public void Reset() { Armed = Confirming = false; confirmUntil = 0; }
    public void Arm(long now) { Reset(); Armed = true; armedUntil = now + ArmMilliseconds; }
    // Called while the dictation goes on, so the time counts from its end.
    public void Extend(long now) { if (Live(now)) armedUntil = now + ArmMilliseconds; }
    public bool Live(long now)
    {
        if (Confirming && now >= confirmUntil) Confirming = false; // not confirmed in time, so power has to be tapped again
        if (!Confirming && now >= armedUntil) Reset();
        return Armed;
    }
    public bool Power(long now, bool confirm)
    {
        if (!Live(now) || Confirming) return false;
        if (confirm) { Confirming = true; confirmUntil = now + ConfirmMilliseconds; }
        else Reset();
        return true;
    }
    // Whether this tap comes shortly after the time to confirm. Only the first one, so that the next can dictate again.
    public bool Missed(long now)
    {
        bool late = Live(now) && !Confirming && confirmUntil != 0 && now < confirmUntil + LateMilliseconds;
        confirmUntil = Confirming ? confirmUntil : 0;
        return late;
    }
    public bool Confirm(long now)
    {
        if (!Live(now) || !Confirming) return false;
        Reset();
        return true;
    }
}
