#!/usr/bin/env python3
"""Launch the original game from a separate writable working copy."""

import argparse
import hashlib
import os
from pathlib import Path
import shutil
import sys
import tempfile
from typing import NamedTuple


ROOT = Path(__file__).resolve().parents[1]
CONTENT = ROOT / "original content"
COPY_ROOT = Path.home() / ".local" / "share" / "modern-gold-box" / "original-game"


class Game(NamedTuple):
    folder: str      # directory under "original content"
    directory: str   # game directory inside GAME
    launch: str      # DOS command that starts the game
    marker: str      # file that proves the copy is complete
    developer: str | None  # launch command with the developer password


# Developer launch: the second parameter must be "Helm" (modeinit.pas, line 10,
# in both Champions and Death Knights); the first is a placeholder that keeps
# the introduction. The other games have no known developer parameter.
GAMES = {
    "cok": Game("Champions of Krynn", "COK", "START.EXE",
                "START.EXE", "START.EXE x Helm"),
    "dkk": Game("Death Knights of Krynn", "DKK", "START.EXE",
                "START.EXE", "START.EXE x Helm"),
    "poolrad": Game("POOLRAD", "POOLRAD", "START.EXE",
                    "START.EXE", None),
    "pod": Game("Pools of Darkness", "DARKNESS", "CALL START.BAT",
                "START.BAT", None),
    "dqk": Game("The Dark Queen of Krynn", "DQK", "CALL START.BAT",
                "START.BAT", None),
}


def game_source(game: Game) -> Path:
    return CONTENT / game.folder / "GAME"


def game_copy(key: str) -> Path:
    # Champions keeps its original location so an existing copy is reused.
    if key == "cok":
        return COPY_ROOT / "GAME"
    return COPY_ROOT / key / "GAME"


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Launch the original game from a writable copy.")
    parser.add_argument(
        "game",
        nargs="?",
        choices=sorted(GAMES),
        default="cok",
        help="Game to launch (default: cok). "
             "cok=Champions, dkk=Death Knights, poolrad=Pool of Radiance, "
             "pod=Pools of Darkness, dqk=Dark Queen of Krynn.")
    parser.add_argument(
        "--audio-driver",
        choices=("auto", "pulseaudio", "alsa", "disk", "dummy"),
        default="auto",
        help="SDL audio backend; auto selects a host backend when available.")
    parser.add_argument(
        "--audio-capture",
        type=Path,
        help="Capture SDL raw PCM outside the repository; implies disk audio.")
    parser.add_argument(
        "--developer",
        action="store_true",
        help="Unlock the game's developer options, such as Alt-X in combat "
             "(cok and dkk only).")
    return parser.parse_args()


def configure_audio(
    environment: dict[str, str],
    driver: str,
    capture: Path | None,
) -> None:
    if capture is not None:
        capture = capture.expanduser().resolve()
        if capture.is_relative_to(ROOT):
            raise ValueError(
                "Audio capture output must be outside the repository.")
        if capture.exists():
            raise ValueError(
                f"Audio capture output already exists: {capture}")
        capture.parent.mkdir(parents=True, exist_ok=True)
        environment["SDL_AUDIODRIVER"] = "disk"
        environment["SDL_DISKAUDIOFILE"] = str(capture)
        print(f"Capturing DOSBox-X audio as raw PCM: {capture}", flush=True)
        return

    if driver == "disk" or (
            driver == "auto" and
            environment.get("SDL_AUDIODRIVER") == "disk"):
        raise ValueError(
            "SDL disk audio requires --audio-capture with an explicit output path.")

    if driver == "auto":
        if environment.get("SDL_AUDIODRIVER"):
            return
        pulse = (
            environment.get("PULSE_SERVER") or
            Path(
                environment.get(
                    "XDG_RUNTIME_DIR",
                    "")).joinpath("pulse", "native").exists())
        driver = "pulseaudio" if pulse else (
            "alsa" if Path("/dev/snd").exists() else "dummy")
        if driver == "dummy":
            print(
                "No host audio backend is available; DOSBox-X is using "
                "dummy audio. Use --audio-capture for test output.",
                flush=True)
    environment["SDL_AUDIODRIVER"] = driver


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


def prepare_copy(game: Game, source: Path, destination: Path) -> None:
    source = source.resolve(strict=True)
    marker = Path(game.directory) / game.marker
    if not (source / marker).is_file():
        raise ValueError(f"Game executable not found in {source}")
    if destination.resolve().is_relative_to(ROOT):
        raise ValueError("The game working copy must be outside the repository.")
    if destination.exists():
        check_no_symlinks(destination)
        if not (destination / marker).is_file():
            raise ValueError(f"Existing working copy is incomplete: {destination}")
        return

    check_no_symlinks(source)
    destination.parent.mkdir(parents=True, exist_ok=True)
    with tempfile.TemporaryDirectory(prefix="game-copy-", dir=destination.parent) as temp:
        copy = Path(temp) / "GAME"
        shutil.copytree(source, copy)
        if file_hashes(source) != file_hashes(copy):
            raise ValueError("The game copy did not match the original files.")
        copy.rename(destination)


def main() -> int:
    try:
        args = parse_args()
        game = GAMES[args.game]
        working_copy = game_copy(args.game)
        if args.developer and game.developer is None:
            print(
                f"No developer parameter is known for {game.folder}; "
                "launching normally.", flush=True)
        prepare_copy(game, game_source(game), working_copy)
        print(f"Launching writable game copy: {working_copy}", flush=True)
        environment = os.environ.copy()
        environment.setdefault("SDL_VIDEODRIVER", "wayland")
        configure_audio(
            environment,
            args.audio_driver,
            args.audio_capture)
        start = (game.developer if args.developer and game.developer
                 else game.launch)
        os.execvpe(
            "dosbox-x",
            [
                "dosbox-x", "-noconfig", "-noautoexec", "-nopromptfolder",
                "-nomenu", "-fastlaunch",
                "-set", "mixer rate=44100",
                "-set", "speaker pcspeaker=true",
                # The shipped KRYNN.CFG selects Tandy 1000 sound ('T'); on the
                # default SVGA machine DOSBox-X's tandy=auto leaves the SN76496
                # disabled, so the game is silent unless it is forced on.
                "-set", "speaker tandy=on",
                "-c", f'mount c "{working_copy}"',
                "-c", "c:", "-c", f"cd \\{game.directory}", "-c", start,
            ],
            environment,
        )
    except (OSError, ValueError) as error:
        print(f"Could not launch original game: {error}", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
