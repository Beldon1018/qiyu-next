# Installers

## macOS

`platforms/macos/scripts/build-dmg.sh` builds a universal UDZO disk image with
an Applications link, checksum sidecar, and ad-hoc development signature.
Developer ID signing and notarization require credentials that are intentionally
not stored in the repository.

## Windows portable ZIP

`platforms/windows/scripts/package-portable.ps1` publishes a self-contained
win-x64 build and writes a ZIP plus SHA-256 sidecar. It is the lowest-friction
development artifact and does not require an installer runtime.

## Windows MSIX

`platforms/windows/installer/msix/build-msix.ps1` packages the portable output
with a full-trust desktop MSIX manifest. It requires the Windows SDK
(`MakeAppx.exe`). An MSIX must be signed with a certificate trusted by the
target device before installation; the development publisher string in the
template is not a production signing identity.

## Release rule

Never publish a package whose checksum does not match its sidecar. Do not
replace a signed package with an unsigned artifact under the same release name.
