#!/usr/bin/env python3
"""Launch the original game from a separate writable working copy."""

import hashlib
import os
from pathlib import Path
import shutil
import sys
import tempfile


ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT / "original content" / "Champions of Krynn" / "GAME"
WORKING_COPY = Path.home() / ".local" / "share" / "modern-gold-box" / "original-game" / "GAME"


def check_no_symlinks(directory: Path) -> None:
    if directory.is_symlink() or any(path.is_symlink() for path in directory.rglob("*")):
        raise ValueError(f"Symbolic links are not allowed in the game directory: {directory}")


def file_hashes(directory: Path) -> dict[Path, str]:
    hashes = {}
    for path in directory.rglob("*"):
        if path.is_file():
            with path.open("rb") as stream:
                hashes[path.relative_to(directory)] = hashlib.file_digest(stream, "sha256").hexdigest()
    return hashes


def prepare_copy(source: Path, destination: Path) -> None:
    source = source.resolve(strict=True)
    if not (source / "COK" / "START.EXE").is_file():
        raise ValueError(f"Game executable not found in {source}")
    if destination.resolve().is_relative_to(ROOT):
        raise ValueError("The game working copy must be outside the repository.")
    if destination.exists():
        check_no_symlinks(destination)
        if not (destination / "COK" / "START.EXE").is_file():
            raise ValueError(f"Existing working copy is incomplete: {destination}")
        return

    check_no_symlinks(source)
    destination.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="cok-copy-", dir=destination.parent) as temp:
        copy = Path(temp) / "GAME"
        shutil.copytree(source, copy)
        if file_hashes(source) != file_hashes(copy):
            raise ValueError("The game copy did not match the original files.")
        copy.rename(destination)


def main() -> int:
    try:
        prepare_copy(SOURCE, WORKING_COPY)
        print(f"Launching writable game copy: {WORKING_COPY}", flush=True)
        environment = os.environ.copy()
        environment.setdefault("SDL_VIDEODRIVER", "wayland")
        os.execvpe(
            "dosbox-x",
            [
                "dosbox-x", "-noconfig", "-noautoexec", "-nopromptfolder",
                "-nomenu", "-fastlaunch",
                "-c", f'mount c "{WORKING_COPY}"',
                "-c", "c:", "-c", r"cd \COK", "-c", "START.EXE",
            ],
            environment,
        )
    except (OSError, ValueError) as error:
        print(f"Could not launch original game: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
