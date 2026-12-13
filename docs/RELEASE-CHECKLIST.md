# Release Checklist

## Before tagging

- [ ] `./scripts/check.sh` passes
- [ ] macOS visual, media, accessibility, localization and long-run smokes pass
- [ ] Windows native smoke and policy tests pass on a Windows runner
- [ ] `python3 scripts/check-version.py` passes
- [ ] update manifests have matching SHA-256 and size
- [ ] release notes state the signing/notarization status
- [ ] no unsigned artifact is presented as a signed release

## Artifacts

- [ ] Universal macOS DMG and SHA-256 sidecar
- [ ] Windows portable ZIP and SHA-256 sidecar
- [ ] Windows MSIX and SHA-256 sidecar when the SDK is available
- [ ] CycloneDX SBOM
- [ ] macOS and Windows update manifests

## Release

- [ ] Draft release contains all artifacts
- [ ] Checksums are downloadable from the same release
- [ ] A fresh install and an update from the previous version pass
- [ ] Rollback artifact remains available
- [ ] Release owner and date are recorded in `MAINTAINERS.md`
