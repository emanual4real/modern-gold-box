# ECL and map: completed work

Related: [pending](../pending/ecl-map.md), [notes and evidence](../reference/ecl-map-notes.md).

## Implemented

| Format | C# owner | Status | Boundaries |
|---|---|---|---|
| ECL payload prefix/header | `EclScriptCodec` | Implemented | Two-byte discarded prefix, Zone-3 7680-byte bound, five literal-word entry points |
| DAX resource extraction | `DaxArchiveCodec` / `DaxEclScriptCodec` / `DaxGeoMapCodec` | Implemented for observed layout | 9-byte directory records, bounded RLE decoding, first duplicate ID, ECL and GEO entry extraction |
| Fixed, string, and computed-count operands | `EclScriptCodec.Decode` | Implemented | Fixed-arity opcode table, packed inline strings, addressed GBVM strings, runtime-count ON GOTO/ON GOSUB and menu lists |
| GBVM state/session | `GbvmMemory` / `EclRunState` / `EclSession` | Implemented | Raw banks 0-3, byte Zone 3, entry-point IP, bounded return stack, decoded stepping |
| ECL callback boundary | `EclExecutionResult.Event` | Implemented | Emits structured approach, picture, clear, line, delay, and character requests without depending on UI or owned game services |
| ECL execution coordinator | `EclScriptCoordinator` | Implemented | Advances owned `GameClock`, routes events through `IEclEventHandler`, and bounds total instruction count |
| Monster DAX catalog | `DaxEclCreatureCatalog` | Implemented with synthetic vectors | Exact 409-byte `MONxCHA`, whole-record `SPC`/`ITM`, fresh character/effect/item instances; missing optional entries are empty |
| Unified game-loop acceptance | `UnifiedGameLoopAcceptanceTests` | Implemented with synthetic vectors | Camp → Exploration → ECL COMBAT → Combat victory → PostCombat → Exploration |
| GEO maps | `GeoMapCodec` / `DaxGeoMapCodec` | Implemented | Four 16x16 byte planes, exact-length round trip, DAX 2-byte payload-prefix skip |

## Exploration behavior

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
- The synthetic exploration shell also runs `B` battle, resolves a dungeon arena
  from the current GEO/resource state, applies source ring/band placement from
  current facing/map position, runs a synthetic ECL
  `LOAD MONSTER`/`COMBAT` script, transitions through Combat/PostCombat, prints
  the encounter outcome, and returns to Exploration.
- The synthetic exploration shell discovers A-J party saves at startup, can
  load an existing party manifest, and writes party saves from the Camp Save
  command using `PartySaveReader`/`PartySaveWriter`.
- Search flags support toggle, Look-pending state, ten-minute Look cost, and
  starting an `EclSession` at the named search entry point. Completion clears
  only the Look-pending bit and preserves active search.
- `ExplorationLoopCoordinator` resolves movement lock, door options, door
  action, wrapped movement, clock advancement, search ECL execution, and
  Look-state completion as one deterministic result.



## Milestone assessment

The minimum **M3: Exploration** statement is met by
`UnifiedGameLoopAcceptanceTests`: it starts from a GEO cell, moves onto a
mapped event byte, resolves and executes its ECL script, runs ECL combat and
post-combat, and returns to the same map cell.
This is a synthetic vertical slice. Production resource loading, renderer/menu
integration, shared zone state, and all callback families remain incomplete.
