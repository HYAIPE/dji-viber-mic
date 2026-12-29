<div align="center">

# DJI VIBE MIC

### **PRESS THE BUTTON ON YOUR MIC AND TALK**

**Voice typing on Windows with a DJI Mic Mini, without reaching for the keyboard.**

<br />

![Windows 11](https://img.shields.io/badge/WINDOWS-11-111111?style=for-the-badge)
![No driver](https://img.shields.io/badge/DRIVER-NONE-111111?style=for-the-badge)
![No tracking](https://img.shields.io/badge/TRACKING-NONE-111111?style=for-the-badge)
![MIT license](https://img.shields.io/badge/LICENSE-MIT-111111?style=for-the-badge)

<br />

I got tired of pressing `Win+H` every time. Now the mic does it.

<br />

![Press the pairing button and talk, pause, then say "press enter" to send](docs/widget.png)

<sub>The widget as a panel and as one line, shown with sample data</sub>

<br />

[**Start**](#-start) &nbsp;·&nbsp; [**Use it**](#-use-it) &nbsp;·&nbsp; [**Widget**](#-widget) &nbsp;·&nbsp; [**How it works**](#-how-it-works) &nbsp;·&nbsp; [**Privacy**](#-privacy) &nbsp;·&nbsp; [**Developers**](#-for-developers)

</div>

---

## ✨ WHAT YOU GET

| Feature | What it does |
|---|---|
| 🎤 **One press to talk** | The pairing button on the mic starts Windows' own voice typing in the text box you are in |
| 🔇 **One press to stop** | The same button turns it off again. Nothing is sent, so you can read it over first |
| 💬 **Say "press enter"** | Sends your text hands-free, and the mic turns itself off |
| 📌 **Always on top** | A small see-through widget shows whether the mic is listening and how loud you are |
| 🔊 **Volume stays put** | To Windows, the button is a volume key. The widget blocks that, and your keyboard's volume keys still work |
| 🪶 **Nothing to install** | No driver, no administrator rights and no packages |

---

## 🚀 START

You need **Windows 11**, a **DJI Mic Mini** with its **USB receiver**, and an internet connection, which Windows needs for voice typing.

| Step | Do this |
|:---:|---|
| **1** | Plug in the receiver and turn on the mic |
| **2** | Download or clone this repository to a folder where it can stay |
| **3** | Run **`widget.bat`** |
| **4** | Click into a text box, press the pairing button once and talk |

The first start builds the widget from source with the C# compiler included in Windows. If you downloaded a ZIP, Windows may
ask whether you trust the `.bat` file. It is short, so have a look inside first.

If the widget says that Windows uses another microphone, click that line and choose **Wireless Mic Rx** as the input.

---

## 🎤 USE IT

| To do this | Do this |
|---|---|
| **Talk** | Press the pairing button |
| **Stop without sending** | Press it again |
| **Send** | **Pause for a second,** then say **"press enter"** |
| **Send by hand** | Press `Enter`, or click **enter** on the widget |

However you send, the mic turns off right after it.

**The pause matters.** Windows only takes "press enter" as a command when you say it on its own. Said in one go with the rest of
your sentence, it is typed as text.

---

## 📌 WIDGET

| Action | Result |
|---|---|
| **Click the title** or **voice typing** | Starts or stops voice typing. The cursor stays in your text box |
| **Click enter** | Presses `Enter` |
| **Double-click an empty spot** | Switches between the panel and one line |
| **Drag** | Moves it anywhere |
| **Right-click** | Pause, "Mic off after Enter" on or off, change keys, view, glass tint, sound settings, "Start with Windows" and close |

Does your app send with `Ctrl+Enter`? Choose it under **Change keys** and click **enter** to send. Saying "press enter" always
presses the plain `Enter` key.

### What the colors mean

| | Status | Meaning |
|:---:|---|---|
| <img src="docs/icons/done.svg" width="16" height="16" alt=""> | **Ready** | Voice typing is off |
| <img src="docs/icons/working.svg" width="16" height="16" alt=""> | **Listening** | Voice typing is on. **Used by** means that another program is using the mic |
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
| **mic still on** | Voice typing could not be turned off after `Enter`. Press the button |

---

## 🧠 HOW IT WORKS

1. **The button.** The receiver reports the pairing button to Windows as a volume key. The widget reads it directly from the
   receiver, holds back the volume change and presses `Win+H` for you.
2. **The typing.** `Win+H` is Windows' voice typing. It uses your default microphone and types wherever your cursor is.
3. **The sending.** "Press enter" is a command of Windows' voice typing. Windows presses the key, but then keeps listening.
4. **The mic.** So the widget watches for `Enter` while voice typing is on, and presses `Win+H` once more to turn it off. This
   takes about half a second. `Shift+Enter`, which starts a new line, leaves the mic on.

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

- **Do not double-press.** DJI may use a double press for pairing. The widget counts it as one press.
- **The power button does nothing here.** The receiver does not report it to Windows without a special driver.
- **"Press enter" is the English command.** If you dictate in another language, Windows may expect it in that language.
- **Want to keep talking after sending?** Turn off **Mic off after Enter** in the menu.
- **Voice typing stops by itself** after some silence. Press the button to go on.
- **Programs that run as administrator** do not accept keys from the widget.
- **While the widget is paused or closed,** the button changes the volume again.
- **Tested with** the first DJI Mic Mini receiver (USB ID `2CA3:4011`), in VS Code.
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
| `src/Stop.cs` | Decides when to turn the mic off after `Enter` |
| `src/Widget.cs` | The window, the menu and the settings |
| `src/build.ps1` | Builds the widget, or the tests |
| `test/Tests.cs` | The tests. They need no microphone |

- Run the tests with `powershell -ExecutionPolicy Bypass -File src/build.ps1 -Test`.
- After a change, close the widget and run `widget.bat` to rebuild it.
- To try another receiver, change its USB ID in `src/Receiver.cs`.

---

<div align="center">

## 🤝 CREDITS

Forked from [Misakago/dji-vibe-mic](https://github.com/Misakago/dji-vibe-mic), where the idea and the picture of the mic come from.
<br />
The look comes from [LLM Meter](https://github.com/HYAIPE/llm-meter).

Released under the [MIT License](LICENSE). Not affiliated with DJI or Microsoft.

### **FORK IT. CHANGE IT. MAKE IT YOURS.**

</div>
