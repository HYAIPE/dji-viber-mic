# DJI Viber Mic for Windows

Use a first-generation DJI Mic Mini and its USB receiver to dictate into a focused text field and trigger its submit shortcut. The compact, always-on-top widget is a native C# Windows application. V1 is receiver-based. Direct Bluetooth is experimental research.

![DJI Mic Mini and the floating widget](docs/widget.png)

## Install

You need Windows 11, a first-generation DJI Mic Mini receiver (`2CA3:4011`) and a paired transmitter. Everything else comes with Windows.

1. Choose **Code → Download ZIP** at the top of this page and unpack it into a new folder that only you use. Or clone the repository.
2. Run `widget.bat`. It builds the widget from the source in that folder with the compiler that comes with Windows, then starts it. Windows may ask first, because the file came from the internet.
3. Choose **Wireless Mic Rx** as the input in the Windows sound settings.
4. For the power button, right-click the widget and choose **Power button presses Enter**. It needs administrator permission once. The rest works without it.
5. Try it in a blank Notepad document first.

There is no finished release yet. This is an alpha: the logic is tested without hardware, while [tests with real microphones](docs/HARDWARE-COMPATIBILITY.md) are still open.

## Use

| Gesture | Default action |
| --- | --- |
| Tap the link/mic button and talk | Start dictation with Win+H. Another tap stops it, but you can leave that to the power button. |
| Tap power | Stop dictation, wait for the last words and press Enter in the text box you dictated into. Works once per dictation, until two minutes after it ends. |
| Tap mic while the widget shows **sending** | Cancel the pending shortcut. Manual Enter, pausing and detected focus or connection changes also invalidate the action. |
| Click the widget's Enter row | Request the configured shortcut directly for the focused target. |

**Power button presses Enter** sets up the receiver's status channel. Only the unbound `MI_06` interface is eligible for automatic setup. The dialog shows the device instance and asks for administrator permission. Standard audio and the mic button use separate interfaces. The same menu recovers a recorded installation. Earlier installations without a recovery record need manual review. See the [driver and recovery guide](docs/TROUBLESHOOTING.md).

Power sends without asking. The widget only sees that noise cancelling changed, so an accidental tap or another program that changes it can also send, for up to two minutes after a dictation and only while the same text box has the focus. To be asked first, turn on **Confirm power with mic button** in the menu. Power then shows **mic button to confirm**, and a tap of the mic button within four seconds sends. If you miss that, tap power again.

Power taps that the widget uses are followed by switching noise cancelling back. Unarmed power taps retain their normal noise-cancellation effect. Pause before using DJI configuration software. Mixed transmitter states cannot be restored with the broadcast command. The utility checks transfer completion and subsequent status when attempting restoration.

**Change keys** sets either shortcut. **Mic off after Enter** uses the observed Windows voice-typing session. The widget can display another application's microphone use, but cannot determine whether its transcription finished. A shortcut accepted by Windows can insert a newline, submit, or be ignored depending on the app. Chromium, Electron and terminal panes may share a native focus handle. Check the text before you tap power. Windows drops keys meant for a program that runs as administrator, so the widget says so instead of sending. An optional process allowlist is described in [troubleshooting](docs/TROUBLESHOOTING.md).

Drag the widget to move it. Double-click an empty area to switch compact and expanded views. The menu controls glass opacity, pause and optional startup. Green indicates ready, blue indicates activity, yellow calls for attention and red indicates an error.

## Privacy

The widget reads USB reports, microphone endpoint/session metadata and peak levels locally. Like any program that reacts to keys, its keyboard hook is called for every key press. It acts on the volume keys and Enter, and on the keys you press while choosing a shortcut. It neither stores nor passes on any of them. User-selected shortcut mappings and display preferences are stored in `data/widget.json`. Source review identified no audio recording, prompt collection, keystroke history, clipboard reads or application network client. Windows voice typing uses Microsoft's online speech recognition and requires internet access. [Microsoft voice typing](https://support.microsoft.com/en-us/accessibility/windows/use-voice-typing-to-talk-instead-of-type-on-your-pc)

## Update and uninstall

Close the running widget. Pull the new revision, or unpack it into a new folder and copy `data` over to keep your settings. Then run `widget.bat`. Recreate the optional **Start with Windows** shortcut if you moved folders. To uninstall, turn off startup, review driver recovery while the same receiver is connected, close the widget and remove its folder.

## Development and credits

Run `powershell -NoProfile -ExecutionPolicy Bypass -File src/build.ps1 -Test` for the hardware-free suite. See [testing](docs/TESTING.md), [hardware compatibility](docs/HARDWARE-COMPATIBILITY.md), [changes](CHANGELOG.md), [release review](docs/RELEASE.md) and the [V2 roadmap](ROADMAP.md).

Forked from [Misakago's macOS utility](https://github.com/Misakago/dji-vibe-mic). The receiver protocol reference is [dji-mic-mo](https://github.com/usokawa/dji-mic-mo). The widget design draws on [LLM Meter](https://github.com/HYAIPE/llm-meter). [MIT license](LICENSE) and [third-party notices](THIRD-PARTY-NOTICES.md).

Independent project, with no affiliation with or endorsement by DJI, Microsoft, OpenAI or Anthropic.
