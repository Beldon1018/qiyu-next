# Permissions

## Shared policy

Qiyu uses one shared capability protocol on macOS and Windows. Rust exposes the
decision function through `qiyu_permission_action`; native shells only provide
the platform status probe, request implementation and System Settings link.

| Status | Meaning |
| --- | --- |
| `notDetermined` | The capability has not been requested or cannot yet be queried |
| `authorized` | The feature may use the capability |
| `denied` | The user or system denied access |
| `restricted` | Policy, managed-device rules or platform limits prevent access |

The action returned by the shared policy is one of `none`, `request` or
`openSettings`.

- Startup checks always pass `userInitiated = false`, so launch can never show a
  permission prompt or open System Settings.
- The first explicit request is allowed only while the status is
  `notDetermined` and the native probe says the capability can be requested.
- The shell persists that a request was attempted. After a denial, the action
  becomes **Open System Settings** instead of prompting again.
- A restricted capability has no action and is shown as **Managed by System**.
- Automatically starting a feature never opens System Settings. The user must
  press the action in the Permissions window.

## Capabilities

| Capability | macOS | Windows |
| --- | --- | --- |
| Accessibility | AX trust for Soda Music controls | Available through UI Automation; no TCC prompt |
| Chat notifications | Read-only Notification Center database, requiring Full Disk Access | Notification Listener access |
| Reminder notifications | `UNUserNotificationCenter` alert and sound permission | Tray notification support; no runtime prompt |
| Calendar | EventKit full-access read permission | Calendar privacy/AppointmentStore access |
| Screen Recording | Window-only capture for Soda artwork | Not required for the current media adapter |
| Mail credentials | Mail account metadata plus Keychain item | Mail account metadata plus Credential Manager item |

Chat notifications and reminder notifications are separate capabilities.
Reading other apps' chat banners never grants permission to post Qiyu's own
focus, task or wellness reminders.

## User flow

**Permissions…** is available from Settings → Modules & Services and from
first-run onboarding. Each row shows the capability, its current status and one
contextual action:

- **Request Access** for a promptable `notDetermined` capability
- **Open System Settings** when macOS or Windows requires manual approval
- **Set Up Mail…** or **Fix Mail Account…** for the local mail credential
- **Enabled** once access is available
- **Managed by System** for restricted capabilities

Calendar access is requested when the user turns on **Enable calendar**.
Reminder notification access is requested when the user first enables water or
standing reminders. Accessibility and Screen Recording are requested only from
the Permissions window, because normal MediaRemote/SMTC playback does not need
them.

## Persistence and privacy

macOS stores request-attempt flags in the app's `UserDefaults` domain. Windows
stores request attempts and last known status codes in:

```text
%LOCALAPPDATA%\QiyuNext\permissions.json
```

These flags contain capability names and status codes only. They contain no
mail, notification, calendar or media content. Permission state is deliberately
excluded from portable backup files. A restored archive cannot silently grant a
capability on another machine.

The Windows permission file is best-effort local state. The operating system
remains the authority for Notification Listener, Calendar and Credential Manager
access. macOS System Settings remains the authority for TCC-protected access.

Ad-hoc development builds have a content-dependent signature. macOS may treat a
rebuild as a new Accessibility client and invalidate the previous grant. Set
`QIYU_CODESIGN_IDENTITY` to a valid local or Developer ID code-signing identity
before `build-app.sh` or `build-universal-app.sh` when testing Accessibility
across rebuilds. The default `-` fallback remains an ad-hoc build.

## Verification

```bash
./scripts/macos-permission-smoke.sh
DOTNET_CLI_HOME="$PWD/work/dotnet-home" \
  work/dotnet/dotnet run --project platforms/windows/tests/PermissionSmoke -c Release
```

The macOS test uses a mock permission probe and renders the six-capability
window without reading real calendar, notification, mail, Accessibility or
screen-capture state. The .NET test uses the same shared Rust action function
with an in-memory state store. CI runs both checks before release artifacts are
accepted.

Real-device verification still covers:

- macOS Full Disk Access, Calendar, Accessibility, Screen Recording and local
  notification approval and revocation
- Windows Notification Listener access under the eventual packaged identity
- Windows Calendar privacy changes without restarting Qiyu
- ensuring repeated Settings toggles cannot produce a second system prompt
