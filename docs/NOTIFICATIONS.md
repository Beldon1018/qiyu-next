# Notifications

## Unified model

The notification layer uses the same compact queue on macOS and Windows:

- stable notification id
- source bundle / app id and display name
- title and body
- received timestamp and priority
- unread state is represented by presence in the queue
- app-icon availability

`qiyu_notification_scene_for_dock_json` renders the persistent banner below (or
beside) the collapsed island. The queue is capped at 20 items and deduplicated
by id. Priority and recency determine the visible item; the unread count is the
number of visible queue entries.

Only chat sources are admitted by default: WeChat, QQ, and WeCom. Bluetooth,
system settings, updater, and other unrelated notification sources are
explicitly ignored so a Bluetooth disconnect can never be rendered as a chat
message.

Notification access is disabled by default. The platform adapter starts only
after the user enables notifications in Settings; this keeps macOS private
database reads and Windows capability prompts explicit. The shared permission
policy never prompts at startup, prompts at most once and then directs a denied
user to System Settings. See [`PERMISSIONS.md`](PERMISSIONS.md).

## macOS

The macOS adapter reads the user's local Notification Center database at:

```text
~/Library/Group Containers/group.com.apple.usernoted/db2/db
```

It joins `record` rows with `app.identifier`, decodes the stored Apple binary
property list, and reads the request title/body. Reads are read-only and are
polled once per second. The database is private Apple storage and can be
unavailable under sandboxing or TCC policy; the shell then degrades to no
notification card instead of guessing at another app's state. If the database is
not readable, grant Full Disk Access to Qiyu in System Settings.

The app icon is loaded from the owning application bundle. The banner remains
visible until it is clicked. Clicking the card opens the source app and removes
that item; clicking the close control removes it without opening the app. The
queue is persisted at:

```text
~/Library/Application Support/QiyuNext/notifications.json
```

## Windows

The Windows adapter uses `UserNotificationListener` from the Windows SDK. It
reads Toast notifications, filters WeChat/QQ/WeCom display names or app ids, and
maps the first text element to the title and the remaining text to the body.
Opening an item launches its app through `explorer.exe shell:AppsFolder\<AUMID>`.
Dismissing an item removes it from both the Qiyu queue and the system listener
when that API is available.

The listener is a restricted Windows capability. A packaged identity with the
`userNotificationListener` capability is required for reliable runtime access;
the current WPF build remains a source-compiled best-effort adapter until the
package/installer work in I07. It never requests permission repeatedly: access
is requested once, and denied access disables the adapter for that run.

The queue is persisted at:

```text
%LOCALAPPDATA%\QiyuNext\notifications.json
```

## Privacy and do not disturb

The collapsed island displays the source app and unread count of the filtered
queue. The compact summary receives neither sender nor message body. Clicking
the banner still opens the source app. A drag temporarily hides the banner and
preserves the queue.

The settings window exposes:

- Enable notifications
- Full preview
- Title only
- App name only
- Do not disturb

`Full preview` uses an 84-point banner for a title and body. A single visible
line uses 64 points. `Title only` omits the body. `App name only` uses a
generic new-message label and omits both private fields. The banner follows
the dock edge and only its rounded silhouette accepts clicks. Do Not Disturb suppresses normal and low-priority cards while allowing
high-priority chat alerts. The source app name may remain visible as the
persistent chat identity.

Notification bodies and message text are never included in diagnostics or debug
logs. The optional debug log records only source ids and notification ids.

## Verification

```bash
./scripts/macos-notification-fixture.sh
./scripts/macos-notification-regression.sh
./scripts/macos-smoke.sh
DOTNET_CLI_HOME="$PWD/work/dotnet-home" \
  work/dotnet/dotnet build platforms/windows/QiyuNext.sln \
  -c Release -p:Platform=x64
```

The macOS fixture uses a deterministic WeChat snapshot. The Windows adapter is
compiled here but requires a packaged Windows runtime for capability and
end-to-end notification-listener validation.
