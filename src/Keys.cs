// Shortcuts, sending them, and the keyboard hook.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

class Shortcut
{
    public readonly bool Win, Ctrl, Alt, Shift;
    public readonly int Key;

    public Shortcut(bool win, bool ctrl, bool alt, bool shift, int key) { Win = win; Ctrl = ctrl; Alt = alt; Shift = shift; Key = key; }

    static readonly Dictionary<int, string> Names = new Dictionary<int, string>
    {
        { 0x08, "Backspace" }, { 0x09, "Tab" }, { 0x0D, "Enter" }, { 0x13, "Pause" }, { 0x1B, "Esc" }, { 0x20, "Space" }, { 0x21, "PageUp" }, { 0x22, "PageDown" },
        { 0x23, "End" }, { 0x24, "Home" }, { 0x25, "Left" }, { 0x26, "Up" }, { 0x27, "Right" }, { 0x28, "Down" }, { 0x2D, "Insert" }, { 0x2E, "Delete" },
        { 0xBA, ";" }, { 0xBB, "=" }, { 0xBC, "," }, { 0xBD, "-" }, { 0xBE, "." }, { 0xBF, "/" }, { 0xC0, "`" }, { 0xDB, "[" }, { 0xDC, "\\" }, { 0xDD, "]" }, { 0xDE, "'" },
    };

    static string Name(int key)
    {
        string name;
        if (Names.TryGetValue(key, out name)) return name;
        if ((key >= '0' && key <= '9') || (key >= 'A' && key <= 'Z')) return ((char)key).ToString();
        if (key >= 0x70 && key <= 0x87) return "F" + (key - 0x6F);
        return "Key" + key;
    }

    public override string ToString()
    {
        return (Win ? "Win+" : "") + (Ctrl ? "Ctrl+" : "") + (Alt ? "Alt+" : "") + (Shift ? "Shift+" : "") + Name(Key);
    }

    // Returns null for something that is not a shortcut.
    public static Shortcut Parse(string text)
    {
        bool win = false, ctrl = false, alt = false, shift = false;
        string rest = text ?? "";
        for (int plus; (plus = rest.IndexOf('+')) > 0; rest = rest.Substring(plus + 1))
        {
            switch (rest.Substring(0, plus).ToLowerInvariant())
            {
                case "win": win = true; break;
                case "ctrl": ctrl = true; break;
                case "alt": alt = true; break;
                case "shift": shift = true; break;
                default: return null;
            }
        }
        for (int key = 1; key < 255; key++)
            if (!IsModifier(key) && string.Equals(Name(key), rest, StringComparison.OrdinalIgnoreCase)) return new Shortcut(win, ctrl, alt, shift, key);
        return null;
    }

    public static bool IsModifier(int key) { return key == 0x5B || key == 0x5C || (key >= 0x10 && key <= 0x12) || (key >= 0xA0 && key <= 0xA5); }

    // What it does, in words, where that is well known.
    public string Meaning
    {
        get
        {
            switch (ToString())
            {
                case "Win+H": return "voice typing";
                case "Enter": return "enter";
                case "Ctrl+Enter": return "send";
                case "Shift+Enter": return "new line";
                case "Ctrl+Z": return "undo";
                case "Ctrl+Backspace": return "delete word";
                case "Esc": return "escape";
                default: return "shortcut";
            }
        }
    }

    // Marks our own key events, so the hook leaves them alone.
    public static readonly IntPtr Tag = new IntPtr(0x444A49);

    public bool Send()
    {
        var down = new List<int>();
        if (Win) down.Add(0x5B);
        if (Ctrl) down.Add(0xA2);
        if (Alt) down.Add(0xA4);
        if (Shift) down.Add(0xA0);
        down.Add(Key);
        var events = down.Select(k => Event(k, false)).Concat(Enumerable.Reverse(down).Select(k => Event(k, true))).ToArray();
        return SendInput(events.Length, events, Marshal.SizeOf(typeof(Input))) == events.Length;
    }

    // Why keys should not be sent right now, or null.
    public static string Problem()
    {
        int process;
        GetWindowThreadProcessId(GetForegroundWindow(), out process);
        if (process == System.Diagnostics.Process.GetCurrentProcess().Id) return "click in a text box first";
        // A held Ctrl would turn Win+H into something else.
        return new[] { 0x10, 0x11, 0x12, 0x5B, 0x5C }.Any(key => GetAsyncKeyState(key) < 0) ? "a key is held" : null;
    }

    static Input Event(int key, bool up)
    {
        bool extended = key == 0x5B || (key >= 0x21 && key <= 0x28) || key == 0x2D || key == 0x2E;
        return new Input { Type = new IntPtr(1), Key = (ushort)key, Scan = (ushort)MapVirtualKey(key, 0), Flags = (extended ? 1 : 0) | (up ? 2 : 0), Extra = Tag };
    }

    // INPUT with its keyboard part. The first field is pointer sized for alignment, the padding makes up for the larger mouse part.
    [StructLayout(LayoutKind.Sequential)]
    struct Input { public IntPtr Type; public ushort Key, Scan; public int Flags, Time; public IntPtr Extra; public int Padding1, Padding2; }
    [DllImport("user32.dll", SetLastError = true)] static extern int SendInput(int count, Input[] events, int size);
    [DllImport("user32.dll")] static extern int MapVirtualKey(int code, int type);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern int GetWindowThreadProcessId(IntPtr window, out int process);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
}

// Has its own thread, because Windows waits for it on every key press.
class KeyboardHook
{
    readonly VolumeGuard guard;
    // Enter was pressed, by hand or by voice typing. Not Shift+Enter, which starts a new line. Must return quickly.
    public volatile Action Enter;
    // While set, keys go here instead of to the computer. Used to choose a new shortcut.
    public volatile Action<int, bool> Recorder;
    // For tests: sees our own events and may keep them from the computer.
    internal volatile Func<int, bool, bool> OwnKeys;
    Callback callback; // keeps the delegate alive

    public KeyboardHook(VolumeGuard guard) { this.guard = guard; }

    // Returns false when Windows refuses the hook.
    public bool Start()
    {
        bool ok = false;
        var ready = new ManualResetEvent(false);
        new Thread(delegate()
        {
            callback = OnKey;
            ok = SetWindowsHookEx(13, callback, GetModuleHandle(null), 0) != IntPtr.Zero;
            ready.Set();
            var message = new byte[64];
            while (ok && GetMessage(message, IntPtr.Zero, 0, 0) > 0) { }
        }) { IsBackground = true, Priority = ThreadPriority.Highest, Name = "Keyboard hook" }.Start();
        ready.WaitOne();
        return ok;
    }

    IntPtr OnKey(int code, IntPtr message, IntPtr data)
    {
        if (code == 0)
        {
            int key = Marshal.ReadInt32(data);
            bool down = message.ToInt32() == 0x100 || message.ToInt32() == 0x104;
            if (Marshal.ReadIntPtr(data, 16) == Shortcut.Tag)
            {
                var own = OwnKeys;
                if (own != null && own(key, down)) return new IntPtr(1);
            }
            else if (key == 0xAE || key == 0xAF)
            {
                if (guard.Swallow(key, down)) return new IntPtr(1);
            }
            else
            {
                var recorder = Recorder;
                if (recorder != null) { recorder(key, down); return new IntPtr(1); }
                var enter = Enter;
                if (key == 0x0D && down && enter != null && GetAsyncKeyState(0x10) >= 0) enter();
            }
        }
        return CallNextHookEx(IntPtr.Zero, code, message, data);
    }

    delegate IntPtr Callback(int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll", SetLastError = true)] static extern IntPtr SetWindowsHookEx(int id, Callback c, IntPtr module, int thread);
    [DllImport("user32.dll")] static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr message, IntPtr data);
    [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")] static extern int GetMessage(byte[] m, IntPtr h, int a, int b);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] static extern IntPtr GetModuleHandle(string name);
}
