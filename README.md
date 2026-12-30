# DJI Viber Mic for Windows

Use a first-generation DJI Mic Mini and its USB receiver to dictate into a focused text field and trigger its submit shortcut. The compact, always-on-top widget is a native C# Windows application. V1 is receiver-based. Direct Bluetooth is experimental research.

![DJI Mic Mini and the floating widget](docs/widget.png)

## Install and use

Use Windows 11 with .NET Framework 4.8, a first-generation receiver (`2CA3:4011`), a paired transmitter and a text field in an app running at your privilege level. Download the source ZIP or clone this repository, unpack it into a trusted folder and run `widget.bat`. It uses the Windows framework compiler. A prepared alpha ZIP also includes an unsigned executable. Verify the ZIP against its accompanying SHA-256 checksum. Choose **Wireless Mic Rx** as the Windows input. For a first trial, open a blank Notepad document.

| Gesture | Default action |
| --- | --- |
| Tap the link/mic button | Send Win+H to start or stop dictation. This arms one power action in the same target for up to two minutes. |
| Tap power after dictating | A noise-cancellation change requests confirmation. Tap the **mic button within four seconds** to confirm. |
| Tap mic while the widget shows **sending** | Cancel the pending shortcut. Manual Enter, pausing and detected focus or connection changes also invalidate the action. |
| Click the widget's Enter row | Request the configured shortcut directly for the focused target. |

Right-click **Power button presses Enter** for optional status-channel setup. Only the unbound `MI_06` interface is eligible for automatic setup. The dialog shows the device instance and asks for administrator permission. Standard audio and the mic button use separate interfaces. The same menu recovers a recorded installation. Earlier installations without a recovery record need manual review. See the [driver and recovery guide](docs/TROUBLESHOOTING.md).

The default confirmation is keyboard-free. Turning off **Confirm power with mic button** opts into single-tap sending while armed. An external noise-cancellation change can then request a send. Unarmed power taps retain their normal noise-cancellation effect. Pause before using DJI configuration software. Mixed transmitter states cannot be restored with the broadcast command. The utility checks transfer completion and subsequent status when attempting restoration.

**Change keys** sets either shortcut. **Mic off after Enter** uses the observed Windows voice-typing session. The widget can display another application's microphone use, but cannot determine whether its transcription finished. A shortcut accepted by Windows can insert a newline, submit, or be ignored depending on the app. Chromium, Electron and terminal panes may share a native focus handle. Recheck the text before confirming. An optional process allowlist is described in [troubleshooting](docs/TROUBLESHOOTING.md).

Drag the widget to move it. Double-click an empty area to switch compact and expanded views. The menu controls glass opacity, pause and optional startup. Green indicates ready, blue indicates activity, yellow calls for attention and red indicates an error.

## Privacy

The widget reads USB reports, microphone endpoint/session metadata and peak levels locally. Its keyboard hook observes volume and Enter and supports the shortcut recorder. User-selected shortcut mappings and display preferences are stored in `data/widget.json`. Source review identified no audio recording, prompt collection, keystroke history, clipboard reads or application network client. Windows voice typing uses Microsoft's online speech recognition and requires internet access. [Microsoft voice typing](https://support.microsoft.com/en-us/accessibility/windows/use-voice-typing-to-talk-instead-of-type-on-your-pc)

## Update and uninstall

Close the running widget. Pull the reviewed revision or unpack a new copy, retain `data` if desired and run `widget.bat`. Recreate the optional **Start with Windows** shortcut if you moved folders. To uninstall, turn off startup, review driver recovery while the same receiver is connected, close the widget and remove its folder.

## Development and credits

Run `powershell -NoProfile -ExecutionPolicy Bypass -File src/build.ps1 -Test` for the hardware-free suite. See [testing](docs/TESTING.md), [hardware compatibility](docs/HARDWARE-COMPATIBILITY.md), [changes](CHANGELOG.md), [release review](docs/RELEASE.md) and the [V2 roadmap](ROADMAP.md).

Forked from [Misakago's macOS utility](https://github.com/Misakago/dji-vibe-mic). The receiver protocol reference is [dji-mic-mo](https://github.com/usokawa/dji-mic-mo). The widget design draws on [LLM Meter](https://github.com/HYAIPE/llm-meter). [MIT license](LICENSE) and [third-party notices](THIRD-PARTY-NOTICES.md).

Independent project, with no affiliation with or endorsement by DJI, Microsoft, OpenAI or Anthropic.
