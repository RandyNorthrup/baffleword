# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Tests for the packaging script: the same files give the same archive, programs stay runnable, and a bad build stops."""

import hashlib
import os
import tarfile
import zipfile

import package
import pytest

WHEN = 1_780_000_000


@pytest.fixture
def build(tmp_path):
    folder = tmp_path / "stage" / "Baffleword"
    folder.mkdir(parents=True)
    for name in ("Baffleword", *package.REQUIRED):
        (folder / name).parent.mkdir(parents=True, exist_ok=True)
        (folder / name).write_bytes(name.encode())
    return folder


@pytest.mark.parametrize("name", ["game.zip", "game.tar.gz"])
def test_the_same_files_give_the_same_archive(build, tmp_path, name):
    sums = []
    for attempt in (1, 2):
        target = tmp_path / str(attempt) / name
        target.parent.mkdir()
        os.utime(build / "LICENSE", (attempt * 1000, attempt * 1000))
        package.archive(build.parent, target, "linux-x64", WHEN)
        sums.append(hashlib.sha256(target.read_bytes()).hexdigest())
    assert sums[0] == sums[1]


def test_only_the_program_is_marked_as_one(build, tmp_path):
    target = tmp_path / "game.tar.gz"
    package.archive(build.parent, target, "linux-x64", WHEN)
    with tarfile.open(target) as pack:
        modes = {entry.name: entry.mode for entry in pack}
    programs = [name for name, mode in modes.items() if mode == 0o755]
    assert programs == ["Baffleword/Baffleword"]
    assert set(modes.values()) == {0o755, 0o644}


def test_a_mac_zip_keeps_the_program_runnable(build, tmp_path):
    target = tmp_path / "game.zip"
    package.archive(build.parent, target, "osx-arm64", WHEN)
    with zipfile.ZipFile(target) as pack:
        assert pack.getinfo("Baffleword/Baffleword").external_attr >> 16 == 0o100755


def test_a_complete_build_passes(build):
    package.check(build, "Baffleword")


def test_a_build_without_its_notices_is_refused(build):
    (build / "THIRD-PARTY-NOTICES.md").unlink()
    with pytest.raises(SystemExit, match=r"missing THIRD-PARTY-NOTICES\.md"):
        package.check(build, "Baffleword")


def test_a_build_with_loose_sound_files_is_refused(build):
    (build / "Assets" / "theme.ogg").write_bytes(b"OggS")
    with pytest.raises(SystemExit, match=r"must not ship: theme\.ogg"):
        package.check(build, "Baffleword")


@pytest.fixture
def mac_app(tmp_path):
    app = tmp_path / "Baffleword.app"
    programs = app / "Contents/MacOS"
    for name in ("Baffleword", "libSkiaSharp.dylib", *package.REQUIRED):
        (programs / name).parent.mkdir(parents=True, exist_ok=True)
        (programs / name).write_bytes(name.encode())
    return app


def test_a_mac_app_keeps_only_code_beside_its_program(mac_app):
    libraries = package.move_resources(mac_app)
    assert [path.name for path in libraries] == ["libSkiaSharp.dylib"]
    assert sorted(path.name for path in (mac_app / "Contents/MacOS").iterdir()) == ["Baffleword", "libSkiaSharp.dylib"]
    package.check(mac_app / "Contents/Resources", "LICENSE")


def test_a_mac_app_with_loose_assemblies_is_refused(mac_app):
    (mac_app / "Contents/MacOS/Avalonia.dll").write_bytes(b"MZ")
    with pytest.raises(SystemExit, match=r"beside it: Avalonia\.dll"):
        package.move_resources(mac_app)
