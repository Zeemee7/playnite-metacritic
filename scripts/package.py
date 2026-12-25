#!/usr/bin/env python3
"""Builds a Playnite .pext package from the compiled plugin output."""

from __future__ import annotations

import argparse
import re
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
PLUGIN_DIR = ROOT / "src" / "MetacriticScore.Plugin"
DEFAULT_MANIFEST = PLUGIN_DIR / "extension.yaml"
VERSION_PATTERN = re.compile(r"^\d+(?:\.\d+){1,3}$")
REQUIRED_MANIFEST_KEYS = ("Id", "Name", "Author", "Version", "Module", "Type", "Icon")


def render_manifest(manifest_text: str, version: str) -> str:
    """Returns the manifest with the Version property replaced by version."""
    version_lines = re.findall(r"^Version:.*$", manifest_text, flags=re.MULTILINE)
    if len(version_lines) != 1:
        raise ValueError("extension.yaml must contain exactly one top-level Version line")
    return re.sub(
        r"^Version:.*$",
        f"Version: {version}",
        manifest_text,
        count=1,
        flags=re.MULTILINE,
    )


def validate_manifest(manifest_text: str, expected_version: str) -> None:
    values: dict[str, str] = {}
    for key in REQUIRED_MANIFEST_KEYS:
        match = re.search(rf"^{key}:\s*(.+?)\s*$", manifest_text, flags=re.MULTILINE)
        if not match:
            raise ValueError(f"extension.yaml is missing required property '{key}'")
        values[key] = match.group(1).strip()

    if not VERSION_PATTERN.match(values["Version"]):
        raise ValueError(f"Invalid manifest version '{values['Version']}'")
    if values["Version"] != expected_version:
        raise ValueError("Manifest version does not match the requested package version")
    if values["Name"] != "Metacritic Score":
        raise ValueError("Manifest Name must be 'Metacritic Score'")
    if values["Author"] != "Simon Erhardt":
        raise ValueError("Manifest Author must be 'Simon Erhardt'")
    if values["Type"] != "MetadataProvider":
        raise ValueError("Manifest Type must be 'MetadataProvider'")
    if values["Module"] != "MetacriticScore.Plugin.dll":
        raise ValueError("Manifest Module must be 'MetacriticScore.Plugin.dll'")
    if values["Icon"] != "icon.png":
        raise ValueError("Manifest Icon must be 'icon.png'")


def build_package(
    version: str,
    configuration: str = "Release",
    output_dir: Path | None = None,
    build_dir: Path | None = None,
    manifest_path: Path | None = None,
) -> Path:
    if not VERSION_PATTERN.match(version):
        raise ValueError(
            f"Invalid package version '{version}'. Expected a .NET-style version such as 20261218.230055.0.0."
        )

    build_dir = build_dir or PLUGIN_DIR / "bin" / configuration / "net462"
    manifest_path = manifest_path or DEFAULT_MANIFEST
    output_dir = output_dir or ROOT / "dist"

    if not build_dir.is_dir():
        raise FileNotFoundError(f"Build directory not found: {build_dir}")
    if not manifest_path.is_file():
        raise FileNotFoundError(f"Manifest not found: {manifest_path}")

    manifest_text = render_manifest(manifest_path.read_text(encoding="utf-8"), version)
    validate_manifest(manifest_text, version)

    required_files = {
        "MetacriticScore.Plugin.dll": build_dir / "MetacriticScore.Plugin.dll",
        "MetacriticScore.Core.dll": build_dir / "MetacriticScore.Core.dll",
        "icon.png": build_dir / "icon.png",
    }
    missing = [name for name, path in required_files.items() if not path.is_file()]
    if missing:
        raise FileNotFoundError(f"Missing plugin build files: {', '.join(missing)}")

    optional_files = {
        "MetacriticScore.Plugin.pdb": build_dir / "MetacriticScore.Plugin.pdb",
        "MetacriticScore.Core.pdb": build_dir / "MetacriticScore.Core.pdb",
    }

    output_dir.mkdir(parents=True, exist_ok=True)
    output_path = output_dir / f"MetacriticScore_{version}.pext"
    if output_path.exists():
        output_path.unlink()

    with zipfile.ZipFile(output_path, "w", compression=zipfile.ZIP_DEFLATED) as archive:
        archive.writestr("extension.yaml", manifest_text)
        for name, path in required_files.items():
            if name != "icon.png":
                archive.write(path, arcname=name)
        archive.write(required_files["icon.png"], arcname="icon.png")
        for name, path in optional_files.items():
            if path.is_file():
                archive.write(path, arcname=name)

    return output_path


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--version", help="Release version; defaults to the version in extension.yaml")
    parser.add_argument("--configuration", default="Release", help="Build configuration")
    parser.add_argument("--output", default=str(ROOT / "dist"), help="Output directory")
    args = parser.parse_args(argv)

    manifest_path = DEFAULT_MANIFEST
    manifest_text = manifest_path.read_text(encoding="utf-8")
    version = args.version
    if not version:
        match = re.search(r"^Version:\s*(.+?)\s*$", manifest_text, flags=re.MULTILINE)
        if not match:
            print("error: could not determine version from extension.yaml", file=sys.stderr)
            return 1
        version = match.group(1).strip()

    try:
        output_path = build_package(
            version=version,
            configuration=args.configuration,
            output_dir=Path(args.output),
            manifest_path=manifest_path,
        )
    except (OSError, ValueError) as error:
        print(f"error: {error}", file=sys.stderr)
        return 1

    print(output_path)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
