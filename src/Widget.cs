// Always-on-top glass widget for a DJI mic. A press of its pairing button starts voice typing, another one turns it off.
// The power button presses Enter, once its driver is set up. Enter turns voice typing off too, also when Windows presses it because you said "press enter".
// Built by build.ps1 with the C# 5 compiler included in Windows. The look is that of github.com/HYAIPE/llm-meter.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]
[assembly: AssemblyInformationalVersion("1.0.0-alpha.1")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyTitle("DJI Vibe Mic")]
[assembly: AssemblyProduct("DJI Vibe Mic for Windows, not made by DJI")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]

partial class Widget : Window
{
    const string AppName = "DJI Vibe Mic";
    static readonly string DataDir = Environment.GetEnvironmentVariable("DJI_VIBE_MIC_DATA") ?? Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "data");
    static readonly string SettingsFile = Path.Combine(DataDir, "widget.json");
    static readonly string StartupLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), AppName + ".lnk");
    static readonly string[] Defaults = { "Win+H", "Enter" };
    static readonly string[] Actions = { "Voice typing", "Enter" };

    static readonly Stopwatch Watch = Stopwatch.StartNew();
    static long Now() { return Watch.ElapsedMilliseconds; }

    readonly VolumeGuard guard = new VolumeGuard(Now);
    readonly KeyboardHook hook;
    readonly Receiver receiver;
    readonly Mic mic = new Mic();
    readonly PowerButton power = new PowerButton(Now);
    readonly Bluetooth bluetooth = new Bluetooth(Now);
    volatile bool useBluetooth = true;
    readonly Shortcut[] shortcuts = Defaults.Select(Shortcut.Parse).ToArray();
    volatile bool paused, sending, stopping, stopAfterEnter = true;
    volatile bool hookFailed;

    // What the widget shows. Set directly by the tests.
    internal bool Attached;          // the buttons can be read, through the receiver or over Bluetooth
    internal bool Wireless;          // over Bluetooth
    internal string Missing = "mic not connected"; // what to say when they cannot
    internal MicState Sound = new MicState { Present = true };
    internal bool PowerReady;        // the power button can be read
    internal bool Sending;           // waiting for the last words before Enter
    internal bool Confirming;        // a tap of the mic button would send
    internal bool SettingsBroken;    // the allowlist cannot be read, so nothing is sent
    internal int Done = -1;          // the row that was just carried out
    internal string Message;         // why nothing was sent
    DateTime doneUntil, messageUntil, silentSince = DateTime.MaxValue;

    readonly StackPanel content = new StackPanel();
    readonly Border panel = new Border { CornerRadius = new CornerRadius(4), BorderBrush = White(0x30), BorderThickness = new Thickness(1) };
    const int Line = 0, Panel = 1;
    internal int View = Panel;
    int tintLevel = 1;
    bool acted; // the last click did something, so a second one must not change the view
    // The corner that stays put when the widget changes size. Only dragging moves it.
    double anchorX = double.NaN, anchorY = double.NaN;
    bool anchorRight, anchorBottom;
    IntPtr handle, before;

    [STAThread]
    static int Main(string[] args)
    {
        if (args.Length == 2 && (args[0] == "--add-power-button" || args[0] == "--remove-power-button"))
        {
            // Started by the menu, with administrator rights.
            string problem = Driver.Change(args[1], args[0] == "--remove-power-button");
            if (problem != null) MessageBox.Show(problem, AppName);
            return problem == null ? 0 : 1;
        }
        bool first;
        using (new Mutex(true, "DjiVibeMic", out first))
        {
            if (!first) return 0;
            var widget = new Widget();
            widget.Listen();
            new Application().Run(widget);
        }
        return 0;
    }

    internal Widget()
    {
        hook = new KeyboardHook(guard);
        receiver = new Receiver(guard, Now);

        Title = AppName;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.Manual;
        AllowsTransparency = true;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Background = Brushes.Transparent;
        Foreground = Brushes.White;
        FontFamily = new FontFamily("HelveticaNeue, Helvetica Neue, Helvetica, Arial");
        FontSize = 11.5;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        UseLayoutRounding = false; // rounding would make the bar gaps uneven
        LoadSettings();
        var grid = new Grid();
        grid.Children.Add(panel);
        grid.Children.Add(content);
        Content = grid;
        ApplyTint();
        ContextMenu = Menu();
        Draw();
    }

    // Connects the button. A press is handled off the window's thread, so drawing cannot delay it.
    void Listen()
    {
        guard.SetActive(false);
        power.Paused = paused;
        hook.Failed = delegate { hookFailed = true; guard.SetActive(false); Interlocked.Increment(ref generation); Show(delegate { }); };
        hookFailed = !hook.Start();
        receiver.Pressed = delegate { if (!paused) Press(); };
        receiver.Changed = delegate { lock (actions) { Cancel(); guard.SetActive(receiver.Attached && !paused && !hookFailed); } ShowLink(); };
        hook.Enter = AfterEnter;
        power.Pressed = SendNow;
        power.Changed = delegate { lock (actions) Cancel(); ShowLink(); };
        power.Warning = delegate(string warning) { lock (actions) Cancel(); Say(warning); };
        bluetooth.Pressed = receiver.Pressed;
        bluetooth.Power = delegate { SendNow(); }; // noise cancelling stays switched, since nothing is sent to the mic
        bluetooth.Changed = delegate { lock (actions) Cancel(); mic.Cabled = bluetooth.Ready; ShowLink(); };
        bluetooth.Wanted = delegate { return useBluetooth; }; // also with a receiver, since a mic that is connected here is not connected there
        // From the tap on, since it takes a moment until Windows is seen listening.
        bluetooth.Speaking = delegate { return !paused && (mic.State.Listener != null || Now() - Interlocked.Read(ref toggled) < 3000); };
        mic.Wireless = delegate { return bluetooth.Peak; };
        ShowLink();
        receiver.Start();
        power.Start();
        bluetooth.Start();
        mic.Start();

        SourceInitialized += delegate { StayOutOfTheWay(); WatchFocus(); };
        Loaded += delegate { Place(); };
        SizeChanged += delegate { if (IsLoaded) KeepOnScreen(); };
        DpiChanged += delegate { Dispatcher.BeginInvoke(new Action(KeepOnScreen)); };
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
        Closed += delegate { lock (actions) { paused = true; Cancel(); power.Closed = true; } StopFocus(); hook.Stop(); Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged; };
        MouseLeftButtonDown += OnPress;
        Every(0.09, Tick);
        Every(0.18, Animate);
        Every(2, StayOnTop);
    }

    void Show(Action change) { Dispatcher.BeginInvoke(DispatcherPriority.Render, new Action(delegate { change(); Draw(); })); }
    void ShowLink()
    {
        Show(delegate
        {
            Wireless = bluetooth.Ready;
            Attached = receiver.Attached || Wireless;
            PowerReady = power.Ready || Wireless;
            Missing = bluetooth.Silent && useBluetooth ? "used as a headset" : "mic not connected";
        });
    }
    void Flash(int i) { Show(delegate { Done = i; doneUntil = DateTime.UtcNow.AddSeconds(0.7); Message = null; }); }
    void Say(string text) { Show(delegate { Message = text; messageUntil = DateTime.UtcNow.AddSeconds(2.5); }); }

    static void Every(double seconds, Action action)
    {
        var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        t.Tick += delegate { action(); };
        t.Start();
    }

    void Tick()
    {
        CheckFocus();
        var old = Sound;
        Sound = mic.State;
        bool wasConfirming = Confirming;
        Confirming = AwaitingConfirmation();
        bool redraw = wasConfirming != Confirming || old.Present != Sound.Present || old.Other != Sound.Other || old.Listener != Sound.Listener;
        bool wasSilent = Silent;
        heard = Sound.Listener != null && (heard || Sound.Peak > 0);
        if (Sound.Listener == null || heard) silentSince = DateTime.MaxValue;
        else if (silentSince == DateTime.MaxValue) silentSince = DateTime.UtcNow;
        if (Done >= 0 && DateTime.UtcNow > doneUntil) { Done = -1; redraw = true; }
        if (Message != null && DateTime.UtcNow > messageUntil) { Message = null; redraw = true; }
        if (redraw || wasSilent != Silent) Draw(); else ShowLevel();
    }

    // Not a single sound since the listening began, not even noise. Someone who just pauses has been heard before.
    bool heard;
    bool Silent { get { return silentSince < DateTime.UtcNow.AddSeconds(-4); } }

    // ---- Glass ----

    static readonly string[] Tints = { "Clear", "Tinted", "Dark" };

    // Plain transparency on purpose: Windows' own blur turns into solid grey on some computers.
    void ApplyTint() { panel.Background = new SolidColorBrush(Color.FromArgb(new byte[] { 0x90, 0xCC, 0xF0 }[tintLevel], 0x0C, 0x0C, 0x0C)); }

    // Not in Alt+Tab, and a click must not take the cursor out of the text box that the button types into.
    void StayOutOfTheWay()
    {
        handle = new WindowInteropHelper(this).Handle;
        SetWindowLong(handle, -20, GetWindowLong(handle, -20) | 0x80 | 0x08000000);
    }

    void StayOnTop()
    {
        // Raising the widget while its menu is open would cover the menu.
        if (handle != IntPtr.Zero && !ContextMenu.IsOpen) SetWindowPos(handle, new IntPtr(-1), 0, 0, 0, 0, 0x13);
    }

    // ---- Drawing ----

    static Brush White(byte alpha) { return new SolidColorBrush(Color.FromArgb(alpha, 255, 255, 255)); }
    static readonly Brush Green = new SolidColorBrush(Color.FromRgb(0x5F, 0xD6, 0x7A));
    static readonly Brush Yellow = new SolidColorBrush(Color.FromRgb(0xFF, 0xCB, 0x4D));
    static readonly Brush Red = new SolidColorBrush(Color.FromRgb(0xFF, 0x6B, 0x6B));
    static readonly Brush Blue = new SolidColorBrush(Color.FromRgb(0x6C, 0xB2, 0xFF));

    static TextBlock Text(string s, FontWeight weight, Brush color)
    {
        return new TextBlock { Text = s, FontSize = 11.5, FontWeight = weight, Foreground = color, VerticalAlignment = VerticalAlignment.Center };
    }

    // Blue works, green is ready, yellow is off, red needs you.
    string Status(out Brush color)
    {
        color = Red;
        if (hookFailed) return "restart the widget";
        if (!Attached) return Missing;
        if (Wireless && !Sound.Present) return "needs VB-CABLE";
        if (SettingsBroken) return "check widget.json";
        color = Yellow;
        if (paused) return "paused";
        if (Confirming) return "mic button to confirm"; // before any message, since it must show as long as it is true
        if (Message != null) return Message;
        if (Sound.Listener != null && Silent && Sound.Other == null) { color = Red; return "no sound, is the mic on?"; }
        color = Blue;
        if (Sending) return "sending\u2026";
        if (Sound.Listener == "voice typing") return "listening";
        if (Sound.Listener != null) return "used by " + Sound.Listener;
        color = Green;
        return "ready";
    }

    void Draw()
    {
        content.Children.Clear();
        spinner = null;
        bool line = View == Line;
        content.Margin = line ? new Thickness(11, 7, 11, 7) : new Thickness(14, 11, 14, 12);
        content.Orientation = line ? Orientation.Horizontal : Orientation.Vertical;

        Brush color;
        string status = Status(out color);
        var header = new StackPanel
        {
            Orientation = Orientation.Horizontal, Tag = 0, Background = Brushes.Transparent, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left,
            ToolTip = "Click to start or stop " + shortcuts[0].Meaning, // see OnPress
        };
        var name = Text("dji mic", FontWeights.Bold, Brushes.White);
        name.Margin = new Thickness(0, 0, 7, 0);
        header.Children.Add(name);
        header.Children.Add(LinkIcon());
        header.Children.Add(color == Blue ? Spinner() : new Border { Width = 8, Height = 8, Background = color, Margin = new Thickness(0, 0, 7, 0) });
        header.Children.Add(Text(status, FontWeights.Normal, color));
        content.Children.Add(header);

        level = new Border[line ? 10 : 32];
        shown = -1;
        var bar = Level(level, line ? 3 : 5.4, line ? 9 : 11);
        bar.Margin = line ? new Thickness(12, 0, 0, 0) : new Thickness(0, 7, 0, 5);
        content.Children.Add(bar);
        ShowLevel();

        if (!line) for (int i = 0; i < shortcuts.Length; i++) content.Children.Add(Row(i));
        if (Sound.Other != null && Attached)
        {
            var note = Text(line ? "wrong mic" : "Windows uses " + Sound.Other, FontWeights.Normal, Yellow);
            note.TextTrimming = TextTrimming.CharacterEllipsis;
            note.MaxWidth = 222;
            note.HorizontalAlignment = HorizontalAlignment.Left;
            var link = new StackPanel { Tag = "sound", Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = "Windows listens to " + Sound.Other + ".\nClick to choose " + (Wireless ? "CABLE Output" : "the DJI mic (Wireless Mic Rx)") + " as input" };
            link.Margin = line ? new Thickness(12, 0, 0, 0) : new Thickness(0, 7, 0, 0);
            link.Children.Add(note);
            content.Children.Add(link);
        }
    }

    // How the mic is connected: the Bluetooth sign, or the USB sign for the receiver. Faint while it is not.
    UIElement LinkIcon()
    {
        var icon = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse(Wireless ? "M0.5,3 L6,8.2 L3.2,10.8 L3.2,0.2 L6,2.8 L0.5,8" : "M4.5,2.5 L4.5,10.5 M4.5,0.4 L5.7,2.5 L3.3,2.5 Z M3.5,11 A1,1 0 1 1 5.5,11 A1,1 0 1 1 3.5,11 Z M4.5,9 L1.2,7 M1.2,7 L1.2,5 M0.6,4.8 A0.6,0.6 0 1 1 1.8,4.8 A0.6,0.6 0 1 1 0.6,4.8 Z M4.5,7.6 L7.8,5.6 M7.8,5.6 L7.8,4 M7.2,3 L8.4,3 L8.4,4.2 L7.2,4.2 Z"),
            Stroke = White(Attached ? (byte)0xE0 : (byte)0x50), StrokeThickness = 1.1, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 9, 0),
            ToolTip = !Attached ? "Plug in the receiver, or connect the mic over Bluetooth" : Wireless ? "Connected over Bluetooth" : "Connected through the receiver",
        };
        if (!Wireless) icon.Fill = icon.Stroke; // its lines are single strokes, so only the arrow, dots and square fill
        System.Windows.Automation.AutomationProperties.SetName(icon, !Attached ? "no connection" : Wireless ? "Bluetooth" : "receiver");
        return icon;
    }

    // For the tests and the README: draws the widget on a dark background without showing it.
    internal System.Windows.Media.Imaging.BitmapSource Picture()
    {
        Draw();
        var inside = (FrameworkElement)Content;
        inside.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        inside.Arrange(new Rect(inside.DesiredSize));
        inside.UpdateLayout();
        var picture = new System.Windows.Media.Imaging.RenderTargetBitmap((int)Math.Ceiling(inside.ActualWidth * 2), (int)Math.Ceiling(inside.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
        picture.Render(inside);
        return picture;
    }

    // What it does, and how to do it with the mic. A click does it too.
    UIElement Row(int i)
    {
        bool say = i == 1 && shortcuts[0].ToString() == Defaults[0] && shortcuts[1].ToString() == Defaults[1]; // a command of Windows' voice typing
        string how = i == 0 ? "mic button" : PowerReady ? "power button" : say ? "pause, say \"press enter\"" : "click here";
        var row = new DockPanel
        {
            Width = 222, Margin = new Thickness(0, 4, 0, 0), Tag = i, Background = Brushes.Transparent, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left,
            ToolTip = "Click to press " + shortcuts[i] + ". Right-click to change the keys",
        };
        var right = Text(how, FontWeights.Normal, Done == i ? Green : say && !PowerReady && Sound.Listener == "voice typing" ? Blue : White(195));
        DockPanel.SetDock(right, Dock.Right);
        row.Children.Add(right);
        row.Children.Add(Text(shortcuts[i].Meaning, FontWeights.Normal, Done == i ? Green : Brushes.White));
        return row;
    }

    Border[] level = new Border[0];
    int shown; // blocks lit, -1 when they have to be drawn

    static StackPanel Level(Border[] cells, double width, double height)
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        for (int i = 0; i < cells.Length; i++) bar.Children.Add(cells[i] = new Border { Width = width, Height = height, Margin = new Thickness(0, 0, 1.6, 0) });
        return bar;
    }

    // From -54 dB, a quiet room, up to the loudest possible.
    internal static int Filled(double peak, int cells)
    {
        if (peak <= 0) return 0;
        return Math.Max(0, Math.Min(cells, (int)Math.Round((20 * Math.Log10(peak) + 54) / 54 * cells)));
    }

    void ShowLevel()
    {
        int filled = Filled(Sound.Peak, level.Length);
        if (filled == shown) return;
        shown = filled;
        for (int i = 0; i < level.Length; i++)
        {
            double at = (i + 1.0) / level.Length;
            level[i].Background = i >= filled ? White(0x30) : at > 0.95 ? Red : at > 0.85 ? Yellow : Green;
        }
    }

    Border[] spinner;
    int step;

    UIElement Spinner()
    {
        var box = new Canvas { Width = 8, Height = 8, Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center };
        spinner = new Border[4];
        for (int i = 0; i < 4; i++)
        {
            spinner[i] = new Border { Width = 3.5, Height = 3.5, Background = Blue };
            Canvas.SetLeft(spinner[i], i == 1 || i == 2 ? 4.5 : 0); // clockwise from the top left
            Canvas.SetTop(spinner[i], i >= 2 ? 4.5 : 0);
            box.Children.Add(spinner[i]);
        }
        Turn();
        return box;
    }

    void Turn() { for (int i = 0; i < 4; i++) spinner[i].Opacity = !SystemParameters.ClientAreaAnimation ? 1 : new[] { 0.15, 1, 0.8, 0.45 }[(i - step % 4 + 4) % 4]; }
    void Animate() { if (spinner == null) return; step++; Turn(); }

    // ---- Clicks ----

    void OnPress(object sender, MouseButtonEventArgs e)
    {
        if (e.ClickCount == 2)
        {
            if (!acted) SetView(1 - View);
            return;
        }
        acted = false;
        if (e.ClickCount > 2 || Mouse.LeftButton != MouseButtonState.Pressed) return;
        double left = Left, top = Top;
        object target = TagAt(e.OriginalSource);
        DragMove(); // returns when the button is released
        if (left != Left || top != Top) { SetAnchor(); KeepOnScreen(); SetAnchor(); SaveSettings(); return; }
        if (target == null) return;
        acted = true;
        if (target is int) Do((int)target); else Open("ms-settings:sound");
    }

    static object TagAt(object clicked)
    {
        for (var el = clicked as DependencyObject; el != null; el = el is Visual ? VisualTreeHelper.GetParent(el) : LogicalTreeHelper.GetParent(el))
        {
            var p = el as Panel;
            if (p != null && p.Tag != null) return p.Tag;
        }
        return null;
    }

    void Open(string address)
    {
        try { Process.Start(address); }
        catch (Exception e) { MessageBox.Show(this, "Could not open it.\n" + e.Message, AppName); }
    }

    // ---- Choosing keys ----

    void Change(int i)
    {
        var chosen = AskKeys(i);
        if (chosen == null) return;
        shortcuts[i] = chosen;
        SaveSettings();
        Draw();
    }

    // Returns null when canceled.
    Shortcut AskKeys(int i)
    {
        Shortcut result = null;
        var body = new StackPanel { Width = 300, Margin = new Thickness(14, 10, 14, 12) };
        body.Children.Add(Text("keys for " + shortcuts[i].Meaning, FontWeights.Bold, Brushes.White));
        var prompt = Text("press the new keys\u2026", FontWeights.Normal, Blue);
        prompt.Margin = new Thickness(0, 9, 0, 9);
        body.Children.Add(prompt);
        body.Children.Add(Text("Now " + shortcuts[i] + ". Esc cancels, Backspace brings back " + Defaults[i] + ".", FontWeights.Normal, White(195)));
        var dialog = new Window
        {
            Owner = this, Title = AppName, WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, SizeToContent = SizeToContent.WidthAndHeight, AllowsTransparency = true,
            Background = Brushes.Transparent, ShowInTaskbar = false, Topmost = true, FontFamily = FontFamily, WindowStartupLocation = WindowStartupLocation.Manual, Left = Left, Top = Top,
            Content = new Border { CornerRadius = new CornerRadius(4), BorderBrush = White(0x50), BorderThickness = new Thickness(1), Background = new SolidColorBrush(Color.FromRgb(0x14, 0x14, 0x14)), Child = body },
        };
        TextOptions.SetTextFormattingMode(dialog, TextFormattingMode.Display);
        var held = new HashSet<int>();
        bool closing = false;
        Action close = delegate { if (!closing) { closing = true; dialog.Close(); } };
        dialog.Loaded += delegate
        {
            var area = WorkArea();
            dialog.Left = Math.Max(area.Left, Math.Min(Left + 12, area.Right - dialog.ActualWidth));
            dialog.Top = Math.Max(area.Top, Math.Min(Top + 40, area.Bottom - dialog.ActualHeight));
            dialog.Activate();
            hook.RecorderWindow = new WindowInteropHelper(dialog).Handle;
            // The hook gets the keys before Windows does, so Win+H can be chosen without opening voice typing.
            hook.Recorder = delegate(int key, bool down)
            {
                if (Shortcut.IsModifier(key)) { if (down) held.Add(key); else held.Remove(key); return; }
                if (!down) return;
                hook.Recorder = null;
                Func<int, int, int, bool> any = delegate(int a, int b, int c) { return held.Contains(a) || held.Contains(b) || held.Contains(c); };
                var keys = new Shortcut(any(0x5B, 0x5C, 0), any(0x11, 0xA2, 0xA3), any(0x12, 0xA4, 0xA5), any(0x10, 0xA0, 0xA1), key);
                if (held.Count > 0 || (key != 0x1B && key != 0x08)) result = keys;
                else if (key == 0x08) result = Shortcut.Parse(Defaults[i]);
                dialog.Dispatcher.BeginInvoke(close);
            };
        };
        dialog.Deactivated += delegate { hook.Recorder = null; dialog.Dispatcher.BeginInvoke(close); };
        try { dialog.ShowDialog(); } finally { hook.Recorder = null; }
        return result;
    }

    // ---- Menu, position and settings ----

    ContextMenu Menu()
    {
        var menu = new ContextMenu();
        Func<ItemsControl, string, Action, MenuItem> add = delegate(ItemsControl to, string text, Action act)
        {
            var item = new MenuItem { Header = text };
            if (act != null) item.Click += delegate { act(); };
            to.Items.Add(item);
            return item;
        };
        var pause = add(menu, "Pause", delegate
        {
            lock (actions) { paused = !paused; Cancel(); }
            guard.SetActive(!paused && receiver.Attached && !hookFailed); // while paused, the buttons do what they normally do
            power.Paused = paused;
            SaveSettings();
            Draw();
        });
        var button = add(menu, "Power button presses Enter", TogglePower);
        var confirm = add(menu, "Confirm power with mic button", delegate { lock (actions) { confirmPower = !confirmPower; Cancel(); } SaveSettings(); });
        var wireless = add(menu, "Use Bluetooth", delegate { useBluetooth = !useBluetooth; lock (actions) Cancel(); SaveSettings(); ShowLink(); });
        var stop = add(menu, "Mic off after Enter", delegate { stopAfterEnter = !stopAfterEnter; SaveSettings(); });
        var change = add(menu, "Change keys", null);
        for (int i = 0; i < Actions.Length; i++) { int n = i; add(change, Actions[n], delegate { Dispatcher.BeginInvoke(new Action(delegate { Change(n); })); }); }
        menu.Items.Add(new Separator());
        var view = add(menu, "View", null);
        add(view, "One line", delegate { SetView(Line); });
        add(view, "Panel", delegate { SetView(Panel); });
        var glass = add(menu, "Glass", null);
        for (int i = 0; i < Tints.Length; i++) { int n = i; add(glass, Tints[n], delegate { tintLevel = n; ApplyTint(); SaveSettings(); }); }
        add(menu, "Sound settings", delegate { Open("ms-settings:sound"); });
        var startup = add(menu, "Start with Windows", ToggleStartup);
        menu.Items.Add(new Separator());
        add(menu, "Close widget", Close);
        menu.Opened += delegate
        {
            lock (actions) Cancel();
            confirm.IsChecked = confirmPower;
            wireless.IsChecked = useBluetooth;
            pause.IsChecked = paused;
            stop.IsChecked = stopAfterEnter;
            button.IsChecked = PowerReady;
            button.IsEnabled = Attached && !Wireless; // Bluetooth needs no driver for it
            startup.IsChecked = File.Exists(StartupLink);
            for (int i = 0; i < 2; i++) ((MenuItem)view.Items[i]).IsChecked = View == i;
            for (int i = 0; i < Tints.Length; i++) ((MenuItem)glass.Items[i]).IsChecked = tintLevel == i;
            // The widget never takes the focus by itself, but without it a click elsewhere would leave the menu open.
            before = GetForegroundWindow();
            SetForegroundWindow(handle);
        };
        menu.Closed += delegate { if (GetForegroundWindow() == handle && before != IntPtr.Zero) SetForegroundWindow(before); };
        return menu;
    }

    // Windows needs a driver to read the power button. It is one of its own, so nothing is downloaded.
    internal void TogglePower()
    {
        if (power.Closed) { Say("setup is already open"); return; }
        string id;
        bool remove;
        try
        {
            id = Driver.Device();
            if (id == null) { Say("receiver not found"); return; }
            remove = Driver.HasRecovery(id);
            if (PowerReady && !remove)
            {
                MessageBox.Show(this, "WinUSB is already configured. No previous binding was recorded for this receiver. Review its driver in Device Manager.", AppName);
                return;
            }
        }
        catch (Exception e) { MessageBox.Show(this, e.Message, AppName); return; }
        string text = remove ? "Review or restore the previous driver binding for the receiver's status interface."
            : "Assign Microsoft's inbox WinUSB driver to the receiver's unbound status interface. Power-button submission uses noise-cancelling changes.";
        if (MessageBox.Show(this, text + "\n\n" + id + "\n\nWindows will ask for administrator permission.", AppName, MessageBoxButton.OKCancel) != MessageBoxResult.OK) return;
        var start = new ProcessStartInfo(Assembly.GetExecutingAssembly().Location, (remove ? "--remove-power-button" : "--add-power-button") + " \"" + id + "\"") { Verb = "runas" };
        lock (actions) { Cancel(); power.Closed = true; }
        ThreadPool.QueueUserWorkItem(delegate
        {
            try { for (int i = 0; power.Ready && i < 30; i++) Thread.Sleep(100);
                if (power.Ready) { Say("receiver channel is busy"); return; }
                using (var p = Process.Start(start)) { p.WaitForExit(); if (p.ExitCode != 0) Say("check driver setup"); }
            }
            catch (System.ComponentModel.Win32Exception e) { Say(e.NativeErrorCode == 1223 ? "setup cancelled" : "could not start setup"); }
            finally { power.Closed = false; }
        });
    }

    void SetView(int next)
    {
        if (next == View) return;
        View = next;
        Draw();
        SaveSettings();
    }

    // The part of the current screen that the taskbar leaves free.
    Rect WorkArea()
    {
        var info = new MonitorInfo { Size = Marshal.SizeOf(typeof(MonitorInfo)) };
        var source = PresentationSource.FromVisual(this);
        if (handle == IntPtr.Zero || source == null || !GetMonitorInfo(MonitorFromWindow(handle, 2), ref info)) return SystemParameters.WorkArea;
        var m = source.CompositionTarget.TransformFromDevice;
        return new Rect(m.Transform(new Point(info.WorkL, info.WorkT)), m.Transform(new Point(info.WorkR, info.WorkB)));
    }

    void ToggleStartup()
    {
        try
        {
            if (File.Exists(StartupLink)) { File.Delete(StartupLink); return; }
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link = shell.CreateShortcut(StartupLink);
            link.TargetPath = Assembly.GetExecutingAssembly().Location;
            link.WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory;
            link.Save();
        }
        catch (Exception e) { MessageBox.Show(this, "Could not change the startup setting.\n" + e.Message, AppName); }
    }

    // Bottom left at first, since LLM Meter starts at the bottom right.
    void Place()
    {
        if (double.IsNaN(anchorX))
        {
            var area = SystemParameters.WorkArea;
            anchorX = area.Left + 16; anchorY = area.Bottom - 16;
            anchorRight = false; anchorBottom = true;
        }
        KeepOnScreen();
    }

    // Uses the corner nearest to the edges of the screen, so a widget in a corner grows away from it.
    void SetAnchor()
    {
        var area = WorkArea();
        anchorRight = Left + ActualWidth / 2 > area.Left + area.Width / 2;
        anchorBottom = Top + ActualHeight / 2 > area.Top + area.Height / 2;
        anchorX = anchorRight ? Left + ActualWidth : Left;
        anchorY = anchorBottom ? Top + ActualHeight : Top;
    }

    void OnDisplayChanged(object sender, EventArgs e) { Dispatcher.BeginInvoke(new Action(KeepOnScreen)); }

    void KeepOnScreen()
    {
        double x = SystemParameters.VirtualScreenLeft, y = SystemParameters.VirtualScreenTop;
        double left = anchorRight ? anchorX - ActualWidth : anchorX, top = anchorBottom ? anchorY - ActualHeight : anchorY;
        Left = Math.Max(x, Math.Min(left, x + SystemParameters.VirtualScreenWidth - ActualWidth));
        Top = Math.Max(y, Math.Min(top, y + SystemParameters.VirtualScreenHeight - ActualHeight));
    }

    void LoadSettings()
    {
        Dictionary<string, object> s = null;
        try
        {
            string json = File.Exists(SettingsFile) ? File.ReadAllText(SettingsFile) : "";
            var read = string.IsNullOrWhiteSpace(json) ? null : new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
            // Edited by hand, so "allowedapps" counts too. The same name twice cannot be read.
            if (read != null) s = new Dictionary<string, object>(read, StringComparer.OrdinalIgnoreCase);
        }
        catch (Exception) { Block(); }
        if (s == null) return; // first start, or an unreadable file: use the defaults
        try
        {
            // Something can be missing in a file of another version.
            Func<string, object, object> get = delegate(string name, object otherwise) { object value; return s.TryGetValue(name, out value) && value != null ? value : otherwise; };
            object list;
            if (s.TryGetValue("allowedApps", out list))
            {
                var apps = list as System.Collections.IList;
                if (apps == null || apps.Cast<object>().Any(x => !(x is string) || string.IsNullOrWhiteSpace((string)x))) Block();
                else allowedApps = apps.Cast<string>().Select(ProcessName).ToArray();
            }
            confirmPower = (bool)get("confirmPower", confirmPower);
            useBluetooth = (bool)get("bluetooth", useBluetooth);
            var keys = ((System.Collections.IEnumerable)get("keys", Defaults)).Cast<string>().ToArray();
            for (int i = 0; i < Math.Min(keys.Length, shortcuts.Length); i++) shortcuts[i] = Shortcut.Parse(keys[i]) ?? shortcuts[i];
            paused = (bool)get("paused", paused);
            stopAfterEnter = (bool)get("stop", stopAfterEnter);
            tintLevel = Math.Max(0, Math.Min(2, Convert.ToInt32(get("tint", tintLevel))));
            View = Math.Max(Line, Math.Min(Panel, Convert.ToInt32(get("view", View))));
            anchorRight = (bool)s["right"];
            anchorBottom = (bool)s["bottom"];
            anchorY = Convert.ToDouble(s["top"]);
            anchorX = Convert.ToDouble(s["left"]);
            if (double.IsInfinity(anchorX) || double.IsInfinity(anchorY) || double.IsNaN(anchorY)) anchorX = double.NaN;
        }
        catch (Exception) { /* a value is missing or of another type: use the defaults from there on */ }
    }

    static string ProcessName(string app)
    {
        app = app.Trim();
        return app.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? app.Substring(0, app.Length - 4) : app;
    }

    // There may be an allowlist in the file, so do not send as if there were none.
    void Block() { SettingsBroken = true; allowedApps = new[] { "<unreadable>" }; }

    void SaveSettings()
    {
        if (SettingsBroken) return; // do not overwrite what the user has to repair
        // Wait for layout, so a size change has settled before its position is stored.
        Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(delegate
        {
            try
            {
                Directory.CreateDirectory(DataDir);
                string json = new JavaScriptSerializer().Serialize(new
                {
                    keys = shortcuts.Select(x => x.ToString()).ToArray(), allowedApps = allowedApps, confirmPower = confirmPower, bluetooth = useBluetooth, paused = paused, stop = stopAfterEnter, view = View, tint = tintLevel,
                    left = anchorX, top = anchorY, right = anchorRight, bottom = anchorBottom,
                });
                string temporary = SettingsFile + "." + Guid.NewGuid().ToString("N") + ".tmp";
                try
                {
                    File.WriteAllText(temporary, json);
                    if (File.Exists(SettingsFile)) File.Replace(temporary, SettingsFile, null);
                    else File.Move(temporary, SettingsFile);
                }
                finally { if (File.Exists(temporary)) File.Delete(temporary); }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }));
    }

    [StructLayout(LayoutKind.Sequential)] struct MonitorInfo { public int Size, L, T, R, B, WorkL, WorkT, WorkR, WorkB, Flags; }
    [DllImport("user32.dll")] static extern IntPtr MonitorFromWindow(IntPtr h, int flags);
    [DllImport("user32.dll")] static extern bool GetMonitorInfo(IntPtr monitor, ref MonitorInfo info);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32.dll")] static extern int GetWindowLong(IntPtr h, int index);
    [DllImport("user32.dll")] static extern int SetWindowLong(IntPtr h, int index, int value);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hgt, int flags);
}
