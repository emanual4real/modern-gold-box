# Modern Gold Box instructions

## Project goal

This repository builds one modernized application that plays multiple SSI Gold
Box games of the same family: *Champions of Krynn* (CoK) first, then
*Death Knights of Krynn* (DKK). *Pool of Radiance* (PoR), a Forgotten Realms
game of the same engine family, is planned in `docs/dev/PoR/PLAN.md`; its open work
is in `docs/dev/PoR/remaining-work.md`.

The goal is modernization, not recreation. Preserve every feature and behavior
the player has in the original games, unless the user overrides it. Everything
behind that, such as architecture, data structures, control flow, and DOS
techniques, is free to change. Write idiomatic, maintainable, testable C#
rather than translating the Pascal line by line.

Original game content formats are still supported. Compatibility with old saves
(original DOS saves and earlier port saves) is not required, and the save
format may change.

This file takes precedence where another document disagrees with it. Open work
is listed in each game's `remaining-work.md`, and recorded decisions are in
`docs/dev/decisions.md` and the `docs/dev/krynn/dkk/compare/` documents.
`docs/dev/krynn/cok/PORTING_README.md` is the *Champions of Krynn* porting guide.

## Multiple games and overrides

- Newer features and behaviors, from a later game or a modern improvement, are
  assumed to override older ones. The user still makes the decision: describe
  the older and newer behavior, present the newer one as the default, and ask.
  Do not change the older behavior until the user has answered.
- Similar names, constants, or file formats do not show that two games behave
  the same; compare both Pascal sources before sharing a rule or a format.
- Record each decision in the Decisions list of the matching
  `docs/dev/krynn/dkk/compare/` document, or in `docs/dev/decisions.md` when no
  comparison covers it: which games it applies to, and
  what behavior it replaces.
- Put code any game could use in `ModernGoldBox.*`, code the Krynn games share
  in `Krynn.*`, and code for one game in that game's own projects
  (`ChampionsOfKrynn.*`, `DeathKnightsOfKrynn.*`). `ModernGoldBox.*` must not
  depend on a Krynn or game project or assume any one game's rules, limits, or
  formats. `Krynn.*` must not depend on a game project or assume one game's
  rules. The one exception is `ModernGoldBox.Desktop`, the application that
  starts the games, which may depend on game projects.
  Move code down a layer when the games above it are shown to need it: into
  `Krynn.*` when two Krynn games need it, into `ModernGoldBox.*` when it has no
  Krynn assumption.
- Hosts that join games on purpose may reference several: `ModernGoldBox.Desktop`,
  `ModernGoldBox.App` and `ModernGoldBox.Import`, the bridge that converts one
  game's files for another (CoK characters for DKK). A game reaches the bridge
  only through an interface it defines (`IForeignPartyImporter`), which the host
  supplies. `ProjectReferenceRulesTests` checks these rules on the project files.
  Test projects may use the bridge to build characters.

## Layers and overrides

Each game is built from layers, lowest first: `ModernGoldBox.Core`,
`Krynn.Core`, then the game's own core (`ChampionsOfKrynn.Core`,
`DeathKnightsOfKrynn.Core`, later `DarkQueenOfKrynn.Core`).

- A layer overrides the one below it by registering a replacement service in
  `GameServices` (an interface plus default implementation; the last layer
  registered wins). A layer may reference only layers below it. A game never
  references another game; behavior two games share moves to `Krynn.Core`, and
  a difference becomes an override in one game's core.
- Krynn-world concepts live in `Krynn.Core` only: the moons (Solinari,
  Lunitari, Nuitari), the White, Red and Black Robe orders, the scrolls
  specific to them, the cleric deities, and the Knight class and its orders
  (Crown, Sword, Rose). The Knight class is available only to Krynn games;
  `ModernGoldBox.Core.Tests.NoKrynnConceptsTests` fails if Core names any of
  these concepts. `ModernGoldBox.Core` never names them; a game core holds
  only its own data (such as border symbols) and overrides. Where a game keeps
  the moon phases is behind `IRobeMoonSource` (CoK's world, DKK's script
  memory); the rules that read it are shared.
- A game's module (`IGameModule`) names its base and registers its services:
  `KrynnModule`, `ChampionsGameModule`, `DeathKnightsGameModule`. Tests of the
  registry and layer order live in `ModernGoldBox.Core.Tests` and
  `Krynn.Core.Tests`.
- Before moving code into `Krynn.Core`, compare both Pascal sources (see
  "Multiple games and overrides"); where the games differ, `Krynn.Core` holds
  the interface and a default and each game registers its override.

## New games

- A new game uses the shared components CoK and DKK already share: the rules
  and services in `ModernGoldBox.*`, and for a Krynn game those in `Krynn.*`
  too, including the shared screens. Do not copy a shared component into the
  game's projects or write a second version of one.
- Where the new game differs, implement the component's host interface or
  register an override. If the component cannot express the difference, extend
  it there, so that CoK and DKK keep their behavior.

## Shared screens

- A screen is written and tested once. `ModernGoldBox.Presentation` holds the
  screens any game uses, `Krynn.Presentation` the Krynn-only rows and screens,
  and a game's presentation project only its captions, word tables, hosts and
  overrides.
- A shared screen never names a game's character type. It reaches the party
  through small interfaces (`IPartyMember`, `IPartyState`) and the game through
  a host interface (`IPartyMenuHost`, `ITreasureHost`) or a policy
  (`ICombatPolicy`). The default is DKK's behavior.
- Test shared behavior once, in the shared project's tests, with expectations
  from the Pascal. A test moves with its code and is not copied into each game.
  Each game tests only what it supplies.

## Characters and shared rules

- Character state is mutable in every game, as it is in the Pascal and C
  sources, which change characters in place through pointers. A game's
  character type is a class whose parts (identity, abilities, progression,
  money, items, effects) are changed in place; do not use immutable records
  changed with `with` or `ref`.
- Rules that two or more games share live in `Krynn.Core` (or
  `ModernGoldBox.Core`) and reach a character through a small interface the
  game's character type implements, such as `ISavingThrower`,
  `ICasterLevelSubject` and `IMoneyHolder`. A shared rule never names a game's
  character type.
- Parts of a character (an ability score, hit points, an item) are mutable classes that
  implement `ModernGoldBox.Core.Characters.ICharacterPart<T>`: a deep `Clone()` and,
  through the `With(edit)` extension, a copy-then-edit for a value built from another.
  Rules change the part in place. A part that both Krynn games keep the same way, once
  both Pascal records are compared, lives in `Krynn.Core.Characters` (`AbilityScore`).
  Tests compare parts by value with `Assert.Equivalent`; the classes have no value equality.
- A snapshot (save, undo, before and after) is a copy made on request, such as
  `Clone()`. It is not a reason to make a type immutable.
- A new game follows this standard from the start.

## Repository boundaries

- `origin source/` is read-only source code, one folder per game
  (`champions-of-krynn/`, `death-knights-of-krynn/`, and others). PoR's is the
  decompilation in `poolrad-decomp/`.
- `original content/` is the read-only production game build.

## New Implementation

Use C# on .NET 10 for the primary implementation unless the task
clearly calls for another language.

Keep the projects independent:

- `src/ModernGoldBox.Core/`: the base of every game: reusable deterministic
  rules and services, the module contract (`IGameModule`) and the service
  registry (`GameServices`, `GameComposer`), with no graphics, audio,
  file-system, DOS, or UI dependencies. A game never needs another game's
  projects.
- `src/Krynn.Core/`: rules and data shared by the Krynn games (CoK, DKK, DQK).
  Depends only on `ModernGoldBox.Core`; overrides Core services.
- `src/Krynn.Presentation/`: screens shared by the Krynn games (the knight's
  petition, the creation lists, and the exploration and script menus).
- `src/ModernGoldBox.Formats/`: reusable bounded archive and format
  primitives.
- `src/ModernGoldBox.Scripting/`: the script machine the games share
  (`ScriptInterpreter`): control flow and data commands. A game derives from it
  and runs the other commands. DKK and PoR use it; CoK after PoR runs.
- `src/ModernGoldBox.Emulation/`: optional DOS-compatible I/O and behavior,
  including all sound emulation: the 8086 host for the original drivers, the
  sound-chip devices, and the sound-effect script player.
- `src/ModernGoldBox.Presentation/`: reusable rendering and input, and the
  screens every game uses (party menu, character creation and sheet, items,
  camp, casting, shop and temple, combat). A game supplies a host interface.
  Write and fix a shared screen here, not in a game's copy.
- `src/ModernGoldBox.MonoGame/`: reusable DesktopGL host: window, scaling,
  display keys, screenshots and the text grid.
- `src/ModernGoldBox.Desktop/`: the application: startup screen, `--game`, and
  `appsettings.json`.
- `src/ModernGoldBox.App/`: developer CLI host (`--dev` party-save editor).
- `src/ModernGoldBox.Import/`: the bridge that reads one game's party and character
  files for another (`ChampionsPartyImporter`, CoK to DKK).
- `src/ChampionsOfKrynn.Core/`: game-specific deterministic state and rules.
- `src/ChampionsOfKrynn.Formats/`: game-specific records and formats.
- `src/ChampionsOfKrynn.Audio/`: game-specific sound: the sound-card choice
  and the embedded `sounddrv` effect data.
- `src/ChampionsOfKrynn.Presentation/`: game-specific screens and interaction
  flow. No sound code: screens send sound command ids only.
- `src/ChampionsOfKrynn.MonoGame/`: CoK's DesktopGL 2D presentation, a library
  run by `ModernGoldBox.Desktop`.
- `src/DeathKnightsOfKrynn.Core/`: DKK's state and rules.
- `src/DeathKnightsOfKrynn.Formats/`: DKK's records, saves, graphics formats and
  the script machine, including the fights a script starts.
- `src/DeathKnightsOfKrynn.Audio/`: DKK's music and sound-effect drivers and
  their data.
- `src/DeathKnightsOfKrynn.Presentation/`: DKK's screens and its hosts for the
  shared ones, drawn into a `ModernGoldBox.Presentation.IndexedCanvas`.
- `src/DeathKnightsOfKrynn.MonoGame/`: DKK's DesktopGL library, run by
  `ModernGoldBox.Desktop`.
- `src/PoolOfRadiance.Audio/`: PoR's sound-effect driver data and commands.
- `src/PoolOfRadiance.Core/`: PoR's module, state and rules. It builds directly
  on `ModernGoldBox.Core`; no PoR project references a Krynn, CoK or DKK project.
- `src/PoolOfRadiance.Formats/`: PoR's records and formats, and its script
  operand layout.
- `src/PoolOfRadiance.Presentation/`: PoR's title, area screen, symbol banks and its hosts for the shared
  screens (party menu, creation, sheet).
- `src/PoolOfRadiance.MonoGame/`: PoR's DesktopGL library, run by
  `ModernGoldBox.Desktop`.
- `src/PoolsOfDarkness.Formats/`: Pools of Darkness picture formats. It has no
  Pascal source; findings come from `origin source/pools-of-darkness/`. No PoD
  project references a Krynn or other game project.
- `tests/`: focused tests for the corresponding projects.
- `fixtures/`: synthetic, non-proprietary test vectors. Create it when first
  needed; it does not exist yet.
- `docs/user/`: player-facing documents only.
- `docs/dev/`: development documents: findings, assumptions, format notes, and
  reproducible evidence.
- `evidence/`: active evidence and analyses.
- `tools/`: active reusable research and development tools.

## Modernization workflow

1. Check the game's open-work list before implementing a system: `docs/dev/krynn/cok/remaining-work.md` or
   `docs/dev/krynn/dkk/remaining-work.md` (developer tools are described in
   `docs/dev/developer.md`). Older per-system documents are in
   `docs/archived/` (kept locally, not in git).
2. Fix or implement what is requested by the user. Comment every difference
   in features or behavior from the Pascal source of the game concerned, and
   include the file name and line numbers of the original Pascal code (and the
   game, when it is not CoK):
   - `// PORT DEFECT:` anything that is implemented, but behaves differently
     from the Pascal source as the player experiences it, whether or not the
     difference is deliberate. This includes user overrides; say so in the
     comment. Internal restructuring that does not change behavior needs no
     comment.
   - `// Unimplemented:` anything that has not been implemented.
3. Document every source defect with a `// SOURCE DEFECT:` comment that
   includes the file name and line numbers of the defect. Fix a source defect
   only when the user explicitly instructs it. The exception is a difference
   that moving from Pascal to C# requires, such as behavior that depends on
   freed or uninitialized memory or on out-of-range reads; document it the
   same way and state why C# requires it. Such a difference is not a port
   defect.
   - **Decided differences.** Once the user has reviewed a difference from the
     Pascal source and decided it (Keep, Fix, or an override), change its
     comment tag to `// DECIDED (user, date):` and keep the rest of the comment:
     the Pascal file and line numbers, what the source does, what the port does,
     and the reason. A decided difference is not a `PORT DEFECT` or a
     `SOURCE DEFECT`, so a search for those tags lists only the differences the
     user has not yet reviewed. Record the decision as described under
     "Multiple games and overrides".
4. After completing an implementation slice or renaming source-driven behavior,
   regenerate the routine tracker:
   - Run `python3 tools/pascal_source_inventory.py`.
   - Do not run the tracker after every micro-edit; once per coherent slice or
     immediately before commit is sufficient.
   - Review changes to
     `docs/dev/krynn/cok/pascal-function-implementation-tracker.md`. The same run
     regenerates the DKK tracker and mapping pair in `docs/dev/krynn/dkk/`.
   - Do not edit the generated tracker by hand; the next run overwrites it.
   - Update evidence-backed status in `docs/dev/krynn/cok/pascal-routine-mapping.csv`, as
     described under "Routine tracker" in Step 13 of
     `docs/dev/krynn/cok/PORTING_README.md`.
     Do not infer status from a C# name.
   - Tick or add the items in the game's `remaining-work.md`.
5. Use the status values and their requirements defined under "Status values".
6. When a
   slice depends on an unported prerequisite, record the stub and the
   behaviors it leaves unverified in the game's `remaining-work.md`.

## Status values

Use the same values in every status document and in the routine trackers:

| Status | Requirement |
|---|---|
| Not started | No C# owner. |
| Partial | Some of the behavior is ported. The missing or stubbed part is named. |
| Implemented | The full behavior is ported and covered by tests whose expectations are derived from the cited Pascal lines. |
| Verified | Implemented, and compared with a reproducible reference observation or accepted by the user. |
| Intentionally deferred / Not applicable | The reason is recorded. |

- Verified is given by system (user, 2026-12-23). When the user accepts a system
  in its acceptance document (section 1 of `docs/dev/krynn/dkk/remaining-work.md`),
  that system's Implemented routines become Verified in the routine mapping. A
  routine is never Verified from unit tests alone, and Partial rows stay
  Partial. A reproducible reference observation from the original game also
  counts, for the routines it covers.
- A shared screen is accepted once (user, 2026-12-24). When the user accepts it
  in one game, its routines become Verified in every game that uses it without
  an override. Each other game then needs a short smoke checklist for that
  screen (open it, pick each row once, leave it) and a full check of its own
  overrides and data.
- Scaffolding, a matching name, and tests that only restate the C# do not
  justify **Implemented**.

## Player documents

Whenever a change adds, removes or changes something a player can notice,
update `docs/user/bugs.md` (defects and unimproved differences) or
`docs/user/improvements.md` (differences for the better) to match.

Whenever the user asks about a spell, or you change a spell's behavior, add or
update that spell's entry in `docs/user/krynn/spells.md`. Write for players, follow
the layout of the existing entries, and describe what the port does now.

## Testing and validation

- Base tests of ported behavior on the `origin source/` Pascal code (or its
  assembly) of the game concerned, tests of overridden behavior on the user's
  recorded decision, and tests of emulated hardware on that hardware's documented
  behavior.
- Run the smallest relevant build and focused test set first, then broaden
  validation when needed.
- Keep ordinary tests synthetic and independent of locally owned game files.
- Make optional validation with user-supplied game data read-only or
  disposable-copy based.
- Test deterministic state transitions and reproducible parser round trips.
- Never change a test expectation to make a failing test pass without
  re-reading the Pascal source the expectation came from.
