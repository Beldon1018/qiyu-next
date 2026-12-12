# Today, Weather, and Calendar

## Today module

`Today` is the fourth default product module (`1` = Music, `2` = Focus,
`3` = Tasks, `4` = Today). Shelf and Mail are optional additional modules. Its
main card is a shared overlay produced by
`qiyu_today_scene_for_dock_json`; the base module remains a lightweight
placeholder while data is loading.

## Weather

The default city is `上海` and can be changed in Settings. Weather data comes
from Open-Meteo:

- geocoding endpoint for the configured city
- current temperature, apparent temperature, humidity, wind, and WMO code
- hourly temperature and weather code
- daily high/low values

The client refreshes every five minutes. City changes trigger a new request. A
failed request leaves the previous card in place; if there is no previous card,
the Today view shows a truthful unavailable/loading state. No API key is needed.

The location is the configured city string, not an OS location permission. This
keeps the weather feature usable without a location-services prompt and makes
the data source explicit.

## Calendar

Calendar access is opt-in in Settings. It is disabled by default so the app does
not prompt repeatedly during onboarding or normal launches.

- macOS uses EventKit and reads events from now through the next seven days.
- Windows uses `AppointmentManager` readonly access when the required packaged
  identity/capability is available.
- Denied or unavailable access renders `Calendar access needed`; the app does
  not invent or cache another app's events.
- Event titles, times, and all-day flags are displayed in the Today card. The
  event bodies and attendee information are not read or logged.

CalDAV subscription and account configuration are not part of this batch; the
current adapter is intentionally local-calendar first.

macOS bundles `NSCalendarsUsageDescription` and
`NSCalendarsFullAccessUsageDescription` in the app bundle. EventKit permission is
requested only after the user enables Calendar in Settings. Periodic refresh
only observes the existing status and never opens a prompt. The shared request
loop is documented in [`PERMISSIONS.md`](PERMISSIONS.md).

## Privacy

Weather requests contain only the configured city/coordinates needed by the two
allowlisted Open-Meteo HTTPS hosts. Redirects are blocked and TLS 1.2+ is
required; see [`NETWORK.md`](NETWORK.md). Calendar data remains local. Neither service writes event titles or
weather payloads to diagnostics. The optional `QIYU_DAILY_DEBUG=1` switch logs
only weather/hour/event counts.

## Verification

```bash
./scripts/macos-today-fixture.sh
./scripts/macos-today-regression.sh
./scripts/macos-smoke.sh
DOTNET_CLI_HOME="$PWD/work/dotnet-home" \
  work/dotnet/dotnet build platforms/windows/QiyuNext.sln \
  -c Release -p:Platform=x64
```

The macOS fixture uses a deterministic Shanghai forecast and three upcoming
events. Windows calendar runtime still requires a packaged capability check and
a live Windows calendar provider.
