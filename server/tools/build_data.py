# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Rebuild the worker's small lookup tables from the desktop rules and pinned Unicode 17 data."""
import argparse
import hashlib
import importlib.util
import json
import re
import sys
from pathlib import Path
from urllib.request import urlopen

ROOT = Path(__file__).resolve().parents[2]
SERVER = ROOT / "server"
UNICODE = {
    "skeleton": ("https://www.unicode.org/Public/17.0.0/security/confusables.txt", "091c7f82fc39ef208faf8f94d29c244de99254675e09de163160c810d13ef22a"),
    "fold": ("https://www.unicode.org/Public/17.0.0/ucd/CaseFolding.txt", "ff8d8fefbf123574205085d6714c36149eb946d717a0c585c27f0f4ef58c4183"),
    "license": ("https://www.unicode.org/license.txt", "e7a93b009565cfce55919a381437ac4db883e9da2126fa28b91d12732bc53d96"),
}


def source(key, cache):
    url, expected = UNICODE[key]
    cached = cache / ("baffleword-unicode-" + key + ".txt") if cache else None
    data = cached.read_bytes() if cached and cached.exists() else urlopen(url, timeout=30).read()
    if hashlib.sha256(data).hexdigest() != expected:
        raise ValueError("Unexpected source digest for " + key)
    return data.decode("utf-8-sig")


def write(path, data):
    path.parent.mkdir(parents=True, exist_ok=True)
    path.write_text(json.dumps(data, ensure_ascii=True, separators=(",", ":")) + "\n", encoding="utf-8", newline="\n")


def generate(cache):
    text = (ROOT / "src/Baffleword.Core/Models/DiceSet.cs").read_text(encoding="utf-8")
    sets = {}
    for size, group in [(4, "StandardDice"), (5, "BigBoardDice"), (6, "SuperBoardDice")]:
        body = text.split(group + " { get; }", 1)[1].split("};", 1)[0]
        dice = [json.loads("[" + row.replace("BlockedFace", '""') + "]") for row in re.findall(r"new\(([^)]+)\)", body)]
        if len(dice) != size * size or any(len(die) != 6 for die in dice):
            raise ValueError("Unexpected dice set " + group)
        sets[size] = dice
    write(SERVER / "src/dice.json", sets)
    maps = {}
    for key in ["fold", "skeleton"]:
        mapping = {}
        for line in source(key, cache).splitlines():
            parts = [part.strip() for part in line.split("#", 1)[0].split(";")]
            if len(parts) < 3 or not parts[0] or (key == "fold" and parts[1] not in {"F", "C"}):
                continue
            sequence = parts[2] if key == "fold" else parts[1]
            mapping[chr(int(parts[0], 16))] = "".join(chr(int(c, 16)) for c in sequence.split())
        maps[key] = mapping
    write(SERVER / "src/unicode.json", maps)
    license_path = SERVER / "licenses/Unicode.txt"
    license_path.parent.mkdir(parents=True, exist_ok=True)
    license_path.write_text(source("license", cache), encoding="utf-8", newline="\n")
    script = ROOT / "tools/wordlist/quiet_words.py"
    spec = importlib.util.spec_from_file_location("baffleword_words", script)
    words = importlib.util.module_from_spec(spec)
    sys.modules[spec.name] = words
    spec.loader.exec_module(words)
    write(SERVER / "src/moderation.json", {
        "strong": sorted(words.TIER1_SLURS | words.TIER3_STRONG),
        "exact": sorted(words.TIER2_DUAL_USE),
        "patterns": [p.pattern for p in [*words.TIER1_PATTERNS, *words.TIER3_PATTERNS]],
    })


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--cache", type=Path)
    generate(parser.parse_args().cache)
