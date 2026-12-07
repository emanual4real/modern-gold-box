# Champions of Krynn Modern Port

`modern-gold-box` modernizes the Pascal game source in SSI's *Champions of Krynn*
into C#. The immediate goal is a faithful, testable engine with idiomatic,
maintainable modern architecture—not a visual redesign or a literal
line-by-line translation.

## Port status

As of 2026-12-07, the generated
[routine tracker](docs/pascal-function-implementation-tracker.md) inventories
908 Pascal routines: 241 are mapped as Implemented and 647 are Partial or Not
started. None are yet Verified by a reproducible reference comparison or user
acceptance. Routine counts are declaration-level coverage, not a completion
percentage for a playable game; many presentation adapters and cross-system
callbacks remain partial even where their headless rules exist.

The current priority is to complete one shared observable interaction rather
than add another broad subsystem: View Character and its Items, equipment,
spell, money, and derived-stat behavior. The same session must serve the main
menu, camp, combat, and post-combat instead of each screen maintaining a
different partial implementation. Once the shared flow works, compare it
through startup, load/save selection, the loaded party, and the first
wilderness encounter. Record each accepted comparison in the
[user testing notes](docs/user-testing-notes.md) and promote routine status only
when its evidence meets
[Step 13](docs/PORTING_README.md#step-13-track-evidence-and-close-a-porting-slice).

## Repository contents and boundaries

- `archive/` contains previous reverse-engineering work, notes, tools, and
  evidence that may be useful when reconstructing behavior. Treat this
  directory as read-only; do not edit it. Useful evidence or tools may be
  copied into the root `evidence/` or `tools/` directory and maintained there.
- `origin source/` contains the game source code being used as the reference
  for modernization. Treat this directory as read-only; do not edit it.
- `original content/` contains original game files and content. Treat this
  directory as read-only, and do not copy any of its contents into the modern
  project or elsewhere without asking first.

  ## Console character creation

  Run `dotnet run --project src/ModernGoldBox.App` from the directory where you
  want saves stored. The main menu starts without a party. After creating and
  confirming a character, its name determines the `.who`, `.stf`, and
  `.sfx` filenames in `saves/` under the current directory. Filenames use the
  first eight ASCII letters, digits, hyphens, or underscores of the name in
  uppercase. Existing files are not overwritten. Saving through a
  symbolic link or inside the protected source and original-content trees is
  refused.

  The saved character is freed from the active creation flow and is not added
  to the party automatically. Use **Add Character to Party** to select saved
  characters by filename; press Enter to return to the main menu.

  **Save Current Game** saves the current party in a modern A-J slot under
  `saves/`, asking before replacing an existing slot. These snapshots are not
  original DOS game saves and do not contain the original world state.
  Use **Load Saved Game** from the empty-party main menu to restore a modern
  slot by number or letter. The `--camp-demo` can also load these party slots.
  **View Character** shows a character sheet and an Items menu. To ready or
  unready supported ordinary and special items, provide your own original
  `ITEMS` file, for example:

  ```sh
  dotnet run --project src/ModernGoldBox.App -- --items-file "/path/to/ITEMS"
  ```

  Successful ready/unready actions show an equipment-adjusted AC, THAC0, and
  movement estimate; recalculation is incomplete and does not include every
  original effect. The character sheet also shows these estimates when returning
  from Items; its main AC and THAC0 values are base values.
  Special items are accepted when their removal callback is implemented;
  unsupported callbacks are reported without changing equipment state. Other
  item actions, spells, and money actions are not yet connected. Equipment
  changes remain in the party until the game is saved or the character is
  removed.
  **Modify Character** lets eligible party members edit abilities, maximum hit
  points, and name. Kept edits remain in the party; save the game or remove the
  character to write them to disk.
  **Train Character** and **Knight Change Classes** appear only while a
  training mask is set, as they do inside the original's training halls.
  Training halls are not connected yet, so supply the mask yourself to try
  them, for example `-- --training-mask 255` to train every class. A mage who
  gains a level is offered only spells allowed by its robe and available slot level.

  ## MonoGame startup

  Run `dotnet run --project src/ChampionsOfKrynn.MonoGame` to open the
  DesktopGL shell. The game starts with an empty party. Select **Create New
  Character**, choose race, gender, class, deity and alignment when applicable,
  preview the generated character sheet and answer `Reroll stats?` with Y or N.
  After accepting the roll, enter the character name and answer `Save Name?`.
  Select/Exit menu actions, S/E hotkeys, and Escape follow the source flow.
  The icon appearance editor supports head/weapon (body), both color layers,
  size, rollback/Keep/Exit, and old/new previews from configured CHEAD/CBODY
  archives.

  Persistent launch paths belong in
  `src/ChampionsOfKrynn.MonoGame/appsettings.json`. It exposes only the save
  directory and the directory containing the required original game content.
  The application discovers the expected `8X8D1.DAX`, `TITLE.DAX`, `GEO1.DAX`,
  `ECL1.DAX`, picture, wall, item, monster, sprite, combat, and optional disk-2
  demo filenames within that directory. Relative paths are resolved from the
  directory containing the configuration file. The application looks for
  `appsettings.json` in the working directory and then beside the executable.
  Both configured directories are required. They may be omitted only when
  equivalent paths are supplied on the command line.
  Select another file with:

  ```sh
  dotnet run --project src/ChampionsOfKrynn.MonoGame -- \
    --config "/path/to/appsettings.json"
  ```

  Command-line options override matching values from `appsettings.json`, so
  existing launch scripts continue to work.

  To use the original 8x8 font, supply a user-owned DAX archive:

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

  The application reads font entry 201 at runtime and validates its exact
  177-glyph, 1,416-byte layout. `TITLE.DAX` entries 1-4 are decoded for the
  original 5/10/10-second title sequence. Entry 4 is composited over the
  retained entry-2/entry-3 frame exactly as in the source, followed by the
  credits. Press any key to skip the sequence. GEO options select the 16x16
  original map entry and validated starting cell; if they are omitted, the
  exploration screen uses its synthetic dungeon. When an ECL script is supplied,
  nonzero GEO movement events run its SearchLocation entry point. Print,
  timing/map-refresh, PICTURE, LOAD FILES, LOAD PIECES, and bounded NEW SCRIPT
  transitions are presented or applied. ECL number/string prompts and vertical
  or horizontal menus pause the script until MonoGame receives a response;
  an unsupported event pauses with an explicit status message. The application
  can decode bounded fixed TREASURE blocks from the configured ITEM archive;
  random treasure remains synthetic when no matching block archive is supplied.
  To begin directly from an original DOS party save, point at the save folder
  and slot:

  ```sh
  dotnet run --project src/ChampionsOfKrynn.MonoGame -- \
    --load-slot A \
    --save-directory "/path/to/COK/SAVE" \
    --geo-archive "/path/to/GEO1.DAX" \
    --ecl-archive "/path/to/ECL1.DAX" \
    --pic-archive "/path/to/PIC1.DAX" \
    --bigpic-archive "/path/to/BIGPIC1.DAX"
  ```

  The title prompt is skipped only for an explicitly loaded slot. The restored
  camp/world becomes the active session and any configured GEO/ECL/PIC/item
  loaders are applied to it.
  keeps no copied font, picture, map, or script asset. Invalid paths or archives are reported
  explicitly and use text/synthetic fallbacks. The **Run MonoGame App** VS Code
  task supplies the workspace's original-content paths when that development
  copy is present.

  After the introduction clears, the Play/Demo prompt uses the original row-24
  horizontal menu colors on a clean screen. Press P for Play or D for Demo;
  after 30 seconds the startup prompt selects Demo automatically. Returning
  from Demo replays the introduction and uses a 10-second chooser timeout. The
  credits frame and ordinary
  startup frame come from 8X8D1 entry 202. Demo uses the disk-2
  ECL/GEO/PIC/WALLDEF/MON resources supplied by the
  VS Code task, advances ECL delays and combat turns automatically, and returns
  to the selector with an isolated empty party when it finishes or is
  interrupted.

  MonoGame shares one asset-backed source-frame renderer across the startup
  menu, exploration, and camp screens. The reusable presentation layer also
  includes source-style horizontal hotkey parsing and paged vertical menu state
  for later screen integration. MonoGame screens share pressed/released input
  edge tracking, the Play/Demo row supports scaled mouse clicks, and the
  320x200 framebuffer is centered with aspect-preserving point sampling rather
  than stretched to the window. F10 toggles this integer-scaled mode versus
  full-window stretching, F11 toggles fullscreen, F12 writes a PNG under the
  ignored local `screenshots/` directory, F9 toggles high-contrast text, and
  F8 mutes or restores native sound. Exploration and combat action bindings
  are exposed through reusable remappable input maps.

  The MonoGame startup menu now connects character creation, saved-character
  addition, party-member drop/remove/modify/view, modern party save/load,
  training, knight promotion, input initialization, and the main game-loop
  transition for adventuring. **Begin Adventuring** opens a playable synthetic
  dungeon or selected original GEO map with a first-person wireframe viewport
  and local map. When ECL wall definitions and companion symbol sets are
  available, the centered front wall uses original 8x8 slice symbols for the
  nearest three depth forms: W moves
  forward, A/D turn, X turns around, S toggles search, M toggles the automap,
  B/P/K handle barriers, C or E enters camp, and Q exits. Camp supports
  character view, rest, fix, memorization, scribing, and party-order/drop
  operations; casting and save adapters remain separate. View currently shows a character
  summary; inventory, money, original GEO/ECL scene loading, wall
  textures, and the original 3D slice renderer remain separate adapter work.
  Native PC-speaker PCM playback now covers source sound commands used by
  exploration steps and ECL sound events. The original auxiliary idle-voice
  duration-clearing defect is preserved behind an explicit compatibility
  switch; MonoGame uses the corrected playable mode by default. Tandy playback
  and reference-audible verification remain open.
  ECL print events retain and paginate the original-style 38 by 6 message
  window, pausing on “Press any key to continue” while the demo advances pages
  automatically. Clear-first print and PRINT RETURN line behavior are shared
  with the same reusable pager.
  Reusable M6 raster adapters now cover 24 by 24 cursor save/composite/restore
  behavior and two-frame icon placement, clipping, black transparency, and
  facing-based mirroring. Production overland/icon call sites remain unconnected.
  Exploration action keys now pass through a reusable binding map rather than
  hard-coded checks. W/up, A/left, D/right, X/down, M, S, B, P, and K remain the
  defaults and composition code can replace any action's bindings.
  Combat presentation is unpinned: target and movement selection now highlight
  their battlefield cell, actor action frames display for 350ms, hit/miss/move
  actions play native PC-speaker cues, and combat navigation/activation controls
  are remappable. Bounded manual aiming can move over the 50 by 25 arena,
  validates existing creature footprints/range, confirms through normal combat
  commands, and pulses the target (red for downed results). Exact
  one-side/multi-selection area policy, ranged/ammunition gates, full body
  footprint repaint and reference timing remain open. The combat battlefield
  now renders the source 7 by 7 arena viewport with 24-pixel tiles and scrolls
  its origin through the source center/delta rule. Completed encounters expose
  a five-row paged action log in the right panel.
  Source ground-area spells now retain the selected cell through
  delayed casts, collect source-radius targets, and use one shared damage roll.
  Source-specific projectile
  sounds for spell IDs 47 and 51, plus the default spell command, now flow
  through the same cue service. Ranged projectile COMSPR IDs, frame count,
  pace, mirror direction, and sound now follow the source item-type branch;
  spell projectiles use 18/146. Downed combatants alternate COMSPR 25/153 over
  the source nine 10ms frames. User-owned assets fall back to a bounded marker.
  Combat status messages use configurable
  elapsed-time text reveal rather than replacing the entire line instantly.
  ECL message pages can now reveal one configured number of characters per
  second from elapsed frame time. Demo playback waits for the current page to
  finish revealing before its continuation pause; exact source `gameDelay`
  calibration remains configurable.

The Pascal code in `origin source/` is the reference source for the
modernization. Read and use it to understand and port behavior, but keep it
unchanged. New implementation belongs in the modern C# project and should
express the same behavior using idiomatic C# types and boundaries rather than
copying the original Pascal/DOS architecture.

## Recommended language

### C# — recommended primary implementation language

C# is the best default choice for this port:

- It maps naturally to the game's records, flags, linked lists, dispatch
  tables, menus, and state machines.
- It provides strong tooling, debugging, testing, and cross-platform support.
- Its binary primitives support deterministic, explicitly sized record and
  asset decoders.
- It supports a clean separation between a platform-independent engine and
  desktop, web, or graphics front ends.
- It is more approachable for a long-term preservation project than C or
  C++, while retaining enough control for exact DOS data layouts.

Use .NET 10 and design the core as a platform-independent class
library. Add a separate presentation project for the user interface; do not
put rendering concerns in game-rule code.

## Development container

The devcontainer provides .NET 10, C# tooling, DOSBox-X, and the host utilities
required by the Pascal reconstruction's `build.sh`.

The historical Pascal build also requires exact copies of Turbo Pascal 6.0,
Turbo Assembler 1.0, and Microsoft EXEPACK 4.06. These tools are not
redistributed by this project. Before running the historical build, place
them in the `drive_c` layout described by
`origin source/champions-of-krynn/README.md`; do not commit or copy these files
elsewhere in the repository. Once supplied, run:

```sh
cd "origin source/champions-of-krynn"
./build.sh
```

`build.sh` creates generated output and logs inside the Pascal project and
verifies the outputs against the expected SHA-256 hashes. Keep the reference
Pascal, batch, and assembly source files unchanged.

### Alternatives

- **C++** is appropriate if exact memory behavior, maximum renderer
  performance, or reuse of low-level Gold Box tools becomes more important
  than maintainability. It increases pointer, lifetime, and portability risk.
- **Rust** offers strong memory safety and reproducible binary parsing, but its
  ownership model would make a direct port of the globally mutable,
  pointer-heavy state more expensive. Consider it for parsers or isolated
  tooling rather than the first engine implementation.
- **TypeScript** is useful for a browser viewer, save editor, visual debugger,
  or companion application. It is less suitable as the sole language for the
  complete engine because precise binary I/O and large, stateful simulations
  are clearer in C#.
- **Free Pascal** would be the lowest-friction mechanical translation, but it
  would preserve too much of the original architecture and constrain the
  modernization goal.

## Proposed architecture

Keep these projects independent:

```text
modern-gold-box/
  docs/                       Findings, assumptions, format notes
  evidence/                   Active evidence copied or derived from research
  tools/                      Active reusable research and development tools
  fixtures/                   Synthetic, non-proprietary test vectors
  src/
    ModernGoldBox.Engine/             Reusable deterministic game rules
    ModernGoldBox.Formats/            Reusable archive and format primitives
    ModernGoldBox.Emulation/          Optional DOS/device compatibility
    ModernGoldBox.Presentation/       Reusable rendering and input abstractions
    ChampionsOfKrynn.Core/            Game-specific state and rules
    ChampionsOfKrynn.Formats/         Game-specific records and formats
    ChampionsOfKrynn.Presentation/    Game-specific screens and interaction flow
    ChampionsOfKrynn.Console/         Temporary console-only fake presentation
    ChampionsOfKrynn.MonoGame/        DesktopGL 2D presentation shell
    ModernGoldBox.App/                Application composition and lifecycle
  tests/
    ModernGoldBox.Engine.Tests/
    ModernGoldBox.Formats.Tests/
    ChampionsOfKrynn.Core.Tests/
    ChampionsOfKrynn.Formats.Tests/
```

Architectural rules:

- Core rules must not depend on graphics, audio, files, or the UI framework.
- Reusable presentation infrastructure must not contain
  *Champions of Krynn*-specific menus, layouts, terminology, or asset behavior.
- Game-specific presentation belongs in `ChampionsOfKrynn.Presentation` and
  consumes reusable presentation services rather than duplicating them.
- Temporary console/demo adapters live in `ChampionsOfKrynn.Console`, so they
  remain useful without becoming the dependency boundary for the future
  graphical presentation.
- Presentation-facing code should target reusable contracts in
  `ModernGoldBox.Presentation` and game-specific contracts in
  `ChampionsOfKrynn.Presentation`; console implementations belong in
  `ChampionsOfKrynn.Console`.
- Preserve byte layouts only at format boundaries. Use named modern types
  internally rather than unions, absolute offsets, and implicit packing.
- Represent original limits explicitly with `checked` arithmetic, integer
  widths, validation, and documented overflow behavior.
- Inject randomness and the clock so scenarios can be replayed deterministically.
- Treat ECL scripts and original game data as external inputs supplied by the
  user from a legitimately owned copy.
- Record each inferred behavior with its reproducible evidence, confidence,
  assumptions, and remaining unknowns.

## Conversion checklist

### 0. Scope and legal boundaries

- [ ] Confirm the project is a Pascal-to-C# modernization that preserves game
      behavior while not redistributing original game assets.
- [ ] Keep `original content/`, extracted proprietary content, and original
      executables outside the distributable project.
- [ ] Decide which original release is the first compatibility target;
      recommend v1.2 to match the reconstructed reference's default branch.
- [ ] Define support for DOS save files, character files, DAX archives, GEO
      maps, and ECL scripts.
- [ ] Decide whether visual fidelity or behavior fidelity is the initial
      milestone.

### 1. Reference baseline

- [ ] Build the reconstructed reference with its documented exact toolchain
      and record `START.EXE` and `GAME.OVR` hashes.
- [ ] Create a behavior catalog from the source reconstruction and
      controlled DOSBox-X observations. Maintain active notes in root-level
      `evidence/`, not in `archive/`.
- [ ] Create a module map: boot, UI, character, camp, magic, exploration,
      ECL, combat, post-combat, save/load, graphics, audio, and I/O.
- [ ] Identify global-state ownership and replaceable dependencies for each
      module.
- [ ] Preserve original defects separately from implementation goals; decide
      per behavior whether the port must reproduce, warn about, or repair it.

### 2. Data and parser foundations

- [ ] Create synthetic, non-proprietary fixtures for every binary parser.
- [ ] Implement bounded readers for little-endian integers, fixed strings,
  flags, bit fields, run-length data, arrays, and resource archives.
- [ ] Document and validate character, item, effect, map, and combat record
      layouts.
- [ ] Add round-trip tests without relying on proprietary fixture data.
- [ ] Verify malformed lengths, truncated input, invalid IDs, and unsupported
      versions fail with explicit errors.
- [ ] Define a neutral asset format or runtime adapter for user-supplied
      original resources.

### 3. Engine foundations

- [ ] Keep `ChampionsOfKrynn.Core` free of UI and file-system dependencies.
- [ ] Model party members, inventories, effects, clocks, zones, maps, and
      combatants with named immutable or mutation-controlled types.
- [ ] Replace shared global state incrementally with owned sessions and
      services.
- [ ] Port identifiers from the `C_*` include units into typed enums and
      constants.
- [ ] Introduce injectable random-number, timer, input, audio, and save
      interfaces.
- [ ] Add event messages or return results for commands instead of drawing
      directly to a screen.

### 4. Observable pilot: camp

Use `camp.pas` as the first gameplay slice because it exercises character
state, menus, spells, rest, healing, saving, and copy-protection state without
requiring the full renderer or combat engine.

- [ ] Specify camp commands: Cast, Memorize, Scribe, Display, Rest, Fix,
      Alter, Save, and Exit.
- [ ] Port spell-slot calculation and preparation-time rules.
- [ ] Port pending memorization and scribing semantics.
- [ ] Port party ordering, dropping, difficulty, speed, icon, and display
      options.
- [ ] Port healing calculations and rest interruption through injected
      services.
- [ ] Isolate original copy-protection checks behind an optional compatibility
      component.
- [ ] Reproduce and label known camp defects rather than silently correcting
      them during the first compatibility pass.
- [ ] Add deterministic state-transition tests for every camp command and
      every documented edge case.

### 5. Core game systems

- [ ] Character generation, progression, classes, races, saving throws, and
      derived statistics
- [ ] Inventory, money, equipment, weight, shops, temples, and treasure
- [ ] Spell definitions, targeting, effects, dispatch, and duration
- [ ] Overland/dungeon exploration, doors, barriers, maps, and automapping
- [ ] ECL/GBVM operand decoding, opcodes, control flow, entry points, and
      script-to-engine callbacks
- [ ] Combat setup, initiative, movement, pathing, actions, AI, damage,
      effects, morale, and post-combat cleanup
- [ ] Save/load compatibility and version migration
- [ ] Input, sound, timing, animation, and event scheduling

### 6. Presentation layer

- [x] Select the first renderer after the core can run headless; consider
      SDL-based rendering or Avalonia/Skia for a native desktop shell.
- [x] Implement an abstract text screen and menu model before a retro renderer.
- [x] Support keyboard first, then mouse and optional gamepad/joystick.
- [x] Keep original resolution rendering and palette presentation switchable
      from the modern UI through scaling and high-contrast controls.
- [x] Load user-supplied original artwork and fonts through validated adapters;
      never include those assets in this repository.
- [x] Add optional scaling, screenshots, accessibility controls, and input
      remapping without changing core behavior.

### 7. Compatibility and verification

- [ ] Add scenario tests derived from controlled observations and synthetic
      vectors.
- [ ] Compare state transitions between DOSBox-X and `ModernGoldBox.App` for camp,
      exploration, combat, and ECL scenarios.
- [ ] Compare parser output before and after refactors with normalized state
      dumps.
- [ ] Record reproducible commands, tool versions, source offsets, and expected
      results for every evidence-backed rule.
- [ ] Test save-file compatibility against disposable user-owned copies.
- [ ] Run tests on Windows, Linux, and macOS.

### 8. Milestones

- [ ] **M0: Loader** — open and validate supported user-supplied formats.
- [ ] **M1: Headless rules** — create/load a party and advance deterministic
      state.
- [ ] **M2: Camp** — complete the camp flow with no game renderer.
- [ ] **M3: Exploration** — render a map and run a small supported ECL scenario.
- [ ] **M4: Combat** — resolve one reproducible encounter end to end.
- [ ] **M5: Compatibility** — load a supported saved game and complete a
      representative play session.
- [x] **M6: Modern UI** — add configurable rendering, input, audio, and
      accessibility without changing engine semantics.
- [ ] **M7: World/save compatibility** — share original world zones across
      map/ECL/camp state and round-trip original `SAVGAMx.DAT` sessions. See
      `docs/m7-save-world-status.md`.

## Evidence standard

For each reverse-engineering or compatibility task, record:

1. The observed behavior or format.
2. Supporting file offsets, byte patterns, disassembly, source locations, or a
   reproducible test.
3. Unknown, conflicting, or unverified evidence.
4. Confidence and assumptions.
5. The smallest next experiment or implementation.
6. The reusable notes, scripts, and synthetic fixtures needed to reproduce it.
7. Any new or completed checklist item.

## First recommended implementation

Start with a C# solution containing `ChampionsOfKrynn.Formats`,
`ChampionsOfKrynn.Core`, and their focused test projects. Before writing a
renderer, implement typed character/item records, deterministic random
behavior, and the `camp.pas` state transitions. This creates a testable
compatibility boundary while avoiding premature reproduction of the original
global-state architecture.


The VS Code task **Run Original DOS Game** runs DOSBox-X using a verified,
writable copy of the game under
`~/.local/share/modern-gold-box/original-game/GAME`. The task creates this
copy on first use and retains it, including game saves, on subsequent runs.
The original game files remain read-only. The launcher auto-selects PulseAudio
or ALSA when available and otherwise uses dummy audio rather than failing.
For deterministic testing in a headless/container session, capture the DOS
speaker/mixer stream outside the repository:

```sh
python3 tools/run_original_game.py \
  --audio-capture "/tmp/champions-of-krynn.raw"
```

The capture is SDL raw PCM at 44,100 Hz, stereo, signed 16-bit little-endian.
If `ffmpeg` is available, convert it for listening with:

```sh
ffmpeg -f s16le -ar 44100 -ac 2 \
  -i /tmp/champions-of-krynn.raw /tmp/champions-of-krynn.wav
```

Capture output is rejected when it targets the repository, and existing
capture files are never overwritten.
