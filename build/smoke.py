#!/usr/bin/env python3
# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Unpack a download the way a player would, start the game and check that it reaches its title and keeps running.

Usage: python build/smoke.py <archive, or the folder of an installed game> [--seconds 30]

The game's saves and log go to a folder of the test's own. Its log must say that the game started, and must have
no error.
"""

from __future__ import annotations

import argparse
import os
import pathlib
import subprocess
import sys
import tarfile
import tempfile
import time
import zipfile

OPENED = "Baffleword application started"


def unpack(archive: pathlib.Path, folder: pathlib.Path) -> pathlib.Path:
    if archive.is_dir():
        return archive / "Baffleword.exe"
    if sys.platform == "darwin":
        subprocess.run(["ditto", "-x", "-k", str(archive), str(folder)], check=True)
        # A Mac refuses a download whose seal is broken as "damaged".
        subprocess.run(["codesign", "--verify", "--deep", "--strict", str(folder / "Baffleword.app")], check=True)
        return folder / "Baffleword.app/Contents/MacOS/Baffleword"
    if archive.suffix == ".zip":
        with zipfile.ZipFile(archive) as pack:
            pack.extractall(folder)
        return folder / "Baffleword/Baffleword.exe"
    with tarfile.open(archive) as pack:
        pack.extractall(folder, filter="data")
    return folder / "Baffleword/Baffleword"


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("archive", type=pathlib.Path)
    parser.add_argument("--seconds", type=int, default=30)
    options = parser.parse_args()

    with tempfile.TemporaryDirectory(ignore_cleanup_errors=True) as temp:
        home = pathlib.Path(temp) / "home"
        home.mkdir()
        program = unpack(options.archive.resolve(), pathlib.Path(temp) / "game")
        environment = {**os.environ, "BAFFLEWORD_PROFILE_DIR": str(home)}
        game = subprocess.Popen([str(program)], cwd=program.parent, env=environment)
        try:
            time.sleep(options.seconds)
            if game.poll() is not None:
                raise SystemExit(f"The game closed by itself with exit code {game.returncode}.")
        finally:
            game.kill()
            game.wait()
        log = "\n".join(path.read_text(encoding="utf-8", errors="replace") for path in home.rglob("*.log"))
        print(log)
        if OPENED not in log:
            raise SystemExit("The game's log doesn't say that it started.")
        if "[ERR]" in log or "[FTL]" in log:
            raise SystemExit("The game logged an error while it started.")
    print("The download starts and keeps running.")


if __name__ == "__main__":
    main()
