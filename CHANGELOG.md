# Changelog

## 1.0.0-alpha.1 (unreleased)

- Work without the receiver over Bluetooth, as an experiment. Both buttons and the voice come through the mic's serial channel. Needs VB-CABLE.
- Show with an icon whether the mic is connected through the receiver or over Bluetooth.
- Replace the Bluetooth LE probe, which could not find this mic, with the connection itself.
- Send with one power tap, only into the text box from the last dictation. A mic-button confirmation is optional. Settings saved by an earlier build keep their choice.
- Accept a confirmation that the receiver reports before the power tap, and never let one that comes shortly too late turn the microphone on.
- Invalidate pending work on pause, observed focus change, manual Enter and receiver changes. Guard delayed dictation-stop shortcuts.
- Preserve unknown driver bindings, journal new unbound-interface installations, verify install and rollback state and report incomplete recovery.
- Check USB writes and observed restoration. Avoid broadcasting a restore when the previous transmitter states differ.
- Reduce keyboard-hook blocking, scope shortcut recording to its dialog, and test shortcut event construction without global input.
- Show the confirmation prompt for exactly as long as a mic tap would send.
- Swallow only the volume keys that the receiver reported, including receivers that report both.
- Send nothing while `data/widget.json` or its allowlist cannot be read, and leave the file for repair.
- Read `allowedApps` in any upper or lower case, with or without `.exe`.
- Let the mic button turn voice typing on and off without a recognized text box, and recognize classic console windows as one.
- Switch noise cancelling back after a repeated power tap as well.
- Let power ask again after a missed confirmation, and count the two minutes from the end of the dictation.
- Say why a power tap did not send, and when an app runs as administrator.
- Ignore focus reports from windows that are not in front, such as the voice typing bar.
- Turn voice typing off after a double Enter too.
- Add Windows build, test, release packaging and compatibility documentation.

Previous audit and source baseline: `a9e904e`.
