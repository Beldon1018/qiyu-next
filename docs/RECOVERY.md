# Startup and Crash Recovery

The native shell writes a small `launch-in-progress.json` marker after the
single-instance check and clears it during a normal termination. If the marker
is present on the next launch, the shell records a warning in the bounded local
diagnostic log and continues with a clean UI startup.

The marker contains only process ID, start time, and app version. It is never
uploaded. Database writes use the existing revision and rollback rules; a stale
marker does not grant permission to overwrite documents.

## Manual check

1. Start the app and force-quit it while the island is visible.
2. Start it again.
3. Confirm `launch-in-progress.json` is replaced and a recovery warning is
   written locally.
4. Quit normally and confirm the marker is removed.

macOS has `QIYU_LAUNCH_RECOVERY_SMOKE=1`; the Windows shell exercises the same
marker path in its native smoke run.
