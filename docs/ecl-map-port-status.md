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
| Core ECL opcodes | `EclVirtualMachine` | Implemented, partial | EXIT, GOTO, GOSUB/RETURN, numeric COMPARE, arithmetic, RANDOM, SAVE, numeric/string input, PRINT, menus, WHO, conditional skips, ON GOTO/ON GOSUB, bitwise AND/OR, indexed tables, CLOCK and presentation/state events |
| ECL callback boundary | `EclExecutionResult.Event` | Implemented | Emits structured approach, picture, clear, line, delay, and character requests without depending on UI or owned game services |
| ECL execution coordinator | `EclScriptCoordinator` | Implemented | Advances owned `GameClock`, routes events through `IEclEventHandler`, and bounds total instruction count |
| ECL map/encounter boundary | `ExplorationMapState` / ECL events | Implemented, partial | Cardinal wrapped movement, GEO wall/event/barrier reads, map/piece/monster setup requests, and known CALL routing |
| Encounter event consumer | `EclEncounterState` / `EclEncounterEventHandler` | Implemented, partial | 63-creature cap, zero-count normalization, setup distance, approach, clear, and open-map distance |
| Encounter-to-combat bridge | `EclCombatEncounterFactory` | Implemented, partial | Expands recorded groups through `IEclCreatureCatalog`; enemy placement remains injected |
| Monster DAX catalog | `DaxEclCreatureCatalog` | Implemented with synthetic vectors | Exact 409-byte `MONxCHA`, whole-record `SPC`/`ITM`, fresh character/effect/item instances; missing optional entries are empty |
| End-to-end encounter slice | ECL coordinator + DAX catalog + combat factory | Implemented with synthetic vectors | ECL monster group → owned encounter → mapped creatures → valid `CombatSession` |
| GEO maps | `GeoMapCodec` / `DaxGeoMapCodec` | Implemented | Four 16x16 byte planes, exact-length round trip, DAX 2-byte payload-prefix skip |

## Deferred

- DAX map/resource extraction beyond ECL and GEO.
- String comparison and the Zone-1 current-character-name mapping.
- Consuming ECL menu, input, and presentation events in application UI.
- Remaining ECL opcodes and engine callbacks.
- Original ECL opcode semantics, callbacks, and ECL-driven encounter setup.
- Renderer-facing GEO wall/event interpretation.

## Evidence

- `eclmenu.pas`: Zone-3 loading, two-byte payload skip, five entry points, and
  operand decoding.
- `eclvm.pas`: arithmetic, comparison, computed control flow, table access, and CLOCK semantics.
  CLOCK currently leaves time mutation to the owning engine and emits the
  resolved amount and unit in `EclExecutionResult`.
- `c_gbvm.pas`: Zone-3 `0x8000..0x9DFF` address range.
- `types.pas`: five ECL entry points and four 16x16 GEO planes.

All current tests use synthetic, non-proprietary vectors.
