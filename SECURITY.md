# Security Policy

## Reporting a vulnerability

Please do not open a public issue for a vulnerability. Contact the maintainer
listed in [`MAINTAINERS.md`](MAINTAINERS.md) privately with:

- affected version and platform
- a short reproduction
- expected and actual behavior
- whether credentials, local files, notifications, or media metadata are involved

Do not include secrets or private data. A proof of concept is welcome if it is
minimal and safe.

## Supported versions

Security fixes target the latest tagged release and `main`. Development builds
are unsigned unless the release notes explicitly say otherwise.

## Project boundaries

Qiyu Next uses best-effort private MediaRemote APIs on macOS and public Windows
SMTC APIs on Windows. Reports about undocumented platform behavior should
include the OS build, player version, and whether Accessibility or Screen
Recording permission was granted.
