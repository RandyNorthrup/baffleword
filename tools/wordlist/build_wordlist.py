#!/usr/bin/env python3
# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Build Baffleword's dictionary from the tournament word list.

The playable words are exactly the words of the NASPA Word List, 2023 edition (NWL2023), the list North American
Scrabble tournaments use, that are long enough to play: 3 letters or more. Nothing is added and nothing is left out.
Only the words are taken; the source's definitions never leave the work directory.

The source file is pinned in sources.json by commit and SHA-256, so the same words come out every time.

Usage:
  python -I tools/wordlist/build_wordlist.py [--work-dir DIR] [--check]

Two files are written:
  src/Baffleword.App/Assets/WordLists/english.txt      every playable word
  src/Baffleword.Core/Dictionary/quiet-words.txt       the ones the game accepts but never asks for

--check writes nothing and fails when either file differs from what the source gives.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import pathlib
import re
import sys
import urllib.request

ROOT = pathlib.Path(__file__).resolve().parent
REPO = ROOT.parents[1]
sys.path.insert(0, str(ROOT))

from quiet_words import is_quiet  # noqa: E402

SOURCES = json.loads((ROOT / "sources.json").read_text(encoding="utf-8"))
DICTIONARY = REPO / "src/Baffleword.App/Assets/WordLists/english.txt"
QUIET = REPO / "src/Baffleword.Core/Dictionary/quiet-words.txt"
SHORTEST = 3
ENTRY = re.compile(r"[A-Z]+(?= |$)")


def sha256(data: bytes) -> str:
    return hashlib.sha256(data).hexdigest()


def fetch(work_dir: pathlib.Path) -> bytes:
    """Get the pinned source, from the work directory when it is already there."""
    source = SOURCES["source"]
    cached = work_dir / f"{source['sha256']}.txt"
    if cached.exists():
        data = cached.read_bytes()
    else:
        with urllib.request.urlopen(source["url"], timeout=60) as reply:  # noqa: S310 - pinned https URL
            data = reply.read()
    if sha256(data) != source["sha256"]:
        raise SystemExit("The word list source does not match its SHA-256 in sources.json.")
    if not cached.exists():
        work_dir.mkdir(parents=True, exist_ok=True)
        cached.write_bytes(data)
    return data


def entries(text: str) -> list[str]:
    """Read the word that starts each line, lowercase; a line without one is an error, never a silent gap."""
    words = []
    for number, line in enumerate(text.splitlines(), 1):
        if not line.strip():
            continue
        match = ENTRY.match(line)
        if match is None:
            raise SystemExit(f"Line {number} of the source does not start with a word.")
        words.append(match.group().lower())
    if len(words) != len(set(words)):
        raise SystemExit("The source lists a word twice.")
    return words


def playable(words: list[str]) -> list[str]:
    return sorted(word for word in words if len(word) >= SHORTEST)


def encode(words: list[str]) -> bytes:
    return ("\n".join(words) + "\n").encode("ascii")


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--work-dir", type=pathlib.Path, default=pathlib.Path.home() / ".cache/baffleword-wordlist")
    parser.add_argument("--check", action="store_true", help="compare the files instead of writing them")
    options = parser.parse_args()

    words = entries(fetch(options.work_dir).decode("utf-8"))
    if len(words) != SOURCES["source"]["words"]:
        raise SystemExit(f"The source has {len(words)} words, not {SOURCES['source']['words']}.")
    dictionary = playable(words)
    outputs = {DICTIONARY: encode(dictionary), QUIET: encode([word for word in dictionary if is_quiet(word)])}

    for path, data in outputs.items():
        name = path.relative_to(REPO).as_posix()
        if options.check:
            if not path.exists() or path.read_bytes() != data:
                raise SystemExit(f"{name} differs from what the source gives.")
        else:
            path.write_bytes(data)
        print(f"{name}: {data.count(b'\n')} words, SHA-256 {sha256(data)}")


if __name__ == "__main__":
    main()
