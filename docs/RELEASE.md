# v1.0.0-alpha.1 review

**Disposition:** experimental candidate. The source is public, without a tagged release. Stable release approval requires the physical and interactive gates below. There is no release tag, signing step or automatic publication in the workflow.

## Proposed release description

DJI Viber Mic for Windows lets a first-generation DJI Mic Mini USB receiver control dictation and submission in a focused text interface. This alpha adds an optional keyboard-free confirmation gesture, focus and reconnection guards, conservative WinUSB setup and journaled recovery. It preserves the compact native widget, configurable shortcuts, level meter and optional startup.

Tap the mic button to dictate. Tap power to send the configured shortcut, Enter by default. To be asked first, turn on **Confirm power with mic button**. Windows voice typing uses Microsoft's online speech service. The widget observes local status and has no transcription or recording client. Try the alpha in a blank document. Direct Bluetooth and other receiver models are outside V1 support.

## Evidence and checklist

- [x] Reviewed source at `a9e904e` and made incremental commits on a dedicated local branch. [Technical audit](AUDIT.md)
- [x] Baseline built. Seventy-seven safe baseline checks passed. The original live-injection test was omitted in isolation.
- [x] Candidate built with the native framework compiler on Windows x64 with warnings as errors. **225 hardware-free checks passed, zero failed.** Coverage includes simulated dictations from the first tap to Enter, one-tap sending, the optional confirmation, pausing, unreadable settings, duplicate gestures, target cancellation, partial writes, partial keyboard insertion, mixed transmitters, settings, recovery policy and delayed dictation transitions.
- [x] Verified exact receiver identifiers, current Microsoft WinUSB binding and widget GUID on a connected receiver using read-only queries.
- [x] Reviewed MIT and BSD terms, notices, artwork provenance and independent-project wording. [Notices](../THIRD-PARTY-NOTICES.md)
- [x] Ran local packaging, extracted the ZIP, checked the executable against the fresh build and generated the checksum sidecar.
- [x] Ran the hosted Windows workflow. Check [the run](https://github.com/HYAIPE/dji-viber-mic/actions) of the exact commit before a release. Its local packaging command compiles and tests, checks product version, compares archived executable bytes and produces a SHA-256 sidecar.
- [ ] Complete installation and rollback on a disposable receiver interface, including prior/custom binding refusal, cancellation, interruption, replug and restart. Recheck standard audio and HID.
- [ ] Complete single-/dual-transmitter, external NC, failure/readback, focus changes, dictation, volume collision, hub and sleep/wake cases in the [test matrix](TESTING.md).
- [ ] Record full latency, CPU and stability measurements, and run an independent ARM64 trial before advertising ARM64.
- [x] Maintainer approved publishing the source on main, December 29, 2026.
- [ ] Obtain explicit approval before any tag or release.

## Local artifacts

Run `powershell -NoProfile -ExecutionPolicy Bypass -File src/package.ps1` to create `artifacts/dji-viber-mic-v1.0.0-alpha.1-windows.zip` and its `.sha256` sidecar. Compare `Get-FileHash -Algorithm SHA256 <archive>` against the first field of that sidecar. The unsigned ZIP contains the widget, buildable sources, tests, documentation and notices. Its checksum identifies that particular build.

## Files changed from the baseline

| Area | Paths |
| --- | --- |
| Application and build | `src/Actions.cs` (new), `src/Driver.cs`, `src/Keys.cs`, `src/Mic.cs`, `src/Power.cs`, `src/Receiver.cs`, `src/Send.cs`, `src/Stop.cs`, `src/Widget.cs`, `src/build.ps1`, `src/package.ps1` (new) |
| Regression and experimental tools | `test/Tests.cs`, `experiments/bluetooth/Probe.ps1` (new) |
| Artwork | `docs/widget.png` |
| Project and notices | `.gitignore`, `README.md`, `CHANGELOG.md`, `CONTRIBUTING.md`, `ROADMAP.md`, `SECURITY.md`, `THIRD-PARTY-NOTICES.md` |
| Technical documentation | `docs/AUDIT.md`, `docs/BLUETOOTH.md`, `docs/HARDWARE-COMPATIBILITY.md`, `docs/RELEASE.md`, `docs/TESTING.md`, `docs/TROUBLESHOOTING.md` |
| GitHub | `.github/workflows/windows.yml`, `.github/ISSUE_TEMPLATE/bug.md`, `.github/ISSUE_TEMPLATE/feature.md`, `.github/ISSUE_TEMPLATE/hardware.md`, `.github/ISSUE_TEMPLATE/installation.md` |

The existing LICENSE already carries both project notices. The other artwork, launcher and manifest were reviewed and retained. Generated local outputs also include `artifacts/build/DJI Vibe Mic.exe` and `artifacts/build/Tests.exe`. The maintainer's untracked metaprompt is excluded from commits and archives.
