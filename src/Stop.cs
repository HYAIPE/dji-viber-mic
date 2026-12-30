// Turns voice typing off after Enter. Windows presses Enter itself when you say "press enter", but then keeps listening.
using System;
using System.Threading;

static class Stop
{
    public const int Settle = 300; // milliseconds for the program to deal with the Enter, and for a mic that is already stopping

    // Waits for the right moment to press the voice typing keys. They switch it on as well as off, so never when it is off already.
    // Returns null to press them, or why not. "" means that there is nothing left to do.
    public static string Wait(Func<bool> listening, Func<string> problem, Action<int> sleep)
    {
        sleep(Settle);
        for (int t = 0; listening(); t += 50)
        {
            string reason = problem(); // mostly a Ctrl that is still held after Ctrl+Enter
            if (reason == null || t >= 2000) return reason;
            sleep(50);
        }
        return "";
    }

    // Enter can come twice in a row, or repeat while it is held. One at a time, and only the last one counts.
    // To be called with the gate locked, which is open while this waits. Returns whether it is this one's turn.
    internal static bool Turn(object gate, Func<bool> busy, Func<bool> latest)
    {
        while (busy() && latest()) Monitor.Wait(gate, 50);
        return latest() && !busy();
    }
}
