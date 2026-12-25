#!/usr/bin/env python3
# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Build the download for one platform, as the release workflow publishes it.

Usage: python build/package.py <win-x64|linux-x64|osx-x64|osx-arm64> [--output artifacts/release] [--from FOLDER]

Windows gets a zip, Linux a tar.gz and macOS a zip with Baffleword.app. The archive's bytes depend only on the files in
it: names are sorted and every entry has the commit's time, so the same commit gives the same archive. macOS builds need
a Mac, for the icon and the signature Apple silicon asks of every program.

--from packs a finished build instead of making one, such as a game whose programs were signed since.

A Mac app is sealed as a whole, and everything beside its program must be signed code. So there the game is one program
file with its native libraries, and its art and notices are in Contents/Resources, where the game looks for them
(ShippedFiles.cs).
"""

from __future__ import annotations

import argparse
import gzip
import os
import pathlib
import plistlib
import shutil
import stat
import subprocess
import sys
import tarfile
import tempfile
import time
import zipfile

ROOT = pathlib.Path(__file__).resolve().parents[1]
PROJECT = ROOT / "src/Baffleword.App/Baffleword.App.csproj"
RUNTIMES = ("win-x64", "linux-x64", "osx-x64", "osx-arm64")
REQUIRED = (
    "LICENSE",
    "LICENSE-ASSETS.md",
    "THIRD-PARTY-NOTICES.md",
    "Licenses/FiraMono-OFL.txt",
    "Licenses/LilitaOne-OFL.txt",
    "Assets/Looks/tabletop/look.json",
    "Assets/Celebration/celebration.json",
    "Assets/Sprites/coin_spin_loop/coin_spin_loop.json",
)
PROGRAMS = {"Baffleword", "createdump"}
# The sounds and music ship inside the game's assembly; their licenses forbid shipping them as files.
FORBIDDEN = {".pdb", ".xml", ".ogg", ".oga", ".wav", ".mp3", ".flac", ".opus"}


def run(*command: str | pathlib.Path) -> str:
    return subprocess.run([str(part) for part in command], cwd=ROOT, check=True, text=True, stdout=subprocess.PIPE).stdout


def game_version() -> str:
    return run("dotnet", "msbuild", PROJECT, "-getProperty:Version").strip()


def commit_time() -> int:
    return int(os.environ.get("SOURCE_DATE_EPOCH") or run("git", "log", "-1", "--format=%ct").strip())


def publish(runtime: str, folder: pathlib.Path) -> None:
    # Restoring every platform the project names keeps the runtime packages on the versions in the lock file.
    run("dotnet", "restore", PROJECT, "--locked-mode", "-p:SelfContained=true")
    run(
        "dotnet", "publish", PROJECT, "--configuration", "Release", "--runtime", runtime, "--self-contained", "true",
        "--no-restore", "--output", folder, "-p:DebugType=None", "-p:DebugSymbols=false", "-p:ContinuousIntegrationBuild=true",
        f"-p:PublishSingleFile={'true' if is_mac(runtime) else 'false'}",
    )
    for name in ("LICENSE", "LICENSE-ASSETS.md"):
        shutil.copy2(ROOT / name, folder / name)


def check(folder: pathlib.Path, program: str) -> None:
    missing = [name for name in (program, *REQUIRED) if not (folder / name).is_file()]
    if missing:
        raise SystemExit(f"The build is missing {', '.join(missing)}.")
    loose = [path.name for path in folder.rglob("*") if path.suffix.lower() in FORBIDDEN]
    if loose:
        raise SystemExit(f"The build has files that must not ship: {', '.join(loose)}.")


def is_mac(runtime: str) -> bool:
    return runtime.startswith("osx")


def move_resources(app: pathlib.Path) -> list[pathlib.Path]:
    """Move all but the code out of the program's folder, and give the libraries and tools left beside the program."""
    programs = app / "Contents/MacOS"
    resources = app / "Contents/Resources"
    resources.mkdir()
    for path in sorted(programs.iterdir()):
        if path.is_dir() or not (path.suffix == ".dylib" or path.name in PROGRAMS):
            shutil.move(path, resources / path.name)
    loose = [path.name for path in resources.rglob("*") if path.suffix == ".dll"]
    if loose:
        raise SystemExit(f"The Mac program should hold its own code, but these are beside it: {', '.join(sorted(loose))}.")
    return sorted(path for path in programs.iterdir() if path.name != "Baffleword")


def make_mac_app(app: pathlib.Path, version: str) -> None:
    """Make the published folder a Mac app: its layout, its description, its icon and its seal."""
    if sys.platform != "darwin":
        raise SystemExit("Build the macOS download on a Mac.")
    libraries = move_resources(app)
    resources = app / "Contents/Resources"
    with tempfile.TemporaryDirectory() as temp:
        iconset = pathlib.Path(temp) / "Baffleword.iconset"
        iconset.mkdir()
        for size in (16, 32, 128, 256, 512):
            for scale in (1, 2):
                name = f"icon_{size}x{size}{'@2x' if scale == 2 else ''}.png"
                pixels = str(size * scale)
                run("sips", "-z", pixels, pixels, ROOT / "docs/assets/app-icon.png", "--out", iconset / name)
        run("iconutil", "-c", "icns", iconset, "-o", resources / "Baffleword.icns")
    with (app / "Contents/Info.plist").open("wb") as file:
        plistlib.dump(
            {
                "CFBundleExecutable": "Baffleword",
                "CFBundleIconFile": "Baffleword",
                "CFBundleIdentifier": "com.baffleword.game",
                "CFBundleName": "Baffleword",
                "CFBundlePackageType": "APPL",
                "CFBundleShortVersionString": version,
                "CFBundleVersion": version,
                "LSApplicationCategoryType": "public.app-category.word-games",
                "LSMinimumSystemVersion": "14.0",
                "NSHighResolutionCapable": True,
            },
            file,
        )
    # The app last: signing it seals its resources and records its libraries' signatures.
    for path in [*libraries, app]:
        run("codesign", "--force", "--sign", "-", path)
    run("codesign", "--verify", "--deep", "--strict", app)


def is_program(path: pathlib.Path, runtime: str) -> bool:
    return not runtime.startswith("win") and path.name in PROGRAMS


def archive(folder: pathlib.Path, target: pathlib.Path, runtime: str, when: int) -> None:
    files = sorted(path for path in folder.rglob("*") if path.is_file())
    if target.suffix == ".zip":
        moment = time.gmtime(when)[:6]
        with zipfile.ZipFile(target, "w", zipfile.ZIP_DEFLATED, compresslevel=9) as pack:
            for path in files:
                entry = zipfile.ZipInfo(path.relative_to(folder).as_posix(), moment)
                entry.create_system = 3
                mode = 0o755 if is_program(path, runtime) else 0o644
                entry.external_attr = (stat.S_IFREG | mode) << 16
                entry.compress_type = zipfile.ZIP_DEFLATED
                with path.open("rb") as source, pack.open(entry, "w") as sink:
                    shutil.copyfileobj(source, sink, 1 << 20)
        return
    with target.open("wb") as raw, gzip.GzipFile("", "wb", 9, raw, when) as zipped, tarfile.open(
        fileobj=zipped, mode="w", format=tarfile.PAX_FORMAT
    ) as pack:
        for path in files:
            entry = tarfile.TarInfo(path.relative_to(folder).as_posix())
            entry.size = path.stat().st_size
            entry.mtime = when
            entry.mode = 0o755 if is_program(path, runtime) else 0o644
            with path.open("rb") as source:
                pack.addfile(entry, source)


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("runtime", choices=RUNTIMES)
    parser.add_argument("--output", type=pathlib.Path, default=ROOT / "artifacts/release")
    parser.add_argument("--from", dest="finished", type=pathlib.Path)
    options = parser.parse_args()
    runtime = options.runtime
    output = options.output.resolve()

    version = game_version()
    when = commit_time()
    stage = output / f"stage-{runtime}"
    if stage.exists():
        shutil.rmtree(stage)
    mac = is_mac(runtime)
    app = stage / "Baffleword.app"
    folder = app / "Contents/MacOS" if mac else stage / "Baffleword"
    folder.mkdir(parents=True)

    if options.finished:
        shutil.copytree(options.finished, folder, dirs_exist_ok=True)
    else:
        publish(runtime, folder)
    check(folder, "Baffleword.exe" if runtime.startswith("win") else "Baffleword")
    if mac:
        make_mac_app(app, version)
    names = {"win-x64": "windows-x64.zip", "linux-x64": "linux-x64.tar.gz", "osx-x64": "macos-intel.zip", "osx-arm64": "macos-apple-silicon.zip"}
    target = output / f"Baffleword-{names[runtime]}"
    archive(stage, target, runtime, when)
    print(f"{target} ({target.stat().st_size / 1_000_000:.0f} MB, version {version})")


if __name__ == "__main__":
    main()
