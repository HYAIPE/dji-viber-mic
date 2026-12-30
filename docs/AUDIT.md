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

## Remediation and residual risk

| Baseline priority | Implemented change | Remaining verification or limitation |
| --- | --- | --- |
| P0 unintended submission | One-shot, two-minute dictation arm bound to a captured target. Default four-second independent HID confirmation. The prompt shows for as long as the confirmation is accepted. Optional process allowlist, which blocks sending when it cannot be read. Reject ambiguous receivers, DJI-named targets, stale Windows sessions and duplicate events. | External NC and physical NC share a status signal. Disabling confirmation accepts this ambiguity. Browser-hosted configurators cannot be identified from process name alone. |
| P0 focus and overlapping actions | Per-action generation, mutual exclusion, WinEvent foreground/focus observation, periodic and final validation of HWND, focus, thread and process. Release pending state in finally. A manual Enter invalidates the generation without waiting in the keyboard hook. | WinEvent delivery is asynchronous and SendInput has no atomic target binding. Focus can change in the final OS interval. Browser fields and terminal panes can share a handle. Physical acceptance remains open. |
| P0 driver state | Restrict setup to one exact enumerated MI_06 instance with matching hardware property, originally unbound and with no prior GUID assignment. Preserve custom bindings by refusing them. Serialize elevated operations, persist the original state before mutation, verify inbox INF, service and GUID. Independently re-enumerate and verify recovery before clearing the journal. | Existing installations without history require manual review. Unplug, interrupted removal, UAC and restart paths need a sacrificial host. The read-only local inspection confirmed the active binding and an absent recovery journal. |
| P1 transmitter state | Baseline on membership change, pause and reconnect. Reject mixed originals before broadcast. Check write length and BOOL result. Compare later status for the same set. | Readback observes state, not authorship. Disconnect or timeout leaves restoration uncertain. Physical single- and dual-TX testing remains open. |
| P1 keyboard | No deliberate wait in the volume hook. Consume one bounded edge for each volume key the receiver reported, pass unattributed input, verify recorder foreground, explicitly unhook at shutdown and disable actions on detected failure. Attempt release of held keys after partial insertion. | Low-level keyboard events lack device identity. Same-key collisions and Windows silently removing a timed-out hook remain possible. A failed cleanup injection also needs user recovery. |
| P1 dictation/state | Observe TextInputHost, refresh unavailable endpoints, require a seen Windows session before physical power submission, guard stop before injection, serialize pending actions and write settings atomically. | An observed session does not prove final recognition. Permissions, connectivity, different audio providers and transient device changes need interactive testing. |
| P1 test isolation | Removed live injection from automated tests. Test ordered events, partial insertion, timing, guarded callbacks and status fixtures. | No evidence of delivery to applications from these tests. |
| P2 native interop and packaging | Restrict native DLL search to System32, retry failed audio-service activation, release device resources and build with warnings as errors. Pin CI actions and assemble a verified source/binary ZIP. | Compiled review is x64-host evidence. ARM64, hosted CI, leak/handle trends and extended runtime remain pending. |

## Performance evidence

One isolated candidate probe constructed the WPF widget in 148 ms, used 41,439,232 bytes of working set and executed 100,000 unmatched volume-policy calls in 3 ms. This excludes a visible window, physical button delivery, scheduling and the real keyboard hook. The running user's widget and attached driver were left alone. Idle/dictating CPU, full launch, button-to-action latency, reconnection and soak measurements are pending. See [testing](TESTING.md).

## Attribution evidence

The original MIT notice was checked against the inherited Git tree. The icon's blob ID matches upstream exactly. The three state screenshots depict the Windows widget. The composite includes upstream transmitter artwork according to the inherited README. The exact compositing source for the current composite was not identified. LLM Meter's local license identifies its contributors. The protocol project's license supplies the BSD copyright holder and terms. See [third-party notices](../THIRD-PARTY-NOTICES.md) and the [upstream BSD license](https://github.com/usokawa/dji-mic-mo/blob/main/LICENSE.md).
