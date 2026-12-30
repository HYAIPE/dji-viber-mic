# V1 source audit

Baseline and starting HEAD were both `a9e904e`. The only untracked input was the maintainer's metaprompt. The ignored executable and local settings belong to the working installation. Scope includes all eight C# files, native declarations, manifest, launcher, build script, tests, tracked images and repository history for attribution.

| Priority | Finding at baseline | Consequence |
| --- | --- | --- |
| P0 | Any noise-cancellation transition called the send callback. The idle path sent immediately. | An external setting change could submit text to the foreground app. |
| P0 | Target acquisition happened inside the queued worker. Invalid focus handles were accepted. Stop could toggle after cancellation and the send flag cleared before injection. | Focus changes, pause, manual Enter and concurrent actions could redirect or duplicate shortcuts. |
| P0 | Setup overwrote the interface GUID list before installation. Removal assumed no previous driver, selected the first match and ignored the rescan result. | An interrupted or mistaken install could lose configuration or report a misleading rollback. |
| P1 | Global restore wrote one value to all transmitters without checking the transfer or the observed result. | Mixed transmitter settings could be overwritten. |
| P1 | The hook blocked up to 40 ms waiting for volume correlation, even without a receiver. Shortcut recording relied on asynchronous deactivation. | Ordinary keyboard input could stall or be consumed. |
| P1 | Tests called SendInput even if their hook failed. | Running QA could operate the user's desktop. |
| P1 | TextInputHost, elapsed quiet time and microphone-level polling were treated as evidence of completed dictation. | Incomplete speech, slow recognition and custom providers can produce different results. |
| P2 | COM activation before the retry loop, loose settings conversion, and process-lifetime hook ownership. | Audio service failures, malformed positions or shutdown could interrupt the widget. |
| P2 | No repeatable release packaging, automated workflow or consolidated notices. | Unclear provenance and inconsistent validation. |

## Surfaces reviewed

Receiver reads Windows HID consumer reports. Power parses framed USB status packets and can write a single noise-cancelling setting. Mic queries Core Audio endpoint, session process and peak meter interfaces. There is no audio capture client, sample stream, audio file or transcription buffer in the inspected source. The widget reads process names for status and uses local JSON for shortcut preferences, position and display options. No clipboard calls, text-field reads, network client, updater, remote endpoint, analytics SDK, package dependency or embedded credential was identified in the tracked application. This is source inspection, not a traffic capture or binary attestation.

Keys observes global low-level keyboard events. Its recorder consumes shortcuts during configuration. The application constructs input events from its configured mappings. Elevation is limited to the user-initiated driver helper. The manifest requests asInvoker. The menu can open Windows Sound settings and explicitly create or delete a current-user Startup link via WScript.Shell. Driver setup uses SetupAPI, NewDev and the system PnP utility. File placement and write access matter because the executable can be launched elevated. Use a trusted local copy.

WPF, .NET Framework, Windows inbox DLLs and WinUSB are host-serviced dependencies. No third-party runtime package manifest exists to scan. USB, hook, Core Audio and display code rely on native structure layout and Windows access checks. Static review alone cannot establish behavior for every driver, keyboard or architecture.

## Baseline verification

Fresh native build in a temporary directory. 77 checks passed and zero failed with only the live global-key test excluded. Read-only PnP enumeration reported a started Wireless Mic Rx, winusb.inf, VID 2CA3, PID 4011, interface MI_06 on x64 build 26200. A running pre-existing widget had a sampled working set of 94,191,616 bytes. Its CPU counter was unavailable and its activity state and build identity were unknown. This is not an idle benchmark of the candidate.
