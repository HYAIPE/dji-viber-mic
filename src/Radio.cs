// Takes the mic's Bluetooth stream apart. Every packet holds up to 8 frames of 5 milliseconds: compressed voice and one byte of status.
// 22 of those bytes make a report with a checksum: about nine a second. Same rules as Radio.swift of github.com/Misakago/dji-vibe-mic.
using System;
using System.Collections.Generic;

class Radio
{
    readonly List<byte> input = new List<byte>(), status = new List<byte>();
    int previous = -1, last = -1;
    bool whole; // the report before was complete, and nothing has been missed since
    public int Frames, Reports, Gaps;
    public long Elapsed { get { return Frames * 5L; } } // milliseconds by the mic's own clock
    public Action<byte[]> Report = delegate { };
    public Action Gap = delegate { };
    public Action<int, byte[]> Sound = delegate { }; // how many frames were lost before this one, and its compressed voice

    public void Feed(byte[] data, int count)
    {
        for (int i = 0; i < count; i++) input.Add(data[i]);
        int at = 0;
        while (at < input.Count)
        {
            if (input[at] != 0xAA) { Miss(); at++; continue; }
            if (input.Count - at < 3) break;
            int word = input[at + 1] << 8 | input[at + 2], frames = word >> 10, end = at + 3 + 125 * frames + (word & 0x3FF);
            if (frames > 8) { Miss(); at++; continue; }
            if (end >= input.Count) break;
            if (input[end] != 0xA5) { Miss(); at++; continue; }
            for (int f = 0; f < frames; f++) Frame(at + 3 + 125 * f);
            at = end + 1;
        }
        input.RemoveRange(0, at);
    }

    void Frame(int at)
    {
        int number = input[at + 12], value = input[at + 11], step = previous < 0 ? 1 : number - previous & 0xFF;
        bool marked = input[at + 6] == 0x55 && input[at + 10] == 0x10;
        if (step == 0) { if (!marked || value != last) Miss(); return; } // the same frame once more
        if (step != 1) Miss();
        previous = number;
        last = value;
        Frames += step; // the time goes on for lost ones too
        if (!marked) { Miss(); return; }
        Sound(step - 1, input.GetRange(at + 13, Voice.Bytes).ToArray());

        if (status.Count == 0 && value != 0x55) { Miss(); return; }
        status.Add((byte)value);
        if (status.Count < 22) return;
        var r = status.ToArray();
        status.Clear();
        if ((r[1] & 0x7F) == 22 && r[7] == 1 && r[8] == 0x77 && r[12] <= 1 && r[9] == Checksum(r)) { whole = true; Reports++; Report(r); return; }
        Miss();
        int next = Array.IndexOf(r, (byte)0x55, 1); // the start may have been in the middle of a report
        for (int i = next; next > 0 && i < r.Length; i++) status.Add(r[i]);
    }

    void Miss()
    {
        status.Clear();
        if (!whole) return;
        whole = false;
        Gaps++;
        Gap();
    }

    internal static byte Checksum(byte[] r)
    {
        int c = 0x77;
        for (int i = 10; i < 22; i++)
        {
            c ^= r[i];
            for (int k = 0; k < 8; k++) c = c >> 1 ^ ((c & 1) != 0 ? 0x8C : 0);
        }
        return (byte)c;
    }
}

// Tells taps from everything else in the reports.
class Taps
{
    public const int None = 0, Mic = 1, Power = 2;
    byte[] last;
    long lastAt, since, powerAt = -10000;
    double delay; // smallest delay seen between the mic's clock and ours
    readonly Once once = new Once();
    const int Late = 500, Settle = 1000;

    // Something was missed or the connection is new. What arrives now can be old, so nothing counts for a second.
    public void Lose() { last = null; }

    // now is our time and elapsed the mic's, in milliseconds. Bluetooth repeats what got lost, so a tap can arrive long after it was made.
    public int See(byte[] report, long now, long elapsed)
    {
        double behind = now - elapsed;
        var before = last;
        if (before == null) { since = now; delay = behind; }
        else delay = Math.Min(behind, delay + (now - lastAt) * 0.0002); // the two clocks do not run equally fast
        last = report;
        lastAt = now;
        if (before == null || now - since < Settle || behind - delay > Late) return None;
        int seen = before[12] == 0 && report[12] == 1 && once.Allow(now) ? Mic : None;
        // A short press of the power button switches noise cancelling. That is all there is to see of it.
        if (((before[11] ^ report[11]) & 0x80) != 0 && now - powerAt >= 350) { seen |= Power; powerAt = now; }
        return seen;
    }
}
