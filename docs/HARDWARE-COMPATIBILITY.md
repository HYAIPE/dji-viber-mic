# Hardware compatibility

| Configuration | Evidence and status |
| --- | --- |
| Windows x64 build 26200, connected Wireless Mic Rx | **Tested and passed** for enumeration and exact interface identity. PnP reported a started WinUSB binding at USB VID 2CA3, PID 4011, MI_06. The candidate's own enumeration found one matching instance. |
| Native compiler and WPF on this x64 host | **Tested and passed** for compilation, isolated widget construction and the hardware-free regression suite. |
| First-generation receiver with two transmitters, Windows 11, VS Code | Previously reported by the original Windows README at `a9e904e`. New confirmation, rollback and dictation behavior require fresh physical testing. |
| First-generation receiver, one or two transmitters | Implemented for USB. Test each configuration, including mixed NC states and a transmitter disappearing mid-restore. |
| Direct USB ports, hubs, sleep/wake, hot unplug, changed port and two receivers | Requires hands-on testing. Only one supported receiver should be attached for power actions or driver setup. |
| Notepad, VS Code, Codex, Claude Code, Windows Terminal, browser fields | Candidate shortcuts need interactive validation in each host. Record whether Enter submitted, inserted a newline, or was ignored. |
| Windows 11 ARM64 | Unverified. Native compiler availability, interop layout and real hardware behavior are release gates for an ARM64 support claim. |
| First-generation Mic Mini over Bluetooth, Windows x64 build 26200, MediaTek adapter, VB-CABLE | Experimental. Five of five mic taps and five of five power taps seen. The maintainer reported that it looks like it works, without counts. See [Bluetooth](BLUETOOTH.md). |
| Other Bluetooth adapters, two mics on Bluetooth | Unverified. With two connected, the widget uses neither. |
| Mic Mini 2, Mic 2, Mic 3, other PIDs | Unsupported by V1. Each needs separate capability evidence. |

Receiver and transmitter firmware versions have not been recorded for any configuration above, so none is claimed as supported. Include them in reports.

No failed physical trial was observed in this audit. Cases without a recorded trial are pending. Use [the validation procedure](TESTING.md) and submit a [hardware report](https://github.com/HYAIPE/dji-viber-mic/issues/new?template=hardware.md).
