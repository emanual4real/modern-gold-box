# Map menu: completed work

Related: [ECL and map pending](../pending/ecl-map.md), [port status](../pending/port-status.md),
[routine mapping](../pascal-routine-mapping.csv) (`explore,MapMainMenu`).

The map menu is how the player acts in every 3D area: towns such as Throtl,
dungeons and buildings. In the source, `Explore.MapMainMenu`
(`explore.pas:309-468`) shows the bottom-row menu
`Move Area Cast View Encamp Search Look` whenever the ECL scripts hand control
back to the main loop (`eclvm.pas:GameLoop`, `2102-2145`).

`MonoGameExploration` shows the 3D and overland map menus on row 24 through
`MapMainMenuSession` (tasks 1-2). Move/Exit, Area (with `areaLock`, task 4),
Search, Encamp, Cast (task 5), View (task 6) and Look (task 8) work through
the menu, and so does character cycling (task 9). A step into a locked or
held barrier shows the `Locked. ` menu (task 10). The overland menu is shown
only while `wildOn` is set (task 11). The 3D screen around the menu is the
source's noncombat interface: view frame, 3D view or automap in the inset,
party roster and position line (task 12).

Status of `explore,MapMainMenu`: **Implemented** (tasks 1-12 and 15 are
done). Task 14, the bookkeeping, closed the slice on 2026-12-19 and moved this
document to `docs/krynn/cok/completed/`. Mouse input (task 13) belongs to
`menucore,MenuHorizontal` and stays open: see "Deferred" in
[pending/ecl-map.md](../pending/ecl-map.md). Nothing here has been run
against the real game data.

## Shared menu (2026-12-27)

The menu itself is `Krynn.Presentation.ExplorationMenus`, shared with DKK; `MapMainMenuSession` is CoK's adapter. It takes
mouse clicks on the words, the 3D view and the overland map. User decisions MM-1 to MM-4 (Escape, other extended keys, the
remembered highlight) are in [menucore.md](../../dkk/compare/menucore.md) and override the source behavior described below.
The shared menu draws into a canvas that MonoGame shows over row 24. Not yet checked by eye.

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
| Menu drawing | `MapMainMenuSession.CurrentMenu` on row 24, LightGreen / White, 3D and overland (`MonoGameExploration.DrawHorizontalMenu`) | No query, so LightMagenta is unused, as in the source |
| Move | Move, then the Exit menu: arrows and keypad digits through `ExplorationSession.Execute` / `ExecuteOverland`. Turns play the step sound (Left/Right only), print position and time and keep the menu up; Up writes `leaveMap`, prints, and steps. `BeginMapMenu` clears `moveLocked` | A forward step does not check `extendedMode` inside `ExplorationSession`; the menu enforces it |
| Area | `A` in the menu, `ExplorationSession.Execute(ToggleAutomap)`: reads `zone0^.areaLock` ($1F6) and shows `Not Here` (Yellow on Black, one `PauseOnly`) when locked | `ParamStr(2) = cmpStr` is replaced by `ExplorationSession.DeveloperUnlocked` (`--developer`), marked `// PORT DEFECT:` |
| Cast | `C` reaches the menu, which checks `ExplorationMenuPolicy.CanCast` and resets the highlight; `KrynnGame` runs camp's cast flow over the map (`MonoGameCamp.StartMapCommand`, `CampScreenSession` with `CampMapCommand.Cast`) without entering camp, then `ExplorationSession.ReturnToMapMenu` | None |
| View | `V` resets the highlight; `KrynnGame` runs camp's character view over the map (`CampScreenSession` with `CampMapCommand.View`) without entering camp, then `ExplorationSession.ReturnToMapMenu` | None |
| Encamp | `E` in the menu, `ExplorationSession.BeginCamp`; after camp `ExplorationSession.ReturnFromCamp` (camp.pas:1191-1197) and the map menu again, with no `vmRun` or movement | A defeat in the pre-camp combat skips the camp menu (`// PORT DEFECT:`; the source shows it, `// SOURCE DEFECT:`). After an interrupted camp the map keeps its highlight (`// PORT DEFECT:`) |
| Search | `S` in the menu, `ExplorationSession.Execute(ToggleSearch)`: the flag, then the position line with or without ` search`; the highlight stays on Search | None |
| Look | `L` ends the menu; `ExplorationSession.Look` sets the Look bit, prints the position line, adds ten minutes, then runs `searchLocation` with `searchFlags = 1` and restores bit 0; the map menu shows again | None |
| Character cycling | Extended keys in the command menu return `SelectCharacter`; MonoGame calls `ExplorationSession.SelectCharacter` (previous or next through `Party`), the roster redraws from `Party.Current` and the position line is printed; the menu stays up | The `mouseOn` / `mouseButtonSeen` guard (`viewchar.pas:1090`) is `// Unimplemented:` (task 13) |
| Locked door menu | `LockedDoorMenuSession` (`ExplorationSession.LockedDoorMenu`) on row 24 after `Locked. `, answered through `ExplorationSession.HandleLockedDoorKey`; `doorOpen[]` kept in the session | User override: Down / F8 no longer run Pick / Bash (`// PORT DEFECT:`); they close the menu. Shared horizontal menu with clicks (2026-12-27); Space does nothing (MC-1) |
| Overland `wildOn` | `ExplorationSession.BeginMapMenu` reads zone 0 `$3EE` and `MapMainMenuSession.Begin` checks `OverlandMenuPolicy.CanEnterMovementMenu`; with `wildOn = 0` no menu, and the host steps at once (`KrynnWorldState.WildernessOn` reads the same word) | The uninitialized `choice` is defined as NONE (`// SOURCE DEFECT:`) |
| Escape / Q | Escape leaves the `Exit` menu (MM-1, MM-2) and does nothing on the command menu; the player quits through camp. Escape/Q leave the demo, and Q leaves exploration in developer builds (`DeveloperShortcuts`); both are marked `// PORT DEFECT:` | None |
| Noncombat screen | `NoncombatInterface.Describe` (VIEW_3D): view frame, `DisplayMapView` in the inset at 3,3 unless `areaView`, roster at `DisplayParty`'s column, position line; `ExplorationSession.DisplayNoncombatInterface` at the source's map call sites | `specialView` is not tracked (`// Unimplemented:`); the camp, shop, loot and main-menu hosts do not draw from `Describe` yet |

`HorizontalMenuSession` and `MenuHorizontalInput`, named below, were deleted on 2026-12-27; the shared
`HorizontalMenu` replaces them.

Reusable pieces already in place: `ExplorationMenuState` / `ExplorationMenuMode`
(Commands/Movement) and `ExplorationInputPolicy.Resolve3D` / `ResolveOverland`
in Core, `HorizontalMenuSession`, `MenuHorizontalInput` and `MapMainMenuSession`
(`ExplorationSession.MapMenu`, task 1) in Presentation, `ExplorationSession.EndMainMenu`
(lines 464-467), and the door rules (`ExplorationDoorCommandService`,
`LockedDoorPolicy`, `DoorOptions`).

## Tasks

Order matters: tasks 1-2 are the base the others plug into. Each task needs
focused tests from the Pascal behavior above, `// PORT DEFECT:` /
`// Unimplemented:` comments for what it leaves different, and its mapping
rows updated.

- [x] **1. Map menu session.** Add a Presentation-layer session (for example
      `MapMainMenuSession`) that owns `extendedMode`, the shared highlight, and the
      four menus: 3D commands, 3D `Exit`, overland `Move Encamp`, overland
      `Exit`. Route keys as `MenuHorizontal` does: Left/Right and `4`/`6` move
      the highlight; letters and Enter choose; Space and Escape choose nothing;
      other extended keys come back as extended. Keep `extendedMode` across
      menu calls and reset it where the source does (see above). Have it return
      whether the menu ended, so the caller knows when to run the scripts. Reuse
      `ExplorationMenuState` / `ExplorationInputPolicy` instead of duplicating
      them.
      Done: `MapMainMenuSession` (Presentation/Exploration), exposed as
      `ExplorationSession.MapMenu`. `MenuHorizontalInput.Route`
      (Presentation/MainMenu) ports the `MenuHorizontal` key dispatch for any
      `HorizontalMenuSession`. `SharedHorizontalChoice` now backs
      `ExplorationSession`'s `horizontalChoice`, and the session's
      `ExplorationMenuState` is shared with `ExplorationMoveCommandService`.
      Each key returns a `MapMainMenuResult`: the command the host performs,
      whether the menu ended, and `MapMainMenu`'s return value for the
      `GameLoop` `UpCase(cmd) = 'E'` test. `ResetMovementMode` stands for
      `eclvm.pas:2101` and `gameinit.pas:202`, `308`. The EclCombat, EclWho
      and EclProgram save/restore pairs (and `combatst.pas:867` inside
      EclCombat's) leave the mode unchanged afterwards, so the session does
      not model them; inside them the cleared mode only gates the unported
      mouse branches. Tests: `MapMainMenuSessionTests`,
      `MenuHorizontalInputTests`. Left for later tasks:
      - Nothing drives the session yet (task 2). Until then
        `ExplorationSession` still starts in movement mode, marked
        `// PORT DEFECT:`, because MonoGame binds movement keys directly.
      - The host still has to do `moveLocked := 0` (line 324) before each
        `Begin` and every command's effect (tasks 3-9).
      - `wildOn` is not checked, marked `// Unimplemented:` (task 11).
      - Mouse, joystick, animation and the auto-answer timer in
        `MenuHorizontal` are marked `// Unimplemented:` (task 13).
      - Source defects recorded: `'\'` with reinterpret returns scan code 55
        rather than Home (`menucore.pas:418`). In the overland Exit menu an
        extended key with scan code 69 or 101 (Ctrl-F8) is returned as
        `cmd`, which `GameLoop` (`eclvm.pas:2107`) takes for Encamp.
- [x] **2. 3D menu in MonoGame.** Draw the menu on row 24 with LightMagenta /
      LightGreen / White (`HorizontalMenuSession`, as overland does). Remove the
      W/A/D/X, M, S, C/E and B/P/K bindings and the key-help rows, or keep any
      developer shortcut behind a flag marked `// PORT DEFECT:`. Decide what
      Escape/Q should do: the source does nothing.
      Done: `MonoGameExploration` begins `session.MapMenu` whenever no
      script is waiting, feeds it each new key (letters, digits including
      the number pad, Space, Enter, Escape, `\`, arrows, Home/End/PgUp/PgDn,
      Insert, Delete, F1-F10 as their scan codes), and carries out the
      result (`Perform`). The 3D and overland screens draw
      `MapMenu.CurrentMenu` on row 24; the old overland `HorizontalMenuSession`
      fields, the W/A/D/X, M, S, C/E bindings, `SetInputBinding` and the
      key-help rows are gone. `Start` calls `MapMenu.ResetMovementMode`
      (`eclvm.pas:2101`). `ExplorationSession.Execute` no longer resets the
      highlight for Area and Search. Escape/Q:
      Escape does nothing; Escape/Q still leave the demo, and Q leaves
      exploration when `KrynnGame` is developer-unlocked; both are marked
      `// PORT DEFECT:`. B/P/K stay as a `// PORT DEFECT:` stand-in for the
      door menu until task 10, only in the 3D command menu. Cast, View, Look
      and character selection are `// Unimplemented:` in `Perform`. An
      overland Exit-menu key that is not a direction steps in the current
      facing, as `GameLoop` does. Tests:
      `ExplorationSessionTests.MapMenuSharesExtendedModeWithMovement`,
      `AreaAndSearchKeepTheMapMenuHighlight`. Not run against the real game
      data in this slice.
- [x] **3. Move mode.** Up: `MoveForward` and end the menu (then `ResolveMovement`).
      Down: turn around with no sound. Left/Right: turn with the step sound.
      Every turn redraws and prints position and time, and the menu stays up.
      Digits are reinterpreted as keypad directions (`reinterpret = True`).
      Done: `ExplorationSession.BeginMapMenu` (used by MonoGame) clears
      `moveLocked` (line 324) and starts the menu. Turns go through
      `ExplorationSession.Turn`: facing and wall ahead, the step sound
      (`soundIds[6]`) for Left and Right only, and `PrintPositionAndTime`
      (`ExplorationSession.PrintPositionAndTime`, which reads `areaLock`,
      `view3dFlag` and `facingOffset` from world memory and prints nothing
      overland). Up runs `explore.pas:MoveForward` as
      `ExplorationMapState.CheckLeaveMap`, writes `zone1^.leaveMap` ($5AA),
      prints, ends the menu and steps through `ResolveMovement`, which
      prints again unless `moveLocked` was 255 (line 535). The MonoGame 3D
      screen draws the position line at 17,15. Digit reinterpretation was
      already in the session (task 1). Tests: `ExplorationSessionTests`
      (`TurnsPlayTheStepSoundOnlyForLeftAndRight`,
      `TurnsPrintPositionAndTimeAndKeepTheMenuUp`,
      `TurnsOutsideMovementModeDoNothing`,
      `ForwardStepEndsTheMenuAndPrintsTheNewPosition`,
      `ForwardStepOffTheMapSetsLeaveMapAndWraps`,
      `BeginMapMenuClearsMoveLocked`), `GeoMapCodecTests.CheckLeaveMap*`.
      What is left of the step after the menu ends is task 15.

- [x] **4. Area.** Pass `KrynnWorldState.AreaLocked` instead of `false`. Show
      `Not Here` (Yellow on Black, `printAndPause`) when locked. Decide what
      stands in for the `ParamStr(2) = cmpStr` developer bypass.
      Done: `ExplorationSession.ToggleAutomap` reads `areaLock` from zone 0
      `$1F6` in world memory (the same word `KrynnWorldState.AreaLocked`
      and `PrintPositionAndTime` read) and calls
      `ExplorationMoveCommandService.ToggleAutomap`. When refused it queues
      `CreatureMessage.PrintAndPause("Not Here", 14, 0)`, a new `Prompt`
      time message (`textrend.pas:506-512`): `MonoGameExploration` clears
      row 24, draws it in its colours over the menu, holds for `PauseOnly`
      (no key, input blocked as in the source) and clears it; the automap
      and the menu highlight stay as they were. Bypass: the existing
      `--developer` switch (`KrynnGame`'s `developerUnlocked`, already the
      port's stand-in for `cmpStr`) sets `ExplorationSession.DeveloperUnlocked`,
      marked `// PORT DEFECT:` in `ToggleAutomap`. Tests:
      `ExplorationSessionTests.AreaTogglesTheAutomapWhenTheAreaIsNotLocked`,
      `AreaInALockedAreaPrintsNotHereAndKeepsTheView`,
      `AreaInALockedAreaTogglesWithTheDeveloperPassword`. Mapping rows
      `explore,MapMainMenu` and `textrend,PrintAndPause` (now Partial: only
      this caller) updated. Not run against the real game data.
- [x] **5. Cast.** Run the noncombat cast flow from the map without entering camp,
      only when the current character is OKAY, with `horizontalChoice := 1`.
      Return to the map menu afterwards. The camp cast flow (`CampScreenSession`,
      `CampCastCommand`) needs a host that does not depend on camp state. Check
      `camp.pas:NoncombatCastMenu` (281+) and the spell handlers for anything
      that assumes camp.
      Done: `CampScreenSession` takes `mapCast: true` (since task 6,
      `mapCommand: CampMapCommand.Cast`; the members below are now
      `MapCommandEnded`, `MapCommandEndMessage`, `MapCommandRedraw`,
      `MonoGameCamp.StartMapCommand`, `CampScreenRequest` and
      `ReturnToMapMenu`). It skips
      `CampSession.Enter` (no PrimeCamp, no rest-time or spell-activity
      reset; `ExitRequested` stays false), clears `lastTarget` and opens
      straight on `SpellMenu(0, 1)` (camp.pas:291-295). Every way out of
      the cast flow (Exit, Escape, a refusal, nothing left) sets
      `MapCastEnded`; target Exit still goes back to the list. A
      `CanDoSpellActivity(1)` refusal and `'has no spells memorized'`
      (first pass, or after the last spell is cast, camp.pas:300-305)
      become `MapCastEndMessage`; `MapCastRedraw` is `needsRedraw`.
      The menu already gates OKAY and sets the highlight (task 1).
      `MonoGameExploration` raises `CastRequested`; `KrynnGame` starts
      `MonoGameCamp.StartMapCast` with the map's view (`DrawCastBackdrop`)
      and position line in place of camp picture 59, lets the spell
      messages pause as in camp, then calls `CompleteCast`, which runs
      `ExplorationSession.CompleteMapCast`: the end message as a
      `PrintCreatureMessage(curChar, ..., 10, True)` time message and,
      with `needsRedraw`, the position line (DisplayNoncombatInterface,
      line 308). The map menu stays up.
      Spell handlers: `magic.pas`, `viewchar.pas` and the effect code only
      branch on `IN_COMBAT`, so camp and map run the same rules. The only
      `CAMPING` tests are display ones: DisplayNoncombatInterface's
      backdrop (charhlp.pas:1538-1550, handled by the map backdrop) and
      `SelectChar`'s menu animation (line 1702, menu animation is not
      ported anywhere). Found on the way: the camp menu's own Cast shows
      these two messages as a status line, now marked `// PORT DEFECT:`
      in `CampScreenSession.BeginCast`.
      Tests: `CampScreenSessionTests.MapCast*` (opening without camp,
      last spell, target Exit, Exit/Escape, nothing memorized,
      anti-magic), `ExplorationSessionTests.CompleteMapCast*`; the OKAY
      check is `MapMainMenuSessionTests.CastIsRefusedWhenTheCurrentCharacterIsNotOkay`.
      Not run against the real game data.
      (2026-12-27: `MapCommandEndMessage` is gone; the shared `CastScreen` prints the refusal or
      'has no spells memorized' over the map itself.)
- [x] **6. View.** Open `CharacterViewSession` for the current character from the
      map with `horizontalChoice := 1`, and return to the map menu. Derive the
      constructor flags (item use, money, trade) from the non-combat branches of
      `viewchar.pas:ViewCharMenu` (321+).
      Done: task 5's map host now takes a `CampMapCommand` (`Cast` or
      `View`). `CampScreenSession` with `mapCommand: CampMapCommand.View`
      skips `CampSession.Enter` and opens `BeginView` (shared with the
      camp menu's View) on the current character. Flags: VIEW_3D takes
      the same branches as CAMPING, so they are camp's:
      `itemUseAllowed: true` (UseItemMenu, viewchar.pas:485-489, still
      refused when out of play or in an anti-magic area), `inCombat:
      false` (Trade with money, line 356), no shop (no Sell/Id, lines
      497-501), and dropped money is lost (money.pas:387-393 keeps it only
      in LOOT and SHOP_TEMPLE). Item Use casts through camp's cast flow,
      whose target picker draws over the map, and comes back to the item
      menu (lines 523-526). Leaving the view (Exit or Escape) ends the
      command with `MapCommandRedraw` set, as DisplayNoncombatInterface
      always runs (line 383); `ExplorationSession.ReturnToMapMenu` then
      prints the position line and the map menu stays up. The menu
      already sets the highlight (task 1). `MonoGameExploration` raises
      `CampScreenRequest = View`; the sheet itself draws full screen as in
      camp. Tests: `CampScreenSessionTests.MapViewOpensTheCurrentCharacterWithoutEnteringCamp`,
      `MapViewExitOrEscapeReturnsToTheMapWithARedraw`,
      `MapViewItemUseCastsAndReturnsToTheItemMenu`,
      `ExplorationSessionTests.ReturnToMapMenuAfterViewPrintsThePositionLine`.
      Not run against the real game data.
- [x] **7. Encamp and Search through the menu.** Route `E` to the existing
      `BeginCamp` and `S` to `ToggleSearch` plus the position/time line. Check
      Encamp against the `cmd = 'E'` loop at `eclvm.pas:2107-2112`: after camp
      the map menu shows again, with no `vmRun` and no movement.
      Done: both keys were already routed (task 2). Search: `Execute(ToggleSearch)`
      now prints the position line after flipping the flag (lines 358-361),
      so the ` search` suffix follows it. Encamp, checked against
      `GameLoop` lines 2107-2125: the menu ends with `'E'`, `BeginCamp` sets
      the highlight to 1 and runs `preCampCheck` (`EnterCamp`, line 1775),
      the camp runs, and the host begins the map menu again; the port runs
      no `vmRun`, `ResolveMovement` or `searchLocation` there. What was
      missing was the end of `camp.pas:CampMainMenu` (lines 1191-1197): new
      `ExplorationSession.ReturnFromCamp`, called by `KrynnGame` whenever
      the camp returns (before `campInterrupted`, as in `EnterCamp`), prints
      the map's position line, clears the message window, and passes on
      the camp menu's highlight (`MonoGameCamp.CommandHighlight`), since
      `horizontalChoice` is shared: after Exit the map menu starts on its
      7th option, Look. Differences recorded:
      - `// SOURCE DEFECT:` `EnterCamp` (lines 1769-1785) has no
        `partyDefeated` test, so a party killed in a pre-camp combat is
        still shown the camp menu. `// PORT DEFECT:` the port skips the
        camp then (comments on `ExplorationSession.BeginCamp`).
      - `// PORT DEFECT:` after an interrupted camp (rest, fix) the port
        does not know which camp sub-menu's highlight was left, so the map
        keeps its own (`KrynnGame`; `RunCampInterrupted` already resets it).
      Tests: `ExplorationSessionTests.EncampThroughTheMenuReturnsToTheMenuWithoutVmRunOrMovement`,
      `ReturnFromCampPrintsThePositionLineAndClearsTheMessageWindow`,
      `SearchPrintsThePositionLineWithTheNewSearchState`,
      `CampScreenSessionTests.LeavingCampLeavesTheMenuHighlightForTheMap`.
      Not run against the real game data.
- [x] **8. Look.** Call `ExplorationMoveCommandService.Look` (bit 1, ten minutes),
      print position and time, and end the menu. In the session, add the
      `searchFlags > 1` branch of `GameLoop`: save bit 0, set `searchFlags := 1`,
      redraw, run `searchLocation` (handling NEW ECL), restore the flags, then
      show the menu again without `vmRun` or `ResolveMovement`. Correct
      [completed/ecl-map.md](ecl-map.md), which describes Look as if
      it were reachable.
      Done: `MonoGameExploration` calls the new `ExplorationSession.Look`.
      Menu part (lines 362-368): `searchFlags or 2` in world memory, the
      position line (printed before the time passes, suffix from bit 0
      only, charhlp.pas:1595), then the new
      `ExplorationMoveCommandService.BeginLook` (Look bit, `AdvanceTime(1, 2)`
      through the game time, so effects age), and `EndMainMenu` (lines
      464-467). GameLoop part (lines 2113-2120): bit 0 is kept in
      `lookSearchBackup`, `searchFlags := 1`, the view is redrawn
      (`MonsterDisplay.ViewRedrawn`), and `searchLocation` runs with
      `RunNewScriptTransitions` for NEW ECL (NewEclDone). `FinishLook` then
      writes bit 0 back, clears the Look bit and resyncs `Searching`. When
      the script pauses (input, combat, shop) the flags stay 1 until it has
      ended; `BeginMapMenu` restores them before the menu shows, which is
      where line 2120 falls. No `vmRun`, `ResolveMovement` or step sound
      runs, and the highlight is left alone (Look does not set it).
      `ExplorationMoveCommandService.Look(script)` now calls `BeginLook`.
      [completed/ecl-map.md](ecl-map.md) now says how Look is
      reached. Not modelled, as for every main-menu command: `prevEcl`
      (GameLoop, lines 2105-2106). Tests:
      `ExplorationSessionTests.LookRunsSearchLocationAsASearchAndRestoresTheSearchBit`
      (searching off and on), `LookRestoresTheFlagsOnlyAfterAPausedSearchScriptEnds`.
      Not run against the real game data.
- [x] **9. Character cycling.** Up/Down in the command menu select the previous/next
      member through `Party.SelectPrevious` / `SelectNext`, and every other
      extended key selects the party head. Then redraw the roster and print
      position and time.
      Done: `MonoGameExploration.Perform` passes the session's
      `MapMainMenuCharacterStep` to the new `ExplorationSession.SelectCharacter`
      (explore.pas, lines 370-374): Previous is `Party.SelectPrevious` (the
      last member from the head, viewchar.pas:1094-1100), Next is
      `Party.SelectNext` (the head after the last, 1101-1103), Head is
      `Party.TrySelectIndex(0)` (1104-1105). Status is not checked, as in
      the source. `DisplayParty(curChar)` (line 372) is the roster the
      host draws from `Party.Current` every frame; `PrintPositionAndTime`
      (line 373) prints the position line. The menu stays up. The
      `mouseOn` / `mouseButtonSeen` guard (viewchar.pas:1090) is marked
      `// Unimplemented:` (task 13). Tests:
      `ExplorationSessionTests.ExtendedKeysInTheCommandMenuSelectThePreviousNextOrHead`
      (Up/Down from each position, Home and End). Not run against the
      real game data.
- [x] **10. Locked door menu.** Replace B/P/K with the `Locked. ` menu built from
      `doorOpen[]`, the thief check and Knock availability, including the type-3
      Pick behavior. The rules are already in Core; this is the menu and the
      routing.
      Done: a 3D step whose barrier ahead is type 2 or 3 now stops in
      `ExplorationSession.Move` with `LockedDoorMenu` up
      (`LockedDoorMenuSession`, Presentation/Exploration). Its text is
      `LockedDoorPolicy.MenuText` (lines 482-490, 503-511): `Bash`, ` Pick`,
      ` Knock`, ` Exit`; with only ` Exit` no menu shows and the step ends
      (`ChangeBarrierImpassable` does nothing, lines 491-492). MonoGame
      draws `Locked. ` in LightMagenta at column 0 and the options after
      it, and feeds keys to `ExplorationSession.HandleLockedDoorKey` instead
      of starting the map menu. Keys go through `MenuHorizontalInput.Route`
      with `reinterpret = False`, starting on the shared `horizontalChoice`.
      B, P and K run `BashDoor`, `PickLock` and `PartyCastsKnock` through
      `ExplorationLoopCoordinator.Resolve`. When the barrier opens, the party
      steps (`MovePartyForward3D`). The position line is printed after the
      answer (line 535). E, Escape and Space do nothing but print.
      `doorOpen[]` is now a session field: all set at session start
      (`gameinit.pas:140`, `251`) and after each 3D step (line 275).
      `PickLock` clears Pick (line 173), and so does Pick at a held barrier
      without rolling (line 518). A member below 18/91 at a held barrier
      clears Bash (lines 119, 127; new `BashDoorResult.ClearsBashChoice`).
      The coordinator no longer drops an action the options did not allow:
      `// SOURCE DEFECT:` the source tests the choice without `extendedKey`,
      so Down (scan 80, `'P'`) and F8 (66, `'B'`) run Pick and Bash even
      when they are not on the menu (Left, 75 `'K'`, only moves the
      highlight).
      Since changed by user override: extended keys run no door action. The B/P/K stand-in, its `// PORT DEFECT:` and the
      `ExplorationAction.Bash`/`Pick`/`Knock` members are gone. Tests:
      `LockedDoorMenuSessionTests`,
      `LockedDoorPolicyTests.MenuTextListsTheOpenChoicesThenExit`,
      `BashDoorCommandTests.WeakMemberAtAHeldBarrierClosesTheBashChoice`,
      `ExplorationLoopCoordinatorTests.ChosenDoorActionRunsEvenWhenTheMenuDidNotOfferIt`,
      `ExplorationSessionTests` (`StepIntoALockedDoorShowsTheLockedMenuAndWaits`,
      `FailedPickClosesPickAtThisDoor`, `AStepReopensEveryChoice`,
      `SuccessfulPickStepsThroughAndPrints`, `PickAtAHeldBarrierOnlyClosesPick`,
      `EscapeLeavesTheDoorAndItsChoicesAsTheyWere`,
      `KnockSpendsTheSpellAndStepsThrough`). Not run against the real game
      data.
- [x] **11. Overland `wildOn`.** Add a `KrynnWorldState` accessor for zone 0 `$3EE`
      and use `OverlandMenuPolicy.CanEnterMovementMenu`. When `wildOn = 0` the
      source shows no menu and returns an uninitialized `choice`
      (`explore.pas:312`, `468`): record that as a `// SOURCE DEFECT:` with the
      defined value C# needs. Before choosing that value, check which
      production scripts run with `wildOn = 0` and what `GameLoop` then does
      (`vmRun`, then `ResolveMovement` steps the party unless `moveLocked` is
      255).
      Done: `KrynnWorldState.WildernessOn` reads zone 0 `$3EE` (GBVM
      `$4CF7`). `ExplorationSession.BeginMapMenu` reads the same word from
      world memory, still clears `moveLocked` (line 324), and passes it to
      `MapMainMenuSession.Begin(overland, wildernessOn)`, which now calls
      `OverlandMenuPolicy.CanEnterMovementMenu`. In the overland interface
      with `wildOn = 0` no menu is shown and `Begin` returns an ended
      `OverlandStep` with no facing and choice NONE. `MonoGameExploration`
      performs it as it does a non-direction key in the overland Exit menu:
      `ExecuteOverland` in the current facing (vmRun, the step unless
      `moveLocked` is 255, searchLocation). The 3D menu ignores `wildOn`, as
      in the source.
      `// SOURCE DEFECT:` (in `MapMainMenuSession.Begin`) the source returns
      `choice` uninitialized (lines 312, 468). The port returns NONE (`#0`),
      which is not `'E'`, so `GameLoop` goes on to vmRun and the step;
      garbage equal to `'E'`/`'e'` would have entered camp.
      Production scripts, checked by scanning `ECL1.DAX`-`ECL3.DAX` from
      the original game for the operand `$4CF7` (raw bytes and decoded
      instructions):
      - Only ECL1 #16, the overland map, writes `wildOn`. Its initial entry
        sets `VIEW_3D` 0 and `wildOn` 1 (`$801A`, `$8020`). It clears
        `wildOn` four times (`$80BA`, `$814B`, `$8365`, `$87B0`), each time
        with `VIEW_3D` 1 and just before `CLEAR BOX` / `NEWECL` into a 3D
        area.
      - Only ECL1 #16, #17 and #18 write `VIEW_3D` (`$4BE6`), which sets
        `interfaceState` (`eclmenu.pas:655-662`). #17 (the first outpost)
        and #18 switch to the overland interface while `wildOn` is 0, but
        neither hands control back to `GameLoop`: #17's vmRun and
        searchLocation both jump into its `WHERE DO YOU WISH TO GO?` loop,
        which leaves only by `NEWECL 16`, and #18 always ends in `NEWECL`.
        `NEWECL 16` runs #16's initial entry, which sets `wildOn` again.
      - A new game starts in 3D (`gameinit.pas:120` sets `VIEW_3D` 1), and
        ECL1 #36 goes straight to `NEWECL 16`.
      So the original never shows the overland map menu with `wildOn = 0`,
      and the defined value is never used with production data. If it
      were, the party would step once per loop, twelve hours each, as the
      source would. Tests:
      `KrynnWorldStateTests.ReadsWildOnFromItsSourceWord`,
      `MapMainMenuSessionTests.OverlandWithWildOnZeroShowsNoMenuAndStepsAtOnce`,
      `MenuIsShownInThreeDOrWithWildOnSet`,
      `ExplorationSessionTests.OverlandMapMenuNeedsWildOn`. Not run against
      the real game data beyond the script scan.
- [x] **12. Noncombat screen.** Port `charhlp.pas:DisplayNoncombatInterface`
      (1521) and finish `PrintPositionAndTime` (1562) and `DisplayParty` on the
      3D screen, replacing the debug rows. Without these the menu has nowhere
      correct to sit.
      Done: `NoncombatInterface` (Presentation/Status) ports the dispatch
      of lines 1521-1560 for every interface state as data
      (`NoncombatInterfaceLayout`: frame, inset contents, DisplayParty,
      PrintPositionAndTime, enteringLoop), and `PartyPanelColumn` ports
      DisplayParty's guards (lines 530-535). `ExplorationSession` exposes
      `NoncombatLayout`, `AreaView` (zone 0 `$270`) and `PartyPanelColumn`.
      The 3D screen in `MonoGameExploration` now draws from the layout: the
      view frame, the 3D view (backdrop, wall slices, monster sprite) or the
      automap in the inset unless `areaView` is set, the roster at column 17
      with `curChar` highlighted, and the position line as last printed.
      The debug rows (title, party list, POS/FACE/TIME, WALL SETS, status),
      the side mini-map and the AHEAD/automap hints are gone.
      The 3D view was drawn from cell 2,5; it now starts at cell 3,3 like
      the source (view3d.pas draws into the view buffer from 2,2 and
      blit.pas:FlushView, lines 814-822, copies it one cell right and
      down), and the sprite moved with it, so the old `// PORT DEFECT:` is
      gone. The automap is now
      view3d.pas:DrawAutoMap (lines 87-122): `AutomapWindow` builds the
      11x11 symbol window (origin clamp, wall mask, arrow), drawn with
      8x8 file 202 (set 4, gameinit.pas:211); without that file (the
      synthetic map) the symbols are text, marked `// PORT DEFECT:`. The
      synthetic map's text walls, also used without wall sets, now fit
      in the inset (demonstration scaffolding).
      `ExplorationSession.DisplayNoncombatInterface` prints the position
      line and clears `enteringLoop` where the source calls it on the map:
      GameLoop lines 2093-2096 (a loaded 3D game whose `prevEcl` is set,
      run at the first `BeginMapMenu` after the initial entry, and not
      after CLEAR BOX cleared `enteringLoop`, line 1626), EclCombat lines
      996-1004 (after combat, post-combat, shop and temple), EnterCamp
      line 1778 (before `campInterrupted`), and the map's Cast and View
      (`ReturnToMapMenu`). The roster's name colours now follow
      `DisplayCreatureName` (lines 1008-1015: light cyan, light red out of
      play); the port's light magenta for members who can train had no
      source and is removed on every screen that uses the shared roster.
      Differences recorded:
      - `// Unimplemented:` `specialView` (eclvm.pas:358) is not tracked,
        so a big picture left in a 3D area does not hide the roster
        (`ExplorationSession.PartyPanelColumn`).
      - `// PORT DEFECT:` EclLoadFiles (eclvm.pas:536-543) also clears
        `enteringLoop`; the port does not, so such a loaded game prints the
        position line once more.
      - `// PORT DEFECT:` an AC of -100 or below ends in column 35 in the
        source (charhlp.pas:552-557); the port ends every AC in column 34.
      - The debug marker of PrintPositionAndTime (lines 1591-1592) stays
        `// Unimplemented:`: the port has no 'Woof' debug mode.
      Tests: `NoncombatInterfaceTests`, `AutomapWindowTests`,
      `ExplorationNoncombatInterfaceTests` (loaded 3D game, new game and
      non-loaded start, combat, interrupted camp, `areaView` in 3D and
      overland). Mapping rows `charhlp,DisplayNoncombatInterface` (now
      Partial), `charhlp,PrintPositionAndTime`, `charhlp,DisplayParty`,
      `view3d,DrawAutoMap` (now Implemented), `mapview,DisplayMapView`,
      `view3d,DrawBackdrop`, `view3d,DrawWallSlice` and
      `portrait,Show3DSprite` updated. The MonoGame drawing has not been
      run against the real game data.
- [ ] **13. Mouse input** (words, 3D view and overland clicks built 2026-12-27; party-row picks remain): row-24 option hotspots, party-row picks and map
      clicks in `MenuHorizontal` (278-361). Mark `// Unimplemented:` until done.
- [x] **14. Bookkeeping.** Run `python3 tools/pascal_source_inventory.py`, update
      the `explore,MapMainMenu`, `explore,ResolveMovement`,
      `viewchar,SelectPrevNextChar`, `menucore,MenuHorizontal`,
      `menucore,ClearBottomLine` and `charhlp,DisplayNoncombatInterface`
      mapping rows, and move finished items to a completed document.
- [x] **15. 3D step through `GameLoop`.** After a forward step ends the menu,
      `eclvm.pas:GameLoop` (lines 2122-2142) runs `vmRun`, then (with no NEW
      ECL) saves `prevX`/`prevY`, runs `ResolveMovement`, redraws, plays the
      step sound again when the position changed, and runs `searchLocation`
      on every step. The port's 3D step (`ExplorationSession.Move`) runs no
      `vmRun`, runs `searchLocation` only on a cell with an event
      (`ExplorationLoopCoordinator.Resolve`), and plays the step sound once
      (`MovePartyForward3D`, line 266, plays it too). `leaveMap` is written,
      but no `vmRun` reads it before the wrap. A script pause in `vmRun` must
      carry on into `ResolveMovement` and `searchLocation` once answered;
      the overland step (`ExecuteOverland`) drops the step after such a
      pause today. Both are marked `// PORT DEFECT:` in
      `ExplorationSession`.
      Done: a forward step (`Execute(MoveForward)`) and an overland step
      (`ExecuteOverland`) now end the menu and run
      `ExplorationSession.RunGameLoopStep`, lines 2126-2142 in order:
      - `vmRun` (line 2127), unless the party is defeated, so it reads
        the `leaveMap` the menu wrote before the party wraps. With a NEW
        ECL in it, `NewEclDone` runs and the rest is skipped (lines
        2128-2129; `stepNewEcl`, set in `BeginNewScriptTransition`).
      - `zone0^.prevX`/`prevY` (`$1E0`/`$1E2`) take the map position
        (lines 2130-2131), which the port did not write before.
      - `ResolveMovement` (line 2132), for the interface whose menu ended
        with the step. 3D: `Move`, which no longer ends the menu or runs
        scripts. The coordinator is built without its event script, so it
        only decides, opens and steps. Overland: the facing is set in the
        menu before `vmRun` (explore.pas:446-455). After `vmRun`,
        `MovePartyWilderness` (new `ExplorationMoveCommandService.MoveWilderness`)
        steps unless `moveLocked` is 255, which stays set (lines 527-530).
        It stores the cell left in `prevX`/`prevY` (lines 294-295). The
        portrait slots are freed as it ends (lines 539-543).
      - The view is redrawn (the sprite is cleared). The step sound plays
        when `mapState` differs from `prevX`/`prevY`, so a 3D step plays
        it twice, the first time from `MovePartyForward3D`. Then
        `searchLocation` runs after every step, event or not, with
        `NewEclDone` (lines 2135-2142).
      A `vmRun` pause leaves the rest pending: `GameLoopStepPending`
      turns true once the script has ended, and the host runs
      `ContinueGameLoopStep` before it shows the map menu again. A
      `Locked. ` menu's answer goes on to lines 2135-2142 itself.
      Differences recorded:
      - `// SOURCE DEFECT:` on the overland `MovePartyWilderness`
        overwrites `prevX`/`prevY` with the overland cell it left. Line
        2136 then compares the 3D `mapState` with that cell. So the sound
        plays when they differ, moved or not, and never with `moveLocked`
        255. The port compares the same values.
      - `// PORT DEFECT:` the portrait slots are also freed as every map
        command starts, where the source keeps them.
      - `// Unimplemented:` `FreeAnimation(bigAnim)` (line 539) and
        `prevEcl` (lines 2105-2106).
      `ExplorationLoopCoordinator.ResolveOverland`, which the session no
      longer uses, now also keeps `moveLocked` 255. Its test expected 0,
      which explore.pas:527-530 does not do.
      Tests: `ExplorationGameLoopStepTests` (3D order and an empty-cell
      `searchLocation`, a `vmRun` pause, `leaveMap` before the wrap,
      NEW ECL skipping the step, `moveLocked` 255 in 3D and overland, the
      overland step, its pause and the sound comparison). Expectations
      changed after re-reading the source:
      - `ExplorationSessionTests.SuccessfulMovementDispatchesStepSound`
        now expects two sounds (explore.pas:266, eclvm.pas:2136-2137).
      - `ExplorationEncounterMenuTests.ADamageLineStaysInTheWindowOnTheNextCommand`
        and `AfterAPrintTheNextCommandClearsTheWindow` expect the second
        step's `searchLocation` to run (line 2140). The kept or cleared
        window shows in front of its DAMAGE line.
      - `ExplorationLoopCoordinatorTests.LockedOverlandMovementCancelsAndKeepsTheLock`.

## Related gaps elsewhere

- Resolved 2026-12-19: a script write that changes the VIEW_3D word
  (`$4BE6`, `eclmenu.pas:655-662`) now switches `ExplorationSession`
  between the overland map and the 3D view (`IGbvmInterfaceWindow`), so
  the menu, the noncombat layout and the encounter commands follow it.
  `previousLocationType` takes the interface before the switch. The
  overland cursor is now zone0^.partyX/partyY (`$4BC3`/`$4BC4`,
  `GbvmOverlandPosition`), so ECL1 #16's cursor writes after its
  `VIEW_3D 0` place it. 2026-12-19: `previousLocationType`'s readers
  are ported too: EclPicture's line 367, EclLoadFiles' lines 536-544,
  NewEclDone's redraw (lines 2034-2036) and reset (line 2049), with the
  load-time value of `saveload.pas:711-712`
  (`InterfaceTransitionRules`; `PreviousLocationTypeTests`). Remaining:
  a switch outside the map interfaces records OVERLAND or VIEW_3D only; a diagonal
  overland facing is not carried into the 3D view; and on the overland
  `$C04B`/`$C04C` still address the cursor, not `mapState`
  (`ExplorationGbvmMapWindow`, `// PORT DEFECT:`).
- Resolved 2026-12-19: `menucore,ClearBottomLine` (menucore.pas:437-440)
  is `BottomLine.Clear` (forty black-on-black spaces on row 24,
  `BottomLineTests`), now Implemented. The MonoGame host draws it before
  the map menu, 3D and overland, so Move (lines 336, 429) clears the row
  before the Exit menu. As the row is redrawn every frame, it is cleared
  before every map menu, which matches MenuHorizontal's own clear past
  the menu text (menucore.pas:197-199). The routine's other callers are
  wired too. `A battle begins...` and the save/load `Please Wait`
  notices are ported. The `Loading...Please Wait` at startup and on each
  ECL script load are still `// Unimplemented:`. The
  `menucore,ClearBottomLine` mapping row lists each caller.

## Tests to add

All synthetic, from the source behavior above:

- [x] Menu key routing: highlight wrap, letter and Enter selection, Escape and
      Space doing nothing, extended keys returned, `4`/`6` with one and with
      several options.
- [x] `extendedMode` kept across a forward step, reset by `Exit`.
- [x] Turns do not end the menu; Up does. Turn sounds on Left/Right only.
- [x] Area with and without `areaLock`.
- [x] Cast refused when the current character is not OKAY.
- [x] Look: ten minutes added, `searchLocation` run with `searchFlags = 1`, bit 0
      restored and bit 1 cleared afterwards, no `vmRun`.
- [x] Encamp returns to the menu without `vmRun`.
- [x] Previous/next character, including the party-head fallback.
- [x] Door menu text for each combination of `doorOpen[]`, thief and Knock, and
      type-3 Pick.
- [x] Overland menu suppressed when `wildOn = 0`.
- [x] The step through `GameLoop`: `vmRun`, NEW ECL, `ResolveMovement`, the
      sound and `searchLocation`, and a `vmRun` pause.
- [x] Noncombat screen: the layout of each interface state, DisplayParty's
      column, the automap window, and the position line at each map call
      site of DisplayNoncombatInterface.
