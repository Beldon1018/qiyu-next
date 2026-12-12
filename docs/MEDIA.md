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

Adapters are tried in this order:

1. **MediaRemote** is the first choice for applications that publish through the
   system Now Playing service. It supplies metadata, playback state, duration,
   position, and artwork when available.
2. **Soda Accessibility** is used for 汽水音乐, whose current MediaRemote
   implementation returns no now-playing dictionary. The adapter reads the
   player tree through `AXUIElement`, selects the bottom progress text by
   position, reads title/artist/state, and invokes the native player buttons.
3. **AppleScript** is an opt-in fallback for Apple Music and Spotify. It is
   disabled by default so the app does not trigger Automation permission prompts
   on ordinary launches. Set `QIYU_ENABLE_APPLESCRIPT_MEDIA=1` to enable it.

The Soda adapter never grants Accessibility permission itself. The onboarding
flow explains the permission, and the adapter becomes available only after the
user has granted it. A player exit or repeated query failure clears the media
card after a short grace period.

### Artwork

For Soda, the AX image value is a signed, relative ByteDance URI and cannot be
downloaded directly. If Screen Recording is already authorized, Qiyu captures
only the Soda window (`screencapture -o -l<window-id>`), crops the visible AX
image rectangle, and stores the result in memory. It never uses a full-screen
crop, which could show an unrelated foreground window. Without Screen
Recording, the card falls back to the shared `♪` placeholder. The app only
checks `CGPreflightScreenCaptureAccess`; it does not request the permission on
its own.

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
- A failed or empty session is published as `nil` once; the island does not
  retain stale metadata indefinitely.
- No media metadata is written to diagnostics. Temporary artwork files are
  deleted after loading.
- `QIYU_MEDIA_DEBUG=1` is a local-only troubleshooting switch. It writes
  metadata and adapter decisions to `/tmp/qiyu-media-debug.log` and
  `/tmp/qiyu-media-ax.log`; do not enable it in a normal release run.

## Verification

```bash
./scripts/macos-media-fixture.sh
./scripts/macos-media-regression.sh
DOTNET_CLI_HOME="$PWD/work/dotnet-home" \
  work/dotnet/dotnet build platforms/windows/QiyuNext.sln \
  -c Release -p:Platform=x64
```

The visual fixture uses a deterministic local album-art file so CI does not
depend on a player, Accessibility permission, or Screen Recording permission.
