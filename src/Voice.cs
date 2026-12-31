// Decodes the voice in the mic's Bluetooth stream: LC3plus, 48 kHz, 5 milliseconds and 111 bytes a frame, one channel. Nothing else.
// A C# version of the decoding half of Google's liblc3 1.1.3, https://github.com/google/liblc3, Copyright 2022 Google LLC,
// Apache License 2.0. Changed: rewritten in C#, one format only, without the long term postfilter, which is off at this size.
using System;

partial class Voice
{
    public const int Bytes = 111, Samples = 240, Rate = 48000;
    const int Lines = 200, Overlap = 180, Points = 120;

    readonly float[] spectrum = new float[Samples], shaped = new float[Samples], half = new float[Samples], delayed = new float[Overlap];
    readonly float[] a = new float[Points * 2], b = new float[Points * 2];
    int lost = 1, seed = 24607;
    float fade = 1;

    // Takes one frame, or null for one that was lost. Returns whether it could be decoded. If not, the last good one fades out.
    public bool Decode(byte[] frame, float[] pcm)
    {
        bool good = frame != null && frame.Length == Bytes && Read(frame);
        if (good) { lost = 1; fade = 1; } else Conceal();
        Transform(good ? shaped : spectrum, pcm);
        for (int i = 0; i < Samples; i++) pcm[i] = Math.Max(-1, Math.Min(1, pcm[i] / 32768));
        return good;
    }

    void Conceal()
    {
        fade *= lost < 4 ? 1f : lost < 8 ? 0.9f : 0.85f;
        lost++;
        Array.Clear(spectrum, 0, Samples);
        for (int i = 0; i < Lines; i++)
        {
            seed = (16831 + seed * 12821) & 0xFFFF;
            spectrum[i] = fade * ((seed & 0x8000) != 0 ? -shaped[i] : shaped[i]);
        }
    }

    // ---- Bits: an arithmetic code from the front, plain bits from the back ----

    byte[] data;
    int front, back, used, over;
    uint low, range, plain;
    bool broken;

    void Open(byte[] frame)
    {
        data = frame; front = 0; back = Bytes; used = 32; over = 0; plain = 0; range = 0xFFFFFF; broken = false;
        low = Front() << 16; low |= Front() << 8; low |= Front();
        Load();
    }

    uint Front() { return front < Bytes ? data[front++] : 0u; }

    void Load()
    {
        int count = Math.Min(used >> 3, back);
        used -= 8 * count;
        for (; count > 0; count--) plain = plain >> 8 | (uint)data[--back] << 24;
        if (used >= 8) { over = Math.Min(over + used, 32); plain >>= used; used = 0; }
    }

    int Bits(int count)
    {
        if (used + count > 32)
        {
            Load();
            int first = Math.Min(32 - used, count);
            uint value = plain >> used & (1u << first) - 1;
            used += first;
            if (count > first)
            {
                Load();
                value |= (plain >> used & (1u << count - first) - 1) << first;
                used += count - first;
            }
            return (int)value;
        }
        uint v = plain >> used & (1u << count) - 1;
        used += count;
        return (int)v;
    }

    bool Bit() { return Bits(1) != 0; }

    int BitsLeft()
    {
        int size = 0;
        for (uint r = range; r != 0; r >>= 1) size++;
        return 8 * (back + 4 - (front - 3)) - (used + over + 26 - size);
    }

    // One of 17 symbols. The table has the lower bound of each, in 1024ths.
    int Symbol(short[] table, int model)
    {
        int at = model * 17, s = 16;
        uint unit = range >> 10 & 0xFFFF;
        broken |= low >= unit << 10;
        if (broken) low = 0;
        if (low < unit * (uint)table[at + 16])
        {
            s = 8;
            s -= low < unit * (uint)table[at + s] ? 4 : -4;
            s -= low < unit * (uint)table[at + s] ? 2 : -2;
            s -= low < unit * (uint)table[at + s] ? 1 : -1;
            s -= low < unit * (uint)table[at + s] ? 1 : 0;
        }
        low -= unit * (uint)table[at + s];
        range = unit * (uint)((s == 16 ? 1024 : table[at + s + 1]) - table[at + s]);
        if (range == 0) { broken = true; range = 0xFFFFFF; }
        for (; range < 0x10000; range <<= 8) low = (low << 8 | Front()) & 0xFFFFFF;
        return s;
    }

    // ---- One frame ----

    readonly int[] order = new int[2], pulses = new int[16];
    readonly int[,] reflection = new int[2, 8];
    readonly float[] scale = new float[64], factors = new float[16];

    bool Read(byte[] frame)
    {
        Open(frame);
        int width = Bits(3);
        if (width > 4) return false;
        int count = Bits(7) + 1 << 1;
        bool coarse = Bit();
        int gain = Bits(8);
        if (count > Lines) return false;

        int filters = width >= 3 ? 2 : 1;
        for (int f = 0; f < 2; f++)
        {
            order[f] = f < filters && Bit() ? 1 + Symbol(Order, 0) : 0;
            if (order[f] > 4) return false;
            for (int i = 0; i < order[f]; i++) reflection[f, i] = Symbol(Coefficients, i) - 8;
        }
        bool pitch = Bit();
        if (!ReadScale()) return false;
        if (pitch) Bits(10); // for the postfilter

        if (!ReadSpectrum(width, count, coarse, gain) || broken || BitsLeft() < 0) return false;
        Filter(width, filters);
        Shape();
        return true;
    }

    bool ReadSpectrum(int width, int count, bool coarse, int gain)
    {
        var x = spectrum;
        Array.Clear(x, 0, Samples);
        int noise = Bits(3), random = 0;
        byte state = 0;
        for (int i = 0; i < count; i += 2)
        {
            int table = ((i > 100 ? 256 : 0) + state) * 4, u = 0, v = 0, k = 0, shift = 0;
            int s = Symbol(Spectrum, Lookup[table]);
            if (coarse && s >= 16) { s = Symbol(Spectrum, Lookup[table + ++k]); shift++; }
            for (; s >= 16 && shift < 14; shift++)
            {
                u |= Bits(1) << shift;
                v |= Bits(1) << shift;
                if (k < 3) k++;
                s = Symbol(Spectrum, Lookup[table + k]);
            }
            if (s >= 16) return false;
            int p = s % 4, q = s / 4;
            u |= p << shift;
            v |= q << shift;
            x[i] = u != 0 && Bit() ? -u : u;
            x[i + 1] = v != 0 && Bit() ? -v : v;
            random = random + (u & 0x7FFF) * i + (v & 0x7FFF) * (i + 1) & 0xFFFF;
            state = (byte)((state << 4) + (k > 1 ? 12 + k : 1 + (p + q) * (k + 1)));
        }

        // What is left over makes the values more exact.
        int left = Math.Max(BitsLeft(), 0);
        if (coarse)
        {
            for (int i = 0; i < count && left > 0; i += 2)
            {
                bool one = x[i] != 0, two = x[i + 1] != 0;
                if (Math.Max(Math.Abs(x[i]), Math.Abs(x[i + 1])) < 4) continue;
                Refine(x, i, one, ref left, ref random);
                Refine(x, i + 1, two, ref left, ref random);
            }
        }
        else for (int i = 0; i < count && left > 0; i++)
        {
            if (x[i] == 0) continue;
            if (Bit()) x[i] += x[i] > 0 ? 0.3125f : 0.1875f; else x[i] -= x[i] < 0 ? 0.3125f : 0.1875f;
            left--;
        }

        bool any = count > 2 || x[0] != 0 || x[1] != 0 || gain > 0 || noise < 7;
        float g = (float)Math.Pow(10, (gain - 147) / 28.0);
        for (int i = 0; i < count; i++) x[i] *= g;
        if (!any) return true;

        // Quiet noise where the encoder left holes.
        int stop = 40 * (width + 1);
        float hiss = g * (8 - noise) / 16;
        for (int i = 11, zeros = 0; i <= stop; i++)
        {
            zeros = i < Math.Min(count, stop) && x[i] != 0 ? 0 : zeros + 1;
            if (zeros <= 2) continue;
            random = 13849 + random * 31821 & 0xFFFF;
            x[i - 1] = (random & 0x8000) != 0 ? -hiss : hiss;
        }
        return true;
    }

    void Refine(float[] x, int i, bool any, ref int left, ref int random)
    {
        if (left-- <= 0 || !Bit()) return;
        if (any) x[i] += x[i] < 0 ? -1 : 1;
        else if (left-- > 0) x[i] = Bit() ? -1 : 1;
        else return;
        random = random + i & 0xFFFF;
    }

    // Undoes the temporal noise shaping.
    void Filter(int width, int filters)
    {
        int part = 40 * (width + 1) / filters, end = 6;
        var s = new float[5];
        var rc = new float[4];
        for (int f = 0; f < filters; f++)
        {
            int start = end;
            end = part * (f + 1);
            if (order[f] == 0) continue;
            for (int k = 0; k < 4; k++) rc[k] = k < order[f] ? (float)(Math.Sign(reflection[f, k]) * Sines[Math.Abs(reflection[f, k])] / 32768.0) : 0;
            for (int i = start; i < end; i++)
            {
                float value = spectrum[i] - s[3] * rc[3];
                for (int k = 2; k >= 0; k--)
                {
                    value -= s[k] * rc[k];
                    s[k + 1] = s[k] + rc[k] * value;
                }
                spectrum[i] = s[0] = value;
            }
            for (int k = order[f]; k < 5; k++) s[k] = 0;
        }
    }

    static readonly int[] Sines = { 0, 0x1785, 0x2E3D, 0x4362, 0x563C, 0x6625, 0x7295, 0x7B1D, 0x7F74 }; // sin(k Pi / 17)

    // ---- How loud each band is ----

    bool ReadScale()
    {
        int lowBook = Bits(5) * 8, highBook = Bits(5) * 8;
        int late = Bits(1), gain = Bits(1 + late), shape, second = 0;
        bool sign = Bit(), secondSign = false;
        int code = Bits(25 - late);
        if (late == 0)
        {
            const int size = 2390004;
            if (code >= size * 14) return false;
            int rest = code / size;
            code %= size;
            shape = rest < 2 ? 1 : 0;
            if (shape == 0) { second = (rest - 2) / 2; secondSign = (rest - 2) % 2 != 0; }
            else gain = gain * 2 + rest % 2;
        }
        else
        {
            const int size = 15158272;
            if (code >= size + 1549824) return false;
            shape = code >= size ? 3 : 2;
            if (shape == 3) { code -= size; gain = gain * 2 + code % 2; code /= 2; }
        }
        Array.Clear(pulses, 0, 16);
        Place(code, sign, new[] { 10, 10, 8, 6 }[shape], 0, shape < 2 ? 10 : 16);
        if (shape == 0) Place(second, secondSign, 1, 10, 6);

        double length = 0;
        foreach (int p in pulses) length += p * p;
        float unit = (float)(1 / Math.Sqrt(Math.Max(length, 1))), g = Gains[shape][gain];
        for (int i = 0; i < 16; i++)
        {
            float sum = 0;
            for (int j = 0; j < 16; j++) sum += pulses[j] * unit * Cosines[i * 16 + j];
            factors[i] = (i < 8 ? Low[lowBook + i] : High[highBook + i - 8]) + g * sum;
        }
        return true;
    }

    // Turns a number back into the pulses it stands for.
    void Place(int index, bool sign, int count, int at, int size)
    {
        int i = size - 1;
        for (; i >= 0 && index != 0; i--)
        {
            int n = 0;
            while (index < Offsets[i * 11 + count - n]) n++;
            index -= Offsets[i * 11 + count - n];
            pulses[at++] = sign ? -n : n;
            count -= n;
            if (n > 0) { sign = (index & 1) != 0; index >>= 1; }
        }
        if (i >= 0) pulses[at] = sign ? -count : count;
    }

    void Shape()
    {
        var s = scale;
        float one = 0, two = -factors[0];
        s[0] = s[1] = two;
        for (int i = 0; i < 15; i++)
        {
            one = two;
            two = -factors[i + 1];
            for (int k = 0; k < 4; k++) s[4 * i + 2 + k] = one + (0.125f + 0.25f * k) * (two - one);
        }
        s[62] = two + 0.125f * (two - one);
        s[63] = two + 0.375f * (two - one);
        for (int i = 0; i < 9; i++) s[i] = 0.5f * (s[2 * i] + s[2 * i + 1]); // 64 steps for 55 bands
        Array.Copy(s, 18, s, 9, 46);
        for (int band = 0, i = 0; band < 55; band++)
        {
            float g = (float)Math.Pow(2, -s[band]);
            for (; i < Limits[band + 1]; i++) shaped[i] = spectrum[i] * g;
        }
    }

    // ---- From frequencies to sound: an inverse MDCT with a 120 point FFT ----

    void Transform(float[] x, float[] y)
    {
        for (int i = 0; i < 60; i++)
        {
            int e = 119 - i;
            float u0 = x[2 * i], u1 = x[239 - 2 * i], v0 = x[2 * i + 1], v1 = x[238 - 2 * i];
            float ur = Rotation[2 * i], ui = Rotation[2 * i + 1], vr = Rotation[2 * e], vi = Rotation[2 * e + 1];
            a[2 * i] = -u0 * ur - u1 * ui; a[2 * i + 1] = -u1 * ur + u0 * ui;
            a[2 * e] = -v1 * vr - v0 * vi; a[2 * e + 1] = -v0 * vr + v1 * vi;
        }
        Five(a, b);
        Three(b, a);
        Two(a, b, 15, 4);
        Two(b, a, 30, 2);
        Two(a, b, 60, 1);
        for (int i = 0; i < 60; i++)
        {
            int e = 119 - i;
            float ur = Rotation[2 * i], ui = Rotation[2 * i + 1], vr = Rotation[2 * e], vi = Rotation[2 * e + 1];
            half[2 * i] = b[2 * i] * ui - b[2 * i + 1] * ur; half[239 - 2 * i] = b[2 * i] * ur + b[2 * i + 1] * ui;
            half[238 - 2 * i] = b[2 * e] * vi - b[2 * e + 1] * vr; half[2 * i + 1] = b[2 * e] * vr + b[2 * e + 1] * vi;
        }

        // The window, and the part that overlaps with the next frame.
        for (int i = 0; i < 60; i++)
        {
            y[59 - i] = delayed[59 - i] - half[i] * Window[360 + i];
            y[60 + i] = delayed[60 + i] + half[i] * Window[359 - i];
        }
        for (int i = 60; i < 120; i++) y[60 + i] = delayed[60 + i] + half[i] * Window[359 - i];
        for (int i = 120; i < 180; i++)
        {
            y[60 + i] = half[i] * Window[359 - i];
            delayed[299 - i] = half[i] * Window[i - 120];
        }
        for (int i = 180; i < 240; i++)
        {
            delayed[i - 180] = half[i] * Window[359 - i];
            delayed[299 - i] = half[i] * Window[i - 120];
        }
    }

    static void Five(float[] x, float[] y)
    {
        const float c1 = 0.3090169944f, c2 = -0.8090169944f, s1 = -0.9510565163f, s2 = -0.5877852523f;
        for (int i = 0; i < 24; i++)
        {
            int p = 2 * i, q = 10 * i;
            float r = x[p], m = x[p + 1];
            float ar = x[p + 48] + x[p + 192], ai = x[p + 49] + x[p + 193], br = x[p + 48] - x[p + 192], bi = x[p + 49] - x[p + 193];
            float cr = x[p + 96] + x[p + 144], ci = x[p + 97] + x[p + 145], dr = x[p + 96] - x[p + 144], di = x[p + 97] - x[p + 145];
            y[q] = r + ar + cr; y[q + 1] = m + ai + ci;
            y[q + 2] = r + ar * c1 - bi * s1 + cr * c2 - di * s2; y[q + 3] = m + ai * c1 + br * s1 + ci * c2 + dr * s2;
            y[q + 4] = r + ar * c2 - bi * s2 + cr * c1 + di * s1; y[q + 5] = m + ai * c2 + br * s2 + ci * c1 - dr * s1;
            y[q + 6] = r + ar * c2 + bi * s2 + cr * c1 - di * s1; y[q + 7] = m + ai * c2 - br * s2 + ci * c1 + dr * s1;
            y[q + 8] = r + ar * c1 + bi * s1 + cr * c2 + di * s2; y[q + 9] = m + ai * c1 - br * s1 + ci * c2 - dr * s2;
        }
    }

    static void Three(float[] x, float[] y)
    {
        for (int i = 0; i < 8; i++)
            for (int j = 0; j < 5; j++)
                for (int k = 0; k < 3; k++)
                {
                    int p = 2 * (i * 5 + j), q = 2 * (i * 15 + j + 5 * k), w = 4 * (j + 5 * k);
                    float r1 = Thirds[w], m1 = Thirds[w + 1], r2 = Thirds[w + 2], m2 = Thirds[w + 3];
                    y[q] = x[p] + x[p + 80] * r1 - x[p + 81] * m1 + x[p + 160] * r2 - x[p + 161] * m2;
                    y[q + 1] = x[p + 1] + x[p + 81] * r1 + x[p + 80] * m1 + x[p + 161] * r2 + x[p + 160] * m2;
                }
    }

    static void Two(float[] x, float[] y, int size, int count)
    {
        for (int i = 0; i < count; i++)
            for (int j = 0; j < size; j++)
            {
                int p = 2 * (i * size + j), q = 2 * (2 * i * size + j), w = 2 * j * (60 / size);
                float r = x[p + 120] * Halves[w] - x[p + 121] * Halves[w + 1], m = x[p + 121] * Halves[w] + x[p + 120] * Halves[w + 1];
                y[q] = x[p] + r; y[q + 1] = x[p + 1] + m;
                y[q + 2 * size] = x[p] - r; y[q + 2 * size + 1] = x[p + 1] - m;
            }
    }

    // Tables that follow from a formula. The others are in VoiceTables.cs.
    static float[] Table(int count, Func<int, double> value)
    {
        var t = new float[count];
        for (int i = 0; i < count; i++) t[i] = (float)value(i);
        return t;
    }

    static double Turn(int i, double part) { return i % 2 == 0 ? Math.Cos(2 * Math.PI * part) : Math.Sin(2 * Math.PI * part); }
    static readonly float[] Rotation = Table(240, i => Turn(i, (i / 2 + 0.125) / 480) * Math.Pow(4 / 480.0, 0.25));
    static readonly float[] Halves = Table(120, i => Turn(i, -(i / 2) / 120.0));
    static readonly float[] Thirds = Table(60, i => Turn(i, -(i / 4) * (i / 2 % 2 + 1) / 15.0));
    static readonly float[] Cosines = Table(256, i => i % 16 == 0 ? 0.25 : Math.Cos(Math.PI * (2 * (i / 16) + 1) * (i % 16) / 32) * Math.Sqrt(0.125));
}
