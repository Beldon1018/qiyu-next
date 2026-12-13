#!/usr/bin/env python3
"""Create the small JSON document consumed by the native update check."""

from __future__ import annotations

import argparse
import hashlib
import json
from pathlib import Path


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--version", required=True)
    parser.add_argument("--artifact", required=True, type=Path)
    parser.add_argument("--url", required=True)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--notes", default="")
    args = parser.parse_args()
    if not args.artifact.is_file():
        raise SystemExit(f"artifact does not exist: {args.artifact}")
    digest = hashlib.sha256(args.artifact.read_bytes()).hexdigest()
    args.output.write_text(
        json.dumps(
            {
                "version": args.version,
                "url": args.url,
                "notes": args.notes,
                "sha256": digest,
                "size": args.artifact.stat().st_size,
            },
            indent=2,
        )
        + "\n",
        encoding="utf-8",
    )
    print(f"QIYU_UPDATE_MANIFEST_OK {args.output}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
