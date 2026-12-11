# macOS Shell

This is a Swift Package executable using AppKit. It intentionally avoids an
Xcode project in the foundation so it can be built with command-line tools.

```bash
./scripts/build-app.sh
open .build/QiyuNext.app
```

The shell links `libqiyu_ffi.a` from `Vendor/QiyuCore`. The Rust build script
copies the library and public header before Swift builds.

## Dock smoke test

```bash
QIYU_DOCK=bottom .build/QiyuNext.app/Contents/MacOS/QiyuNext
QIYU_DOCK=left .build/QiyuNext.app/Contents/MacOS/QiyuNext
QIYU_DOCK=right .build/QiyuNext.app/Contents/MacOS/QiyuNext
```
