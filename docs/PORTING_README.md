# Pascal-to-C# Porting Guide

This guide is the step-by-step workflow for porting the Pascal implementations
of SSI Gold Box games to C#, and the current record of project direction,
milestones, and the recommended next slice. *Champions of Krynn* (CoK) comes
first, then *Death Knights of Krynn* (DKK), then other games of the family
(about ten in total). See [Completion milestones](#completion-milestones).

The goal is modernization, not recreation: one idiomatic, testable .NET 10
application that preserves the features and behaviors the player has in each
game, unless the user overrides them. The goals and override rules are in
[CLAUDE.md](../CLAUDE.md#project-goal). Do not mechanically translate every
Pascal global, procedure, union, pointer operation, or screen write into C#.

## Rules that apply to every step

- Read `origin source/`; never edit or reformat it.
- Inspect `original content/` read-only. Never add original content, decoded
  assets, or save-file contents to the repository.
- Use synthetic, non-proprietary fixtures for ordinary automated tests.
- Record observations separately from interpretations. State confidence,
  assumptions, evidence, and remaining unknowns.
- Keep game rules independent of graphics, audio, timing, DOS, and file-system
  concerns.
- Preserve known Pascal defects. Mark source defects and differences from the
  Pascal source as described in steps 2 and 3 of the modernization workflow in
  [CLAUDE.md](../CLAUDE.md#modernization-workflow), which also says when a
  source defect may be fixed.
- Port one coherent slice at a time. A slice is complete only when it has
  focused tests and reproducible compatibility evidence.
- Derive every test expectation from the Pascal source, not from the C# port.
  Cite the unit, routine, and lines the expectation comes from.
- Keep demonstration scaffolding (fixed weapons, fixed placements, synthetic
  catalogs, demonstration shells) in `ModernGoldBox.App` or in tests. Scaffolding in
  a library project does not count toward port status.
- Do not commit runtime output such as `saves/`. Smoke tests write to a
  temporary directory and remove what they create.

## Step 1: Establish the compatibility target

This step and its recorded baseline cover CoK. Record the same facts for each
game before porting it.

Treat `origin source/champions-of-krynn/` as the source being replaced. The
C# implementation will be built and tested as a new program; there is no
requirement to reproduce the original executable bytes.

1. Adopt DOS **v1.2** as the initial target because the reference project’s
   `main` branch contains that reconstruction.
2. Record the source revision used for the port, plus the location of the main
   program, included units, and build configuration.
3. Set up the root .NET 10 solution, `ModernGoldBox.slnx`, so the C# projects
   under `src/` and their tests under `tests/` can build and run.
4. Define how the source behavior will be tested:
   - Prefer automated C# tests driven by synthetic inputs.
   - When a behavior can be run from the Pascal source, capture a small,
     reproducible scenario and compare normalized C# results with it.
   - When the historical toolchain or DOS runtime cannot execute the behavior
     here, document the exact scenario and ask the user to perform acceptance
     testing.
5. Create a short acceptance checklist for the first slice. Each item must name
   the input, the user-visible action, the expected state or result, and the
   source location that supports it.
6. Separate test-blocking unknowns from implementation unknowns. A porting
   slice may proceed from source evidence while acceptance testing remains
   pending, but it is not complete until that test passes or the difference is
   documented and resolved.
7. List the first slice as character/item records and camp behavior. Defer
   presentation, full exploration, ECL, and combat until their headless
   foundations exist.

If a runtime comparison is possible, record the command, scenario, and
normalized result—not a requirement for matching executable files. If it is
not possible, mark the test **requires user acceptance** and provide the user
with exact steps that do not require modifying reference or original content.

**Done when:** the source revision is recorded, the C# solution builds, the
first acceptance scenarios are written, and every scenario is assigned either
an automated/reproducible test path or a user-acceptance path.

### Recorded baseline

| Item | Value |
|---|---|
| Product and release | *Champions of Krynn*, DOS v1.2 |
| Pascal reference | `origin source/champions-of-krynn/`, branch `main` |
| Pascal source revision | `bc5b8679b5ba2b5effa686de2ae07143c7019812` |
| C# solution | `ModernGoldBox.slnx`, .NET 10 |
| First build | `dotnet build ModernGoldBox.slnx --nologo` succeeded with 0 warnings and 0 errors on 2026-11-30 (SDK `10.0.100-rc.2.25502.107`) |
| Reference toolchain | Exact TP 6.0/TASM/EXEPACK rebuild confirmed on 2026-12-06; see M0 under [Completion milestones](#completion-milestones) |

Step 1 is complete. Concrete acceptance cases now live in the camp, combat, and
ECL encounter acceptance scenarios, the parser round-trip tests, the unified
game-loop acceptance test, and the root `User Acceptance.md`.

## Step 2: Inventory the Pascal program

1. Create a table for every `.pas` unit and included constant file.
2. For each unit, record:
   - its responsibility;
   - imported units and shared globals;
   - records and enumerated values;
   - externally visible commands;
   - file, video, sound, input, timer, and DOS side effects;
   - the intended C# project and owning type.
3. Mark units as shared infrastructure, game-specific rules, format handling,
   emulation, presentation, or non-essential research support.
4. Identify the entry point and build a high-level call graph.
5. Group tightly coupled units into porting slices.

Suggested initial groups:

- Constants and types: `types.pas`, `gdconsts.pas`, `gdvars.pas`, and the
  `c_*.pas` includes.
- Format and save boundaries: `daxio.pas`, `saveload.pas`, and record
  definitions used by those files.
- Character and item rules: `chargen.pas`, `charhlp.pas`, `classcal.pas`,
  `magic.pas`, `money.pas`, and `effhndlr.pas`.
- Camp: `camp.pas`, `fixmain.pas`, and `viewchar.pas`.
- Exploration: `explore.pas`, `mapcurs.pas`, `maptiles.pas`, `mapview.pas`,
  `view3d.pas`, and `pathing.pas`.
- Combat: `combat.pas`, `cbtacts.pas`, `cbtmap.pas`, `combatst.pas`,
  `combatai.pas`, and `postcbt.pas`.
- Script execution: `eclvm.pas`, `eclmenu.pas`, and ECL constants.
- UI and platform services: menu, text, graphics, input, timing, and sound
  units.

**Done when:** every Pascal source file has an owner, a purpose, a dependency
list, and a planned C# destination.

## Step 3: Confirm the C# architecture

Use the root solution, `ModernGoldBox.slnx`, and preserve these dependency
directions:

```text
ModernGoldBox.App             -> ChampionsOfKrynn.Core, .Formats
                                 ModernGoldBox.Engine, .Formats, .Emulation
ChampionsOfKrynn.MonoGame     -> ChampionsOfKrynn.Presentation, .Audio, .Core,
                                 .Formats, ModernGoldBox.Emulation
ChampionsOfKrynn.Presentation -> ChampionsOfKrynn.Core, .Formats
                                 ModernGoldBox.Presentation
ChampionsOfKrynn.Audio        -> ModernGoldBox.Emulation
ChampionsOfKrynn.Formats      -> ChampionsOfKrynn.Core, ModernGoldBox.Formats
ChampionsOfKrynn.Core         -> ModernGoldBox.Engine
ModernGoldBox.Formats, .Emulation, .Presentation -> ModernGoldBox.Engine
```

The projects and what each one owns are listed under "New Implementation" in
[CLAUDE.md](../CLAUDE.md#new-implementation). Tests live in matching projects
under `tests/`.

1. Keep reusable engine rules free of UI, file-system, DOS, and rendering
   dependencies.
2. Keep each game's specific records and rules in that game's own projects,
   separate from reusable Gold Box infrastructure. Shared projects must not
   depend on a game project or assume one game's rules, limits, or formats.
3. Keep parsers and writers in format projects. Preserve byte layout only at
   these boundaries.
4. Keep reusable rendering, layout primitives, and input abstractions in
   `ModernGoldBox.Presentation`. Put *Champions of Krynn*-specific menus,
   screens, artwork flow, and interaction sequencing in
   `ChampionsOfKrynn.Presentation`.
5. Place optional DOS-compatible behavior in the emulation project. Sound is
   separate from presentation: device emulation, driver hosting and the
   effect-script player live in `ModernGoldBox.Emulation`, game-specific
   sound data and card selection in `ChampionsOfKrynn.Audio`. Screens only
   send sound command ids (`ChampionsOfKrynn.Core.Audio.KrynnSoundCommands`).
6. Put each project’s focused tests in the corresponding test project.
7. Replace Pascal global state with owned session state and injected services.
8. Keep temporary demo adapters in `ModernGoldBox.App` or in tests so
   they never become the dependency boundary for graphical presentation.
   Presentation code targets the contracts in `ModernGoldBox.Presentation` and
   `ChampionsOfKrynn.Presentation`.

Recommended services include:

- random-number generation;
- clock and timing;
- input;
- persistence;
- audio;
- platform capabilities;
- optional compatibility or copy-protection behavior.

### Language choice

C# on .NET 10 was chosen because it maps naturally to the game's records,
flags, lists, dispatch tables, menus, and state machines; has explicit-width
binary primitives for exact DOS layouts; and supports a platform-independent
core with separate front ends. Alternatives considered:

- **C++**: closer memory behavior, but more pointer, lifetime, and portability
  risk for a long-term preservation project.
- **Rust**: safe, reproducible parsing, but its ownership model makes porting
  globally mutable, pointer-heavy state expensive. Reasonable for isolated
  parsers or tooling.
- **TypeScript**: suited to a browser viewer, save editor, or companion tool,
  not the complete engine.
- **Free Pascal**: the easiest mechanical translation, but it would keep the
  original architecture the port is meant to replace.

**Done when:** a dependency review shows that core state transitions can run
headlessly and deterministically.

## Step 4: Port shared constants and domain types

1. Replace Pascal integer aliases and magic values with named C# types,
   enums, and constants.
2. Convert shared records into named classes or records.
3. Replace unions, absolute offsets, packed arrays, and implicit memory layout
   with explicit semantic properties.
4. Define legal ranges and original width limits.
5. Use checked arithmetic at compatibility-sensitive calculations.
6. Keep serialization DTOs separate from engine state.
7. Add tests for valid boundaries, invalid values, and enum mappings.

Do not add a `[StructLayout]` attribute merely because the Pascal source used a
packed record. Use it only when a byte-level external format requires it.

**Done when:** domain types compile independently, expose clear invariants, and
do not depend on presentation or DOS concepts.

## Step 5: Build bounded binary primitives

1. Implement little-endian readers and writers.
2. Support fixed-length strings, Pascal strings, bit fields, arrays, and
   run-length or archive-specific encodings as required.
3. Reject truncated data, invalid lengths, unsupported versions, invalid IDs,
   and out-of-range values with explicit exceptions or result errors.
4. Bound every read and allocation from untrusted data.
5. Never overwrite an input file.
6. Refuse output paths inside `origin source/` and `original content/`.
7. Build synthetic fixtures for round-trip and malformed-input tests.

**Done when:** every primitive has success, boundary, truncation, and
out-of-range tests and no test requires a proprietary file.

## Step 6: Port the first observable format slice

Start with character and item records because they unblock rules, camp, and
save/load work.

1. Document each field’s observed width and meaning with a source location.
2. Mark unknown fields as preserved bytes or opaque data; do not guess.
3. Read a synthetic record into a C# DTO.
4. Convert the DTO into a validated domain type.
5. Convert back and verify a round trip for every established field. Preserve
   opaque or unknown bytes, and require byte identity only where byte-level
   format compatibility is explicitly part of the supported contract.
6. Add malformed-length and invalid-ID tests.
7. If original-data validation is needed, use a disposable copy and record only
   hashes, normalized metadata, and test results.

**Done when:** the supported record can be read, validated, written safely, and
round-tripped using synthetic data.

## Step 7: Implement deterministic engine commands

For each Pascal procedure or behavior slice:

1. List its inputs, outputs, state changes, and side effects.
2. Separate the pure rule from menu, drawing, sound, timing, and I/O.
3. Define a command object and a result or event type.
4. Execute the rule against an owned game-session state.
5. Inject random, clock, input, and persistence dependencies.
6. Translate original ordering and off-by-one behavior exactly.
7. Add tests for normal, boundary, invalid, and known-defect cases.
8. Write the expected values from the Pascal expression or table before
   running the C#. For a small input domain (a direction cone, a lookup table,
   a status transition), test the whole domain rather than one sample.
9. Port a source ordering algorithm as written when its result depends on
   input order, such as an exchange sort with a non-transitive tie rule. Do
   not substitute a library sort.

Example:

```text
Pascal procedure
  + state from globals
  + direct menu/drawing calls
  + file/timer/random side effects

C# transition
  command + explicit session state + injected services
  -> result + domain events + controlled state mutation
```

**Done when:** the rule can be exercised without a renderer, produces the
same state transition for the same seed and inputs, and its test expectations
cite the Pascal lines they were derived from.

## Step 8: Complete the camp pilot

Port `camp.pas` before the renderer or combat engine.

1. Specify the Cast, Memorize, Scribe, Display, Rest, Fix, Alter, Save, and
   Exit commands.
2. Port party ordering and character-selection semantics.
3. Port spell-slot, memorization, and scribing calculations.
4. Port healing, rest, time advancement, and interruption behavior.
5. Port options, dropping characters, and save flow.
6. Represent menu choices as abstract requests rather than display calls.
7. Isolate copy-protection behavior behind the compatibility layer.
8. Add deterministic state-transition tests for every command and edge case.
9. Label and test known defects.

**Done when:** an entire camp session can run in tests and through a simple
text/console adapter without graphics, audio, or DOSBox.

## Step 9: Port core systems in dependency order

Port the next systems only when their prerequisites are complete:

1. Character generation, progression, derived statistics, and saving throws.
2. Inventory, equipment, items, encumbrance, money, shops, and temples.
3. Effects, spells, targeting, duration, and dispatch.
4. Time, party state, overland movement, and dungeon exploration.
5. Maps, doors, barriers, triggers, visibility, and automapping.
6. ECL/GBVM bytecode decoding, stack/operands, control flow, and callbacks.
7. Combat setup, initiative, movement, pathing, actions, AI, damage, morale,
   and post-combat.
8. Save/load coordination and version checks. Old saves need not load.

For each system:

- port the smallest end-to-end scenario first;
- preserve source ordering and state-transition timing;
- add focused unit tests before broad integration tests;
- compare normalized results with controlled reference observations.

### Current dependency and coverage state

The port has not followed the dependency order. Character rules, formats,
camp, exploration, ECL, combat, and save/load all have owners and focused
tests, but their cross-system integration and presentation adapters are not
complete. Current routine counts, overall and per unit, are in the generated
[routine tracker](./krynn/cok/pascal-function-implementation-tracker.md); do not copy
them into other documents, where they go stale.

The largest incomplete unit-level groups are presentation and dispatch paths
that depend on them, such as `effhndlr.pas`, `magic.pas`, `eclvm.pas`,
`eclmenu.pas`, `cbtacts.pas`, `blit.pas`, and `charhlp.pas`. Routine totals are
useful for avoiding false completion claims, but do not by themselves establish
priority; many declarations are helper or DOS-adapter routines with different
user impact.

Combat, camp, and exploration therefore still run against named partial
handlers or injected stand-ins. The gaps are listed under "Deferred" in
[pending/combat.md](./krynn/cok/pending/combat.md) and
[pending/ecl-map.md](./krynn/cok/pending/ecl-map.md), and under
"Remaining camp work" in [pending/camp.md](./krynn/cok/pending/camp.md).

### Recommended next slice

The combat spell profiles, the last slice recommended here, have been in
place since 2026-12-15; their open leftovers are in
[pending/combat-spells.md](./krynn/cok/pending/combat-spells.md). The next slice has not
been chosen.

Before extending exploration, ECL, or combat further, either:

1. return to items 1–3 of the dependency order above; or
2. record in the affected status document which prerequisite is stubbed, what
   the stub does, and which behaviors are therefore unverified.

Option 2 is recorded in the "Stubbed prerequisites and unverified behavior"
sections of the camp, combat, and ECL/map documents in
[pending/](./krynn/cok/pending/). A synthetic end-to-end slice may proceed only within
their stated boundaries.

**Done when:** each system has a headless end-to-end scenario, not merely
translated helper methods.

## Step 10: Define and replace platform services

Once a game rule requires platform behavior:

1. Define an interface at the engine boundary.
2. Move DOS, file, timer, input, sound, or video details into an adapter.
3. Provide an in-memory or deterministic test implementation.
4. Provide a production implementation in the appropriate emulation or
   presentation project.
5. Ensure game code requests actions; it does not perform rendering directly.
6. Keep demonstration stand-ins out of library projects. A handler in
   `ChampionsOfKrynn.Core` or `ChampionsOfKrynn.Formats` takes equipment,
   placement, and catalogs from session state or injected services; fixed
   values used only to make a demo run belong in `ModernGoldBox.App`.

Do not mix assembly/DOS compatibility emulation into normal rule code. Keep it
isolated and label its role as compatibility support.

**Done when:** the same scenario can run with test adapters and production
adapters without changing engine rules.

## Step 11: Add presentation after headless behavior works

1. Implement an abstract screen and menu model.
2. Add a minimal text or diagnostic front end.
3. Add keyboard input before mouse or gamepad support.
4. Implement the first renderer for camp and exploration.
5. Add switchable original-resolution and modern rendering modes.
6. Load user-supplied artwork and fonts through validated adapters.
7. Add audio, animation scheduling, scaling, screenshots, remapping, and
   accessibility controls.
8. Keep all rendering and input choices outside rule calculations.

**Done when:** presentation changes can be tested or replaced without changing
game-state test results.

## Step 12: Verify compatibility continuously

Run the smallest relevant checks for every change:

```sh
dotnet build ModernGoldBox.slnx
dotnet test tests/<changed-test-project> --no-restore
```

Before completing a slice:

1. Run all tests for affected projects.
2. Verify synthetic parser round trips and malformed inputs.
3. Reproduce the same seed, command sequence, and normalized result in the
   Pascal reference and C# port. Use `TurboPascalRandom` behind `IRandom` and
   the paired harnesses in
   `tools/ModernGoldBox.RandomHarness` and `tools/TPRAND.PAS`. The generator
   itself was verified against the exact Turbo Pascal 6.0 toolchain on
   2026-12-06. Before marking a randomized behavior **Verified**, run the
   comparison in
   [turbo-pascal-random-harness.md](./krynn/cok/reference/turbo-pascal-random-harness.md).
4. Compare state dumps or events rather than screen captures where possible.
5. Test with user-owned game files only read-only or on disposable copies.
6. Record source locations, commands, expected results, tool versions,
   assumptions, and unresolved differences.
7. Broaden to the full solution only after focused validation passes.
8. Before a release, run the test suite on Windows, Linux, and macOS.

## Step 13: Track evidence and close a porting slice

For every behavior or format slice, update active documentation with:

1. what was observed;
2. the Pascal source locations;
3. runtime evidence, if available;
4. synthetic fixtures and focused tests;
5. conflicting or missing evidence;
6. confidence and supported release/version;
7. known defects preserved by the port;
8. intentional deviations and the reason for each, including, for any
   source defect fix, the explicit instruction or the reason C# requires it;
9. the smallest remaining follow-up.

### Status values

Use the same values in every status document and in the routine tracker:

| Status | Requirement |
|---|---|
| Not started | No C# owner. |
| Partial | Some of the behavior is ported. The missing or stubbed part is named. |
| Implemented | The full behavior is ported and covered by tests whose expectations are derived from the cited Pascal lines. |
| Verified | Implemented, and compared with a reproducible reference observation or accepted by the user. |
| Intentionally deferred / Not applicable | The reason is recorded. |

Scaffolding, a matching name, and tests that only restate the C# do not
justify **Implemented**.

Rows marked **Implemented** before 2026-12-02 predate the requirement that test
expectations cite Pascal source lines and have not been re-audited against it.

### Routine tracker

`docs/krynn/cok/pascal-routine-mapping.csv` is the source of truth for routine-level
status. It has one row per Pascal routine with the unit, routine, status,
C# owner, test, Pascal source lines, and notes.

`tools/pascal_source_inventory.py` merges that mapping with the Pascal
declarations and writes `docs/krynn/cok/pascal-function-implementation-tracker.md`.

Identifier-name matching is not used. The generator never overwrites the
hand-maintained mapping. A Pascal declaration with no mapping row appears as
**Unmapped** in the generated tracker, and an obsolete mapping row fails
validation.

Do not edit the generated tracker file by hand. Make evidence/status
changes in `pascal-routine-mapping.csv`, then regenerate. For
**Implemented** and **Verified** mappings the generator requires a C# owner,
a test, and Pascal source lines. **Partial** requires a note naming the
missing or stubbed behavior.

A slice is closed only when:

- the C# behavior has clear ownership;
- test expectations cite the Pascal source lines they were derived from;
- the status documents, routine tracker, and milestones below agree;
- all relevant tests pass;
- parser writes are safe and bounded;
- source and runtime evidence are reproducible;
- unknown data is preserved rather than invented;
- remaining questions are recorded explicitly.

### Test evidence audit (2026-12-02)

The test suite was reviewed for Pascal-derived expectations with priority on
tables, formulas, fixed-width boundaries, ordering rules, and state-machine
transitions. The routine mapping remains the index from C# tests back to
Pascal source locations; a green assertion without that mapping is not
compatibility evidence.

The audit strengthened:

- all eight overland directions;
- every Bash/Pick barrier-strength and die boundary table entry;
- exhaustive SouthWest target-cone comparison across the 50×25 arena;
- Pascal target-list exchange ordering;
- reference `RandSeed` sequence and inclusive/exclusive range translation;
- post-combat flee, defeat, restoration, and party-removal sequencing;
- the thief-item special 11 bonus carried from skill 2 into skills 3–8.

That last case exposed a real test-design gap: prior tests checked only the
first two thief skills, so `ThiefSkillCalculator` could reset a bonus that
Pascal carries forward. The implementation and test were corrected together.

## Completion milestones

### Milestone 1: Champions of Krynn accepted by playthrough

- [ ] The user plays CoK through with their own original game files and accepts
      it.

Done when the playthrough is complete, and every item in
[User Acceptance.md](../User%20Acceptance.md) is checked or explicitly deferred
or accepted as is by the user. Open work is listed in that file and in
[pending/](./krynn/cok/pending/).

### Milestone 2: Death Knights of Krynn, and a path for further games

- [ ] DKK is playable in the same application and accepted by the user's
      playthrough.
- [ ] DKK can import Champions of Krynn characters (user decision, 2026-12-20). The
      import source format, original record or the port's own format, is open.
- [ ] Adding another game is easy: its rules, formats, data, and screens go in
      its own projects, and shared code changes only for features that no
      earlier game has.

Where DKK differs from CoK, the newer behavior is the default, but the user
decides; see [Multiple games and
overrides](../CLAUDE.md#multiple-games-and-overrides). Starting points are the
[CoK/DKK comparison and port plan](./krynn/dkk/cok-dkk-comparison.md) and the
[per-unit comparisons](./krynn/dkk/README.md).

Open questions:

- The application shell is `ChampionsOfKrynn.MonoGame`. How one shell selects
  and hosts several games is not designed.
- `origin source/` holds Champions of Krynn, Death Knights of Krynn, Dark Queen
  of Krynn, and `poolrad-decomp`. No source is available here for the other
  games, so how to port them is not decided.
- The order of games after DKK is not settled. The root
  [README.md](../README.md#milestones) lists candidates from an earlier plan.

### Earlier technical checkpoints

M0-M7 are the checkpoints used before the two milestones above, kept because
other documents refer to them. They record progress toward Milestone 1 and do
not define completion. Compatibility with original saves, part of M5 and M7, is
no longer required; world state still has to survive saving and loading in the
port's own format.

- [x] **M0: Baseline** — reference build, release target, module map, and
      evidence process established. The exact TP 6.0/TASM/EXEPACK toolchain
      rebuilt `START.EXE` and `GAME.OVR` byte-identically to SSI's hashes on
      2026-12-06, and the paired random harness matches line-for-line after
      CRLF normalization. See [evidence/m0-toolchain-probe.md](../evidence/m0-toolchain-probe.md).
- [x] **M1: Types and formats** — character/item records and bounded parsers
      round-trip synthetic fixtures. Character, item, effect, DAX, GEO, and
      ECL format slices have focused synthetic round-trip or malformed-input
      coverage.
- [x] **M2: Camp, headless completion** — camp behavior runs headlessly and
      deterministically at its native rule boundary. Character/item/save and
      core camp transitions are implemented, and every camp-capable source
      spell has a handler or preserves an exact source no-op. Combat/map-only
      removal callbacks, production item-catalog composition, original runtime
      acceptance, and graphics/audio remain outer adapters. See
      [pending/camp.md](./krynn/cok/pending/camp.md).
- [x] **M3: Exploration, minimum synthetic scenario** — one map and supported
      ECL scenario run end to end. `UnifiedGameLoopAcceptanceTests` moves onto
      a GEO event cell, resolves its mapped ECL script, runs combat and
      post-combat, and returns to the same map cell. This does not claim full
      production resource loading, renderer, menu, or callback coverage.
- [x] **M4: Combat, minimum synthetic scenario** — one reproducible encounter
      resolves from setup through post-combat.
      `UnifiedGameLoopAcceptanceTests` covers a synthetic ECL monster group,
      encounter setup, autonomous combat, post-combat resolution, and cleanup.
      This checks the milestone minimum, not complete combat behavior: the
      known defects and stubbed equipment, placement, effects, AI, and
      production tables remain open.
- [x] **M5: Save compatibility, minimum synthetic scenario** — a supported
      disposable save can be loaded and advanced. Synthetic original-layout
      `SAVGAMx.DAT` plus `SAV/STF/SFX` party files now decode read-only, restore
      the source clock words, and advance through the camp session. Modern
      `.COK` bundles still round-trip; opaque world-state semantics, original
      save writing, graphics, and reference-runtime acceptance remain partial.
      **Superseded 2026-12-20:** by user decision the port saves one JSON file
      per slot (`slotA.save.json`, world and party) and one JSON file per roster
      character (`NAME.character.json`), and no longer reads or writes original
      or earlier port saves. The original character record reader is kept only
      to import original characters. See
      [save-format-inventory](krynn/cok/pending/save-format-inventory.md).
- [ ] **M6: Presentation** — partial input, rendering, native audio, animation,
      and accessible modern UI options without changing engine behavior.
      MonoGame now covers keyboard/mouse, source frame rendering, original
      assets/font, source PC-speaker PCM, 7x7 combat, ECL/combat animation and
      targeting, configurable pacing, remapping, integer scaling, fullscreen,
      screenshots, mute, and high-contrast text. Joystick and DOS-only
      direct-video/device-timer paths remain intentionally excluded; Tandy
      effects and music play (2026-12-19), and the effects still await
      comparison with the original. Combat's
      main and Done command sets now follow the source ordering, and movement
      uses live arrow/diagonal input with Enter completion and Escape undo.
      Flee/ally confirmations and the Aim target/info panel are connected;
      hostile NPC team flips, quickfight controls, queued-spell replay,
      same-side Aim consent, and post-View/Use attack recalc are connected;
      remaining exact target ordering/panels and cross-encounter state remain
      under rework.
- [ ] **M7: World/save compatibility** — original world zones, map/ECL
      variables, party state, and saved-game files round-trip through one
      session owner, then pass normalized original-runtime acceptance. See
      [pending/save-world.md](./krynn/cok/pending/save-world.md).

## Open process items

Recorded by the 2026-12-02 process review. Remove an item when it is done.

- [x] Replace token matching in the routine tracker with the hand-maintained
      mapping described in Step 13.
- [x] Provide a reference-compatible random generator and repeatable C#/Pascal
      harnesses (Step 12). The generator sequence matched the Turbo Pascal 6.0
      run on 2026-12-06.
- [x] Record the Step 9 ordering deviation and its stubbed prerequisites in
      the camp, combat, and ECL/map status documents. The recommended next slice is recorded in Step 9.
- [x] Create and integrate a shared View Character session covering the main
      menu, camp, combat, and post-combat.
- [ ] Complete that session's item, equipment, spell, money, and
      recalculation actions (the `viewchar` rows still Partial in the mapping).
- [ ] Capture the original-versus-modern load/View/first-encounter sequence,
      resolve the documented mismatches, and record accepted routine evidence.
      This is required before claiming additional M6 presentation completion.
- [x] Reconcile the milestone checkboxes above with the status documents.
      M1, M2's headless boundary, and the minimum synthetic M3-M5 scenarios
      satisfy their stated milestone text. M0's exact reference build is
      complete. M6 remains open pending observable presentation acceptance;
      optional and reference-only exclusions are recorded in its milestone
      note.
- [x] Move the fixed weapons and party placement out of
      `EclCombatEventHandler`. The Formats handler now requires injected
      placement and weapon policies; synthetic defaults live in the app/test
      callers.
- [x] Define `saves/` as local runtime output. The directory is ignored and
      tracked runtime files have been removed from the index. Automated save
      coverage creates synthetic files in temporary directories and deletes
      them after each test.
- [x] Align the project names in the root `README.md` with the solution's
      `ModernGoldBox` and `ChampionsOfKrynn` projects.
- [x] Fix the reviewed defects in the combat and ECL/map status documents. Resolved items are covered by focused tests
      or, for the demo's shared session clock, by construction/build review.

