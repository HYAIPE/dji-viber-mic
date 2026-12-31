# Testing

## Hardware-free suite

From the repository root in Windows PowerShell:

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File src/build.ps1 -Force -OutputDirectory artifacts/build
powershell -NoProfile -ExecutionPolicy Bypass -File src/build.ps1 -Test -Force -OutputDirectory artifacts/build
.\artifacts\build\Tests.exe probe
```

The first two commands compile with warnings as errors and run deterministic policy, recorded-packet and WPF settings tests. The flow tests take the real widget through a whole dictation, from the first tap to Enter, with a pretended mic, text box and keyboard. They also interrupt it: another window, another box, a pause, a cancel, a confirmation that comes too early or too late, a double Enter. Shortcut tests inspect the ordered event buffer and use fake injection callbacks. They never invoke SendInput, install drivers or require a paired transmitter. The optional final command constructs an isolated widget, measures the in-process volume policy and enumerates the supported USB interface without opening its channel.

## Interactive acceptance

Use a disposable document and an empty prompt. In terminals use an empty, disposable session. Record OS build, architecture, application version, receiver and transmitter firmware, confirmation setting and observed result.

1. Start with the widget in VS Code or a browser with an accessibility tool running, then without. Tap mic, speak and tap power. If the widget says **not sent: window changed** although nothing was touched, note the app, since its focus reports then need separate treatment.
2. For each target in [the matrix](HARDWARE-COMPATIBILITY.md), tap mic once, speak a short phrase and tap power. Do it again with a mic tap before the power tap. Then turn on **Confirm power with mic button** and confirm with mic: quickly, in time, and after five seconds. The microphone must never stay on. Record text completeness and what the shortcut did. Repeat with Ctrl+Enter and with a custom dictation shortcut.
3. Double-tap each button, cancel with mic during settling, press Enter by hand, switch fields or windows then return, close the target, pause/resume and unplug during settling. Confirm no extra shortcut reaches either target. Repeat in two fields sharing one browser window and document the limitation.
4. Change NC from DJI software while unarmed, then while armed with confirmation turned on. The change alone must never inject Enter. With confirmation off it may, but only in the text box from the dictation. Repeat with one and two transmitters. Observe per-transmitter NC after normal, mixed-state and interrupted writes. Test disconnection between request and readback.
5. Exercise a physical keyboard's volume keys on their own, during receiver presses and after unplug. Activate the shortcut recorder, switch focus and type a harmless key. Confirm the recorder stops consuming input. Test recovery from hook failure in an isolated user session.
6. Switch the default microphone, deny microphone access, stop voice typing independently and disconnect the internet mid-phrase. Check the status against actual Windows behavior. Avoid asserting finished transcription from a meter reading.
7. On a dedicated test receiver and host, record all composite-interface IDs and bindings. Test UAC denial, single unbound interface installation, an existing driver, multiple receivers, unplug and restart mid-setup. Verify the same MI_06 binding and channel after install. Test rollback and interrupted rollback, preserving the journal on failure. Check audio and HID before and after every operation. Repeat on another port, a hub and after sleep/wake.
8. Measure cold and warm launch to visible ready, idle and active CPU (process CPU time delta / elapsed seconds), working set, button-to-widget latency and reconnect-to-ready over ten cycles. Observe at least an hour of connect/disconnect and dictation, recording handle count and memory trend. Use a stopwatch or camera for physical events. Keep speech and prompt contents out of reports.

## Local audit results

Baseline: fresh native build, 77 checks passed and zero failed, excluding the live global-key test. Candidate results and release gates are in [the release review](RELEASE.md). The original live-key test has been replaced by harmless event-buffer assertions.
