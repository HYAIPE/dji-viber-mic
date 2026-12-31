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
| P0 unintended submission | One-shot, two-minute dictation arm bound to a captured target. Optional four-second independent HID confirmation, off by default since December 31, 2026. The prompt shows for as long as the confirmation is accepted. Optional process allowlist, which blocks sending when it cannot be read. Reject ambiguous receivers, DJI-named targets, stale Windows sessions and duplicate events. | External NC and physical NC share a status signal. Without confirmation this ambiguity is accepted: such a change can send while the target is armed and in front. Browser-hosted configurators cannot be identified from process name alone. |
| P0 focus and overlapping actions | Per-action generation, mutual exclusion, WinEvent foreground/focus observation, periodic and final validation of HWND, focus, thread and process. Release pending state in finally. A manual Enter invalidates the generation without waiting in the keyboard hook. | WinEvent delivery is asynchronous and SendInput has no atomic target binding. Focus can change in the final OS interval. Browser fields and terminal panes can share a handle. Physical acceptance remains open. |
| P0 driver state | Restrict setup to one exact enumerated MI_06 instance with matching hardware property, originally unbound and with no prior GUID assignment. Preserve custom bindings by refusing them. Serialize elevated operations, persist the original state before mutation, verify inbox INF, service and GUID. Independently re-enumerate and verify recovery before clearing the journal. | Existing installations without history require manual review. Unplug, interrupted removal, UAC and restart paths need a sacrificial host. The read-only local inspection confirmed the active binding and an absent recovery journal. |
| P1 transmitter state | Baseline on membership change, pause and reconnect. Reject mixed originals before broadcast. Check write length and BOOL result. Compare later status for the same set. | Readback observes state, not authorship. Disconnect or timeout leaves restoration uncertain. Physical single- and dual-TX testing remains open. |
| P1 keyboard | No deliberate wait in the volume hook. Consume one bounded edge for each volume key the receiver reported, pass unattributed input, verify recorder foreground, explicitly unhook at shutdown and disable actions on detected failure. Attempt release of held keys after partial insertion. | Low-level keyboard events lack device identity. Same-key collisions and Windows silently removing a timed-out hook remain possible. A failed cleanup injection also needs user recovery. |
| P1 dictation/state | Observe TextInputHost, refresh unavailable endpoints, require a seen Windows session before physical power submission, guard stop before injection, serialize pending actions and write settings atomically. | An observed session does not prove final recognition. Permissions, connectivity, different audio providers and transient device changes need interactive testing. |
| P1 test isolation | Removed live injection from automated tests. Test ordered events, partial insertion, timing, guarded callbacks and status fixtures. | No evidence of delivery to applications from these tests. |
| P2 native interop and packaging | Restrict native DLL search to System32, retry failed audio-service activation, release device resources and build with warnings as errors. Pin CI actions and assemble a verified source/binary ZIP. | Compiled review is x64-host evidence. ARM64, leak and handle trends during use and extended runtime remain pending. |

## Follow-up audit, December 30, 2026

Source, history, repository settings and the installed copy were read again at `3e8c655`. All fork commits use the maintainer's GitHub noreply address. No secret, personal path or private address was found in them. The inherited history is identical to upstream at `60aa228`. The pinned GitHub Actions matched their official tags. Microsoft Defender found no threats in the project folder, including the built executables. The running widget had no TCP connection and no UDP endpoint.

| Finding at `3e8c655` | Change |
| --- | --- |
| Tapping power again while the widget asked or sent left noise cancelling switched. | The tap counts as one for the widget and is taken back as well. |
| A missed confirmation used up the dictation. The next power tap did nothing and said nothing. | Power asks again within the original limit. |
| The two minutes ran from the first tap, so a longer dictation could not be sent. | They run from the end of the dictation. |
| Losing the target was silent. | The next power tap says why nothing was sent. |
| The mic button did nothing without a recognized text box, so voice typing could not be turned off there either. | It always works. Only sending needs a text box. |
| Windows names a thread without focus information for classic console windows, so no text box was found in them. Measured with `conhost.exe`. | Ask for the thread in front instead. Measured again, and found. |
| Any focus report from any window disarmed the widget. Windows' own voice typing bar may send such reports. | Only reports from the window in front count. A change of windows is still noticed separately. |
| Windows drops keys for programs with more rights and reports success, so the widget showed a sent shortcut. | Compare integrity levels first, and say so. |
| The second of two quick Enters stopped the first from turning voice typing off, then gave up itself. | The last one waits for its turn. |
| `allowedapps`, `null` or `notepad.exe` in the settings meant every app, or none. | Read names in any case, with or without `.exe`. Anything unclear blocks sending. |
| The README picture showed sending without the confirmation. | It shows the confirmation, using a picture of the current widget. |
| Issues and private vulnerability reporting were off, so both reporting routes failed. | Both are on. |
| The workflow used actions for a retired Node.js version. | Current versions, pinned by commit. |

Each of the changed rules that can be tested without hardware was broken again on purpose. The suite failed every time, and only in the matching checks. The console and integrity checks were run against real windows and programs on this computer. Nothing here was tried with a transmitter in hand.

## Change after use, December 31, 2026

The maintainer used the build of `4e16973` with a transmitter and reported that the microphone sometimes came back on instead of sending. Simulated dictations showed why. With confirmation on, the mic button means two things, and the moment decides which.

| Finding at `4e16973` | Change |
| --- | --- |
| The receiver reports the mic button at once, but a power tap only by its effect on noise cancelling. A quick confirmation arrived first and turned voice typing on. | A mic tap that resumes voice typing in the same text box less than a second before the power tap counts as the confirmation. Voice typing is turned off again, then the shortcut is sent. |
| A confirmation just after the four seconds turned voice typing on. | For two more seconds, one such tap only says to tap power again. It can still turn a running dictation off. |
| Confirming every message was confusing in daily use. | Power sends directly. Confirmation is an option in the menu. |

Sending directly is less strict than the original remediation. The target, time, focus, receiver and allowlist checks still apply to every power tap. The delay between a power tap and its report has not been measured, so one second is an estimate. The maintainer then used the changed build with a transmitter, with confirmation off, and reported that it works well. No app, firmware or counts were recorded.

## Performance evidence

The installed build of `3e8c655` ran for 4 hours and 41 minutes, mostly idle. It used 149 seconds of processor time, about 0.9% of one core, with 1,543 handles and 64 MB of working set at the end.

One isolated candidate probe constructed the WPF widget in 148 ms, used 41,439,232 bytes of working set and executed 100,000 unmatched volume-policy calls in 3 ms. This excludes a visible window, physical button delivery, scheduling and the real keyboard hook. The running user's widget and attached driver were left alone. Idle/dictating CPU, full launch, button-to-action latency, reconnection and soak measurements are pending. See [testing](TESTING.md).

## Attribution evidence

The original MIT notice was checked against the inherited Git tree. The icon's blob ID matches upstream exactly. The three state screenshots depict the Windows widget. The composite includes upstream transmitter artwork according to the inherited README. The exact compositing source for the current composite was not identified. LLM Meter's local license identifies its contributors. The protocol project's license supplies the BSD copyright holder and terms. See [third-party notices](../THIRD-PARTY-NOTICES.md) and the [upstream BSD license](https://github.com/usokawa/dji-mic-mo/blob/main/LICENSE.md).
