#!/usr/bin/env python3
"""Generate a deterministic CycloneDX 1.5 SBOM from locked Cargo metadata."""

from __future__ import annotations

import argparse
import hashlib
import json
import subprocess
import sys
import uuid
from pathlib import Path
from urllib.parse import quote

ROOT = Path(__file__).resolve().parent.parent
DEFAULT_OUTPUT = ROOT / "sbom" / "qiyu-next.cdx.json"
NAMESPACE = uuid.UUID("f2f9a2ab-69e4-49a6-b805-e224cc41e30d")


def run_metadata() -> dict:
    result = subprocess.run(
        ["cargo", "metadata", "--locked", "--format-version", "1", "--all-features"],
        cwd=ROOT,
        check=True,
        capture_output=True,
        text=True,
    )
    return json.loads(result.stdout)


def lock_checksums() -> dict[tuple[str, str], str]:
    checksums: dict[tuple[str, str], str] = {}
    name = None
    version = None
    for line in (ROOT / "Cargo.lock").read_text(encoding="utf-8").splitlines():
        if line == "[[package]]":
            name = None
            version = None
            continue
        if line.startswith("name = "):
            name = line.split("=", 1)[1].strip().strip('"')
        elif line.startswith("version = "):
            version = line.split("=", 1)[1].strip().strip('"')
        elif line.startswith("checksum = ") and name and version:
            checksums[(name, version)] = line.split("=", 1)[1].strip().strip('"')
    return checksums


def normalized_license(value: str | None) -> str | None:
    if not value:
        return None
    # Some crates still use slash-separated dual-license shorthand.
    expression = " OR ".join(part.strip() for part in value.split("/") if part.strip())
    if "/" in expression:
        raise ValueError(f"invalid SPDX expression: {value}")
    return expression


def bom_ref(package: dict) -> str:
    return f"pkg:cargo/{quote(package['name'])}@{quote(package['version'])}"


def component(package: dict, checksums: dict[tuple[str, str], str]) -> dict:
    value = {
        "type": "library",
        "bom-ref": bom_ref(package),
        "name": package["name"],
        "version": package["version"],
        "purl": bom_ref(package),
    }
    license_expression = normalized_license(package.get("license"))
    if license_expression:
        value["licenses"] = [{"expression": license_expression}]
    checksum = checksums.get((package["name"], package["version"]))
    if checksum:
        value["hashes"] = [{"alg": "SHA-256", "content": checksum}]
    properties = []
    if package.get("source"):
        properties.append({"name": "cdx:rust:cargo:source", "value": package["source"]})
    if package.get("repository"):
        value["externalReferences"] = [{"type": "website", "url": package["repository"]}]
    if properties:
        value["properties"] = properties
    return value


def generate() -> dict:
    metadata = run_metadata()
    checksums = lock_checksums()
    packages = {package["id"]: package for package in metadata["packages"]}
    workspace_ids = set(metadata["workspace_members"])
    if not workspace_ids:
        raise RuntimeError("workspace has no members")
    version = packages[sorted(workspace_ids)[0]]["version"]
    workspace_components = [component(packages[item], checksums) for item in sorted(workspace_ids)]
    components = [component(package, checksums) for package in metadata["packages"]]
    components.sort(key=lambda item: (item["name"].lower(), item["version"], item["bom-ref"]))
    workspace_components.sort(key=lambda item: item["name"])

    dependencies = []
    for node in sorted(metadata.get("resolve", {}).get("nodes", []), key=lambda item: item["id"]):
        package = packages.get(node["id"])
        if package is None:
            continue
        dependencies.append(
            {
                "ref": bom_ref(package),
                "dependsOn": sorted(
                    {
                        bom_ref(packages[dep["pkg"]])
                        for dep in node.get("deps", [])
                        if dep.get("pkg") in packages
                    }
                ),
            }
        )

    resolved = metadata.get("resolve", {})
    root_id = resolved.get("root")
    if root_id and root_id in packages:
        root_ref = bom_ref(packages[root_id])
        root_name = packages[root_id]["name"]
    else:
        root_ref = "pkg:cargo/qiyu-next-workspace@{}".format(quote(version))
        root_name = "qiyu-next-workspace"

    lock_digest = hashlib.sha256((ROOT / "Cargo.lock").read_bytes()).hexdigest()
    serial = uuid.uuid5(NAMESPACE, f"{root_name}:{version}:{lock_digest}")
    dependencies.append(
        {
            "ref": root_ref,
            "dependsOn": sorted(item["bom-ref"] for item in workspace_components),
        }
    )
    dependencies.sort(key=lambda item: item["ref"])

    return {
        "bomFormat": "CycloneDX",
        "specVersion": "1.5",
        "serialNumber": f"urn:uuid:{serial}",
        "version": 1,
        "metadata": {
            "tools": {
                "components": [
                    {
                        "type": "application",
                        "name": "qiyu-next-sbom-generator",
                        "version": "1",
                    }
                ]
            },
            "component": {
                "type": "application",
                "bom-ref": root_ref,
                "name": root_name,
                "version": version,
                "licenses": [{"expression": "MIT OR Apache-2.0"}],
            },
        },
        "components": components,
        "dependencies": dependencies,
    }


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path, default=DEFAULT_OUTPUT)
    parser.add_argument("--check", action="store_true")
    args = parser.parse_args()
    generated = generate()
    encoded = json.dumps(generated, ensure_ascii=False, indent=2) + "\n"
    if args.check:
        if not args.output.exists():
            print(f"missing SBOM: {args.output}", file=sys.stderr)
            return 1
        if args.output.read_text(encoding="utf-8") != encoded:
            print(f"stale SBOM: {args.output}", file=sys.stderr)
            return 1
        print(f"SBOM_OK {args.output} components={len(generated['components'])}")
        return 0
    args.output.parent.mkdir(parents=True, exist_ok=True)
    args.output.write_text(encoded, encoding="utf-8")
    print(f"SBOM_OK {args.output} components={len(generated['components'])}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
