# ECL and Map Port Status

## Scope

The initial format slice covers synthetic, bounded ECL DAX payloads and GEO map
blocks. It does not read original game files or execute engine callbacks yet.

## Implemented

| Format | C# owner | Status | Boundaries |
|---|---|---|---|
| ECL payload prefix/header | `EclScriptCodec` | Implemented | Two-byte discarded prefix, Zone-3 7680-byte bound, five literal-word entry points |
| DAX resource extraction | `DaxArchiveCodec` / `DaxEclScriptCodec` / `DaxGeoMapCodec` | Implemented for observed layout | 9-byte directory records, bounded RLE decoding, first duplicate ID, ECL and GEO entry extraction |
| Fixed, string, and computed-count operands | `EclScriptCodec.Decode` | Implemented | Fixed-arity opcode table, packed inline strings, addressed GBVM strings, runtime-count ON GOTO/ON GOSUB and menu lists |
| GBVM state/session | `GbvmMemory` / `EclRunState` / `EclSession` | Implemented | Raw banks 0-3, byte Zone 3, entry-point IP, bounded return stack, decoded stepping |
| Core ECL opcodes | `EclVirtualMachine` | Implemented, partial | EXIT, GOTO, GOSUB/RETURN, numeric/string COMPARE, arithmetic, RANDOM, SAVE, input, PRINT, menus, WHO, NEW ECL, SURPRISE, COMBAT, conditional skips, ON GOTO/ON GOSUB, bitwise AND/OR, indexed tables, CLOCK and presentation/state events |
| ECL callback boundary | `EclExecutionResult.Event` | Implemented | Emits structured approach, picture, clear, line, delay, and character requests without depending on UI or owned game services |
| ECL execution coordinator | `EclScriptCoordinator` | Implemented | Advances owned `GameClock`, routes events through `IEclEventHandler`, and bounds total instruction count |
| ECL map/encounter boundary | `ExplorationMapState` / ECL events | Implemented, partial | Cardinal wrapped movement, GEO wall/event/barrier reads, map/piece/monster setup requests, and known CALL routing |
| ECL resource consumer | `EclResourceState` / `EclResourceEventHandler` | Implemented, partial | Consumes LOAD FILES/PIECES through injected map/wall loader with 3D, area-graphics, 127, and 255 rules |
| Encounter event consumer | `EclEncounterState` / `EclEncounterEventHandler` | Implemented, partial | 63-creature cap, zero-count normalization, setup distance, approach, clear, and open-map distance |
| Encounter-to-combat bridge | `EclCombatEncounterFactory` | Implemented, partial | Expands recorded groups through `IEclCreatureCatalog`; enemy placement remains injected |
| ECL party consumer | `EclPartyEventHandler` | Implemented, partial | Selection, strength, CHECK PARTY, surprise, item/effect search, item destruction, XP, and catalog-backed ADD NPC |
| Monster DAX catalog | `DaxEclCreatureCatalog` | Implemented with synthetic vectors | Exact 409-byte `MONxCHA`, whole-record `SPC`/`ITM`, fresh character/effect/item instances; missing optional entries are empty |
| End-to-end encounter slice | ECL coordinator + DAX catalog + combat factory | Implemented with synthetic vectors | ECL monster group → ECL COMBAT event → mapped creatures → autonomous outcome → encounter cleanup → script continuation |
| Reusable ECL combat bridge | `EclCombatEventHandler` | Partial, scaffolding | Encounter-to-party combatant expansion, injected arena/random, autonomous outcome, and `CombatOutcome` response. Party placement and weapons are fixed demonstration values; see Known defects |
| Unified game-loop acceptance | `UnifiedGameLoopAcceptanceTests` | Implemented with synthetic vectors | Camp → Exploration → ECL COMBAT → Combat victory → PostCombat → Exploration |
| GEO maps | `GeoMapCodec` / `DaxGeoMapCodec` | Implemented | Four 16x16 byte planes, exact-length round trip, DAX 2-byte payload-prefix skip |

## Deferred

- DAX map/resource extraction beyond ECL and GEO.
- Zone-1 current-character-name mapping.
- Consuming ECL menu, input, and presentation events in application UI.
- Remaining ECL opcodes and engine callbacks.
- All dispatch-listed opcodes now decode; callback-heavy operations emit
  events. `PROTECTION` preserves the original no-op behavior.
- External tables/UI are required for the consumers of TREASURE, ROB,
  ENCOUNTER, PARLAY, PROGRAM, DAMAGE, and post-combat presentation.
- Original ECL opcode semantics, callbacks, and ECL-driven encounter setup.
- Renderer-facing GEO wall/event interpretation.
- Party surprise modifier ownership and damage semantics beyond event emission
  remain deferred.
- Thief-skill recalculation is now Core-owned from `classcal.pas` and
  `gdconsts.pas`, including level, race, Dexterity, earlier-class activation,
  equipped special 11/2 behavior, and bounded 0..255 output.
- Exploration commands now include source-driven Pick Lock and Bash Door
  checks. `ExplorationDoorCommandService` applies successful results to both
  sides of the GEO barrier, including map-edge wraparound.
- Knock finds the first non-pending memorized spell 31, clears that slot
  without re-sorting, and applies the same two-sided barrier transition.
- `ExplorationMapState` now separates edge-probing movement (`LeaveMap` plus
  clamping) from actual 3D movement (16×16 wrap, wall/event refresh).
- Overland movement clamps to 38×15, retains previous coordinates, and reports
  the 12-hour clock advance. 3D movement advances one minute, or ten minutes
  while searching.
- Movement resolution now separates movement lock, open movement, and locked
  door decisions, including current/active-former thief eligibility and
  non-pending Knock availability. A lock value of 255 cancels one movement
  request and is returned as zero for the next request.
- The movement-menu command layer translates 3D arrow input into forward,
  reverse, left-turn, and right-turn actions. Overland directions use the
  eight-arrow-key directions and carry the resulting position and 12-hour
  clock advance back to the caller.
- A synthetic `--exploration-demo` application shell runs a phase-owned
  Camp/Exploration loop with the real map, movement, turn, door, and console
  camp-menu services. Entering camp opens the camp command menu and Exit returns
  to exploration.
- The synthetic exploration shell also runs `B` battle, transitions through
  a synthetic ECL `LOAD MONSTER`/`COMBAT` script, then transitions through
  Combat/PostCombat, prints the encounter outcome, and returns to Exploration.
- The synthetic exploration shell discovers A-J party saves at startup, can
  load an existing party manifest, and writes party saves from the Camp Save
  command using `PartySaveReader`/`PartySaveWriter`.
- Search flags support toggle, Look-pending state, ten-minute Look cost, and
  starting an `EclSession` at the named search entry point. Completion clears
  only the Look-pending bit and preserves active search.
- `ExplorationLoopCoordinator` resolves movement lock, door options, door
  action, wrapped movement, clock advancement, search ECL execution, and
  Look-state completion as one deterministic result.

## Stubbed prerequisites and unverified behavior

ECL and map integration were advanced before Step 9 items 1–3 were complete.
The VM and selected event consumers can execute synthetic and bounded
production slices, but the following prerequisites are still explicit:

| Missing prerequisite | Current stand-in | Behavior still unverified |
|---|---|---|
| Character generation and progression | Party members are loaded from character saves or constructed directly; monster records are mapped from DAX catalogs | ADD CHARACTER/NPC semantics that require generation, complete progression/recalculation, current-character-name mapping, and original NPC setup |
| Inventory and equipment | Party event handlers inspect domain `Item` records; the combat bridge ignores equipment | Source item destruction, special-item effects, shops/treasure, scroll semantics, equipped/cursed-item interactions, and production combat weapons/ammunition |
| Complete magic/effects | A partial dispatcher and known effects exist in Core | Spell callbacks, broad effect application/removal, damage semantics, transformations, item-backed effects, and combat/map presentation side effects |
| Resource and map ownership | Injected ECL resource loader, synthetic GEO data, and optional DAX codecs | Full DAX set loading, production area/map switching, WALLDEF/tiles/pictures, renderer state, and original resource lifetime |
| Combat setup | `EclCombatEventHandler` creates party/enemy combatants with fixed demonstration placement and weapons | Source arena placement, equipment selection, combat-map setup, party/enemy id conflicts, and encounter UI |
| Game/session state | `EclScriptCoordinator`, map services, camp sessions, and demo code own separate clocks/state objects | Shared clock ownership, save restoration into map/ECL state, zone variables, callback result persistence, and resume-after-combat state |
| ECL callbacks requiring external subsystems | Events are emitted for TREASURE, ROB, ENCOUNTER, PARLAY, PROGRAM, DAMAGE, and presentation operations | Their state transitions, UI, economy, shop/temple/party effects, sound, delay, and file/program behavior |
| Production presentation/input | Console demo and event consumers | Menus, strings, pictures, clear/delay operations, mouse/keyboard flow, renderer-facing GEO data, and original timing |
The production opcode scan and synthetic acceptance scenarios do **not**
remove these prerequisites. They demonstrate the bounded ECL/format slice
only; any ECL path that reaches a stubbed callback remains **Partial** even if
the pure VM instruction sequence executes.

## Known defects

Found by the 2026-12-02 process review by reading the code. Neither has been
reproduced by a test or a run.

1. **`EclCombatEventHandler` placement and weapons.** Each party member is
   placed at column `1 + id % 3` on row 1, and the default enemy placement
   starts at column 3 on row 1. Two members whose ids are congruent modulo 3
   share a cell, and a member whose id is 2 modulo 3 shares a cell with the
   first enemy. `CombatSession` rejects combatants on the same cell, so the
   handler throws for those parties; a two-member party with ids 1 and 2 is
   one example. The existing tests use a single member with id 100. The
   handler also gives every party member a fixed 1d8 weapon and every enemy a
   fixed 1d4 weapon, ignoring equipment. These are demonstration values in a
   library project; see Step 10 of [PORTING_README.md](./PORTING_README.md).
2. **`--exploration-demo` session state.** The demo keeps only the `Party`
   from a loaded save and creates a new `CampSession` each time camp is
   entered. The loaded clock, healing carry, and save cadence are discarded,
   so a save written from the demo records a reset clock. Movement and ECL
   execution also use separate `GameClock` instances.

Status values are defined in Step 13 of
[PORTING_README.md](./PORTING_README.md). No row in this document is
**Verified**. Rows marked **Implemented** predate the requirement that test
expectations cite Pascal source lines and have not been re-audited against it.

## Evidence

- `eclmenu.pas`: Zone-3 loading, two-byte payload skip, five entry points, and
  operand decoding.
- `eclvm.pas`: arithmetic, comparison, computed control flow, table access, and CLOCK semantics.
  CLOCK currently leaves time mutation to the owning engine and emits the
  resolved amount and unit in `EclExecutionResult`.
- `c_gbvm.pas`: Zone-3 `0x8000..0x9DFF` address range.
- `types.pas`: five ECL entry points and four 16x16 GEO planes.

All current tests use synthetic, non-proprietary vectors.

## Milestone assessment

**M3: Exploration** remains open. The repository now has synthetic GEO/map
movement coverage, ECL production/synthetic execution coverage, and an
exploration demo that can independently run a fixed ECL combat script. There is
not yet one end-to-end automated scenario that starts from a map location or
map event, dispatches the corresponding supported ECL script, returns to map
exploration, and preserves the shared session/clock state. The unified
game-loop test demonstrates phase transitions, but does not satisfy that
map-to-ECL boundary.

## Production validation

`tools/ModernGoldBox.Validation` reads supported original DAX archives
read-only and reports hashes, archive entry counts, and parse/shape outcomes.
It does not extract, print, or retain decoded proprietary payloads. Run it
against the `GAME/COK` directory from a user-owned copy.

The current owned-copy validation covers 15 archives: all 22 ECL scripts and
4,551 statically reachable instructions across 49 opcodes, 15 GEO entries, 88 monster character records,
44 monster effect entries, and 35 monster item entries. The first production
pass found and corrected raw numeric ECL entry operands, opaque monster-item
name fields, and the omitted class IDs 1, 11, 12, and 13.

The bounded execution pass starts all distinct production entry points with
zeroed named state, executes pure opcodes, and stops at the first external event.
All 110 paths reached 54 stops or 56 callback boundaries after 970 instructions,
with no pure VM failures. It maps the source pseudo-registers at `0xC04B`–`0xC05F`
without guessing unrelated addresses.

## Script 57 combat comparison

The modern normalized trace reaches ECL `COMBAT` at script address `0x8354`
after loading groups 2×ID 10, 4×ID 4, and 6×ID 31. The dedicated original
runtime trace enters opcode `$24` with script index `0x8354` (`33620`) and
advances to `0x8355` on handler entry. It opens `DUNGCOM.DAX` and
`RANDCOM.DAX` during the combat call and returns through the handler.
An active mechanics probe snapshots the 409-byte character list and bounded
`TCombatRec` fields only; its active `tools/summarize_demo_mechanics.py`
extractor omits names, VGA data, payload bytes, and hashes from summaries.

This supports parity at the ECL dispatch/resource boundary. It does not yet
prove battle-state or timing parity: the debugger perturbs timing, its sampled
VGA screens are not a complete playback trace, and file-open attempts do not
prove which payload bytes produced each visible state.

The fast-start mechanics probe, which skips title waits through BIOS injection,
captured 15 combatants at the original battle call: three party members and
twelve enemies. A later sampled state had eight in play, one Dead record, six
Gone records, and aggregate HP reduced from 361 to 218. The original starting
party HP values were 75, 48, and 40; enemy groups matched the ECL IDs and had
the expected 36, 18, and 9 HP distributions. The samples establish real
mechanics execution and state transitions, not a turn-for-turn replay.

A BPM write-watch run narrowed one original damage sequence to creature 60
(class 7): HP `75→73→67`, with both mutations occurring at the same observed
combat instruction `2F6A:25CF`. Another run differs because the Demo battle
uses random decisions, so the result is evidence for genuine HP mutation at
that instruction, not a deterministic expected transcript. The active probe
is [trace_cok_demo_24_mechanics.py](/workspaces/modern-gold-box/tools/trace_cok_demo_24_mechanics.py);
its summaries omit code, names, payloads, and VGA data.
