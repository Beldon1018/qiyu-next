# Wireless Devices

## Unified model

`WirelessSnapshot` contains Bluetooth devices with:

- stable device id, display name, address, and connected state
- device kind: headphones, earbuds, mouse, keyboard, speaker, or other
- a dynamic list of battery parts

Each `BatteryPart` has an id (`left`, `right`, `case`, or `overall`), label,
optional percentage, and charging state. The renderer draws exactly the parts
reported by the platform. It never synthesizes a missing charging case or hides
one that is present.

Newly detected headphones and earbuds appear on the compact island for 4.5
seconds unless a visible message takes priority. Battery updates for the same
device do not restart the timer. A missing reading shows a connection label.

Click the clock in the expanded island to see wireless devices alongside
system metrics. A connected device with separate left/right/case
keys renders three rows; a device with only one battery key renders one row. If
no device is connected, the panel says so instead of showing a stale Bluetooth
name or fake telemetry.

## macOS

The adapter runs:

```text
system_profiler SPBluetoothDataType -json
```

It reads `device_connected` and `device_not_connected` entries, detects the
controller state, and extracts every battery key reported by macOS. Common
AirPods keys include left, right, and case percentages; generic keyboards,
mice, speakers, and headphones expose a single percentage. The adapter polls at
five-second intervals and publishes only when the normalized snapshot changes,
so connect/disconnect transitions produce one UI update rather than continuous
redraws.

No CoreBluetooth pairing or new TCC prompt is requested by the adapter. If macOS
does not expose battery keys for a device, Qiyu shows the device as connected
without inventing a battery value.

## Windows

The adapter uses `DeviceInformation.FindAllAsync` with connected Bluetooth
selectors and requested PnP battery properties. If a property battery key is not
available, it attempts the public GATT Battery Service
(`0x180F` / `0x2A19`) through `BluetoothLEDevice`. Values are normalized into
the same dynamic battery-part model.

Classic-device and vendor-specific battery layouts vary by driver. The adapter
supports any numeric PnP property whose key contains `Battery`, including
left/right/case naming when the driver exposes it. USB receivers and vendor-only
battery protocols remain a compatibility item until their transports are
specified.

## Privacy

Wireless data is read locally and is never sent to a network service. Diagnostic
reports expose only whether a wireless panel is available; device names,
addresses, and battery values stay out of diagnostics. The optional
`QIYU_WIRELESS_DEBUG=1` switch writes only aggregate device and connection
counts.

## Verification

```bash
./scripts/macos-wireless-fixture.sh
./scripts/macos-wireless-regression.sh
./scripts/macos-smoke.sh
DOTNET_CLI_HOME="$PWD/work/dotnet-home" \
  work/dotnet/dotnet build platforms/windows/QiyuNext.sln \
  -c Release -p:Platform=x64
```

The fixture renders an AirPods-style device with left, right, and case values.
The Windows adapter compiles under the Windows targeting SDK; a real Bluetooth
device is still required for Windows runtime acceptance.
