# Packaging and releases

## Unified desktop shell (Windows + macOS)

The default shipping UI on both platforms is the shared Rust + egui shell in
`platforms/windows-shell/`.

### macOS Universal app / DMG / ZIP

Requires macOS 13+, Rust stable with `x86_64-apple-darwin` and
`aarch64-apple-darwin`, and Xcode command-line tools:

```bash
zsh scripts/package-macos-shell.sh 0.1.0-shell3
```

The script builds the universal `qiyu-ffi` dynamic library, builds both shell
architectures, and writes under `outputs/release/<version>/macos-universal/`:

- `QiyuNext.app` (contains `Contents/Frameworks/libqiyu_ffi.dylib`)
- `QiyuNext-<version>-macos-universal.dmg`
- `QiyuNext-<version>-macos-universal.zip`
- `SHA256SUMS-macos.txt` and the ZIP `.sha256` sidecar

It verifies the Universal architectures, `@rpath/libqiyu_ffi.dylib` linkage,
and the ad-hoc/delegated code signature. Developer ID signing and notarization
still require repository credentials. The legacy Swift app under
`platforms/macos` is kept for reference only.

### Windows portable ZIP

On Windows:

```powershell
./scripts/package-windows-shell.ps1 -Version 0.1.0-shell3 -Build -FastRelease
```

This produces `outputs/release/<version>/windows-x64/publish/` and
`QiyuNext-<version>-windows-x64.zip` with `qiyu.exe`, `qiyu_ffi.dll`, licenses,
SBOM and portable notes. The legacy WPF/MSIX flow remains in
`platforms/windows` as reference.

## GitHub Actions

[`.github/workflows/release.yml`](../.github/workflows/release.yml) runs on pushes
to `main`, tag pushes matching `v*`, and manual dispatch.

- Every run builds and uploads Universal DMG and Windows ZIP artifacts.
- Tag runs also generate macOS and Windows update manifests from the verified
  artifacts and attach them to the draft release.
- A tag whose name differs from `v<Cargo workspace version>` fails the draft
  release job.
- Matching tags create or update a **draft** GitHub Release and attach DMG, ZIP,
  SHA-256 sidecars and the CycloneDX SBOM.
- No automatic publication happens until signing/notarization and the release
  checklist are complete.

## Current signing limitations

The following remain blocked on external credentials or installer work:

- Apple Developer ID Application certificate
- Apple notarization credentials and stapling
- Windows Authenticode certificate
- final public v0.1.0 release approval

A SHA-256 sidecar is integrity metadata, not a substitute for publisher
signatures. Release notes must state that unsigned builds are development
artifacts.
