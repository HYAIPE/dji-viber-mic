# dji-viber-mic

<img align="right" width="10%" src="docs/icon.png" alt="Black transmitter with a brushed silver DJI plate and a blue status light">

**Two buttons. One widget. Any text box.**

Use the buttons on a first-generation DJI Mic Mini to dictate and send on Windows, in Claude Code, Codex or another text field. The mic captures your voice, Windows' own voice typing transcribes it, and the active app gets the text. This always-on-top widget connects them.

**Independent open-source project.** No affiliation with or endorsement by DJI or Microsoft.

![Press the mic button and talk, then tap the power button to send](docs/widget.png)

[Install](#install) · [Set up](#setup) · [Update or uninstall](#update)

| Button | Shortcut | Action |
| --- | --- | --- |
| Mic button | Win+H | Start dictation. Press again to stop without sending. |
| Power button | Enter ↩ | Turn the mic off, wait for the last words, then send, insert a line break or confirm, depending on the active app. |
| No button | Say “press enter” | Windows sends, and the widget turns the mic off. Pause for a second first. |

The mic button is the one with the link symbol, which DJI uses for pairing. The power button needs a [one-time setup](#power). Everything else works without it.

**Tested with one first-generation USB receiver (`2CA3:4011`) and two transmitters, on Windows 11, in VS Code.** Other receivers are not recognized yet. Try it in a blank document first.

<a id="install"></a>
## Install

Use a PC running Windows 11, a first-generation DJI Mic Mini and its USB receiver. Windows' voice typing also needs an internet connection. There is nothing else to download.

```sh
git clone https://github.com/HYAIPE/dji-viber-mic.git
```

Or choose **Code → Download ZIP** and unpack it. Put the folder where it can stay, then run `widget.bat`.

The first start builds `DJI Vibe Mic.exe` from source with the C# compiler included in Windows. Because it is built on your own computer, **nobody has signed it**. If you downloaded a ZIP, Windows may ask whether you trust `widget.bat`. It is short, so have a look inside first.

The widget starts at the bottom left of the screen. Right-click it and choose **Start with Windows** to have it there every day.

<a id="setup"></a>
## First use

1. Plug in the USB receiver and turn on the transmitter. The widget shows **ready**. If it says that Windows uses another microphone, click that line and choose **Wireless Mic Rx** as the input.
2. Click into a text field and press the mic button once. The widget shows **listening** and how loud you are. Speak, then press again to stop. Your text stays where it is, so you can read it over first.
3. Set up the [power button](#power), then tap it to send. You can tap it while you are still talking, or after you have stopped.
4. Change either shortcut under **Change keys**, for example to Ctrl+Enter for sending. Esc cancels, Backspace brings back the original. You can choose the shortcut of another dictation app too, but the widget only recognizes Windows' own: with others, it does not wait for the last words or turn the mic off.

Changed your mind? Press the mic button while the widget shows **sending**, and nothing is sent. Pressing Enter by hand or clicking **enter** on the widget works too. After any Enter, the mic turns off. To keep talking instead, turn off **Mic off after Enter** in the menu. Shift+Enter never turns the mic off.

“Press enter” is a command of Windows' voice typing. It only counts when you say it on its own. Said in one go with the rest of your sentence, it is typed as text.

<a id="power"></a>
### Set up the power button

Right-click the widget, choose **Power button presses Enter**, click **OK**, then **Yes** when Windows asks for permission. You do this once on each computer. Choose the same entry again to undo it.

- The receiver does not report the power button as a key. It only shows in the receiver's status channel, for which Windows has no driver. The setup assigns WinUSB to that channel, a general driver made by Microsoft that comes with Windows. The sound and the mic button keep their own drivers.
- A tap normally switches noise cancelling on or off. The widget notices that and switches it back in about 0.1 seconds. To switch it on purpose, pause the widget and tap the button.
- Tap the button, do not hold it. Holding it turns the transmitter off.

### The widget

Click a line to do it with the mouse. The cursor stays in your text field. Drag the widget to move it, and double-click an empty spot to switch between the panel and one line. Right-click for everything else, such as pausing it or making the glass darker.

<table><tr>
<td width="33%" valign="top"><img src="docs/before-setup.png" width="320" alt="Without the power button, the widget suggests saying press enter"></td>
<td width="33%" valign="top"><img src="docs/other-mic.png" width="320" alt="A yellow line says that Windows uses another microphone"></td>
<td width="33%" valign="top"><img src="docs/no-receiver.png" width="320" alt="A red status says that the receiver was not found"></td>
</tr></table>

Green is ready, blue is busy, yellow is paused or not sent, and red needs you. These pictures are drawn by the widget's own code with sample data: before the power button is set up, with another microphone selected, and without the receiver.

## Audio and privacy

- The widget does not listen to the microphone. It asks Windows which program does, and how loud it is. The mic is only on during voice typing, unless another program uses it.
- **Windows' voice typing sends your speech to Microsoft** to turn it into text, just as when you press Win+H yourself. The widget itself never goes online.
- To Windows, the mic button is a volume key. The widget reads it directly from the receiver and holds back the volume change. The volume keys on your keyboard still work.
- For this, the widget sees key presses. It acts on the volume keys, on Enter during voice typing, and on the keys you press while choosing a shortcut. It ignores all others and records none.
- The widget does not save or upload audio, and it does not read text fields or the clipboard. Its settings are in `data/widget.json`.

If you go to another window while the widget shows **sending**, it does not press Enter. It cannot see the text, so it waits until you have been quiet for a second, turns the mic off, and gives the last words another second to arrive. Do not press the mic button twice in a row, because DJI may use that for pairing. The widget counts it as one press.

<a id="update"></a>
## Update or uninstall

Close the widget with **right-click → Close widget**, get the new version and run `widget.bat` again. Keep the `data` folder to keep your settings.

```sh
git pull
```

To uninstall, first choose **Power button presses Enter** again if you have set it up, and turn off **Start with Windows**. Then close the widget and delete the folder.

<a id="repair"></a>
## Repair

| Status in the widget | What to do |
| --- | --- |
| ready | Click into a text field, then press the mic button. |
| receiver not found | Plug in the USB receiver. Only the first-generation one is recognized. |
| Windows uses … | Click that line and choose **Wireless Mic Rx** as the input. |
| no sound, is the mic on? | Turn on the transmitter and check that it is linked to the receiver. |
| used by … | Another program is using the microphone. Close it if dictation does not start. |
| sending… takes long | It waits for a pause, for at most 2.5 seconds when it is noisy. |
| not sent: window changed | You went to another window or field before the text was complete. Go back and tap the power button again. |
| not sent: click in a text box first | The widget itself was active. Click where the text should go. |
| not sent: a key is held | Let go of Ctrl, Alt, Shift or the Windows key and try again. |
| mic still on | Voice typing could not be turned off after Enter. Press the mic button. |

The power button does nothing? Check that the **enter** line says **power button**. The button must be set to switch noise cancelling, as it was on the transmitters tested. Only one program can read the receiver's status at a time.

The buttons do nothing in one program? Windows does not let the widget press keys in programs that run as administrator.

If you change noise cancelling in DJI's app while the widget is running, it looks like a tap on the power button. Pause the widget first.

## Build from source

`widget.bat` builds the widget whenever the source has changed. Close the widget before you rebuild it. To run the tests, use the following command from the repository root.

```sh
powershell -ExecutionPolicy Bypass -File src/build.ps1 -Test
```

The tests need neither a microphone nor a receiver. Building needs no SDK and no packages.

| File | Contents |
| --- | --- |
| `src/Receiver.cs` | The mic button, and telling it apart from real volume keys |
| `src/Power.cs` | The power button, and putting noise cancelling back |
| `src/Driver.cs` | Setting up and removing the driver for the power button |
| `src/Mic.cs` | Which microphone is used, by which program, and how loud it is |
| `src/Keys.cs` | Shortcuts, sending them, and the keyboard hook |
| `src/Send.cs`, `src/Stop.cs` | When to press Enter, and when to turn the mic off after it |
| `src/Widget.cs` | The window, the menu and the settings |

## License and credits

[MIT licensed](LICENSE). The DJI plate on the icon and the picture identifies the supported hardware. The MIT license does not cover third-party trademarks. All marks belong to their respective owners.

- Forked from [Misakago/dji-vibe-mic](https://github.com/Misakago/dji-vibe-mic), where the idea, the icon and the picture of the transmitter come from.
- The format of the receiver's status was worked out by [dji-mic-mo](https://github.com/usokawa/dji-mic-mo).
- The look of the widget comes from [LLM Meter](https://github.com/HYAIPE/llm-meter).
