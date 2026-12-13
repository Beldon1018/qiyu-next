# Contributing to Qiyu Next

Qiyu Next is a clean-room native desktop project. Contributions must not copy
source code, assets, private data, or undocumented protocols from the legacy
project. Implement behavior from written specifications, tests, and public APIs.

## Development

1. Read [`AGENTS.md`](AGENTS.md) if present, plus [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md).
2. Keep platform-specific behavior in `platforms/`; shared geometry and domain
   logic belong in `crates/qiyu-core`.
3. Add tests for every new contract, transition, parser, and boundary.
4. Run the relevant checks before opening a pull request:

```bash
./scripts/check.sh
./scripts/macos-smoke.sh
DOTNET_CLI_HOME="$PWD/work/dotnet-home" \
  work/dotnet/dotnet build platforms/windows/QiyuNext.sln \
  -c Release -p:Platform=x64 --no-restore
```

## Commit sign-off

This project uses the Developer Certificate of Origin (DCO). Every commit must
contain a `Signed-off-by` trailer certifying that you have the right to submit
the contribution:

```text
Signed-off-by: Your Name <you@example.com>
```

Use `git commit -s` to add the trailer automatically. See [`DCO`](DCO).

## Pull requests

Keep changes focused, include the evidence used to verify them, and state any
platform or hardware that could not be exercised. Do not claim a Windows or
macOS native check passed merely because a cross-build succeeded.

## Security and privacy

Do not attach tokens, credentials, private messages, raw notification content,
full home paths, or unredacted diagnostic bundles to issues or pull requests.
Follow [`SECURITY.md`](SECURITY.md) for vulnerability reports.
