# Direct Bluetooth feasibility

**Disposition:** research prototype only. DJI documents direct transmitter Bluetooth connections to smartphones. The dji-mic-mo reference demonstrates transmitter configuration over Bluetooth. Neither source establishes that both physical gestures are independently observable on a Windows PC while the microphone is streaming. [DJI FAQ](https://www.dji.com/mic-mini/faq) · [protocol reference](https://github.com/usokawa/dji-mic-mo)

## Read-only experiment

In Windows Settings, pair a test transmitter as the user and disconnect its USB receiver. Run `powershell -NoProfile -ExecutionPolicy Bypass -File experiments/bluetooth/Probe.ps1` to list paired DJI LE names visible to the session. Run again with `-DeviceName "exact displayed name"` to enumerate service and characteristic UUIDs and properties. Discovery can activate a connection and prompt for Windows Bluetooth access. The probe never changes a characteristic, subscribes to input, records audio or injects keys. It is separate from the native V1 build.

Windows provides DeviceWatcher, BluetoothLEDevice, GATT service discovery and characteristic ValueChanged notifications. A characteristic marked Notify or Indicate is a candidate for observation. Review the profile before subscribing and requesting a per-user connection. The packaged Windows API example declares a Bluetooth capability. Verify the packaging and permissions of any later desktop implementation on its target Windows build. [Microsoft GATT client guide](https://learn.microsoft.com/en-us/windows/apps/develop/devices-sensors/gatt-client)

## Evidence required for integration

1. With USB absent, record the Windows build, adapter, firmware, whether a usable capture endpoint appears and the audio profile Windows selects. Test single and dual-device pairing, denied consent and reconnection after sleep. Keep device addresses out of the report.
2. For one documented candidate service, observe changes on an explicitly selected transmitter. Compare ten labeled link taps, power taps, long presses, reconnect baselines and externally changed NC. Test with audio streaming and stopped. Record event types, counts and timing, keeping audio and text out of the trace.
3. Measure event loss and latency alongside a working capture endpoint. Distinguish a gesture event from an editable state change. Without distinguishable events, advertise only the measured capabilities. Keep USB as the supported mode.
4. If evidence justifies implementation, add a separate Bluetooth transport with device-specific capability flags and connection generations. Pair/unpair via Windows consent, subscribe once per connection, unsubscribe and dispose on loss. Route confirmed gestures through the existing target/intent policy. Keep audio-session monitoring independent. Expose explicit transport selection before considering automatic detection.

## Local result

Windows loaded the WinRT types, but the managed sandbox denied the paired-device discovery call (HRESULT 0x80070005). No service list, button events or audio profile were observed. Repeat the probe in the consenting user's normal interactive session.
