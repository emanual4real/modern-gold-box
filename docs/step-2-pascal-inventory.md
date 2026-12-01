# Step 2: Pascal Module Inventory

## Scope and method

This inventory covers the 51 Pascal program/unit files under
`origin source/champions-of-krynn/src/` and the 20 constant units under
`src/includes/`. It is based on each unit's source comment, interface,
`uses` clauses, and identifiable side effects at source revision
`bc5b8679b5ba2b5effa686de2ae07143c7019812`.

The "C# destination" is a proposed owner, not proof of a final API. A module can
be split when its Pascal responsibilities cross architectural boundaries.
`Types`, `GDConsts`, and `GDVars` must be decomposed rather than copied as three
large global C# declarations.

In this inventory, game-specific "Presentation" destinations mean
`ChampionsOfKrynn.Presentation`. `ModernGoldBox.Presentation` is reserved for
reusable rendering, layout, animation, and input abstractions that could serve
another game.

## Entry point and top-level flow

`fixmain.pas` is the Pascal program:

```text
FixMain
  -> GameBoot (unit initialization/configuration)
  -> GameInit.InitializeGame
  -> Intro.Introduction, unless the Woof argument is supplied
  -> SndLoad.StartSound
  -> CopyProt.CopyProtection
  -> CharGen.MainMenu
  -> EclVm.GameLoop
  -> shutdown
```

`fixmain.pas` also references every overlay unit so the DOS overlay manager can
load the implementation. Overlay priming procedures are packaging concerns and
do not have a one-to-one role in C#.

## Shared foundations

| Pascal file | Responsibility and exported contracts | Dependencies / side effects | Proposed C# destination |
|---|---|---|---|
| `types.pas` | Shared records and named types for items, effects, characters, combat, terrain, maps, scripts, graphics, and input. No implementation code. | Depends on `C_Gbvm`; supplies the common Pascal type identity used by nearly every unit. | Split across `ChampionsOfKrynn.Core`, `ModernGoldBox.Engine`, and format DTOs. |
| `gdvars.pas` | Mutable global state grouped by subsystem in data-segment order. | Owned state read and written across almost the entire program. | Replace with owned `GameSession` state and subsystem state objects in the engine/core projects. |
| `gdconsts.pas` | Initialized tables for protection data, character rules, spells, text, graphics, combat, and game data. | Depends on `Types`, `C_Keys`, `C_Dir`; exposes tables globally. | Split into typed immutable rule sets, compatibility data, and presentation catalogs. |
| `emptyc.pas` | Placeholder unit with no state or behavior. | None. | No C# equivalent unless overlay ordering needs a documented compatibility no-op. |

## Startup, configuration, and application lifecycle

| Pascal file | Responsibility and exported contracts | Dependencies / side effects | Proposed C# destination |
|---|---|---|---|
| `fixmain.pas` | Program entry point, title flow, copy-protection check, game loop, and shutdown. | DOS/Crt, overlays, all major game units. | `ModernGoldBox.App`; orchestration only. |
| `gameboot.pas` | Startup and interactive `KRYNN.CFG` creation/loading; graphics, sound, input, save path, joystick, overlays, and Tandy memory. Runs during unit initialization. | DOS/config files, device probes, video memory, joystick, overlay setup. | Split between App configuration and `ModernGoldBox.Emulation`. |
| `gameinit.pas` | `InitializeGame`, `ResetGameState`, persistent graphics allocation, and soft-reset state. | Mutates most startup state; depends on graphics and effects systems. | App/engine session factory; explicit initialization rather than module initialization. |
| `modeinit.pas` | Developer-mode unlock behavior. | `GDConsts`, `GDVars`. | App-only development configuration. |
| `intro.pas` | Title screens and credits, with temporary sound driver ownership. | Video, sound, portraits, input, game data. | `ModernGoldBox.Presentation` plus App sequencing. |
| `heaperr.pas` | Out-of-memory handler; offers save during an active game and exits otherwise. | Global heap callback, UI, save, process exit. | Explicit persistence/error policy in the App and persistence projects; do not install a process-global heap hook. |
| `copyprot.pas` | Documentation-lookup copy-protection challenge. | Random selection, `GDConsts`, UI, global state. | Optional `ChampionsOfKrynn.Core` policy invoked by App; externally authenticated. |

## File formats, storage, and save behavior

| Pascal file | Responsibility and exported contracts | Dependencies / side effects | Proposed C# destination |
|---|---|---|---|
| `daxio.pas` | DAX directory/RLE loading, file lookup, disk prompting, DOS filenames, volume labels, BIOS text output, and push/pop disk state. | File I/O, RLE, sound, BIOS video, mutable disk paths. | Split: bounded DAX parser in `ModernGoldBox.Formats`; file selection and disk prompting in Emulation/App; BIOS output in Presentation compatibility adapter. |
| `saveload.pas` | Game and character persistence; `.who`, `.stf`, `.sfx`, `.sav`, creature data, party creation, save deletion, icon rebuilding, and `SAVGAMx.DAT`. | Extensive file I/O, UI, graphics, character recalculation, DOS errors. | Format parsing in `ChampionsOfKrynn.Formats`/`ModernGoldBox.Formats`; state services in `ChampionsOfKrynn.Core`; user prompts in Presentation/App. |
## Character, item, and party rules

| Pascal file | Responsibility and exported contracts | Dependencies / side effects | Proposed C# destination |
|---|---|---|---|
| `chargen.pas` | Character generation, add/drop/train party operations, top-level `FUNCTION` menu, icon editing, knight advancement, and input setup. | UI, files, graphics, joystick, save/load, class rules. | Rule service in `ChampionsOfKrynn.Core`; workflow adapters in Presentation/App. |
| `classcal.pas` | `RecalcClassStats`, cleric slots, saves, thief skills, and current/earlier class selection. | `Types`, menu/global tables, `GDVars`; currently mixed with menu/debug dependencies. | `ChampionsOfKrynn.Core` pure calculation services. |
| `charhlp.pas` | Character, inventory, combat display, status, strength, encumbrance, item helpers, selection, damage, healing, and UI helpers. | Broad dependencies spanning rules, graphics, pathing, sound, menus, and globals. | Split pure character/item methods into `ChampionsOfKrynn.Core`; UI rendering into Presentation. |
| `viewchar.pas` | Character sheet, inventory/trade/drop menus, spell menu, item use, equipment readiness, and stat display. | UI, money, magic, class, save/global state. | Character query/commands in Core; screen flow in Presentation/App. |
| `money.pas` | Currency values, pooling, sharing, trading, dropping, treasure generation, random items, and appraisal. | Rules mixed with menus, random generation, UI, and globals. | Pure economy/item rules in Core with generated random values injected. |
| `magic.pas` | Spell menus, ranges/durations, casting, memorization, scribing, scroll use, spell dispatch, and spell/breath effects. | Randomness, effects, maps, combat, UI, sound, global state. | Spell definitions/resolution in Core; menu selection in Presentation; format-backed tables in Formats. |
| `effhndlr.pas` | Effect callback dispatch, transformations, combat modifiers, and persistent effect cleanup. | Large global callback-style dependency graph; UI and combat/map effects. | Typed `EffectHandler` strategy/registry in `ChampionsOfKrynn.Core`. |
| `fxengine.pas` | Effect-list lifecycle, triggers, attack rolls, saves, dice, damage, Strength encoding, healing/revival, and area effects. | Randomness, rendering, pathing, class rules, character state, globals. | `ModernGoldBox.Engine` generic mechanics plus `ChampionsOfKrynn.Core` effect registrations. |
| `camp.pas` | Camp menus, noncombat preparation/casting, party order, rest, fixing, options, saving, and copy-protection cadence. | UI, save, character generation, view, time, magic, effects, protection, globals. | Camp commands/session reducer in `ChampionsOfKrynn.Core`; menus in Presentation. |
| `gametime.pas` | Seven-component game clock, time advancement, camp rest, healing ticks, and clock repaint. | Character/magic/effects rules plus UI and globals. | `ModernGoldBox.Engine` clock service plus Core camp/rest rules. |
| `shop.pas` | Merchant and shop flow, purchase, character view, money, and appraisal. | Menus, ECL, money, character display, globals. | Shopping commands in Core; menu workflow in Presentation/App. |
| `temple.pas` | Healing, cure, resurrection, and temple service menus. | UI, money, magic, effects, class/status rules. | Temple rules in Core; menu flow in Presentation. |

## Exploration, maps, and movement

| Pascal file | Responsibility and exported contracts | Dependencies / side effects | Proposed C# destination |
|---|---|---|---|
| `explore.pas` | `ResolveMovement`, locked doors, map menu, dungeon/wilderness movement, and exploration flow. | UI, sound, maps, camp, save, view, ECL-facing state. | Exploration service in `ModernGoldBox.Engine`/Core with map adapters and input commands. |
| `mapcurs.pas` | Draw/restore overland party cursor over saved map pixels. | Direct blitting and globals. | Presentation cursor layer. |
| `maptiles.pas` | 2D tile/icon animation loading and rendering. | Graphics, DAX-derived data, UI, globals. | Format/model in Formats; renderer in Presentation. |
| `mapview.pas` | Chooses and redraws the current 3D map view, sky colors, or picture. | 3D view, portraits, tiles, graphics state. | Presentation scene coordinator. |
| `view3d.pas` | Perspective dungeon renderer, automap, GEO/WALLDEF loading, walls/barriers/events. | DAX, maps, graphics, globals. | `ModernGoldBox.Formats` for map data; Presentation for ray/grid rendering; Core for event semantics. |
| `pathing.pas` | Combat path walking, direction checks, and target-list construction. | Combat map and globals. | Pure pathing algorithms in `ModernGoldBox.Engine`. |

## ECL and game scripting

| Pascal file | Responsibility and exported contracts | Dependencies / side effects | Proposed C# destination |
|---|---|---|---|
| `eclmenu.pas` | Script variable/GBVM access, ECL operand decoding, menus, movement, theft, damage, script and creature loading. | DAX, save, UI, maps, combat state, globals. | Bytecode IO/operand layer in Formats/Engine; callbacks in App/Core. |
| `eclvm.pas` | `GameLoop`, ECL block loading, interpreter loop, control flow, opcode dispatch, encounter/parlay orchestration. | Nearly all game systems and UI. | `ModernGoldBox.Engine` VM plus `ChampionsOfKrynn.Core` command callbacks. |
| `debug.pas` | ECL opcode names and debug trace output. | UI and globals. | Logging/diagnostics in App or tools. |

## Combat and post-combat

| Pascal file | Responsibility and exported contracts | Dependencies / side effects | Proposed C# destination |
|---|---|---|---|
| `combatst.pas` | Combat setup, arena construction, record initialization, creature placement, and interface activation. | Save/character/effect/map/UI systems and globals. | Combat setup service in Core; scene commands in Presentation. |
| `combat.pas` | Combat round and player-turn driver. | AI, actions, time, magic, effects, maps, UI, input, globals. | Combat coordinator in `ModernGoldBox.Engine`/Core. |
| `cbtacts.pas` | Combat actions, targeting, movement, attacks, opportunity attacks, fleeing, special attacks, and combat spells. | Nearly all combat/rule/UI dependencies. | Explicit combat command handlers and queries in Engine/Core. |
| `combatai.pas` | Automated combatant turns and equipment/spell/item selection. | Combat actions, magic, effects, pathing, UI, randomness, globals. | Injected AI policy in Core. |
| `cbtmap.pas` | Combat arena viewport, placement, line/coordinate checks, icon visibility, and downed-creature bookkeeping. | Graphics, sound, map state, globals. | Split pure arena model into Engine and rendering into Presentation. |
| `postcbt.pas` | Experience, result summary, loot, creature cleanup, NPC treasure share, and bank hand-out. | Shop, ECL, character, money, magic, effects, UI. | Post-combat commands in Core; summary/loot UI in Presentation. |

## Input, menus, text, graphics, and sound

| Pascal file | Responsibility and exported contracts | Dependencies / side effects | Proposed C# destination |
|---|---|---|---|
| `gameio.pas` | Unified input pending/read/flush, synthesized mouse/joystick input, sound toggle, debug input, exit, and overlay reads. | DOS keyboard, mouse, joystick, sound, globals. | Input abstraction in Presentation/App; persistence adapter for reads; no game-rule dependency. |
| `menucore.pas` | Horizontal/vertical menus, yes/no menus, bottom-line clearing, and string-list allocation. | Input, text, mouse, joystick, portraits, graphics, globals. | Abstract menu view models in Presentation; pure selection results passed to Core. |
| `mouse.pas` | INT 33h mouse initialization, visibility, coordinates, cursor, reset, and direction. | DOS interrupt and globals. | `ModernGoldBox.Emulation` compatibility adapter or native Presentation input. |
| `joystick.pas` | Game-port probing, calibration, position zones, buttons, and assembly `ReadJoystick`. | DOS/game port, CRT, globals. | Optional Emulation adapter and native gamepad mapping. |
| `textrend.pas` | Game font, text drawing, EGA/CGA/Tandy blitting, message wrapping, prompts, number/string input, pauses, and screen clearing. | DAX, BIOS/DOS, mouse, direct graphics memory, globals. | Presentation text/layout renderer plus App input workflow. |
| `border.pas` | Window frames and rectangle clearing. | Direct blit/video memory, symbols, mouse. | Presentation decorative renderer. |
| `sym8x8.pas` | Loads and renders 8x8 graphics-symbol sets. | DAX graphics, blit, input, globals. | Formats for symbol data; Presentation renderer. |
| `blit.pas` | Picture conversion, compositing, mirroring, clipping, palettes, and CGA/EGA/Tandy display. | DAX, direct video, mouse, DOS memory, globals. | Core-neutral image model in Formats plus renderer in Presentation/Emulation. |
| `portrait.pas` | Portrait, animation, 3D sprite, and big-picture loading/display. | DAX, graphics, mouse, UI, globals. | Asset formats plus Presentation animation/rendering. |
| `sounddrv.pas` | Interrupt-driven PC-speaker/Tandy command driver. | Interrupts, global timing/sound state, constant units. | Optional Emulation backend; modern audio should implement an interface. |
| `sndload.pas` | MIDI and sound-effect load/dispatch and timer installation. | DAX, DOS memory, interrupts, sound buffers. | Formats + audio adapter. |

## Constant units

These units currently provide global Pascal constants. In C#, prefer scoped
enums and constants owned by the domain concept that consumes them.

| Pascal file | Meaning | Proposed C# destination |
|---|---|---|
| `includes/c_class.pas` | Single and multiclass IDs in table order. | `ChampionsOfKrynn.Core/Classes`. |
| `includes/c_cond.pas` | Effect trigger conditions. | `ChampionsOfKrynn.Core/Effects`. |
| `includes/c_dir.pas` | Compass directions and heading slopes. | `ModernGoldBox.Engine/Direction`. |
| `includes/c_effect.pas` | Effect IDs and handler table indexes. | `ChampionsOfKrynn.Core/Effects`. |
| `includes/c_ega.pas` | EGA ports and plane-mask values. | `ModernGoldBox.Emulation/Video`. |
| `includes/c_gbvm.pas` | Script-visible memory addresses/zone indexes. | Format compatibility model plus ECL engine. |
| `includes/c_ifc.pas` | Interface-state values. | App/Presentation state enum. |
| `includes/c_init.pas` | Combat initiative constants. | `ModernGoldBox.Engine/Combat`. |
| `includes/c_item.pas` | Item-type IDs and base-item table indexes. | `ChampionsOfKrynn.Core/Items`. |
| `includes/c_keys.pas` | ASCII/BIOS extended menu-key values and no-selection value. | Presentation input mapping, with semantic commands above it. |
| `includes/c_npc.pas` | NPC flag and morale bits. | `ChampionsOfKrynn.Core/Characters`. |
| `includes/c_race.pas` | Race IDs and table order. | `ChampionsOfKrynn.Core/Characters`. |
| `includes/c_screen.pas` | Text prompt row. | Presentation layout constant. |
| `includes/c_side.pas` | Combat-side values. | `ModernGoldBox.Engine/Combat`. |
| `includes/c_sound.pas` | Configured sound-driver modes. | App configuration/Presentation audio. |
| `includes/c_spell.pas` | Named spell IDs. | `ChampionsOfKrynn.Core/Spells`. |
| `includes/c_stat.pas` | Ability-score indexes. | `ChampionsOfKrynn.Core/Characters`. |
| `includes/c_status.pas` | Creature status values. | `ChampionsOfKrynn.Core/Characters`/combat. |
| `includes/c_terr.pas` | Arena terrain values. | `ModernGoldBox.Engine/Combat`. |
| `includes/c_video.pas` | Video BIOS set-mode and EGA framebuffer constants. | `ModernGoldBox.Emulation/Video`. |

## Shared-global ownership map

`gdvars.pas` must not be replaced with a static C# class. Its source groupings
show the following ownership boundaries:

| State group | Intended owner |
|---|---|
| ECL run control, script load flags, active character save/restore | ECL session/VM |
| Party members, character ordering, current character, party size | Game session/party aggregate |
| Inventory, effects, and creature records | Owned character aggregate |
| Game time and camp/rest clocks | Clock/session time service |
| Map, 3D view, walls, overland position, and loaded graphics | Scene/map session state |
| Arena, pathing, combatants, initiative, targets, and action state | Combat session |
| Menus, prompts, input state, selection, and interface state | Presentation/application UI state |
| Graphics buffers, animation IDs, palettes, cursor pixels | Renderer state |
| Mouse, joystick, sound, video registers, and DOS devices | Emulation/presentation adapters |
| Save path, disk state, loaded file names | Persistence/adapters |
| Randomly generated treasure/encounter working state | Command-local or engine state with injected randomness |

State that must survive a load/save boundary will be modeled explicitly in a
save DTO. Transient pixels, device registers, menu flags, and animation state
must not leak into permanent game-state formats.

## External side-effect inventory

| Side effect | Pascal units that expose or consume it | C# boundary |
|---|---|---|
| File/directory/DOS errors | `daxio`, `saveload`, `gameboot`, `sndload` | Injected persistence/archive adapter |
| BIOS text/video and direct memory | `daxio`, `blit`, `textrend`, `border`, `sym8x8`, `portrait` | Renderer or emulation adapter |
| DOS keyboard/mouse/joystick | `gameio`, `mouse`, `joystick`, `menucore` | Input adapter producing semantic commands |
| Interrupts, timer, PC-speaker/Tandy sound | `sndload`, `sounddrv`, `gameboot` | Optional emulation/audio backend |
| Randomness | `copyprot`, `magic`, `money`, `fxengine`, combat/AI | Injected `IRandom` with deterministic test implementations |
| Process exit and memory failure | `gameio`, `heaperr`, `gameboot` | App lifecycle/error policy |
| Screen drawing from rules | Most camp, shop, magic, character, exploration, and combat units | Replace with commands, results, and presentation events |
| Overlays | `fixmain` and every `Prime*` routine | No direct C# equivalent |

## Original runtime game-file dependencies

The Pascal source does **not** contain enough data to run the complete game by
itself. It refers to original or user-supplied game data at runtime. These
files will not be copied into the repository. The C# app must accept a path to
a legitimately owned game installation, read the required files through
validated adapters, and write new saves only to a separate configured location.

### Executable/runtime files

| File or pattern | Use | Source evidence |
|---|---|---|
| `GAME.OVR` | DOS overlay file initialized and checked by the Pascal startup path. It is an artifact of the historical architecture, not a required input to native C#. | `gameboot.pas`, `daxio.pas` |
| `KRYNN.CFG` | Stores data/save/device configuration. Native C# should use a modern configuration format rather than modify the original file. | `gameboot.pas`, `chargen.pas` |

`GAME.OVR` is needed by the Pascal executable, but the C# port does not use DOS
overlays and therefore does not load it as a native runtime dependency.

### Game data and content archives

| File or pattern | Purpose | Source evidence |
|---|---|---|
| `ITEMS` | Base item definitions and item data. | `gameinit.pas` |
| `*.DAX` | General packed archive container for scripts, maps, monsters, pictures, fonts, wall data, items, and sound. | `daxio.pas` and its callers |
| `8X8D1.DAX` | Game font/symbol data. | `textrend.pas` |
| `ECL<disk>.DAX` | ECL scripts. | `eclmenu.pas` |
| `GEO<disk>.DAX` | Dungeon map data. | `view3d.pas` |
| `WALLDEF<disk>.DAX` | Wall-definition and rendering data. | `view3d.pas` |
| `MON<disk>CHA.DAX` | Creature/monster character records. | `saveload.pas` |
| `MON<disk>SPC.DAX` | Monster special/effect records. | `saveload.pas` |
| `MON<disk>ITM.DAX` | Monster item records. | `saveload.pas` |
| `ITEM<disk>.DAX` | Script-referenced item blocks. | `eclvm.pas` |
| `MIDI.DAX` | Runtime MIDI driver data. | `sndload.pas` |
| `SOUND.DAX` | Sound-effect data. | `sndload.pas` |
| Picture-named DAX archives such as portrait and title archives | Portraits, animations, title art, and other images. Exact archive names are selected at runtime. | `blit.pas`, `portrait.pas` |

### Save and character files

These files are user-owned mutable data, not distributable fixtures:

| File or pattern | Purpose |
|---|---|
| `SAVGAMx.DAT`, where `x` is `A` through `J` | Saved-game manifest/state |
| `*.WHO` | Standalone character records |
| `*.SAV` | Character copies associated with a saved game |
| `*.STF` | Character inventory/items |
| `*.SFX` | Character active effects |

`saveload.pas` owns their current read/write behavior. Tests must use synthetic
files. Optional validation against an owned save must use a disposable copy or
read-only access and must never retain decoded character/save payloads in the
repository.

### Required inventory work before those formats are ported

For each required runtime pattern:

1. identify every Pascal caller and file-ID range;
2. confirm its pathname rules and disk-prefix behavior;
3. define the minimum supported release and format version;
4. model only established fields;
5. preserve unsupported/unknown bytes where round-tripping is required;
6. validate lengths and IDs before allocation;
7. provide a synthetic fixture;
8. test with a disposable user-owned copy only when explicitly approved;
9. record whether the file is read-only content, generated configuration, or
   writable save state.

## First porting slices

### Slice A: types and constants

Source:

- `types.pas`
- `gdconsts.pas`
- `gdvars.pas`
- `includes/c_class.pas`, `c_item.pas`, `c_stat.pas`, `c_race.pas`,
  `c_status.pas`, `c_effect.pas`, `c_npc.pas`
- focused portions of `classcal.pas`

Outcome:

- named character, inventory item, effect, money, and class types;
- immutable rule tables where values are established;
- explicit party/session ownership;
- no static mutable state.

### Slice B: character/item formats

Source:

- record layouts in `types.pas`;
- save serialization in `saveload.pas`;
- file naming and DAX helpers in `daxio.pas`;
- character recalculation calls into `classcal.pas`, `charhlp.pas`, and
  `chargen.pas`.

Outcome:

- synthetic read/write DTOs;
- bounded malformed-input errors;
- established fields modeled semantically;
- unknown bytes preserved;
- normalized domain conversion;
- safe output path checks.

### Slice C: camp headless behavior

Source:

- `camp.pas` as the flow owner;
- `gametime.pas` for rest/time;
- `magic.pas` for memorize, scribe, and cast;
- `viewchar.pas` and `charhlp.pas` for item/character queries;
- `saveload.pas` for save requests;
- `copyprot.pas` for optional challenge policy.

Outcome:

- explicit Camp command types;
- Camp state/result objects;
- no drawing, console, file, timer, or sound calls in rules;
- deterministic command tests;
- documented adapter requests for save, UI, audio, and time.

## Concrete first acceptance cases

These cases should be expanded with exact field values when their layouts are
implemented.

| Case | Starting input | Action | Expected evidence | Validation |
|---|---|---|---|---|
| Character boundary values | Synthetic character with every established field at each valid boundary | Parse, convert to domain state, write, and parse again | Same normalized state; established fields round-trip | Automated format test |
| Truncated character | Synthetic character ending before its minimum record length | Parse | Explicit truncated-input error; no allocation/read beyond bounds | Automated malformed-input test |
| Unknown character bytes | Synthetic record with an established unknown/reserved byte pattern | Read and write without editing unknown fields | Pattern preserved in opaque data | Automated round-trip test |
| Item union variants | One synthetic normal item and one scroll item with complete variant data | Parse each and inspect its typed representation | Correct variant selected and unrelated bytes handled explicitly | Automated format test |
| Pending camp spell preparation | Synthetic character with pending memorized and scribed spells at selected levels | Calculate camp preparation time | Result agrees with `camp.pas` source algorithm, including level-0 handling and 4/6-hour base | Automated deterministic test |
| Camp rest progression | Party with controlled HP, time, and no interruption, then with interruption | Request rest | Time, healing, and interruption results match source order | Automated command test; user acceptance if behavior remains ambiguous |
| Camp option/party ordering | Explicit party with multiple order slots | Reorder, drop, and alter supported options | Stable party order and exact affected state only | Automated transition test |
| Camp save | Party in a valid state with a test persistence adapter | Request Save | Save request emitted with exact session snapshot; engine does not write directly | Automated integration test |
| Camp copy-protection cadence | Controlled save count and copy-protection policy | Request repeated saves | Challenge requested at source-defined cadence; failed/accepted policy result handled explicitly | Automated policy test; optional user acceptance |

## Review status

- [x] Every Pascal file is listed once by module group.
- [x] Every constant file is listed.
- [x] Program entry and major call flow are identified.
- [x] Exported responsibilities and direct side effects are categorized.
- [x] `GDVars` ownership is assigned to modern boundaries.
- [x] Original runtime game-file dependencies are identified.
- [x] Initial porting slices and concrete acceptance cases are defined.
- [ ] Reviewer confirms module responsibilities and proposed C# owners.
- [ ] Reviewer confirms the order of the first three slices.
- [ ] Implementation-specific field semantics and exact binary layouts remain
      to be established in later steps.

