# SPDX-FileCopyrightText: 2025-2026 Randy Northrup
# SPDX-License-Identifier: MIT
"""Fetch, verify and install the pinned tools and models of Baffleword's art pipeline.

Usage:
  python -I tools/art-pipeline/fetch_tools.py status
  python -I tools/art-pipeline/fetch_tools.py fetch [NAME ...]
  python -I tools/art-pipeline/fetch_tools.py setup
  python -I tools/art-pipeline/fetch_tools.py pin NAME

Every download is pinned in art-pipeline.lock.json by version, URL, size and SHA-256, with its license. Downloads go
to a per-user cache outside the repository, %LOCALAPPDATA%\\baffleword-tools (or $BAFFLEWORD_TOOLS_CACHE), and never
to a Downloads folder. A file is kept only when its size, SHA-256 and magic bytes match and it opens (a zip passes
its CRC test). A file that fails is deleted. An archive is extracted into a new folder of its own, refusing unsafe
paths, and every extracted file is pinned too. An entry the owner hasn't approved ("approved": false) is never
downloaded.

status  lists every entry with its license and whether the cache holds a verified copy.
fetch   downloads and verifies the named approved entries (all of them by default) and extracts archives.
setup   fetches the approved wheels and models, makes the pipeline's Python environment (<cache>/venv) from the
        verified wheels only (pip runs offline with --no-index --no-deps), and checks that onnxruntime opens the
        depth model.
pin     for an approved entry with no SHA-256 yet: downloads it (its size must match the lock), checks its magic
        bytes and that it opens, extracts an archive into its own new folder, and prints the SHA-256 of the download
        and of every extracted file. Nothing is trusted until those values are reviewed and copied into the lock.

Standard library only, so it runs on a bare Python before the environment exists.
"""

from __future__ import annotations

import argparse
import hashlib
import json
import os
import shutil
import subprocess
import sys
import sysconfig
import urllib.request
import zipfile
from dataclasses import dataclass, field
from pathlib import Path, PurePosixPath

HERE = Path(__file__).resolve().parent
REPO = HERE.parents[1]
LOCK_FILE = HERE / "art-pipeline.lock.json"
CACHE_ENV = "BAFFLEWORD_TOOLS_CACHE"
CACHE_NAME = "baffleword-tools"
USER_AGENT = "baffleword-art-pipeline/1 (python-urllib)"
CHUNK = 1 << 20
TIMEOUT_SECONDS = 120
# The Windows known-folder id of the user's Downloads folder (it may be moved to another drive).
DOWNLOADS_FOLDER_ID = "{374DE290-123F-4565-9164-39C4925E467B}"
MAGIC = {
    "zip": b"PK\x03\x04",
    # An ONNX model is a protobuf ModelProto. It opens with field 1 (ir_version), a varint, whose tag byte is 0x08.
    "onnx": b"\x08",
}
SYMLINK_MODE = 0o120000
FILE_TYPE_MASK = 0o170000

# Run inside the pipeline's environment by `setup`: report versions as JSON, then open each model in onnxruntime.
PROBE = """
import json, sys
import numpy, PIL, onnxruntime
print(json.dumps({"python": sys.version.split()[0], "numpy": numpy.__version__, "pillow": PIL.__version__,
                  "onnxruntime": onnxruntime.__version__}))
for path in sys.argv[1:]:
    session = onnxruntime.InferenceSession(path, providers=["CPUExecutionProvider"])
    inputs = [(i.name, i.shape, i.type) for i in session.get_inputs()]
    outputs = [(o.name, o.shape, o.type) for o in session.get_outputs()]
    print(f"{path} opens in onnxruntime: inputs {inputs}, outputs {outputs}")
"""


class FetchError(Exception):
    """A lock, cache or download problem. The message says what to do."""


@dataclass(frozen=True)
class Download:
    """One pinned download from the lock."""

    name: str
    kind: str
    version: str
    folder: str
    file: str
    url: str
    size: int | None
    sha256: str | None
    magic: str
    license: str
    license_url: str
    approved: bool
    blocked: str | None = None
    files: dict[str, str] = field(default_factory=dict)
    engine: dict[str, object] = field(default_factory=dict)

    @staticmethod
    def parse(entry: dict[str, object]) -> Download:
        try:
            download = Download(
                name=str(entry["name"]), kind=str(entry["kind"]), version=str(entry["version"]),
                folder=str(entry["folder"]), file=str(entry["file"]), url=str(entry["url"]),
                size=entry.get("bytes"), sha256=entry.get("sha256"), magic=str(entry["magic"]),
                license=str(entry["license"]), license_url=str(entry["licenseUrl"]),
                approved=entry.get("approved") is True, blocked=entry.get("blocked"),
                files=dict(entry.get("files") or {}), engine=dict(entry.get("engine") or {}))
        except KeyError as missing:
            raise FetchError(f"a lock entry is missing {missing}: {entry.get('name', entry)}") from None
        if download.kind not in ("wheel", "model", "archive"):
            raise FetchError(f"{download.name}: unknown kind '{download.kind}'")
        if download.magic not in MAGIC:
            raise FetchError(f"{download.name}: unknown magic '{download.magic}'")
        for part in (download.folder, download.file):
            if not part or "/" in part or "\\" in part or part in (".", ".."):
                raise FetchError(f"{download.name}: '{part}' must be a plain file or folder name")
        if not download.url.startswith("https://"):
            raise FetchError(f"{download.name}: downloads use https only")
        return download

    @property
    def pinned(self) -> bool:
        return bool(self.sha256) and isinstance(self.size, int) and self.size > 0


def read_lock(path: Path = LOCK_FILE) -> list[Download]:
    data = json.loads(path.read_text(encoding="utf-8"))
    if data.get("schema") != 1:
        raise FetchError(f"{path} is lock format {data.get('schema')}; this script reads format 1")
    downloads = [Download.parse(entry) for entry in data["downloads"]]
    names = [d.name for d in downloads]
    twins = sorted({n for n in names if names.count(n) > 1})
    if twins:
        raise FetchError(f"{path} lists {', '.join(twins)} more than once")
    return downloads


def find(name: str, downloads: list[Download] | None = None) -> Download:
    for d in downloads if downloads is not None else read_lock():
        if d.name == name:
            return d
    raise FetchError(f"the lock has no entry named '{name}'")


# ----------------------------------------------------------------------------------------------------------------
# The cache
# ----------------------------------------------------------------------------------------------------------------

def downloads_folders() -> list[Path]:
    """The user's Downloads folders: the default one and, on Windows, wherever the known folder points."""
    folders = [Path.home() / "Downloads"]
    if os.name == "nt":
        try:
            import winreg
            key_path = r"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders"
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER, key_path) as key:
                value, _ = winreg.QueryValueEx(key, DOWNLOADS_FOLDER_ID)
            folders.append(Path(os.path.expandvars(value)))
        except OSError:
            pass  # no such setting: the default folder is the only one
    return [folder.resolve() for folder in folders]


def refuse_unsafe(path: Path, what: str) -> Path:
    """Downloads and extracted tools stay out of the repository and out of the user's Downloads folder."""
    path = path.resolve()
    if path == REPO or REPO in path.parents:
        raise FetchError(f"{what} {path} is inside the repository {REPO}; use a folder outside it")
    for folder in downloads_folders():
        if path == folder or folder in path.parents:
            raise FetchError(f"{what} {path} is inside the Downloads folder {folder}; use the tool cache instead")
    return path


def cache_root() -> Path:
    configured = os.environ.get(CACHE_ENV)
    if configured:
        root = Path(configured)
    else:
        base = os.environ.get("LOCALAPPDATA") or os.environ.get("XDG_CACHE_HOME")
        root = (Path(base) if base else Path.home() / ".cache") / CACHE_NAME
    return refuse_unsafe(root, "The tool cache")


def download_path(d: Download) -> Path:
    return cache_root() / "downloads" / d.folder / d.file


def extract_path(d: Download) -> Path:
    return cache_root() / "tools" / d.folder


def venv_dir() -> Path:
    return cache_root() / "venv"


def venv_python(venv: Path | None = None) -> Path:
    venv = venv or venv_dir()
    return venv / ("Scripts/python.exe" if os.name == "nt" else "bin/python")


# ----------------------------------------------------------------------------------------------------------------
# Verification
# ----------------------------------------------------------------------------------------------------------------

def sha256_file(path: Path) -> str:
    digest = hashlib.sha256()
    with path.open("rb") as stream:
        for chunk in iter(lambda: stream.read(CHUNK), b""):
            digest.update(chunk)
    return digest.hexdigest()


def check_file(path: Path, d: Download, *, expect_sha256: bool = True) -> None:
    """Checks a downloaded file: size, magic bytes, SHA-256, and that it opens (a zip's CRC test)."""
    size = path.stat().st_size
    if isinstance(d.size, int) and size != d.size:
        raise FetchError(f"{d.name}: {path} is {size} bytes; the lock pins {d.size}")
    with path.open("rb") as stream:
        head = stream.read(8)
    if not head.startswith(MAGIC[d.magic]):
        raise FetchError(f"{d.name}: {path} starts with {head.hex(' ')}, not a {d.magic} file")
    if expect_sha256:
        actual = sha256_file(path)
        if actual != d.sha256:
            raise FetchError(f"{d.name}: {path} has SHA-256 {actual}; the lock pins {d.sha256}")
    if d.magic == "zip":
        try:
            with zipfile.ZipFile(path) as archive:
                broken = archive.testzip()
        except zipfile.BadZipFile as error:
            raise FetchError(f"{d.name}: {path} does not open as a zip: {error}") from error
        if broken is not None:
            raise FetchError(f"{d.name}: {path} fails its CRC test at {broken}")


def verify_extracted(folder: Path, d: Download) -> None:
    """Every file in an extracted archive must be pinned in the lock, and nothing else may be there."""
    if not d.files:
        raise FetchError(f"{d.name}: the lock pins none of the extracted files; run 'pin {d.name}' and copy them in")
    present = {p.relative_to(folder).as_posix() for p in folder.rglob("*") if p.is_file()}
    expected = set(d.files)
    if present != expected:
        raise FetchError(f"{d.name}: {folder} does not hold exactly the pinned files "
                         f"(unexpected {sorted(present - expected)}, missing {sorted(expected - present)})")
    for relative, pinned in sorted(d.files.items()):
        actual = sha256_file(folder / relative)
        if actual != pinned:
            raise FetchError(f"{d.name}: {folder / relative} has SHA-256 {actual}; the lock pins {pinned}")


# ----------------------------------------------------------------------------------------------------------------
# Downloading and extracting
# ----------------------------------------------------------------------------------------------------------------

def fetch_to(d: Download, path: Path) -> str:
    """Downloads into path (through a .part file); returns the SHA-256. Refuses a size or hash the lock doesn't pin."""
    path.parent.mkdir(parents=True, exist_ok=True)
    part = path.with_name(path.name + ".part")
    digest = hashlib.sha256()
    received = 0
    request = urllib.request.Request(d.url, headers={"User-Agent": USER_AGENT})
    try:
        with urllib.request.urlopen(request, timeout=TIMEOUT_SECONDS) as response, part.open("wb") as out:
            for chunk in iter(lambda: response.read(CHUNK), b""):
                received += len(chunk)
                if isinstance(d.size, int) and received > d.size:
                    raise FetchError(f"{d.name}: {d.url} sent more than the pinned {d.size} bytes")
                digest.update(chunk)
                out.write(chunk)
        if isinstance(d.size, int) and received != d.size:
            raise FetchError(f"{d.name}: {d.url} sent {received} bytes; the lock pins {d.size}")
        actual = digest.hexdigest()
        if d.sha256 and actual != d.sha256:
            raise FetchError(f"{d.name}: {d.url} has SHA-256 {actual}; the lock pins {d.sha256}")
        os.replace(part, path)
    finally:
        part.unlink(missing_ok=True)
    return actual


def ensure(d: Download) -> Path:
    """Returns the verified cached copy of an approved, pinned download, downloading it when needed."""
    if not d.approved:
        raise FetchError(f"{d.name} is not approved for download. {d.blocked or ''}".strip())
    if not d.pinned:
        raise FetchError(f"{d.name} has no pinned SHA-256 and size; run 'pin {d.name}', review the values and "
                         f"copy them into {LOCK_FILE.name}")
    path = download_path(d)
    if path.exists():
        try:
            check_file(path, d)
            return path
        except FetchError as problem:
            print(f"{d.name}: the cached copy failed verification ({problem}); downloading again", file=sys.stderr)
            path.unlink()
    print(f"{d.name}: downloading {d.url}", file=sys.stderr)
    fetch_to(d, path)
    try:
        check_file(path, d)
    except FetchError:
        path.unlink(missing_ok=True)
        raise
    return path


def safe_extract(archive: Path, dest: Path) -> list[str]:
    """Extracts a zip into a new folder, refusing absolute paths, '..', drive letters and links."""
    if dest.exists():
        raise FetchError(f"{dest} already exists; an archive is only extracted into a new folder")
    dest.mkdir(parents=True)
    root = dest.resolve()
    names: list[str] = []
    with zipfile.ZipFile(archive) as zipped:
        for info in zipped.infolist():
            name = info.filename.replace("\\", "/")
            parts = PurePosixPath(name).parts
            if not parts or name.startswith("/") or ".." in parts or ":" in parts[0]:
                raise FetchError(f"{archive.name} holds the unsafe path '{info.filename}'")
            if (info.external_attr >> 16) & FILE_TYPE_MASK == SYMLINK_MODE:
                raise FetchError(f"{archive.name} holds a link, '{info.filename}'")
            target = dest.joinpath(*parts).resolve()
            if root not in target.parents:
                raise FetchError(f"{archive.name}: '{info.filename}' would land outside {dest}")
            if info.is_dir():
                target.mkdir(parents=True, exist_ok=True)
                continue
            target.parent.mkdir(parents=True, exist_ok=True)
            with zipped.open(info) as source, target.open("wb") as out:
                shutil.copyfileobj(source, out)
            names.append("/".join(parts))
    return sorted(names)


def ensure_extracted(d: Download) -> Path:
    """Returns the verified extracted folder of an approved archive, extracting it into a new folder when needed."""
    archive = ensure(d)
    folder = extract_path(d)
    if folder.exists():
        verify_extracted(folder, d)
        return folder
    staging = folder.with_name(folder.name + ".partial")
    if staging.exists():
        shutil.rmtree(staging)
    safe_extract(archive, staging)
    try:
        verify_extracted(staging, d)
    except FetchError:
        shutil.rmtree(staging, ignore_errors=True)
        raise
    os.replace(staging, folder)
    return folder


# ----------------------------------------------------------------------------------------------------------------
# Commands
# ----------------------------------------------------------------------------------------------------------------

def state_of(d: Download) -> str:
    if not d.approved:
        return "blocked (not approved)"
    if not d.pinned:
        return "approved, not pinned yet"
    path = download_path(d)
    if not path.exists():
        return "not downloaded"
    try:
        check_file(path, d)
    except FetchError as problem:
        return f"cached copy FAILS: {problem}"
    if d.kind == "archive":
        folder = extract_path(d)
        if not folder.exists():
            return "downloaded, not extracted"
        try:
            verify_extracted(folder, d)
        except FetchError as problem:
            return f"extracted copy FAILS: {problem}"
    return "verified"


def cmd_status(downloads: list[Download]) -> int:
    print(f"cache: {cache_root()}")
    for d in downloads:
        print(f"{d.name:26} {d.kind:8} {d.license.split('(')[0].strip()[:44]:44} {state_of(d)}")
    python = venv_python()
    print(f"environment: {python if python.exists() else 'not set up (run setup)'}")
    return 0


def cmd_fetch(downloads: list[Download], names: list[str]) -> int:
    chosen = [find(n, downloads) for n in names] if names else [d for d in downloads if d.approved]
    for d in chosen:
        path = ensure_extracted(d) if d.kind == "archive" else ensure(d)
        print(f"{d.name}: verified {path} ({d.version})")
    skipped = [d.name for d in downloads if not d.approved and not names]
    if skipped:
        print(f"not approved, skipped: {', '.join(skipped)}")
    return 0


def check_interpreter(lock_path: Path = LOCK_FILE) -> None:
    pinned = json.loads(lock_path.read_text(encoding="utf-8"))["python"]
    version = f"{sys.version_info.major}.{sys.version_info.minor}"
    platform = sysconfig.get_platform().replace("-", "_")
    if version != pinned["version"] or platform != pinned["platform"]:
        raise FetchError(f"the wheels are pinned for Python {pinned['version']} on {pinned['platform']}; this is "
                         f"Python {version} on {platform}")


def cmd_setup(downloads: list[Download]) -> int:
    check_interpreter()
    wheels = [ensure(d) for d in downloads if d.kind == "wheel" and d.approved]
    models = [ensure(d) for d in downloads if d.kind == "model" and d.approved]
    venv = venv_dir()
    python = venv_python(venv)
    if not python.exists():
        print(f"creating {venv}", file=sys.stderr)
        subprocess.run([sys.executable, "-I", "-m", "venv", str(venv)], check=True)
    subprocess.run([str(python), "-I", "-m", "pip", "install", "--no-index", "--no-deps", "--no-input",
                    "--disable-pip-version-check", "--quiet", *[str(w) for w in wheels]], check=True)
    probe = subprocess.run([str(python), "-I", "-c", PROBE, *[str(m) for m in models]],
                           capture_output=True, text=True, encoding="utf-8")
    if probe.returncode != 0:
        raise FetchError(f"the environment does not work:\n{probe.stderr.strip()}")
    lines = probe.stdout.strip().splitlines()
    versions = json.loads(lines[0])
    for d in downloads:
        if d.kind == "wheel" and d.approved and versions.get(d.name) != d.version:
            raise FetchError(f"the environment has {d.name} {versions.get(d.name)}; the lock pins {d.version}")
    print(f"environment ready: {python}")
    print("versions: " + ", ".join(f"{k} {v}" for k, v in versions.items()))
    for line in lines[1:]:
        print(line)
    return 0


def cmd_pin(downloads: list[Download], name: str) -> int:
    d = find(name, downloads)
    if not d.approved:
        raise FetchError(f"{d.name} is not approved. {d.blocked or ''}".strip())
    if d.sha256:
        raise FetchError(f"{d.name} is already pinned; use fetch")
    path = download_path(d)
    path.unlink(missing_ok=True)
    digest = fetch_to(d, path)
    check_file(path, d, expect_sha256=False)
    result: dict[str, object] = {"sha256": digest}
    if d.kind == "archive":
        folder = extract_path(d)
        if folder.exists():
            raise FetchError(f"{folder} already exists; delete it to pin {d.name} again")
        names = safe_extract(path, folder)
        result["files"] = {n: sha256_file(folder / n) for n in names}
    print(json.dumps(result, indent=2))
    print(f"Review these values, then copy them into the '{d.name}' entry of {LOCK_FILE.name}.", file=sys.stderr)
    return 0


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    commands = parser.add_subparsers(dest="command", required=True)
    commands.add_parser("status", help="list every pinned download and its state")
    fetch = commands.add_parser("fetch", help="download and verify approved entries")
    fetch.add_argument("names", nargs="*", help="entries to fetch (default: every approved entry)")
    commands.add_parser("setup", help="fetch the wheels and models and make the pipeline's Python environment")
    pin = commands.add_parser("pin", help="download an approved entry that has no SHA-256 yet and print its hashes")
    pin.add_argument("name")
    args = parser.parse_args(argv)
    try:
        downloads = read_lock()
        if args.command == "status":
            return cmd_status(downloads)
        if args.command == "fetch":
            return cmd_fetch(downloads, args.names)
        if args.command == "setup":
            return cmd_setup(downloads)
        return cmd_pin(downloads, args.name)
    except FetchError as problem:
        print(f"error: {problem}", file=sys.stderr)
        return 1


if __name__ == "__main__":
    sys.exit(main())
