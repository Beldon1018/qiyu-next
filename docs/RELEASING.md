# Packaging and releases

## macOS Universal app

Build both Rust targets and combine the static libraries with `lipo`, then build
the Swift release executable for both architectures:

```bash
./platforms/macos/scripts/build-universal-app.sh
```

The output is `outputs/release/<version>/macos-universal/QiyuNext.app`. The
script verifies:

- Mach-O architectures `x86_64` and `arm64`
- minimum macOS version `13.0`
- application bundle signature
- bundled font resources

The current community build is ad-hoc signed. Developer ID signing and
notarization remain I02/I03 and require repository credentials.

## macOS DMG

```bash
./platforms/macos/scripts/build-dmg.sh
```

The compressed UDIF disk image is written to:

```text
outputs/release/<version>/QiyuNext-<version>-macos-universal.dmg
```

It contains `Qiyu Next.app` and an Applications shortcut. The script verifies
the image and generates a SHA-256 sidecar. The image is ad-hoc signed until the
Developer ID/notarization work is completed.

## Windows portable ZIP

On Windows:

```powershell
./platforms/windows/scripts/package-portable.ps1 -Version 0.1.0
```

The script builds the Rust DLL, publishes a self-contained `win-x64` WPF app,
and creates:

```text
outputs/release/<version>/QiyuNext-<version>-windows-x64.zip
outputs/release/<version>/QiyuNext-<version>-windows-x64.zip.sha256
```

The ZIP includes the executable, .NET runtime, `qiyu_ffi.dll`, licenses, SBOM and
portable launch notes. It does not require a separate .NET installation. Current
builds are unsigned until I08 code signing is available.

## Windows MSIX

On a Windows machine with the Windows SDK:

```powershell
./platforms/windows/installer/msix/build-msix.ps1 -Version 0.1.0
```

The script stages the portable output, writes a full-trust desktop manifest,
packs the MSIX with `MakeAppx.exe`, and writes a SHA-256 sidecar. The development
publisher string is not a production signing identity; installation requires a
certificate trusted by the target device.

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
