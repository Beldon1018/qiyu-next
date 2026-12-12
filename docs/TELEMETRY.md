# System Telemetry and Calendar

## Telemetry model

The shared `TelemetrySnapshot` carries CPU, GPU, memory, receive/send rate,
temperature, and three calendar labels. `qiyu_telemetry_scene_for_dock_json`
renders performance metrics and `qiyu_temporal_scene_for_dock_json` renders
the date and lunar/solar-term labels. Click the clock in the expanded island
to view both alongside Bluetooth battery levels.

Missing values are rendered as `--`; the UI does not use synthetic percentages
or hard-coded network values.

## macOS

- CPU: Mach `host_statistics(HOST_CPU_LOAD_INFO)` deltas.
- GPU: IOKit `IOAccelerator` `PerformanceStatistics` utilization and
  `Temperature(C)` when exposed by the driver.
- Memory: `host_statistics64(HOST_VM_INFO64)` active/wire/compressed pages.
- Network: `getifaddrs` `if_data` byte counters, excluding loopback.
- Calendar: Foundation Gregorian/Chinese calendars plus a deterministic
  solar-term calculation.

The macOS test machine exposes GPU utilization and temperature through the
Intel IOKit accelerator statistics. Apple Silicon and other GPU drivers may
expose different keys; the adapter falls back to `--` for unsupported fields.

## Windows

- CPU: `GetSystemTimes` deltas.
- Memory: `GlobalMemoryStatusEx`.
- Network: `NetworkInterface.GetIPStatistics`.
- GPU: the WMI GPU performance counter class when the driver publishes it.
- Temperature: `MSAcpi_ThermalZoneTemperature` when the WMI provider is
  available.

Windows GPU and thermal providers vary by driver. Unsupported fields remain
empty rather than showing fabricated values.

## Calendar

The System & devices overview shows a localized date, Chinese lunar date when available, and the
current solar term. The solar-term calculation uses the conventional 1900 base
year and is intentionally offline and deterministic; it does not call a network
calendar service.

## Privacy and verification

Telemetry is local-only and excluded from diagnostics and notification logs.
The optional debug switch `QIYU_TELEMETRY_DEBUG=1` writes only aggregate
numbers to `/tmp/qiyu-telemetry-debug.log`.

```bash
./scripts/macos-telemetry-fixture.sh
./scripts/macos-telemetry-regression.sh
./scripts/macos-smoke.sh
DOTNET_CLI_HOME="$PWD/work/dotnet-home" \
  work/dotnet/dotnet build platforms/windows/QiyuNext.sln \
  -c Release -p:Platform=x64
```

The fixture renders known CPU/GPU/memory/network/temperature values and a
date/lunar/solar-term line. Windows live telemetry still requires a Windows
runtime check because WMI and driver availability are machine-dependent.
