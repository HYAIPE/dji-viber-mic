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
        for (int t = 0; t < Patience && listening() && sinceLoud() < Quiet && problem() == null; t += Step) sleep(Step);
        return problem();
    }

    // How much of that is still to come.
    public static int Rest(bool listening, long sinceVoice) { return listening ? Settle : (int)Math.Max(0, Settle - sinceVoice); }

    // Waits until voice typing has stopped and its last words have had time to arrive. Returns why Enter must not be pressed, or null.
    public static string Wait(int rest, Func<bool> listening, Func<string> problem, Action<int> sleep)
    {
        for (int t = 0; listening(); t += Step)
        {
            if (t >= 2000) return "still listening";
            if (problem() != null) return problem();
            sleep(Step);
        }
        for (int t = 0; t < rest; t += Step)
        {
            if (listening()) return "listening again";
            if (problem() != null) return problem();
            sleep(Step);
        }
        return listening() ? "listening again" : problem();
    }
}

// The place that was dictated into. Only window handles, never what is in it.
class Target
{
    IntPtr window, control;

    public static Target Current()
    {
        var info = new ThreadInfo { Size = Marshal.SizeOf(typeof(ThreadInfo)) };
        GetGUIThreadInfo(0, ref info);
        return new Target { window = GetForegroundWindow(), control = info.Focus };
    }

    public bool Left { get { var now = Current(); return now.window == IntPtr.Zero || now.window != window || now.control != control; } }

    [StructLayout(LayoutKind.Sequential)]
    struct ThreadInfo { public int Size, Flags; public IntPtr Active, Focus, Capture, MenuOwner, MoveSize, Caret; public int L, T, R, B; }
    [DllImport("user32.dll")] static extern bool GetGUIThreadInfo(int thread, ref ThreadInfo info);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
}
