# Running and Building

How to run the modern applications, the historical Pascal build, and the
original DOS game. What each screen currently supports is tracked in the
[status documents](../README.md#by-subsystem), not here.

Original game content is never included in this repository. Every option below
that names an archive or `ITEMS` file expects a path to a legitimately owned
copy.

## Development container

The devcontainer provides .NET 10, C# tooling, DOSBox-X, and the host utilities
required by the Pascal reconstruction's `build.sh`.

VS Code tasks: **Build Solution**, **Run Console App**, **Run MonoGame App**,
and **Run Original DOS Game**. The MonoGame task supplies the workspace's
original-content paths when that development copy is present.

## Console app

```sh
dotnet run --project src/ModernGoldBox.App
```

Run it from the directory where saves should be stored: files are written to
`saves/` under the current directory, which is ignored by Git.

- The main menu starts without a party. A created character is saved as
  `.who`, `.stf`, and `.sfx` files named from the first eight ASCII letters,
  digits, hyphens, or underscores of its name, in uppercase. It is not added to
  the party automatically; use **Add Character to Party**.
- Existing files are not overwritten. Saving through a symbolic link or inside
  `origin source/` or `original content/` is refused.
- **Save Current Game** / **Load Saved Game** use modern A-J party slots under
  `saves/`. These are not original DOS saves and hold no original world state.

| Option | Effect |
|---|---|
| `--items-file "/path/to/ITEMS"` | Loads the base-item table so View Character can ready and unready items |
| `--training-mask <n>` | Sets the training mask so **Train Character** and **Knight Change Classes** appear (training halls are not connected yet); `255` allows every class |
| `--camp-demo` | Runs the camp loop; can load the modern party slots |
| `--exploration-demo` | Runs the synthetic exploration demo |

Pass options after `--`, for example
`dotnet run --project src/ModernGoldBox.App -- --training-mask 255`.

## MonoGame app

```sh
dotnet run --project src/ChampionsOfKrynn.MonoGame
```

### Configuration

Persistent paths belong in `src/ChampionsOfKrynn.MonoGame/appsettings.json`,
which has two required settings: the save directory and the directory holding
the original game content. The application discovers the expected archive
names (`8X8D1.DAX`, `TITLE.DAX`, `GEO1.DAX`, `ECL1.DAX`, picture, wall, item,
monster, sprite, combat, and optional disk-2 demo files) inside that directory.

- Relative paths resolve from the directory containing the configuration file.
- `appsettings.json` is looked for in the working directory, then beside the
  executable. Use `--config "/path/to/appsettings.json"` to choose another.
- Command-line options override matching configuration values. Either setting
  may be omitted only when equivalent paths are given on the command line.
- Invalid paths or archives are reported and fall back to text or synthetic
  content.
- `developer.unlocked` (default `false`) replaces the original developer
  password (`ParamStr(2) = cmpStr`). The equivalent command-line flag is
  `--developer`. It currently unlocks only the combat Alt-X victory cheat,
  where every enemy dies ("The Gods intervene!"). While locked, Alt-X shows
  "That doesn't work".

### Command-line options

```sh
dotnet run --project src/ChampionsOfKrynn.MonoGame -- \
  --font-archive "/path/to/8X8D1.DAX" \
  --title-archive "/path/to/TITLE.DAX" \
  --geo-archive "/path/to/GEO1.DAX" \
  --geo-map 32 --geo-x 4 --geo-y 2 --geo-facing N \
  --ecl-archive "/path/to/ECL1.DAX" --ecl-script 32 \
  --treasure-archive "/path/to/ITEM1.DAX" \
  --pic-archive "/path/to/PIC1.DAX" \
  --bigpic-archive "/path/to/BIGPIC1.DAX" \
  --walldef-archive "/path/to/WALLDEF1.DAX"
```

- `--geo-map`, `--geo-x`, `--geo-y`, `--geo-facing` select an original 16x16
  map entry and a validated starting cell. Without them, exploration uses a
  synthetic dungeon.
- `--ecl-script` runs that script's SearchLocation entry point on nonzero GEO
  movement events.
- `--treasure-archive` supplies fixed TREASURE blocks; random treasure stays
  synthetic without it.

To start directly from an original DOS save slot (the title prompt is skipped
only in this case):

```sh
dotnet run --project src/ChampionsOfKrynn.MonoGame -- \
  --load-slot A \
  --save-directory "/path/to/COK/SAVE" \
  --geo-archive "/path/to/GEO1.DAX" \
  --ecl-archive "/path/to/ECL1.DAX" \
  --pic-archive "/path/to/PIC1.DAX" \
  --bigpic-archive "/path/to/BIGPIC1.DAX"
```

### Startup

The title sequence can be skipped with any key. At the Play/Demo prompt press
P or D; Demo is chosen automatically after 30 seconds (10 seconds after
returning from a demo). Demo uses the disk-2 resources and returns to the
prompt with an isolated empty party.

### Keys

| Key | Action |
|---|---|
| F8 | Mute or restore sound |
| F9 | Toggle high-contrast text |
| F10 | Toggle integer-scaled versus full-window stretch |
| F11 | Toggle fullscreen |
| F12 | Save a PNG screenshot under the ignored `screenshots/` directory |

Exploration defaults (remappable through the exploration binding map):

| Key | Action |
|---|---|
| W / Up | Move forward |
| A / Left, D / Right | Turn left, turn right |
| X / Down | Turn around |
| S | Toggle search |
| M | Toggle automap |
| B, P, K | Bash, pick, knock at a barrier |

## Historical Pascal build

The historical build requires exact copies of Turbo Pascal 6.0, Turbo
Assembler 1.0, and Microsoft EXEPACK 4.06. They are not redistributed by this
project. Place them in the `drive_c` layout described by
`origin source/champions-of-krynn/README.md`; do not commit or copy them
elsewhere in the repository. Then:

```sh
cd "origin source/champions-of-krynn"
./build.sh
```

`build.sh` writes generated output and logs inside the Pascal project and
verifies the results against the expected SHA-256 hashes. The 2026-12-06
byte-identical rebuild is recorded in
[evidence/m0-toolchain-probe.md](../../evidence/m0-toolchain-probe.md).

## Original DOS game

The **Run Original DOS Game** task runs DOSBox-X on a verified, writable copy
of the game at `~/.local/share/modern-gold-box/original-game/GAME`. The copy is
created on first use and kept, including its saves, on later runs; the files in
`original content/` stay read-only. The launcher uses PulseAudio or ALSA when
available and otherwise dummy audio.

For deterministic testing in a headless session, capture the speaker/mixer
stream outside the repository:

```sh
python3 tools/run_original_game.py \
  --audio-capture "/tmp/champions-of-krynn.raw"
```

The capture is SDL raw PCM: 44,100 Hz, stereo, signed 16-bit little-endian.
Convert it for listening with:

```sh
ffmpeg -f s16le -ar 44100 -ac 2 \
  -i /tmp/champions-of-krynn.raw /tmp/champions-of-krynn.wav
```

A capture path inside the repository is rejected, and existing capture files
are never overwritten.
