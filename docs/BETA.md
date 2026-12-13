# Beta Plan

## Audience

Beta builds are for users who accept unsigned/ad-hoc development packages and
can report the exact OS, player, display layout, and permission state.

## Intake

Use the Beta Feedback issue template. Include the diagnostic bundle only after
reviewing it for private data. Do not paste credentials or raw message content.

## Exit criteria

- At least one macOS and one Windows install/update cycle passes
- Media controls pass on the user's active player or the limitation is documented
- No startup loop, permission prompt loop, or unrecoverable migration failure
- Crash-report opt-in behavior is verified
- Known blockers are recorded in the release notes

## Rollback

Keep the previous DMG/ZIP and checksum. If an update fails verification, do not
install it. Use the previous package and attach the failing diagnostic report to
the beta issue.
