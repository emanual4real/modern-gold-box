# ECL and map: completed work

Related: [pending](../pending/ecl-map.md), [notes and evidence](../reference/ecl-map-notes.md).

## Implemented

| Format | C# owner | Status | Boundaries |
|---|---|---|---|
| ECL payload prefix/header | `EclScriptCodec` | Implemented | Two-byte discarded prefix, Zone-3 7680-byte bound, five literal-word entry points |
| DAX resource extraction | `DaxArchiveCodec` / `DaxEclScriptCodec` / `DaxGeoMapCodec` | Implemented for observed layout | 9-byte directory records, bounded RLE decoding, first duplicate ID, ECL and GEO entry extraction |
| Fixed, string, and computed-count operands | `EclScriptCodec.Decode` | Implemented | Fixed-arity opcode table, packed inline strings, addressed GBVM strings, runtime-count ON GOTO/ON GOSUB and menu lists |
| GBVM state/session | `GbvmMemory` / `EclRunState` / `EclSession` | Implemented | Raw banks 0-3, byte Zone 3 (low byte kept, `eclmenu.pas:673`), entry-point IP, bounded return stack, decoded stepping |
| Command skip after a false IF | `EclSession.SkipCommand` | Implemented (2026-12-18) | `eclmenu.pas:SkipEclCmd` (1075-1099) table and `LoadEclVars` widths. Its SOURCE DEFECT is kept: CLOCK/ADD NPC skip one of two arguments, and VERTICAL MENU, ON GOTO/GOSUB and HORIZONTAL MENU skip one byte. A scan of the production ECL archives found none of them after an IF. Tests: `EclSkipCommandTests` |
| Operand primitives | `EclScriptCodec` / `GbvmMemory.GetBank` / `EclVirtualMachine` | Implemented (2026-12-18) | `CombineBytesToWord`, `DecodeGameCharacter`, `ConvGbString` (with the `String[255]` limit), `GbvmZone`, `EclCompareInt`, `EclGosub`. Tests cite `eclmenu.pas` lines |
| ECL callback boundary | `EclExecutionResult.Event` | Implemented | Emits structured approach, picture, clear, line, delay, and character requests without depending on UI or owned game services |
| ECL execution coordinator | `EclScriptCoordinator` | Implemented | Advances owned `GameClock`, routes events through `IEclEventHandler`, and bounds total instruction count |
| Monster DAX catalog | `DaxEclCreatureCatalog` | Implemented with synthetic vectors | Exact 409-byte `MONxCHA`, whole-record `SPC`/`ITM`, fresh character/effect/item instances; missing optional entries are empty |
| Unified game-loop acceptance | `UnifiedGameLoopAcceptanceTests` | Implemented with synthetic vectors | Camp → Exploration → ECL COMBAT → Combat victory → PostCombat → Exploration |
| GEO maps | `GeoMapCodec` / `DaxGeoMapCodec` | Implemented | Four 16x16 byte planes, exact-length round trip, DAX 2-byte payload-prefix skip |

## Exploration behavior

- A script write to `$7F12` selects the disk (`daxio.pas:367-371`), and
  scripts, maps, pictures, wall sets, symbols, monsters, sprites and treasure
  then come from that disk's archives. Saves keep the disk. Script arithmetic
  wraps at a word (`eclvm.pas:127-135`).
- A script waiting for input keeps the game screen: the 3D view or picture,
  party, position line and message window. Menus and typed input are on row
  24; a vertical menu is listed in the message window (`eclvm.pas:603-640`).
- The 3D view draws every wall slice of `view3d.pas:Display3DMapView`
  (275-494) from far to near, so farther walls show through archways.
- Saves record the loaded map and wall sets (`eclvm.pas:507`,
  `view3d.pas:532-546`), and a load repeats `LoadWallSet` for each.
- Script `DELAY` and `CALL $E804` wait `gameDelay` x 100 ms in normal play,
  with no key read (`eclvm.pas:1470-1475`, `1753-1761`).
- User override (CoK, 2026-12-21): a monster that appears adjacent in the 3D
  view is held there for 0.5 s before its close-up. The source draws the
  close-up with no wait, leaving the sprite visible only while the picture
  loads (`eclmenu.pas:DisplayMonster`); the port previously never showed it.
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
- The synthetic `--exploration-demo` console shell (Camp/Exploration loop,
  `B` battle through a synthetic ECL `LOAD MONSTER`/`COMBAT` script, and A-J
  party save/load) was removed with `ChampionsOfKrynn.Console`.
- Search flags support toggle, Look-pending state, ten-minute Look cost, and
  starting an `EclSession` at the named search entry point. Completion clears
  only the Look-pending bit and preserves active search
  (`ExplorationMoveCommandService`). The map menu's Look reaches them
  through `ExplorationSession.Look` (2026-12-19, map-menu.md task 8):
  `BeginLook` sets the bit and adds ten minutes, and GameLoop's
  `searchFlags > 1` branch runs `searchLocation` with searchFlags 1 and
  then puts bit 0 back (`eclvm.pas:2107-2121`).
- Scripts read and move the party through the GBVM map registers
  (2026-12-18). `ExplorationGbvmMapWindow` connects `$C04B`..`$C04F`,
  `$4BEA` and `$033D` to `ExplorationMapState`, or to
  `OverlandMovementState` on the overland map (`eclmenu.pas:ReadGbvm`
  741-742 and 754-778, `WriteGbvm` 684-712). X/Y are ShortInts that
  sign-extend. A facing write keeps the value mod 4 as a C_Dir. The 3D view
  reads facing halved. A write refreshes neither the cell event nor the wall
  ahead until `CALL $AE11` does. Read registers `$B1`/`$FB`/`$FC` always
  read 0, and writes to unnamed addresses outside the zones are ignored.
  Production scripts use these registers: 22 COMPARE ANDs on facing, and
  10 SAVEs each to X and Y. Tests: `GbvmMemoryTests`,
  `ExplorationGbvmMapWindowTests`.
- `ExplorationLoopCoordinator` resolves movement lock, door options, door
  action, wrapped movement, clock advancement, search ECL execution, and
  Look-state completion as one deterministic result. It serves the forward
  step; Look itself runs in `ExplorationSession.Look`, not here.
- ECL SPELL (`eclvm.pas:EclSpell`, 1670-1707) is Implemented
  (2026-12-18). It writes the first member and slot holding the spell, or
  slot 255 and the last member's position. Pending spells do not match.
  Tests: `EclPartyEventHandlerTests`.

- User override (Champions of Krynn): a script's text waits for a key before
  PRINTCLEAR replaces it, or before a following COMBAT changes the screen,
  when nothing has let the player dismiss it. The original replaces it at
  once (`eclvm.pas:EclPrint`, lines 417-426; `EclCombat`, lines 903-1007).
  The wait shows "press <enter>/<return> to continue" black on White, and so
  do full message windows, where the source shows "Press any key to
  continue" in LightMagenta (`textrend.pas`, line 400). Any key continues.
  "A battle begins..." shows during the pause before combat
  (`combatst.pas`, lines 829-831).
  Tests: `ExplorationUnreadTextTests`.


## Milestone assessment

The minimum **M3: Exploration** statement is met by
`UnifiedGameLoopAcceptanceTests`: it starts from a GEO cell, moves onto a
mapped event byte, resolves and executes its ECL script, runs ECL combat and
post-combat, and returns to the same map cell.
This is a synthetic vertical slice. Production resource loading, renderer/menu
integration, shared zone state, and all callback families remain incomplete.

## Area map shows only entered cells

User decision 2026-12-21, CoK and DKK: the area map draws only the cells the
party has stood in, instead of every cell of the 11x11 window
(`view3d.pas:DrawAutoMap`, CoK lines 87-122, DKK lines 71-111). Cells only
seen in the 3D view stay blank.

- A cell counts after a step into it (menu or script), or when a script run
  ends, with no prompt open, with the party in it.
- `ExploredCells` keeps one bit per cell for each GEO map id; the slot save
  stores it as `ExploredMaps`. A save without it loads with nothing explored.
- Implemented for CoK; DKK has no application yet.

## Area map marks doors

User request 2026-12-21, CoK and DKK: the area map draws a yellow bar on a
door, instead of showing it as a plain wall (`view3d.pas:DrawAutoMap`, CoK
lines 112-117, DKK lines 101-106). A door is a wall side whose barrier type is
not 0, so passable walls with no door art are marked too. Explored cells only.

## Area map hides secret doors

User request 2026-12-21, CoK: a side that a script's secret-door check guards
draws as a plain wall until the check succeeds or the party walks through it,
and from then on has a dotted yellow line instead of a solid bar (first
magenta, changed at the user's request the same day).

- The engine has no secret-door data, so `SecretDoors` lists the sides and
  their script variables: maps 48, 49 and 68.
- The slot save keeps the known doors in `ExploredMaps`.
- DKK's scripts have not been searched for secret-door checks.

## Area map colors exits

User request 2026-12-21, CoK: a door that leads to another area or overland
is magenta instead of yellow (dotted too if it is a secret door).

- `AreaExits` lists them from the scripts: the outer-edge doors of maps whose
  script loads another script on leaving, and three doors inside maps 64
  and 97.
- Exits with no door, and teleports within a map, are not marked, except
  stairs (below).
- User request 2026-12-21, CoK: stairs are magenta too, door or not.
  `AreaExits.IsStairs` takes them from the wall type that draws the stairs
  picture on each map (the user's suggestion), plus two stairs down drawn as a
  dark passage: (9,0) north on map 32 and (12,0) north on map 82. Found by
  rendering every map's wall sets.
- DKK has no list yet.
