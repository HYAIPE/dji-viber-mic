# Bluetooth without the receiver

**Status:** experimental, for the first-generation Mic Mini. Turned on by default, used only when exactly one such mic is connected. Setup is in the [README](../README.md#bluetooth), problems in [troubleshooting](TROUBLESHOOTING.md#bluetooth).

## How it works

The mic is a classic Bluetooth headset with one more service: a serial port (UUID `1101`, RFCOMM channel 12). It carries compressed voice and a status report about nine times a second. The widget opens that port, and only if the mic lists exactly one on channel 12. It never tries the mic's other channels, since [another project](https://github.com/Lucas-learner/MicFlow/blob/75ca29a2a9c84d8db4403dfbefaeff70bc04291f/DEVELOPMENT.md) saw the mic hang with them. It sends nothing to the mic.

| What | Where it comes from |
| --- | --- |
| Mic button | Byte 12 of the report, 1 while it is pressed |
| Power button | Bit 7 of byte 11, noise cancelling. A short press switches it, as long as that is not turned off for the button in DJI's app |
| Voice | LC3plus, 48 kHz, 5 ms and 111 bytes a frame |

The packet format was worked out by [Misakago](https://github.com/Misakago/dji-vibe-mic), [jtc268](https://github.com/jtc268/dji-mic-mini-action-button) and [MicFlow](https://github.com/Lucas-learner/MicFlow).

While Windows records from the mic as a headset, the serial port goes silent, the buttons with it. Windows offers no way for an ordinary program to be a microphone. So the widget decodes the voice (`src/Voice.cs`) and plays it into a virtual cable (`src/Cable.cs`), only while something listens to the cable or in the three seconds after a tap.

A tap counts only if the report before it arrived too, at least a second after connecting or after something was missed, and at most half a second late. Losing the connection cancels what was waiting to be sent.

## What was measured

One PC, Windows 11 build 26200, MediaTek adapter, one mic of unrecorded firmware, December 31, 2026.

| Test | Result |
| --- | --- |
| Reports in 10 seconds | 87, no gap |
| Mic button, five labeled taps | 5 presses |
| Power button, five labeled taps | 5 changes of byte 11, no other change |
| 15 seconds without touching it | No change |
| Windows records from the headset for 6 seconds | Reports stop within 2 seconds. They came back after the port was opened again |
| Voice, 10 seconds | 1,920 frames, none lost or refused |
| Decoder against Google's liblc3 1.1.3 | 192,000 generated frames, also damaged and lost ones: same verdict on all, largest difference 0.000006 of full scale |
| A tone through the cable, with the timing of the real stream | 44 seconds without a break |

## Still open

Other adapters and firmware, long dictations, two mics, sleep and wake, a weak connection, and how well Windows understands this voice compared with the receiver.
