#!/usr/bin/env python3
"""Unity project integrity checks. No Unity, no license, no dependencies.

Run from anywhere in the repo:  python3 tools/check_project.py
Looks at tracked files plus new files git does not ignore, reports every
problem it finds, and exits 1 if there is any.
"""

from __future__ import annotations

import json
import re
import subprocess
import sys
from collections import defaultdict
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path, PurePosixPath

# Third-party code: may ship without .meta files. Every other rule still applies.
MISSING_META_EXEMPT = ("Assets/Packages/",)

GENERATED = re.compile(r"^(library|temp|logs|obj|builds?|usersettings)/", re.IGNORECASE)
CONFLICT = re.compile(rb"^(?:<{7}|>{7})(?: |\r?$)", re.MULTILINE)
GUID = re.compile(rb"^guid: ([0-9a-f]{32})\s*$", re.MULTILINE)
NETWORK_PREFABS = "Assets/DefaultNetworkPrefabs.asset"
NETWORK_OBJECT = b"guid: d5a57f767e5e46a458fc5d3c628d0cbb"  # script of Netcode's NetworkObject
SCENE = re.compile(r"^\s*path: (.+?)\s*\n\s*guid: ([0-9a-f]{32})", re.MULTILINE)


def git_files(root: Path, *args: str) -> set[str]:
    out = subprocess.run(
        ["git", "-C", str(root), "ls-files", "-z", *args], check=True, capture_output=True
    ).stdout
    return {name for name in out.decode("utf-8").split("\0") if name}


def unity_ignores(path: str) -> bool:
    """Unity does not import these names, so they need no .meta."""
    return any(
        part.startswith(".") or part.endswith("~") or part.lower() == "cvs"
        for part in PurePosixPath(path).parts
    ) or path.lower().endswith(".tmp")


def check_metas(files: set[str]) -> list[str]:
    metas = {f for f in files if f.startswith("Assets/") and f.endswith(".meta")}
    assets = {f for f in files if f.startswith("Assets/")} - metas
    # Folders need a .meta too; git only knows the ones that contain a file.
    for path in list(assets | metas):
        for parent in PurePosixPath(path).parents:
            if str(parent) not in ("Assets", "."):
                assets.add(str(parent))
    problems = [
        f"missing meta: {a}"
        for a in assets
        if f"{a}.meta" not in metas and not unity_ignores(a) and not a.startswith(MISSING_META_EXEMPT)
    ]
    problems += [f"orphan meta: {m}" for m in metas if m.removesuffix(".meta") not in assets]
    return problems


def check_guids(guids: dict[str, str | None]) -> list[str]:
    owners = defaultdict(list)
    for meta, guid in guids.items():
        owners[guid].append(meta)
    problems = [f"meta without a guid: {m}" for m in owners.pop(None, [])]
    problems += [
        f"duplicate guid {guid}: {', '.join(sorted(metas))}"
        for guid, metas in owners.items()
        if len(metas) > 1
    ]
    return problems


def check_scenes(root: Path, files: set[str], guids: dict[str, str | None]) -> list[str]:
    settings = (root / "ProjectSettings/EditorBuildSettings.asset").read_text(encoding="utf-8")
    problems = []
    for path, guid in SCENE.findall(settings):
        if path not in files:
            problems.append(f"build settings list a scene that does not exist: {path}")
        elif guids.get(f"{path}.meta") != guid:
            problems.append(f"build settings guid does not match the scene's meta: {path}")
    return problems


def check_packages(root: Path) -> list[str]:
    def dependencies(name: str) -> dict:
        return json.loads((root / "Packages" / name).read_text(encoding="utf-8"))["dependencies"]

    try:
        manifest, lock = dependencies("manifest.json"), dependencies("packages-lock.json")
    except (OSError, ValueError, KeyError) as error:
        return [f"cannot read Packages/manifest.json or packages-lock.json: {error!r}"]

    problems = []
    for name, version in manifest.items():
        locked = lock.get(name)
        if locked is None:
            problems.append(f"in manifest.json but not in packages-lock.json: {name}")
        elif locked["source"] != "embedded" and locked["version"] != version:
            problems.append(
                f"package version differs: {name} manifest {version}, lock {locked['version']}"
            )
    problems += [
        f"direct dependency in packages-lock.json but not in manifest.json: {name}"
        for name, entry in lock.items()
        if entry["depth"] == 0 and entry["source"] != "embedded" and name not in manifest
    ]
    return problems


def check_network_prefabs(root: Path, files: set[str], guids: dict[str, str | None]) -> list[str]:
    """Netcode adds a missing prefab by itself, but only on a fresh import. Players compare this list
    when they connect, so two builds of the same commit could then refuse each other."""
    listed = (root / NETWORK_PREFABS).read_text(encoding="utf-8")
    return [
        f"prefab with a NetworkObject is not in {NETWORK_PREFABS}: {f}"
        for f in files
        if f.startswith("Assets/") and f.endswith(".prefab")
        and NETWORK_OBJECT in (root / f).read_bytes()
        and f"guid: {guids.get(f + '.meta')}" not in listed
    ]


def scan(root: Path, path: str) -> tuple[str, bool, str | None]:
    """Read one file once: does it hold conflict markers, and which guid (metas only)?"""
    data = (root / path).read_bytes()
    is_text = b"\0" not in data[:8192]
    guid = GUID.search(data) if path.endswith(".meta") else None
    return path, bool(is_text and CONFLICT.search(data)), guid.group(1).decode() if guid else None


def main() -> int:
    root = Path(
        subprocess.run(
            ["git", "rev-parse", "--show-toplevel"],
            cwd=Path(__file__).parent, check=True, capture_output=True, text=True,
        ).stdout.strip()
    )
    tracked = git_files(root)
    files = {
        f for f in tracked | git_files(root, "--others", "--exclude-standard") if (root / f).is_file()
    }

    problems = [f"generated file is tracked: {f}" for f in tracked if GENERATED.match(f)]
    with ThreadPoolExecutor() as pool:
        project = [f for f in files if f.startswith(("Assets/", "Packages/", "ProjectSettings/"))]
        scanned = list(pool.map(lambda f: scan(root, f), project))
        guids = {f: guid for f, _, guid in scanned if f.startswith("Assets/") and f.endswith(".meta")}
        problems += [f"merge conflict marker: {f}" for f, conflicted, _ in scanned if conflicted]
        checks = [
            pool.submit(check_metas, files),
            pool.submit(check_guids, guids),
            pool.submit(check_scenes, root, files, guids),
            pool.submit(check_packages, root),
            pool.submit(check_network_prefabs, root, files, guids),
        ]
        for check in checks:
            problems += check.result()

    for problem in sorted(problems):
        print(problem)
    print(f"{len(problems)} problem(s) in {len(files)} files")
    return 1 if problems else 0


if __name__ == "__main__":
    sys.exit(main())
