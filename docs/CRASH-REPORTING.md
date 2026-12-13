# Crash Reporting

Qiyu Next does not upload crash data or diagnostics automatically. This is the
default because notification and media data can identify a user.

## Opt-in switch

Development builds may use:

```bash
QIYU_CRASH_REPORTING=1
```

The switch only enables local crash-note collection in the diagnostic bundle;
it never opens a network upload connection by itself. A future remote crash
provider must be separately documented, disabled by default, and gated by an
explicit user action.

## Manual report

1. Reproduce the failure with `QIYU_MEDIA_DEBUG=1` only when media is involved.
2. Copy or save the sanitized diagnostic bundle from About.
3. Open the beta feedback template.
4. State the exact version, OS, and reproduction steps.
