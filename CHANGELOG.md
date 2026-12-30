# Changelog

## 1.0.0-alpha.1 (unreleased)

- Require an armed target and, by default, a separate mic-button confirmation for physical submission.
- Invalidate pending work on pause, observed focus change, manual Enter and receiver changes. Guard delayed dictation-stop shortcuts.
- Preserve unknown driver bindings, journal new unbound-interface installations, verify install and rollback state and report incomplete recovery.
- Check USB writes and observed restoration. Avoid broadcasting a restore when the previous transmitter states differ.
- Reduce keyboard-hook blocking, scope shortcut recording to its dialog, and test shortcut event construction without global input.
- Show the confirmation prompt for exactly as long as a mic tap would send.
- Swallow only the volume keys that the receiver reported, including receivers that report both.
- Send nothing while `data/widget.json` or its allowlist cannot be read, and leave the file for repair.
- Add Windows build, test, release packaging and compatibility documentation.

Previous audit and source baseline: `a9e904e`.
