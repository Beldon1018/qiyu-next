# App State Protocol

`qiyu-core::app_state` is the platform-neutral command, event and snapshot
contract for the desktop shell. The current schema version is `1`.

## Snapshot

The snapshot carries:

- `revision` — monotonically increasing after every applied command
- `runState` — starting, running, suspended, stopping, stopped or failed
- `selectedModule` and ordered `modules`
- per-module lifecycle (`dormant`, `active`, `suspended`, `disposed`, `failed`)
- presentation state (`collapsed`, `expanding`, `expanded`, `collapsing`)
- keyboard mode and the optional cancellable async command reservation

## Command flow

```text
native input → AppCommandRequest → AppStateMachine → AppCommandResponse
                                                   ├─ next snapshot
                                                   ├─ events
                                                   └─ contiguous patch
```

Commands are rejected without changing the revision when the state transition,
module, revision guard, cancellation token or request shape is invalid.

## Incremental patches

`AppSnapshotPatch` has `baseRevision`, `revision` and optional changed fields.
It can only apply when `baseRevision == snapshot.revision` and
`revision == baseRevision + 1`. Stale or out-of-order patches are rejected.

## Async cancellation

`beginAsync` reserves a cancellable command ID while the shell is performing
network or native work. `cancel` succeeds only for a matching cancellable
reservation; `finishAsync` clears it on completion. This prevents a late
network result from being applied to a newer UI state.

## FFI

The C ABI exposes:

```c
char *qiyu_app_snapshot_json(void);
char *qiyu_app_command_json(const char *snapshot_json, const char *request_json);
char *qiyu_app_patch_json(const char *snapshot_json, const char *patch_json);
```

All returned strings are owned by the caller and must be released with
`qiyu_string_free`.
