# Dependency and release integrity

## Cargo deny policy

`deny.toml` is the release gate for the Rust workspace:

```bash
./scripts/dependency-audit.sh
```

It checks advisories, crate bans, SPDX license requirements and registry
sources. Unknown registries and Git sources are denied. Wildcard dependencies
are denied, including workspace path dependencies without an explicit version.

Allowed licenses are intentionally limited to OSI/FSF-compatible licenses used
by the current Cargo.lock:

- 0BSD
- Apache-2.0 and Apache-2.0 WITH LLVM-exception
- BSD-3-Clause
- BSL-1.0
- MIT
- Unicode-3.0
- Unlicense
- Zlib

Any new license must be reviewed and added explicitly.

### Advisory exception

`RUSTSEC-2026-0543` marks `chrono` as unmaintained. It is a transitive dependency
of the current `imap` connector; Qiyu does not use it for authentication or
cryptography. The exception is explicit and reasoned in `deny.toml`. Replacing
the connector is tracked as dependency work; the exception must be removed once
the IMAP stack no longer pulls in `chrono`.

The older bundled SQLite vulnerability `RUSTSEC-2026-0459` was fixed by moving
`qiyu-storage` to `rusqlite 0.44` with bundled SQLite 3.54+ on both platforms.

## CycloneDX SBOM

The committed SBOM is deterministic and generated from `cargo metadata --locked`
plus SHA-256 checksums from `Cargo.lock`:

```bash
python3 scripts/generate_sbom.py
python3 scripts/generate_sbom.py --check
```

The output is [`../sbom/qiyu-next.cdx.json`](../sbom/qiyu-next.cdx.json), using
CycloneDX 1.5. It contains every locked Cargo package, purl, SPDX license
expression, SHA-256 checksum and dependency edge. The serial number is derived
from the workspace version and Cargo.lock digest, so it is reproducible without
a timestamp.

CI fails when `Cargo.lock` changes without regenerating the committed SBOM. The
SBOM is uploaded as a release artifact by the supply-chain workflow.

## Update package integrity

Release metadata is validated by shared Rust code before the native shells show
an update action:

- semantic version
- allowlisted HTTPS update host
- maximum notes and manifest size
- valid SHA-256 when supplied
- direct package URLs (`.dmg`, `.pkg`, `.zip`, `.exe`, `.msi`, `.msix`, `.appx`,
  `.tar.gz`, `.tgz`, `.7z`) require SHA-256
- optional package size must be positive and no larger than 4 GiB

A GitHub release page does not require a digest because no package is downloaded
from that URL. A direct artifact manifest looks like:

```json
{
  "version": "0.2.0",
  "url": "https://github.com/example/qiyu/releases/download/v0.2.0/Qiyu.dmg",
  "sha256": "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef",
  "size": 123456789,
  "notes": "Release notes"
}
```

Automatic package download and signature enforcement remain part of I09. H10
guarantees that a future downloader receives a hash-validated manifest instead
of trusting an arbitrary URL.

## Verification

```bash
./scripts/dependency-audit.sh
python3 scripts/generate_sbom.py --check
cargo test --locked -p qiyu-core -p qiyu-ffi
dotnet run --project platforms/windows/tests/PermissionSmoke -c Release
```

CI runs the audit on every push and pull request and uploads the SBOM artifact.
