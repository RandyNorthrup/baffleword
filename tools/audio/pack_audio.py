#!/usr/bin/env python3
# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Move the audio that may not be passed on as separate files into the game's one audio pack.

ElevenLabs' terms allow the sounds and music made with it inside a game, but not as isolated audio files. So the
repository holds them only in src/Baffleword.App/Assets/Audio/generated.pack, which the game reads through
src/Baffleword.Audio/AudioPack.cs. A file belongs there when Assets/Credits/audio.json credits it to ElevenLabs.

Usage:
  python -I tools/audio/pack_audio.py           after building new audio: loose files in, loose copies removed
  python -I tools/audio/pack_audio.py --check   fail if one of these files is loose or missing from the pack
"""

from __future__ import annotations

import argparse
import json
import pathlib
import struct

ASSETS = pathlib.Path(__file__).resolve().parents[2] / "src/Baffleword.App/Assets"
PACK = ASSETS / "Audio/generated.pack"
SIGNATURE = b"BWAP"


def read_pack() -> dict[str, bytes]:
    if not PACK.exists():
        return {}
    data = PACK.read_bytes()
    if data[:4] != SIGNATURE:
        raise SystemExit("The audio pack doesn't start with its signature.")
    count, position = struct.unpack_from("<i", data, 4)[0], 8
    sizes = []
    for _ in range(count):
        name_length = struct.unpack_from("<i", data, position)[0]
        name = data[position + 4 : position + 4 + name_length].decode("utf-8")
        position += 4 + name_length
        sizes.append((name, struct.unpack_from("<i", data, position)[0]))
        position += 4
    files = {}
    for name, length in sizes:
        files[name] = data[position : position + length]
        position += length
    return files


def write_pack(files: dict[str, bytes]) -> None:
    names = sorted(files)
    index = b"".join(
        struct.pack("<i", len(name.encode())) + name.encode() + struct.pack("<i", len(files[name])) for name in names
    )
    PACK.parent.mkdir(parents=True, exist_ok=True)
    PACK.write_bytes(SIGNATURE + struct.pack("<i", len(names)) + index + b"".join(files[name] for name in names))


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--check", action="store_true")
    options = parser.parse_args()

    credits = json.loads((ASSETS / "Credits/audio.json").read_text(encoding="utf-8"))
    names = sorted(name for entry in credits if "ElevenLabs" in entry["license"] for name in entry["files"])
    packed = read_pack()
    loose = [name for name in names if (ASSETS / name).exists()]
    if options.check:
        if loose or sorted(packed) != names:
            raise SystemExit(f"Run tools/audio/pack_audio.py: {len(loose)} loose files, {len(packed)} of {len(names)} packed.")
        print(f"{len(names)} files packed, none loose.")
        return

    files = {name: (ASSETS / name).read_bytes() if name in loose else packed.get(name, b"") for name in names}
    missing = [name for name, data in files.items() if not data]
    if missing:
        raise SystemExit(f"Neither loose nor packed: {', '.join(missing)}")
    write_pack(files)
    if read_pack() != files:
        raise SystemExit("The pack doesn't read back as written; the loose files are still there.")
    for name in loose:
        (ASSETS / name).unlink()
    print(f"Packed {len(names)} files, {PACK.stat().st_size:,} bytes; {len(loose)} loose copies removed.")


if __name__ == "__main__":
    main()
