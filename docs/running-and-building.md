# Running and Building

How to run the modern applications, the historical Pascal build, and the
original DOS game. What each screen currently supports is tracked in the
[status documents](README.md#by-subsystem), not here.

Original game content is never included in this repository. Every option below
that names an archive or `ITEMS` file expects a path to a legitimately owned
copy.

## Development container

The devcontainer provides .NET 10, C# tooling, DOSBox-X, and the host utilities
required by the Pascal reconstruction's `build.sh`.

VS Code tasks: **Build Solution**, **Run MonoGame App**, and **Run Original
DOS Game**. The MonoGame task supplies the workspace's
original-content paths when that development copy is present.

## Developer CLI

`ModernGoldBox.App` only hosts the developer party-save editor; see
[developer tools](krynn/cok/developer-tools.md). Run without `--dev`, it prints usage
and exits with code 2.

```sh
dotnet run --project src/ModernGoldBox.App -- --dev --save-directory saves --slot A --content "/path/to/original content"
```

## Game application

```sh
dotnet run --project src/ModernGoldBox.Desktop
```

It opens a startup screen listing the games whose content directory is
configured: arrows and Enter, or a mouse click, to play; Esc to quit. Add
`-- --game cok` to skip the screen. `-- --game dkk` starts Death Knights of
Krynn's first slice: the opening's map, arrow keys to turn and step, F5 to
save, F7 to load. Options: `--party <path>` (a Champions of Krynn save,
character file or folder), `--load <path>`, `--save-directory <folder>`. See
[krynn/dkk/view.md](./krynn/dkk/view.md).

### Configuration

Persistent paths belong in `src/ModernGoldBox.Desktop/appsettings.json`. It
needs the save directory (`saves.directory`) and each game's original content
directory (`gameContent`, keyed by `champions-of-krynn` and
`death-knights-of-krynn`). The application discovers the expected archive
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
  where every enemy dies ("The Gods intervene!"). Charmed allies are
  released instead of killed (user override; both the menu and computer-turn
  Alt-X). While locked, Alt-X shows
  "That doesn't work".
- `sound.device` (default `AdLib`) picks the sound card, as the original
  `KRYNN.CFG` does: `Cms`, `AdLib`, `Tandy`, `PcSpeaker` or `Off`, in any
  case.
  The effects play on the Tandy chip in `Tandy` mode and on the PC speaker
  otherwise; `Off` silences the music and the effects. The equivalent
  command-line option is `--sound-device`. `Roland` is refused as not
  implemented yet.

### Command-line options

```sh
dotnet run --project src/ModernGoldBox.Desktop -- \
  --game cok \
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
- With `--title-archive`, the title music plays if `MIDI.DAX` and `SOUND.DAX`
  are in the same folder as `TITLE.DAX`. The original driver for the chosen
  card from `MIDI.DAX` runs on an emulated 8086 and drives an emulated OPL2
  chip (a C# port of ymfm) for AdLib, two emulated SAA1099 chips for CMS, an
  emulated Tandy SN76496, or an emulated PC speaker. F8 mutes it
  with the other sound.
- `--sound-device Cms|AdLib|Tandy|PcSpeaker|Off` overrides `sound.device`.

To start directly from an original DOS save slot (the title prompt is skipped
only in this case):

```sh
dotnet run --project src/ModernGoldBox.Desktop -- \
  --game cok \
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
| F12 | Save a PNG screenshot in `screenshots.directory` from appsettings.json (or `--screenshot-directory`); default the ignored `screenshots/` directory in the working directory |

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
[evidence/m0-toolchain-probe.md](../evidence/m0-toolchain-probe.md).

## Original DOS game

The **Run Original DOS Game** task runs DOSBox-X on a verified, writable copy
of the game at `~/.local/share/modern-gold-box/original-game/GAME`. The copy is
created on first use and kept, including its saves, on later runs; the files in
`original content/` stay read-only. The launcher uses PulseAudio or ALSA when
available and otherwise dummy audio.

### Sound in the devcontainer

The devcontainer has no sound device. `.devcontainer/devcontainer.json` bind
mounts the host's PulseAudio socket (`$XDG_RUNTIME_DIR/pulse/native`, which
PipeWire provides through `pipewire-pulse`) to `/tmp/pulse-native` and sets
`PULSE_SERVER=unix:/tmp/pulse-native`. After changing it, run **Dev
Containers: Rebuild Container**. Inside, `pactl info` (package `pulseaudio-utils`)
shows whether the server answers. MonoGame plays through OpenAL Soft, which
picks the Pulse backend by itself; DOSBox-X uses `SDL_AUDIODRIVER=pulseaudio`
(`tools/run_original_game.py` chooses it when `PULSE_SERVER` is set).

The shipped `KRYNN.CFG` selects Tandy 1000 sound (its second line is `T`).
DOSBox-X enables the Tandy sound chip only on Tandy machines by default, so
the launcher passes `speaker tandy=on`; without it the game is silent even
when the Pulse connection works.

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
