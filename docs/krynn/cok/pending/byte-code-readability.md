# Make byte and address code readable

## Context
Game code reaches state through raw offsets, addresses and bit masks, which is hard to read.
The same field is even addressed twice: `ExplorationSession.cs:374-384` writes game delay as
zone 0 byte `0x1F8` and again as word `0x4BFC`; attacked-ally as zone 1 byte `0x666` and `0x7F33`.
Goal: each address, offset and bit is named once. **Game behavior does not change.**
The world byte storage stays, because scripts address it.

Decision (2026-12-20, now in `CLAUDE.md`): compatibility with old saves, both original DOS saves
and saves already written by the port, is no longer required. The save format changes (Phase 2);
original game content is still loaded in its original formats.

Multiple games: this work is for Champions of Krynn. Death Knights of Krynn has different zone
layouts, a vault, and a separate spell block (`docs/krynn/dkk/cok-dkk-comparison.md`), so the
world view, offsets and names added here are CoK-owned (`ChampionsOfKrynn.*`). Do not copy them
to another game without comparing both Pascal sources. Share an interface or helper only when
both games are shown to need it.

Out of scope: `ModernGoldBox.Emulation`, `KrynnSoundDriverData`, ECL opcode decoding, data tables.

## Phase 1: world memory view (done 2026-12-20)
Result: `KrynnWorldLayout` (`Formats/World`) names every zone 0 and zone 1 offset once.
`KrynnWorldState` (moved to `Formats/World`), `KrynnZone0Registers`, `KrynnZone1Registers` and
`GbvmOverlandPosition` all derive from it. `IKrynnWorld` (Core) carries the named values the camp
uses. `CampSession.GetOrCreateWorldState` is replaced by `AdoptNewGameWorld(world)`, and
`GetOrCreateKrynnWorld(camp)` in `KrynnWorldAccess` supplies the new-game world. The offsets in
`ExplorationSession`, `ExplorationEclEventHandler`, `EclCombatEventHandler`,
`EclEncounterEventHandler` and `LegacyGameSave*` are replaced. The redundant writes of game delay,
attacked-ally and move-locked are gone (the session's script memory is built over the world's own
zones). Tests: `KrynnWorldLayoutTests` pins addresses to `c_gbvm.pas`/`camp.pas` and checks both
directions between properties and GBVM addresses; five clock/ornament tests moved to
`CampSessionWorldTests` (Formats.Tests); Core tests use `InMemoryKrynnWorld`. All tests pass.

Left for later or by design:
- One view over both raw zones and `GbvmMemory` was not built (decided 2026-12-20: keep the table): the layout and the register
  classes give the same single naming without a second storage abstraction. `GbvmMemory` still
  holds a few literal addresses of its own (`$4BEA` facing, the `$C04B` map registers), which are
  pseudo-registers rather than zone words.
- Zone words with no Pascal name (game delay at `$1F8`, display bits at `$1FE`, the top-border
  counters at `$3F8`) are named from the routine that uses them, and the layout says so.

Original plan:
Rule: game rules and screens never see offsets or addresses.

- In `src/ChampionsOfKrynn.Core/Game/`, add `IKrynnWorld`: named properties and operations only,
  no offsets, addresses or zone bytes. `CampSession` depends on it.
- Move `KrynnWorldState` (the zone storage) to `src/ChampionsOfKrynn.Formats`, implementing
  `IKrynnWorld`. Offsets and Pascal reference comments live there, each named once. Core does
  not reference Formats.
- `CampSession.GetOrCreateWorldState` calls `KrynnWorldState.CreateNewGame`; have the caller
  supply the new-game world instead.
- `CampSession` binds `GameClock` (Engine) to `ClockStorage`. Keep that one `Memory<byte>` on
  the interface, passed through without being read, unless the clock is given an abstraction.
- One view in Formats serves both the raw zones and `GbvmMemory`. Over `GbvmMemory` it goes
  through `ReadWord`/`WriteWord`, so the existing side effects stay (character window, view-3D
  switch, `$4BEA` facing).
- Replace raw access in `ExplorationSession`, `ExplorationEclEventHandler`,
  `EclCombatEventHandler`, `EclCombatRouter`, `LegacyGameSaveReader`, `GbvmOverlandPosition`.
  `KrynnZone1Registers` stays for script-operand use, derived from the same offsets.
- Remove a double write only where the world state and the script memory demonstrably share
  storage (check how the session builds its memory; keep both if it can own separate zones).
- Name a field only from its Pascal declaration (`types.pas:441-512`) or a documented use.
- Tests: Core tests use a small in-memory `IKrynnWorld`; move `KrynnWorldStateTests` to
  `tests/ChampionsOfKrynn.Formats.Tests` with its expectations unchanged.

## Phase 2: JSON save format
Inventory and open decisions: [save-format-inventory.md](./save-format-inventory.md). Step 1 (shared header and the world-save
codec) is done but not yet wired in.

- (Done 2026-12-20) Replace `LegacyGameSave*` (`Formats/Saves`) and the binary character and party save files with
  their `Modern*SaveCodec` JSON side files (`Formats/Characters`) by one versioned JSON format.
  No converter for old saves.
- First list every value that survives a save today, including ones kept only because a whole
  record or zone is copied. Give each one the game uses a named JSON field.
- Store the three world zones in full: scripts keep story progress there.
- Decided (2026-12-20): one JSON file per slot (world and party) and one JSON file per roster
  character; characters are named fields from the domain `Character`, not the 409-byte record;
  zones whole plus named fields for values outside them.
- Decided (2026-12-20): game delay, the pictures/animations options and the top-border
  counters are named JSON fields, not only words inside zone 0.
- Make the JSON format usable by more than one game: a versioned envelope that names the game,
  with a game-specific payload. The envelope and file-safety code are shared
  (`ModernGoldBox.Formats`); the fields below are CoK's. DKK adds its own payload later.
- Keep the save safety behavior (transaction, conflict detection, `SaveDirectoryGuard`).
- Update the `--dev` party-save editor (`ModernGoldBox.App`) and any other save reader.
- Keep `CharacterRecordCodec` and the record reading path: monster data uses the same record.
  Delete record writing only once nothing calls it.
- Death Knights must import CoK characters (user decision, 2026-12-20; DKK's own conversion is
  `saveload.pas:436-507`). The import source format is open: the port's CoK JSON character
  file, the original 409-byte record, or both. Choose it with the Phase 2 format design and
  record it in the Death Knights import document. Until then keep the original-record reader.
  The import is an explicit, lossy conversion (see `docs/krynn/dkk/cok-dkk-comparison.md`).
- Update the checkpoints M5 and M7 in `docs/krynn/cok/PORTING_README.md` and the save/world documents
  (`docs/krynn/cok/pending/save-world.md`, `docs/krynn/cok/completed/save-world.md`,
  `docs/krynn/cok/reference/save-world-evidence.md`), which still describe original-save round trips.
  Also re-check the save items in `User Acceptance.md`.

## Phase 3: record layouts (loading only)
- Add `CharacterRecordLayout` (named offsets and lengths) in `Formats/Characters`, used by both
  `CharacterRecordDto` and `CharacterRecordMapper` (which has about 100 literal accesses).
- Item and effect codecs already read named fields in order; change them only where a bare
  number remains.

## Phase 4: flags and magic values (Core rules)
- `[Flags] ItemProperties` for `definition.Properties` (`ReadiedItemQuery`,
  `WeaponAdjustmentService`, `CombatWeaponProfileFactory`).
- A helper for item special bytes (`> 0x80`, `& 0x7F`), extending `Items/EquipmentItemEffect.cs`,
  used by `AbilityRecalculationService`, `StrengthRecalculationService`,
  `ThiefSkillCalculator`, `CharacterDerivedStatCalculator`.
- Named NPC members on `CharacterIdentity` for `Npc < 0x80`, `> 0x7F`, `0xB3`, `& 0x7F`.
- Named masks for element, character-type, target-flag, terrain-class and pending-spell bits
  (reuse `EquipmentItemEffect`'s pending-spell encoding).
- Take each bit's meaning from the CoK Pascal source. Where it gives none, leave the literal with a
  comment instead of inventing a name. Keep signed/unsigned and `<` vs `<=` edges exactly.

## Working rules
- One phase at a time, one area per step, keeping `PORT DEFECT` / `SOURCE DEFECT` /
  `Unimplemented` comments next to the code they describe.
- After each phase run `python3 tools/pascal_source_inventory.py`, review the tracker diff, and
  update `docs/krynn/cok/pascal-routine-mapping.csv` if it names a renamed member.

## Verification
- Before editing: `dotnet test ModernGoldBox.slnx` to record the baseline.
- Phase 1: add tests in `tests/ChampionsOfKrynn.Formats.Tests` that write each view property
  over both the raw zones and `GbvmMemory` and check the exact bytes and addresses.
- Phase 2: save, reload and compare the whole game state, with every listed value set to a
  non-default. Replace the legacy save tests; re-read the Pascal source before changing any
  game-state expectation.
- Phases 3 and 4: add tests only where existing ones do not cover a boundary (record reading;
  NPC values `0x7F`, `0x80`, `0xB3`).
- After each phase: the full `dotnet test ModernGoldBox.slnx`. Outside the replaced save-format
  tests, no expected values change.
