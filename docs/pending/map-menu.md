# Map menu: pending work

Related: [ECL and map pending](./ecl-map.md), [port status](./port-status.md),
[routine mapping](../pascal-routine-mapping.csv) (`explore,MapMainMenu`).

The map menu is how the player acts in every 3D area: towns such as Throtl,
dungeons and buildings. In the source, `Explore.MapMainMenu`
(`explore.pas:309-468`) shows the bottom-row menu
`Move Area Cast View Encamp Search Look` whenever the ECL scripts hand control
back to the main loop (`eclvm.pas:GameLoop`, `2102-2145`).

The port has no 3D map menu. `MonoGameExploration` binds the commands it
supports straight to keys (W/A/D/X, M, S, C/E, B/P/K, Q) and draws a developer
key-help line on rows 23-24 where the menu belongs. Cast, View and Look cannot
be reached from the map. Only the overland `Move Encamp` / `Exit` menus exist,
and they ignore `wildOn`.

Status of `explore,MapMainMenu`: **Partial**. It cannot leave Partial until
tasks 1-12 below are done.

## Source reference

### `explore.pas:MapMainMenu` (309-468)

| Lines | Behavior |
|---|---|
| 324 | `zone1^.moveLocked := 0` on every entry |
| 326-418 | 3D view (`interfaceState = VIEW_3D`) |
| 330-331 | `extendedMode = 0`: `MenuHorizontal('', 'Move Area Cast View Encamp Search Look', LightMagenta, LightGreen, White, reinterpret=True, animate=False)` |
| 335-338 | **Move**: `ClearBottomLine`, `extendedMode := 1`. Does not end the menu |
| 339-345 | **Area**: if `zone0^.areaLock = 0` or `ParamStr(2) = cmpStr`, toggle `automapOn` and redraw with `Display3DMapView`; else `printAndPause('Not Here', Yellow, Black)`. Does not end the menu |
| 346-349 | **Cast**: only when `curChar^.status = OKAY`: `horizontalChoice := 1`, `Camp.NoncombatCastMenu`. Does not end the menu |
| 350-353 | **View**: `horizontalChoice := 1`, `ViewChar.ViewCharMenu(viewDone)`. Does not end the menu |
| 354-357 | **Encamp**: ends the menu, `horizontalChoice := 1` |
| 358-361 | **Search**: `searchFlags xor $01`, `PrintPositionAndTime`. Does not end the menu |
| 362-368 | **Look**: `searchFlags or $02`, `PrintPositionAndTime`, `AdvanceTime(1, 2)` (ten minutes), `eclIp := searchLocation`, ends the menu |
| 370-374 | Any extended key the menu does not use itself: `SelectPrevNextChar(choice)`, `DisplayParty(curChar)`, `PrintPositionAndTime` |
| 375-416 | `extendedMode <> 0`: `MenuHorizontal('', 'Exit', ...)` |
| 379 | `E` (or Enter on Exit): `extendedMode := 0` |
| 383-388 | Up: `Explore.MoveForward` (leave-map clamp, 229-259), ends the menu, `PrintPositionAndTime`, choice := NONE |
| 389-396 | Down: facing + 4, refresh `wallAhead`, redraw, `PrintPositionAndTime`. No sound |
| 397-405 | Left: facing + 6, step sound (`soundIds[6]`), refresh, redraw, `PrintPositionAndTime` |
| 406-414 | Right: facing + 2, step sound, refresh, redraw, `PrintPositionAndTime` |
| 420-461 | Overland, **only when `zone0^.wildOn <> 0`**: `Move Encamp`, then `Exit` with eight arrow-key facings |
| 464-467 | When `bottomClear = 0`: `ClearBox(1, 17, 38, 22)`, `bottomClear := 1` |

`extendedMode` is global. It survives the end of the menu: after a step the
next menu is still `Exit`. It is reset to 0 at `eclvm.pas:2101`, around script
combat and other script events (`eclvm.pas:917`, `1006`, `1638`, `1644`,
`1801`, `1824`), in `combatst.pas:867` and in `gameinit.pas:202`, `308`.

### `menucore.pas:MenuHorizontal` (134-432) key handling that matters here

- Left/Right arrows, and `4`/`6` when there is more than one option, move the
  highlight with wrap. They do not end the menu (253-264, 367-396).
- With one option (`Exit`), every extended key ends the menu with
  `ext = True` (266). With `reinterpret = True`, digits `1`-`9` and `\`
  become keypad scan codes with `ext = True` (375-395, 416-421).
- Any other extended key ends the menu with `ext = True` (265). In the 3D
  command menu that is how Up/Down select the previous/next character.
- A letter in the menu selects its option and ends the menu. Enter ends on the
  highlighted option. Space ends with `' '` (no action). Escape ends with
  `#0` (no action) (272-276, 362-365, 398-415).
- The highlight (`horizontalChoice`) is shared by all horizontal menus.

### `viewchar.pas:SelectPrevNextChar` (1086-1109)

Up selects the previous member, wrapping to the last. Down selects the next,
and the head after the last. Any other extended key selects the party head.
Nothing changes while `mouseOn` and `mouseButtonSeen <> 0`.

### `eclvm.pas:GameLoop` (2102-2145), the menu's caller

1. `cmd := MapMainMenu`, `savedChar := curChar`, remember `prevEcl`.
2. While `searchFlags > 1` (a Look) or `cmd = 'E'` (Encamp), and the party is
   not defeated:
   - Encamp: `Camp.PrimeCamp`, `EclVm.EnterCamp`.
   - Look: `searchBackup := searchFlags and 1`, `searchFlags := 1`, redraw,
     run the `searchLocation` entry, `NewEclDone` if needed, then
     `searchFlags := searchBackup`. This also clears the Look bit.
   - Show `MapMainMenu` again.
3. Run `vmRun`. Then `ResolveMovement`, `DisplayMapView`, the step sound when
   the position changed, and the `searchLocation` entry.

Area, Cast, View and Search never leave the menu. A turn never leaves it
either: only a forward step, Encamp or Look gives control back to the scripts.

### `explore.pas:ResolveMovement` (470-544), the door menu

On a locked barrier (types 2 and 3) the bottom row shows
`MenuHorizontal('Locked. ', menuText, ...)` with `Bash`, ` Pick` (thief in the
party), ` Knock` (a memorized Knock, spell 31) and ` Exit`, filtered by
`doorOpen[]`. When only Exit is left, `ChangeBarrierImpassable` runs, which
does nothing (53-66). On a held barrier (type 3) Pick only clears
`doorOpen[1]`.

## Current port state

| Command | Port | Gap |
|---|---|---|
| Menu drawing | None in 3D; `HorizontalMenuSession("Move Encamp")` overland | 3D menu and the 3D `Exit` menu missing |
| Move | W/A/D/X and arrows act at once (`MonoGameExploration.cs`, `ExplorationSession.Execute`) | No Move/Exit mode in 3D. Arrows should move the highlight or pick the character outside Move mode |
| Area | M, `ExplorationSession.Execute(ToggleAutomap)` | Passes `areaLocked: false` (`ExplorationSession.cs`, ToggleAutomap case), so `zone0^.areaLock` is ignored and "Not Here" never shows. `KrynnWorldState.AreaLocked` exists |
| Cast | None | `ExplorationMenuPolicy.CanCast` exists but nothing calls it. The cast flow lives inside `CampScreenSession` |
| View | None | `CharacterViewSession` exists, with no exploration host |
| Encamp | C/E, `ExplorationSession.BeginCamp` | Works; only the menu route is missing |
| Search | S, `ExplorationSession.Execute(ToggleSearch)` | Works; only the menu route is missing |
| Look | None | `ExplorationMoveCommandService.Look` / `CompleteSearch` and `ExplorationSearchState` exist in Formats with tests, but nothing in the game calls them |
| Character cycling | None in exploration | `Party.SelectPrevious` / `SelectNext` exist (mapping row `viewchar,SelectPrevNextChar`, Partial) |
| Locked door menu | B/P/K act at once | No `Locked. Bash Pick Knock Exit` menu |
| Overland `wildOn` | Menu always shown | `OverlandMenuPolicy.CanEnterMovementMenu` exists but nothing calls it; `KrynnWorldState` has no `wildOn` accessor (zone 0 `$3EE`, `types.pas:503-504`) |
| Escape / Q | Leaves exploration (`ExitRequested`) | A developer key; in the source Escape does nothing in this menu |
| Noncombat screen | Debug rows 1-3, 20, 23-24 | `charhlp,DisplayNoncombatInterface` is Not started; `PrintPositionAndTime` and `DisplayParty` are Partial |

Reusable pieces already in place: `ExplorationMenuState` / `ExplorationMenuMode`
(Commands/Movement) and `ExplorationInputPolicy.Resolve3D` / `ResolveOverland`
in Core, `HorizontalMenuSession` in Presentation, `ExplorationSession.EndMainMenu`
(lines 464-467), and the door rules (`ExplorationDoorCommandService`,
`LockedDoorPolicy`, `DoorOptions`).

## Tasks

Order matters: tasks 1-2 are the base the others plug into. Each task needs
focused tests from the Pascal behavior above, `// PORT DEFECT:` /
`// Unimplemented:` comments for what it leaves different, and its mapping
rows updated.

1. **Map menu session.** Add a Presentation-layer session (for example
   `MapMainMenuSession`) that owns `extendedMode`, the shared highlight, and the
   four menus: 3D commands, 3D `Exit`, overland `Move Encamp`, overland
   `Exit`. Route keys as `MenuHorizontal` does: Left/Right and `4`/`6` move
   the highlight; letters and Enter choose; Space and Escape choose nothing;
   other extended keys come back as extended. Keep `extendedMode` across
   menu calls and reset it where the source does (see above). Have it return
   whether the menu ended, so the caller knows when to run the scripts. Reuse
   `ExplorationMenuState` / `ExplorationInputPolicy` instead of duplicating
   them.
2. **3D menu in MonoGame.** Draw the menu on row 24 with LightMagenta /
   LightGreen / White (`HorizontalMenuSession`, as overland does). Remove the
   W/A/D/X, M, S, C/E and B/P/K bindings and the key-help rows, or keep any
   developer shortcut behind a flag marked `// PORT DEFECT:`. Decide what
   Escape/Q should do: the source does nothing.
3. **Move mode.** Up: `MoveForward` and end the menu (then `ResolveMovement`).
   Down: turn around with no sound. Left/Right: turn with the step sound.
   Every turn redraws and prints position and time, and the menu stays up.
   Digits are reinterpreted as keypad directions (`reinterpret = True`).
4. **Area.** Pass `KrynnWorldState.AreaLocked` instead of `false`. Show
   `Not Here` (Yellow on Black, `printAndPause`) when locked. Decide what
   stands in for the `ParamStr(2) = cmpStr` developer bypass.
5. **Cast.** Run the noncombat cast flow from the map without entering camp,
   only when the current character is OKAY, with `horizontalChoice := 1`.
   Return to the map menu afterwards. The camp cast flow (`CampScreenSession`,
   `CampCastCommand`) needs a host that does not depend on camp state. Check
   `camp.pas:NoncombatCastMenu` (281+) and the spell handlers for anything
   that assumes camp.
6. **View.** Open `CharacterViewSession` for the current character from the
   map with `horizontalChoice := 1`, and return to the map menu. Derive the
   constructor flags (item use, money, trade) from the non-combat branches of
   `viewchar.pas:ViewCharMenu` (321+).
7. **Encamp and Search through the menu.** Route `E` to the existing
   `BeginCamp` and `S` to `ToggleSearch` plus the position/time line. Check
   Encamp against the `cmd = 'E'` loop at `eclvm.pas:2107-2112`: after camp
   the map menu shows again, with no `vmRun` and no movement.
8. **Look.** Call `ExplorationMoveCommandService.Look` (bit 1, ten minutes),
   print position and time, and end the menu. In the session, add the
   `searchFlags > 1` branch of `GameLoop`: save bit 0, set `searchFlags := 1`,
   redraw, run `searchLocation` (handling NEW ECL), restore the flags, then
   show the menu again without `vmRun` or `ResolveMovement`. Correct
   [completed/ecl-map.md](../completed/ecl-map.md), which describes Look as if
   it were reachable.
9. **Character cycling.** Up/Down in the command menu select the previous/next
   member through `Party.SelectPrevious` / `SelectNext`, and every other
   extended key selects the party head. Then redraw the roster and print
   position and time.
10. **Locked door menu.** Replace B/P/K with the `Locked. ` menu built from
    `doorOpen[]`, the thief check and Knock availability, including the type-3
    Pick behavior. The rules are already in Core; this is the menu and the
    routing.
11. **Overland `wildOn`.** Add a `KrynnWorldState` accessor for zone 0 `$3EE`
    and use `OverlandMenuPolicy.CanEnterMovementMenu`. When `wildOn = 0` the
    source shows no menu and returns an uninitialized `choice`
    (`explore.pas:312`, `468`): record that as a `// SOURCE DEFECT:` with the
    defined value C# needs. Before choosing that value, check which
    production scripts run with `wildOn = 0` and what `GameLoop` then does
    (`vmRun`, then `ResolveMovement` steps the party unless `moveLocked` is
    255).
12. **Noncombat screen.** Port `charhlp.pas:DisplayNoncombatInterface`
    (1521) and finish `PrintPositionAndTime` (1562) and `DisplayParty` on the
    3D screen, replacing the debug rows. Without these the menu has nowhere
    correct to sit.
13. **Mouse input** (later): row-24 option hotspots, party-row picks and map
    clicks in `MenuHorizontal` (278-361). Mark `// Unimplemented:` until done.
14. **Bookkeeping.** Run `python3 tools/pascal_source_inventory.py`, update
    the `explore,MapMainMenu`, `explore,ResolveMovement`,
    `viewchar,SelectPrevNextChar`, `menucore,MenuHorizontal`,
    `menucore,ClearBottomLine` and `charhlp,DisplayNoncombatInterface`
    mapping rows, and move finished items to a completed document.

## Related gaps elsewhere

- A script write to the VIEW_3D word (`$4BE6`, `eclmenu.pas:655-662`) does
  not switch between the overland map and the 3D view
  ([ecl-map.md](./ecl-map.md), "eclmenu.pas gaps"). The menu picks the 3D
  or overland variant from that state, so a town that switches view would
  show the wrong menu.
- `menucore,ClearBottomLine` is Not started (used by Move, line 336).

## Tests to add

All synthetic, from the source behavior above:

- Menu key routing: highlight wrap, letter and Enter selection, Escape and
  Space doing nothing, extended keys returned, `4`/`6` with one and with
  several options.
- `extendedMode` kept across a forward step, reset by `Exit`.
- Turns do not end the menu; Up does. Turn sounds on Left/Right only.
- Area with and without `areaLock`.
- Cast refused when the current character is not OKAY.
- Look: ten minutes added, `searchLocation` run with `searchFlags = 1`, bit 0
  restored and bit 1 cleared afterwards, no `vmRun`.
- Encamp returns to the menu without `vmRun`.
- Previous/next character, including the party-head fallback.
- Door menu text for each combination of `doorOpen[]`, thief and Knock, and
  type-3 Pick.
- Overland menu suppressed when `wildOn = 0`.
