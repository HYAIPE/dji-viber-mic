<div align="center">

# DJI VIBE MIC

### **ONE BUTTON TO TALK, ONE BUTTON TO SEND**

**Voice typing on Windows with a DJI Mic Mini, without reaching for the keyboard.**

<br />

![Windows 11](https://img.shields.io/badge/WINDOWS-11-111111?style=for-the-badge)
![No downloads](https://img.shields.io/badge/EXTRA_DOWNLOADS-NONE-111111?style=for-the-badge)
![No tracking](https://img.shields.io/badge/TRACKING-NONE-111111?style=for-the-badge)
![MIT license](https://img.shields.io/badge/LICENSE-MIT-111111?style=for-the-badge)

<br />

I got tired of pressing `Win+H` every time. Now the mic does it.

<br />

![Press the mic button and talk, then tap the power button to send](docs/widget.png)

<sub>The widget as a panel and as one line, shown with sample data</sub>

<br />

[**Start**](#-start) &nbsp;·&nbsp; [**Use it**](#-use-it) &nbsp;·&nbsp; [**Power button**](#-power-button) &nbsp;·&nbsp; [**Widget**](#-widget) &nbsp;·&nbsp; [**How it works**](#-how-it-works) &nbsp;·&nbsp; [**Privacy**](#-privacy) &nbsp;·&nbsp; [**Developers**](#-for-developers)

</div>

---

## ✨ WHAT YOU GET

| Feature | What it does |
|---|---|
| 🎤 **One press to talk** | The mic button starts Windows' own voice typing in the text box you are in |
| 🔇 **One press to stop** | The same button turns it off again. Nothing is sent, so you can read it over first |
| 📨 **One tap to send** | The power button waits for your last words, presses `Enter` and turns the mic off. Optional, [set it up once](#-power-button) |
| 💬 **Or say "press enter"** | Works without any setup, and the mic turns itself off too |
| 📌 **Always on top** | A small see-through widget shows whether the mic is listening and how loud you are |
| 🔊 **Volume stays put** | To Windows, the button is a volume key. The widget blocks that, and your keyboard's volume keys still work |
| 🪶 **Nothing to download** | It is built with what Windows already has. Only the power button needs administrator permission, once |

---

## 🚀 START

You need **Windows 11**, a **DJI Mic Mini** with its **USB receiver**, and an internet connection, which Windows needs for voice typing.

| Step | Do this |
|:---:|---|
| **1** | Plug in the receiver and turn on the mic |
| **2** | Download or clone this repository to a folder where it can stay |
| **3** | Run **`widget.bat`** |
| **4** | Click into a text box, press the mic button once and talk |
| **5** | Optional: [set up the power button](#-power-button), so that it sends your text |

The **mic button** is the one with the link symbol, which DJI uses for pairing.

The first start builds the widget from source with the C# compiler included in Windows. If you downloaded a ZIP, Windows may
ask whether you trust the `.bat` file. It is short, so have a look inside first.

If the widget says that Windows uses another microphone, click that line and choose **Wireless Mic Rx** as the input.

---

## 🎤 USE IT

| To do this | Do this |
|---|---|
| **Talk** | Press the mic button |
| **Stop without sending** | Press it again |
| **Send** | Tap the power button, even while you are still talking |
| **Send by voice** | **Pause for a second,** then say **"press enter"** |
| **Change your mind** | Press the mic button while the widget says **sending**. Your text stays |
| **Send by hand** | Press `Enter`, or click **enter** on the widget |

However you send, the mic turns off right after it.

**"Press enter" needs the pause.** Windows only takes "press enter" as a command when you say it on its own. Said in one go with the rest of
your sentence, it is typed as text.

---

## 📨 POWER BUTTON

Right-click the widget, choose **Power button presses Enter** and click **Yes** when Windows asks for permission. You do this once
on each computer. Everything else works without it.

| Question | Answer |
|---|---|
| **Why is this needed?** | The receiver does not report the power button as a key. It only shows in the receiver's status channel, and Windows has no driver for that |
| **What does it change?** | It assigns WinUSB to that channel, a general driver made by Microsoft that comes with Windows. The sound and the mic button have their own drivers, which stay as they are |
| **Why "unknown publisher"?** | The widget is built on your own computer, so nobody has signed it. The setup is in `src/Driver.cs` |
| **How do I undo it?** | Choose the same menu entry again |
| **What about noise cancelling?** | A tap normally switches it on or off. The widget puts it back right away, in about 0.1 seconds. To switch it on purpose, pause the widget and tap the button |

**Tap it, do not hold it.** Holding the power button turns the mic off.

---

## 📌 WIDGET

| Action | Result |
|---|---|
| **Click the title** or **voice typing** | Starts or stops voice typing. The cursor stays in your text box |
| **Click enter** | Presses `Enter` |
| **Double-click an empty spot** | Switches between the panel and one line |
| **Drag** | Moves it anywhere |
| **Right-click** | Pause, power button, "Mic off after Enter" on or off, change keys, view, glass tint, sound settings, "Start with Windows" and close |

Does your app send with `Ctrl+Enter`? Choose it under **Change keys**. The power button and a click on **enter**
will use it. Saying "press enter" always presses the plain `Enter` key.

### What the colors mean

| | Status | Meaning |
|:---:|---|---|
| <img src="docs/icons/done.svg" width="16" height="16" alt=""> | **Ready** | Voice typing is off |
| <img src="docs/icons/working.svg" width="16" height="16" alt=""> | **Listening** or **sending** | Voice typing is on, or the widget waits for your last words. **Used by** means that another program is using the mic |
| <img src="docs/icons/off.svg" width="16" height="16" alt=""> | **Paused** or **not sent** | You paused the widget, or it could not press the keys |
| <img src="docs/icons/needs-you.svg" width="16" height="16" alt=""> | **Needs you** | The receiver is missing, or there is no sound at all |

### When it says something else

| Message | What to do |
|---|---|
| **receiver not found** | Plug in the USB receiver. Only the first Mic Mini receiver is recognized so far |
| **no sound, is the mic on?** | Turn on the mic, or check that it is linked to the receiver |
| **Windows uses ...** | Click it and choose **Wireless Mic Rx** as the input |
| **not sent: click in a text box first** | The widget itself was active. Click where the text should go |
| **not sent: a key is held** | Let go of `Ctrl`, `Alt`, `Shift` or `Win` and try again |
| **not sent: window changed** | You went to another window or text box before the text was complete. Go back and tap the button again |
| **mic still on** | Voice typing could not be turned off after `Enter`. Press the button |

---

## 🧠 HOW IT WORKS

1. **The mic button.** The receiver reports it to Windows as a volume key. The widget reads it directly from the
   receiver, holds back the volume change and presses `Win+H` for you.
2. **The typing.** `Win+H` is Windows' voice typing. It uses your default microphone and types wherever your cursor is.
3. **The power button.** A tap switches noise cancelling, and the receiver's status shows that. The widget notices the change,
   switches noise cancelling back, turns voice typing off, waits a second for the last words and presses `Enter`. It does not
   press it if you went to another window in the meantime.
4. **"Press enter".** This is a command of Windows' voice typing. Windows presses the key, but then keeps listening.
5. **Turning the mic off.** So the widget watches for `Enter` while voice typing is on, and presses `Win+H` once more. This takes
   about half a second. `Shift+Enter`, which starts a new line, leaves the mic on.

---

## 🔒 PRIVACY

The widget has no tracking, saves no sound or text, and never goes online itself. **Windows' voice typing does:** it sends your
speech to Microsoft to turn it into text, just as when you press `Win+H` yourself.

- **Microphone.** The widget does not listen to it. It only asks Windows which program does, and how loud it is.
- **Keyboard.** To block the volume key, the widget sees key presses. It acts on the volume keys, on `Enter` while voice typing
  is on, and on the keys you press while choosing new ones. It ignores all others.
- **Files.** `data/widget.json` holds your settings, nothing else.

---

## 💡 GOOD TO KNOW

- **Do not double-press the mic button.** DJI may use a double press for pairing. The widget counts it as one press.
- **The power button counts noise cancelling.** If you switch that in DJI's app while the widget runs, it looks like a tap. The
  button also has to be set to switch noise cancelling, as it was on the mics tested here.
- **"Press enter" is the English command.** If you dictate in another language, Windows may expect it in that language.
- **Want to keep talking after sending?** Turn off **Mic off after Enter** in the menu.
- **Voice typing stops by itself** after some silence. Press the button to go on.
- **Programs that run as administrator** do not accept keys from the widget.
- **While the widget is paused or closed,** the mic button changes the volume again, and the power button switches noise
  cancelling.
- **Tested with** the first DJI Mic Mini receiver (USB ID `2CA3:4011`) and two transmitters, on one computer, in VS Code.
- **To update,** close the widget, get the new version and run `widget.bat` again. Keep your `data` folder.

---

## 🔧 FOR DEVELOPERS

![C# and WPF](https://img.shields.io/badge/C%23_%2B_WPF-111111?style=flat-square&logo=dotnet)
![.NET Framework 4.8](https://img.shields.io/badge/.NET_Framework_4.8-111111?style=flat-square&logo=dotnet)
![PowerShell](https://img.shields.io/badge/PowerShell-111111?style=flat-square)

| Path | Contents |
|---|---|
| `src/Receiver.cs` | Reads the button and tells it apart from real volume keys |
| `src/Keys.cs` | Shortcuts, sending them, and the keyboard hook |
| `src/Mic.cs` | Which microphone is used, by which program, and how loud it is |
| `src/Power.cs` | Notices the power button in the receiver's status, and puts noise cancelling back |
| `src/Driver.cs` | Sets up and removes the driver for the power button |
| `src/Send.cs` | Waits for the last words before `Enter` |
| `src/Stop.cs` | Decides when to turn the mic off after `Enter` |
| `src/Widget.cs` | The window, the menu and the settings |
| `src/build.ps1` | Builds the widget, or the tests |
| `test/Tests.cs` | The tests. They need no microphone |

- Run the tests with `powershell -ExecutionPolicy Bypass -File src/build.ps1 -Test`.
- After a change, close the widget and run `widget.bat` to rebuild it.
- To try another receiver, change its USB ID in `src/Receiver.cs`. The power button also needs the one in `src/Driver.cs`, and
  other receivers may use another channel.

---

<div align="center">

## 🤝 CREDITS

Forked from [Misakago/dji-vibe-mic](https://github.com/Misakago/dji-vibe-mic), where the idea and the picture of the mic come from.
<br />
The receiver's status format was worked out by [usokawa/dji-mic-mo](https://github.com/usokawa/dji-mic-mo).
<br />
The look comes from [LLM Meter](https://github.com/HYAIPE/llm-meter).

Released under the [MIT License](LICENSE). Not affiliated with DJI or Microsoft.

### **FORK IT. CHANGE IT. MAKE IT YOURS.**

</div>
