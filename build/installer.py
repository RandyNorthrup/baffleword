#!/usr/bin/env python3
# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Build the Windows installer from a folder with the finished game.

Usage: python build/installer.py <game folder> [--output artifacts/release] [--uninstaller FILE | --uninstaller-to FILE]

The installer is build/windows/Baffleword.iss, compiled with the version of Inno Setup below. It is downloaded once from
its maker's release page, checked, and unpacked into artifacts/, so nothing is installed on this computer.

An installer carries its uninstaller inside, so the uninstaller has to be signed before the installer is built.
--uninstaller-to writes the bare uninstaller and builds nothing else. --uninstaller takes it back with its signature.
Without either, the installer's uninstaller has no signature.
"""

from __future__ import annotations

import argparse
import hashlib
import os
import pathlib
import shutil
import subprocess
import sys
import tempfile
import urllib.request

from package import ROOT, commit_time, game_version

SCRIPT = ROOT / "build/windows/Baffleword.iss"
NAME = "Baffleword-windows-x64-setup.exe"
INNO = "7.1.1"
INNO_URL = f"https://github.com/jrsoftware/issrc/releases/download/is-{INNO.replace('.', '_')}/innosetup-{INNO}-x64.exe"
INNO_SHA256 = "8a5a6711c3766a6e5fb74f280ba0e3551e719ce94538d901fdbd1f8f9920b3f0"


def inno_compiler() -> pathlib.Path:
    folder = ROOT / f"artifacts/inno-{INNO}"
    compiler = folder / "ISCC.exe"
    if compiler.is_file():
        return compiler
    with urllib.request.urlopen(INNO_URL, timeout=120) as response:
        setup = response.read()
    if hashlib.sha256(setup).hexdigest() != INNO_SHA256:
        raise SystemExit(f"{INNO_URL} isn't the file this script was written for.")
    with tempfile.TemporaryDirectory() as temp:
        program = pathlib.Path(temp) / "innosetup.exe"
        program.write_bytes(setup)
        subprocess.run(
            [program, "/PORTABLE=1", "/VERYSILENT", "/SUPPRESSMSGBOXES", "/NORESTART", "/CURRENTUSER", f"/DIR={folder}"],
            check=True,
        )
    return compiler


def compile_script(game: pathlib.Path, output: pathlib.Path, version: str, signed: pathlib.Path | None) -> subprocess.CompletedProcess:
    command = [inno_compiler(), "/Q", f"/DVersion={version}", f"/DGameFolder={game}", f"/O{output}"]
    if signed:
        command += ["/DSigned", f"/DSignedUninstallerDir={signed}"]
    return subprocess.run([*command, SCRIPT], stdout=subprocess.PIPE, stderr=subprocess.STDOUT, text=True, errors="replace")


def bare_uninstaller(game: pathlib.Path, folder: pathlib.Path, version: str) -> pathlib.Path:
    """Asked for a signed uninstaller it doesn't have, Inno Setup writes the bare one into the folder and stops."""
    result = compile_script(game, folder, version, folder)
    files = list(folder.glob("uninst*"))
    if len(files) != 1:
        raise SystemExit(f"Inno Setup didn't write the uninstaller.\n{result.stdout}")
    return files[0]


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("game", type=pathlib.Path)
    parser.add_argument("--output", type=pathlib.Path, default=ROOT / "artifacts/release")
    uninstaller = parser.add_mutually_exclusive_group()
    uninstaller.add_argument("--uninstaller", type=pathlib.Path)
    uninstaller.add_argument("--uninstaller-to", type=pathlib.Path)
    options = parser.parse_args()
    if sys.platform != "win32":
        raise SystemExit("Build the installer on Windows.")
    game = options.game.resolve()
    if not (game / "Baffleword.exe").is_file():
        raise SystemExit(f"{game} has no Baffleword.exe.")
    output = options.output.resolve()
    version = game_version()
    # The installer records each file's time, so the same commit gives the same installer.
    when = commit_time()
    for path in game.rglob("*"):
        os.utime(path, (when, when))

    with tempfile.TemporaryDirectory() as temp:
        folder = pathlib.Path(temp)
        signed = None
        if options.uninstaller or options.uninstaller_to:
            bare = bare_uninstaller(game, folder, version)
            if options.uninstaller_to:
                options.uninstaller_to.parent.mkdir(parents=True, exist_ok=True)
                shutil.move(bare, options.uninstaller_to)
                print(options.uninstaller_to)
                return
            shutil.copyfile(options.uninstaller, bare)
            signed = folder
        result = compile_script(game, output, version, signed)
        if result.returncode:
            raise SystemExit(result.stdout)
    target = output / NAME
    print(f"{target} ({target.stat().st_size / 1_000_000:.0f} MB, version {version})")


if __name__ == "__main__":
    main()
