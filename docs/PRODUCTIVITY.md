# Tasks, Focus, and Wellness

## Tasks

The Tasks module is a local to-do list shared by the macOS and Windows shells.
Select Tasks with `3`, click the module, or press Space while the module is
active to open the native task sheet.

- Tasks support a title and an optional relative reminder time.
- Clicking a task row toggles completion.
- The `×` action deletes the task.
- The core scene shows up to five tasks without hiding the mascot or rail.
- Reminder labels are localized as today, tomorrow, or an explicit date.
- Due reminders are delivered once while Qiyu Next is running.

The add-task choices are:

| Choice | Due time |
| --- | --- |
| No reminder | No due time |
| In one hour | Current time + 60 minutes |
| Today at 18:00 | Next available 18:00 |
| Tomorrow at 09:00 | 09:00 the following day |

## Focus

The Focus module provides a local Pomodoro-style cycle:

- Default focus duration: 25 minutes.
- Default break duration: 5 minutes.
- Space or the center control starts and pauses the timer.
- Reset returns the module to a fresh 25-minute session.
- Completing focus automatically starts a break.
- Completing the break changes the module to the complete state.

The countdown is derived from an absolute end timestamp, so pausing, sleeping,
or restarting the app does not drift the remaining time. A completed interval
is reconciled on the next app launch.

## Wellness reminders

Settings contains independent switches for water and standing reminders.
Water defaults to 60 minutes and standing defaults to 45 minutes. Enabling a
switch starts a fresh interval instead of immediately firing an old reminder.

The shells use native notification surfaces:

- macOS: `UserNotifications`, requested only on the first reminder that needs it.
- Windows: the Qiyu notification-area balloon.

## Persistence and privacy

Data stays on the local machine:

- macOS: `~/Library/Application Support/QiyuNext/productivity.json`
- Windows: `%LOCALAPPDATA%\QiyuNext\productivity.json`

The file contains task titles, due timestamps, focus state, wellness timestamps,
and the two reminder switches. It is never uploaded. Diagnostics do not include
task titles or reminder contents.

## Verification

```sh
scripts/macos-productivity-smoke.sh
scripts/macos-productivity-regression.sh
cargo test -p qiyu-core productivity
```

The macOS smoke test covers task creation persistence, completion, deletion,
focus transitions, focus completion reminders, and JSON persistence. The visual
regression covers the populated Tasks and Focus scenes.

## Known limits

- Task editing, tags, projects, and recurring tasks are not implemented yet.
- Focus and wellness durations are fixed defaults in the UI. Test overrides are
  available through `QIYU_FOCUS_WORK_SECONDS`, `QIYU_FOCUS_BREAK_SECONDS`,
  `QIYU_WATER_INTERVAL_SECONDS`, and `QIYU_STAND_INTERVAL_SECONDS`.
- Reminders run while the app is running; they are not registered as persistent
  OS alarms after the app quits.
- Windows compiles successfully, but the new controls still need a native
  Windows runtime and installer regression pass.
