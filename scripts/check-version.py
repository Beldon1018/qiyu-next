#!/usr/bin/env python3
"""Keep the release version consistent across native project files."""

from __future__ import annotations

import argparse
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]


def read_version() -> str:
    text = (ROOT / "Cargo.toml").read_text(encoding="utf-8")
    match = re.search(r'^version\s*=\s*"([^"]+)"', text, re.MULTILINE)
    if not match:
        raise SystemExit("Cargo.toml is missing a workspace version")
    return match.group(1)


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--tag", help="optional v-prefixed release tag")
    args = parser.parse_args()
    version = read_version()

    csproj = (ROOT / "platforms/windows/src/Qiyu.App/Qiyu.App.csproj").read_text(
        encoding="utf-8"
    )
    project_version = re.search(r"<Version>([^<]+)</Version>", csproj)
    file_version = re.search(r"<FileVersion>([^<]+)</FileVersion>", csproj)
    if not project_version or project_version.group(1) != version:
        raise SystemExit(f"Qiyu.App.csproj Version does not match {version}")
    if not file_version or not file_version.group(1).startswith(version + "."):
        raise SystemExit(f"Qiyu.App.csproj FileVersion does not match {version}")

    if args.tag is not None and args.tag != f"v{version}":
        raise SystemExit(f"tag {args.tag} does not match v{version}")
    print(f"QIYU_VERSION_OK {version}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
