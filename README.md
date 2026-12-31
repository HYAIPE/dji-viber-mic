# DJI Viber Mic for Windows

Dictate and send with the two buttons on a DJI Mic Mini, without touching the keyboard.

1. **Tap the mic button and talk.** Windows types your words where the cursor is.
2. **Tap the power button.** The widget turns the mic off, waits for your last words and presses Enter.

![DJI Mic Mini and the floating widget](docs/widget.png)

A small native C# widget for Windows 11 that stays on top. It works with the USB receiver of the first-generation Mic Mini, and also without it over Bluetooth, which is new and experimental. The icon next to **dji mic** shows which of the two it uses.

## Install

You need Windows 11 and a first-generation DJI Mic Mini, with its receiver (`2CA3:4011`) or connected over [Bluetooth](#bluetooth). With the receiver, everything else comes with Windows.

1. Choose **Code → Download ZIP** at the top of this page and unpack it into a new folder that only you use. Or clone the repository.
2. Run `widget.bat`. It builds the widget from the source in that folder with the compiler that comes with Windows, then starts it. Windows may ask first, because the file came from the internet.
3. Choose **Wireless Mic Rx** as the input in the Windows sound settings. For Bluetooth, see [below](#bluetooth).
4. To send with the power button, right-click the widget and choose **Power button presses Enter**. It needs administrator permission once. The rest works without it.
5. Try it in a blank Notepad document first: tap mic, talk, tap power.

There is no finished release yet. This is an alpha: the logic is tested without hardware, while [tests with real microphones](docs/HARDWARE-COMPATIBILITY.md) are still open.

## Use

| You do | What happens |
| --- | --- |
| Tap the mic button and talk | Voice typing starts (Win+H). |
| Tap the power button | Voice typing stops, then Enter is pressed. The widget shows **sending…** for a moment. |
| Tap the mic button again instead | Voice typing stops and nothing is sent. Power still sends it for the next two minutes. |
| Tap the mic button during **sending…** | Nothing is sent. |
| Click the widget's **enter** row | Enter is pressed without the power button. |

If you switch to another window before you tap power, nothing is sent, and the widget says why.

**Power sends without asking.** An accidental tap within two minutes of a dictation sends too, as long as the same text box is in front. So can another program that changes noise cancelling, since that is how the widget notices the button. To be asked first, right-click the widget and turn on **Confirm power with mic button**. Power then shows **mic button to confirm**, and a mic tap within four seconds sends. If you miss that, tap power again.

### Bluetooth

1. Install [VB-CABLE](https://vb-audio.com/Cable/), a free virtual audio cable by VB-Audio. It is a separate program with its own driver and terms.
2. Pair the mic in the Windows Bluetooth settings.
3. In the Windows sound settings, choose **CABLE Output** as the input. Keep your speakers or headphones as the output.

The widget connects by itself and shows the Bluetooth sign. Mic and power work as above, and power needs no driver here.

Why the cable: while Windows records from the mic as a Bluetooth headset, its buttons go silent. So the widget takes your voice from the same channel as the buttons and plays it into the cable, where Windows can hear it. It only does that while something listens. Two things to know:

- Each power tap leaves noise cancelling switched, on or off. The widget sends nothing to the mic over Bluetooth, so it cannot switch it back.
- If the widget shows **used as a headset**, a program is recording from the mic directly. Choose **CABLE Output** there too.

To leave the mic's Bluetooth alone, turn off **Use Bluetooth** in the menu.

### Settings and limits

**Power button presses Enter** sets up the receiver's status channel. Only the unbound `MI_06` interface is eligible for automatic setup. The dialog shows the device instance and asks for administrator permission. Standard audio and the mic button use separate interfaces. The same menu recovers a recorded installation. Earlier installations without a recovery record need manual review. See the [driver and recovery guide](docs/TROUBLESHOOTING.md).

Power taps that the widget uses are followed by switching noise cancelling back. Unarmed power taps retain their normal noise-cancellation effect. Pause before using DJI configuration software. Mixed transmitter states cannot be restored with the broadcast command. The utility checks transfer completion and subsequent status when attempting restoration.

**Change keys** sets either shortcut. **Mic off after Enter** uses the observed Windows voice-typing session. The widget can display another application's microphone use, but cannot determine whether its transcription finished. A shortcut accepted by Windows can insert a newline, submit, or be ignored depending on the app. Chromium, Electron and terminal panes may share a native focus handle. Check the text before you tap power. Windows drops keys meant for a program that runs as administrator, so the widget says so instead of sending. An optional process allowlist is described in [troubleshooting](docs/TROUBLESHOOTING.md).

Drag the widget to move it. Double-click an empty area to switch compact and expanded views. The menu controls glass opacity, pause and optional startup. Green indicates ready, blue indicates activity, yellow calls for attention and red indicates an error.

## Privacy

The widget reads USB reports, microphone endpoint/session metadata and peak levels locally. Over Bluetooth it also receives the voice. It decodes it only while a program listens to the cable, or in the three seconds after a tap, and passes it on to the cable. It is never stored. Like any program that reacts to keys, its keyboard hook is called for every key press. It acts on the volume keys and Enter, and on the keys you press while choosing a shortcut. It neither stores nor passes on any of them. User-selected shortcut mappings and display preferences are stored in `data/widget.json`. Source review identified no audio recording, prompt collection, keystroke history, clipboard reads or application network client. Windows voice typing uses Microsoft's online speech recognition and requires internet access. [Microsoft voice typing](https://support.microsoft.com/en-us/accessibility/windows/use-voice-typing-to-talk-instead-of-type-on-your-pc)

## Update and uninstall

Close the running widget. Pull the new revision, or unpack it into a new folder and copy `data` over to keep your settings. Then run `widget.bat`. Recreate the optional **Start with Windows** shortcut if you moved folders. To uninstall, turn off startup, review driver recovery while the same receiver is connected, close the widget and remove its folder.

## Development and credits

Run `powershell -NoProfile -ExecutionPolicy Bypass -File src/build.ps1 -Test` for the hardware-free suite. See [testing](docs/TESTING.md), [hardware compatibility](docs/HARDWARE-COMPATIBILITY.md), [changes](CHANGELOG.md), [release review](docs/RELEASE.md) and the [V2 roadmap](ROADMAP.md).

Forked from [Misakago's macOS utility](https://github.com/Misakago/dji-vibe-mic). The receiver protocol reference is [dji-mic-mo](https://github.com/usokawa/dji-mic-mo). The voice decoder is a C# version of Google's [liblc3](https://github.com/google/liblc3). The widget design draws on [LLM Meter](https://github.com/HYAIPE/llm-meter). [MIT license](LICENSE) and [third-party notices](THIRD-PARTY-NOTICES.md).

Independent project, with no affiliation with or endorsement by DJI, Microsoft, OpenAI or Anthropic.
