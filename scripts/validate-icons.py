#!/usr/bin/env python3
"""Validate the shared icon source set without raster dependencies."""

from __future__ import annotations

from pathlib import Path
import sys

ROOT = Path(__file__).resolve().parents[1]
ICONS = ROOT / "assets/icons"
EXPECTED = {
    "bell", "calendar", "chevron-down", "copy", "external", "focus", "mail",
    "music", "next", "pause", "pin", "play", "plus", "previous", "refresh",
    "settings", "shelf", "sun", "tasks", "today", "trash", "volume", "wireless",
}


def main() -> int:
    found = {path.stem for path in ICONS.glob("*.svg")}
    missing = EXPECTED - found
    extra = found - EXPECTED
    if missing or extra:
        print(f"missing={sorted(missing)} extra={sorted(extra)}", file=sys.stderr)
        return 1
    for name in sorted(EXPECTED):
        text = (ICONS / f"{name}.svg").read_text(encoding="utf-8")
        if 'viewBox="0 0 24 24"' not in text:
            print(f"{name}: expected 24x24 viewBox", file=sys.stderr)
            return 1
        if "currentColor" not in text:
            print(f"{name}: expected semantic currentColor", file=sys.stderr)
            return 1
    print(f"QIYU_ICONS_OK {len(EXPECTED)}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
