# Troubleshooting

## Receiver and driver

1. Plug in one first-generation receiver. Run the read-only command below in a terminal. Look for the exact hardware ID, status and driver name. Redact the unique instance suffix before sharing.
2. If there is no matching device, reconnect directly to a different USB port and check Device Manager. An audio endpoint alone does not identify the status interface.
3. **Power button presses Enter** offers setup or recovery. Check the displayed instance before approving UAC. Automatic installation requires an initially unbound interface without existing interface GUID assignments. Setup records that original state in the machine registry under `SOFTWARE\DJI Vibe Mic\Driver recovery`, per instance. A denied prompt leaves the driver in place.
4. After setup, verify the same instance reports `winusb.inf`, started, and that the widget sees the power channel. Test standard audio and HID separately. If Windows requests a restart, restart at a convenient time, reconnect to the same port and check again.
5. For interrupted setup or rollback, reconnect **the same receiver to the same port** and choose the menu again. The helper keeps the recovery record until the interface is present, unbound and clear of the widget's GUID. Close other software using the channel before retrying. If Windows picked another driver, the helper stops.
6. A pre-alpha or independently installed WinUSB binding has no verified previous state. In Device Manager, use **Properties → Details → Hardware Ids** and confirm `MI_06`. Review **Driver** and the original installation record. Use **Roll Back Driver** if Windows offers the known prior binding. If the previous state is unknown, leave the binding in place and report the installation details. Never delete a shared driver package. The widget can be closed or removed independently.

```powershell
pnputil /enum-devices /connected /deviceid "USB\VID_2CA3&PID_4011&MI_06" /ids
```

## What the widget shows

| Not set up yet | Not connected | Another microphone |
| --- | --- | --- |
| ![The power button is not set up](before-setup.png) | ![The mic is not connected](no-receiver.png) | ![Windows uses another microphone](other-mic.png) |
| Without the power button, say "press enter" or click the Enter row. | Plug the receiver in, or connect the mic over Bluetooth. The widget finds it by itself. | Click the yellow line and choose **Wireless Mic Rx**, or **CABLE Output** for Bluetooth. |

## Bluetooth

- **needs VB-CABLE**: the buttons work, but Windows cannot hear the mic yet. Install [VB-CABLE](https://vb-audio.com/Cable/), restart Windows if it asks, and choose **CABLE Output** as the input.
- **used as a headset**: the mic is connected but sends nothing, usually because a program records from **Headset (DJI Mic Mini-…)**. Choose **CABLE Output** in that program and in Windows, also as the default for calls. The widget reconnects a few seconds after the recording ends.
- **mic not connected** although Windows shows it as connected: only one first-generation Mic Mini may be connected, and no other program may use its serial port. Turn the mic off and on again.
- Music or other sounds end up in the text: the output of Windows is set to **CABLE Input**. Choose your speakers or headphones.
- The first second after connecting, taps do nothing. A tap that arrives over half a second late does nothing either.

## Dictation and focus

- **check Windows voice typing**: select Wireless Mic Rx as default input, verify Windows microphone permissions and internet availability, click a blank document and try Win+H manually. Finish any competing audio session. The widget uses the TextInputHost session as a hint. Slow recognition or an interrupted connection can leave text incomplete.
- **mic button to confirm**: only shown while **Confirm power with mic button** is on in the menu. Press the transmitter's link button once within four seconds. The prompt shows for as long as a press would send. Pausing, focusing another target, a manual Enter or a connection change can cancel. After four seconds, tap power again to get the prompt back. For two more seconds a mic tap only says **not sent: tap power again**, so that it does not turn the microphone on. A mic tap that the receiver reports up to a second before the power tap counts as the confirmation. After a cancellation, restart dictation to re-arm. Control handles do not identify individual browser fields, terminal tabs or editor panes reliably.
- **not sent: window changed**, **dictate again**, **no text box found** or **app not allowed**: the tap reached the widget, but the text box from the dictation is no longer in front, the dictation ended over two minutes ago, Windows reports no text box, or the app is not on your list. Noise cancelling then changes as it does without the widget. Tap power once more to change it back.
- **app runs as admin**: Windows drops keys that an ordinary program sends to it. Use a window that was not started as administrator.
- **a key is held** or **click in a text box first**: let go of Ctrl, Alt, Shift and Windows, or click in the app you want to type in.
- **focus monitor unavailable**, **restart the widget** or **Windows refused it**: restart the widget and use an ordinary, non-elevated test editor. Check for held modifiers. The widget cannot inspect the destination's result.
- **noise restore unverified** or **noise restore write failed**: check each transmitter's setting with the widget paused. A full USB write is only transport evidence. The next matching status from the same transmitter set provides readback. Partial or missing readback leaves restoration uncertain. Received status has no reliable origin or per-transmitter restore acknowledgement.
- Two power taps within about a third of a second count as one, which can leave noise cancelling switched. Tap power once and wait until the widget reacts.
- Keyboard volume keys normally pass immediately. Windows' low-level hook supplies no originating device handle. A physical key very close to a matching HID edge can still correlate incorrectly. An early receiver event may adjust system volume.
- Custom shortcuts send the configured combination. Session-based settling and automatic stop are specific to Windows voice typing. Other dictation apps may need extra time to finish.

## Restrict submission to selected applications

Close the widget and edit `data/widget.json`. Add `"allowedApps": ["notepad", "Code", "WindowsTerminal"]` to the existing JSON object. Use process names as in Task Manager's **Details** tab. Upper and lower case and `.exe` make no difference. An empty list permits eligible foreground processes. The process-name check also excludes foreground names beginning with DJI. A browser-hosted configuration tool shares the browser process, so pause before changing receiver settings. If the file or its allowlist cannot be read, the widget shows **check widget.json**, sends nothing and leaves the file unchanged. Correct the file, or remove it to restore defaults, and restart the widget.
