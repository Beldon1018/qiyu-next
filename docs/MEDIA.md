# Media Session

## Contract

`qiyu-core::media::MediaSession` is the platform-neutral now-playing contract.
Both native shells decode the same JSON fields:

```json
{
  "id": "com.soda.music:1234",
  "source": "汽水音乐",
  "title": "Track",
  "artist": "Artist",
  "album": "Album",
  "durationMs": 263000,
  "positionMs": 76000,
  "state": "playing",
  "canPrevious": true,
  "canNext": true,
  "artworkRef": "media-artwork-v1"
}
```

`state` is `playing`, `paused`, or `stopped`. Missing optional fields are
accepted for forward compatibility. The shell passes the session JSON to
`qiyu_media_scene_for_dock_json`; the Rust scene owns layout, progress, artwork
frame, and play/pause icon geometry. Native code owns input hit testing and the
platform-specific command transport.

## macOS adapters

Adapters are probed on a serial utility queue so an AX tree walk never blocks
the island's animation or hit-testing loop:

1. **Soda Accessibility** is used for 汽水音乐, whose current MediaRemote
   implementation returns no now-playing dictionary. The adapter reads the
   player tree through `AXUIElement`, selects the main progress text by its
   relationship to the seek track, reads title/artist/state, and invokes the
   three native transport buttons. Button semantics are used when available;
   the stable previous/center/next order remains the fallback because Soda does
   not expose labels on those buttons.
2. **MediaRemote** is used for applications that publish through the system
   Now Playing service. It supplies metadata, playback state, duration,
   position, and artwork when available.
3. **AppleScript** is an opt-in fallback for Apple Music and Spotify. It is
   disabled by default so the app does not trigger Automation permission prompts
   on ordinary launches. Set `QIYU_ENABLE_APPLESCRIPT_MEDIA=1` to enable it.

The Soda adapter never grants Accessibility permission itself. The onboarding
flow explains the permission, and the adapter becomes available only after the
user has granted it. Soda's renderer occasionally leaves its visual `playing`
class stale for a moment; Qiyu cross-checks progress movement and transport
commands before publishing state so the island does not stay on pause when
playback is actually running. A player exit or repeated query failure keeps the
last successful card during a short grace period, then clears it.

### Artwork

For Soda, the AX image value is a signed ByteDance URI. Qiyu downloads it only
from the explicit media-artwork host allowlist, with HTTPS, image MIME checks,
a 10 MiB limit and redirects disabled. See [`NETWORK.md`](NETWORK.md). If the URI
cannot be validated or downloaded directly, Qiyu falls back to the window
capture path when Screen Recording is already authorized. It captures only the
Soda window (`screencapture -o -l<window-id>`), crops the visible AX
image rectangle, and stores the result in memory. It never uses a full-screen
crop, which could show an unrelated foreground window. Without Screen
Recording, the card falls back to the shared `♪` placeholder. The app only
checks `CGPreflightScreenCaptureAccess` during polling. A user can explicitly
request Screen Recording from the Permissions window; background media polling
never opens a prompt. See [`PERMISSIONS.md`](PERMISSIONS.md).

MediaRemote is a private framework. It is a best-effort adapter for local
builds and must not be the only path for future App Store distribution.

## Windows adapter

Windows uses `GlobalSystemMediaTransportControlsSessionManager` (SMTC). It
polls the playing session with a paused/stopped fallback at a 750 ms cadence,
then maps:

- media title, artist, album, source app
- timeline duration and position
- playback state and previous/next availability
- thumbnail as `BitmapImage`
- play, pause, toggle, previous, next, and seek commands

SMTC is the public transport on Windows and is shared by players that implement
the system media contract. The source mapping includes Spotify, Apple Music,
QQ 音乐, 网易云音乐, 酷狗音乐, 酷我音乐, and 汽水音乐.

## Controls and lifecycle

- Previous, play/pause, and next are semantic Scene elements with generous
  native hit targets.
- The progress track is also a wide hit target. Dragging previews the target
  position locally and sends one seek command on release. MediaRemote,
  AppleScript, and Windows SMTC support seek; Soda's current AX progress is a
  set of non-settable groups, so seek is intentionally a no-op there until a
  supported transport is found.
- Native managers deduplicate unchanged sessions, so a missing player does not
  cause a redraw every polling interval.
- A failed or empty session is held for a short recovery window and then
  published as `nil` once; the island does not retain stale metadata forever.
- While a track is playing, the macOS shell extrapolates the last observed
  position between provider polls and rebuilds the music Scene at a bounded
  cadence. The progress thumb and elapsed time therefore move smoothly without
  running an AX tree walk every frame.
- No media metadata is written to diagnostics. Temporary artwork files are
  deleted after loading.
- `QIYU_MEDIA_DEBUG=1` is a local-only troubleshooting switch. It writes
  metadata and adapter decisions to `/tmp/qiyu-media-debug.log` and
  `/tmp/qiyu-media-ax.log`; do not enable it in a normal release run.

## Lyrics

Lyrics are optional metadata and are fetched only after a media session has a
title and artist. The public LRCLIB endpoint is tried first, followed by its
search endpoint when the exact duration/key match is missing. The request uses
the track title, artist, album, and duration; no media metadata is uploaded
anywhere else.

The shell parses synced LRC through `qiyu_lyrics_timeline_json` so both platforms
use the same timestamp normalization and active-line binary search. The music
card shows one current lyric line above the progress track. Instrumental,
plain-only, unavailable, or unmatched lyrics leave the line empty rather than
inventing a timeline.

Both shells use the [SQLite lyrics cache](STORAGE.md#lyrics-cache). A track's
legacy JSON is imported on demand. Tracks refresh after 30 days and expire after
90 days. The cache retains up to 512 entries within 16 MiB of encoded payloads.

Failed requests retry after 60 seconds. A cached timeline is still usable when a
refresh fails. The LRCLIB source is recorded in the cache metadata and is named
in the provider adapter, not in diagnostics.

## System audio

The media card exposes the current system volume and a speaker control. Clicking
the speaker toggles system mute; scrolling over the expanded music card changes
the system volume in small steps. macOS uses the default CoreAudio output device,
including per-channel fallback when the device has no master volume slider.
Windows uses the default render endpoint through `IAudioEndpointVolume`.

The transport controls remain player controls. Player-specific volume is only
available when a provider exposes it; SMTC and the current Soda Accessibility
tree do not, so those paths deliberately fall back to system volume rather than
pretending to control a player slider that is not writable.

## Verification

```bash
./scripts/macos-media-fixture.sh
./scripts/macos-media-regression.sh
./scripts/macos-media-transport-smoke.sh
./scripts/macos-lyrics-smoke.sh
DOTNET_CLI_HOME="$PWD/work/dotnet-home" \
  work/dotnet/dotnet build platforms/windows/QiyuNext.sln \
  -c Release -p:Platform=x64
```

The visual fixture uses a deterministic local album-art file so CI does not
depend on a player, Accessibility permission, or Screen Recording permission.
The transport smoke is an opt-in local check against the currently running
player: it waits for a real session, toggles pause/play, verifies both state
transitions, and restores the original playback state. Do not run it as part of
headless CI.
`macos-lyrics-smoke.sh` is an optional network check against LRCLIB; it is kept
separate from the deterministic CI gate so a provider outage does not fail a
release build.
