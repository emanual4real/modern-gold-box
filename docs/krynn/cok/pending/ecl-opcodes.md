# ECL opcode handlers: pending work

Related: [ECL and map pending work](ecl-map.md), [ECL notes](../reference/ecl-map-notes.md).

Source line numbers are in `origin source/champions-of-krynn/src/eclvm.pas`
unless another unit is named. Findings come from reading the code; nothing was
run.

Each `- [ ]` box is one open item. `- [x]` marks a finished item kept for
context. Plain bullets need no work: kept source defects, deliberate
differences and descriptions of what is ported.

## Current state

`EclVirtualMachine` decodes all of these and emits an event.

| Opcode | Name | C# event | Handled | Mapping |
|---|---|---|---|---|
| `$29` | ENCOUNTER | `EncounterMenu` (10 values, address, 3 messages) | Yes, `EclEncounterEventHandler` + `ExplorationSession` | Partial |
| `$2C` | PARLAY | `Parlay` (5 values, raw address, menu) | Yes, as a paused horizontal menu | Implemented |
| `$31` | SPRITE OFF | `SpriteOff` | Yes, `EclEncounterEventHandler` | Implemented |
| `$39` | WHO | `SelectCharacter` (prompt text) | Yes, as a paused roster pick | Implemented |
| `$3E` | DUMP | `DumpCharacter` | Yes, `EclPartyEventHandler` | Implemented |
| `$3B` | SPELL | `FindMemorizedSpell` | Yes, `EclPartyEventHandler` | Implemented |

For the unhandled events, `ExplorationEclEventHandler.Handle` reaches its
default case, sets `UnsupportedEvent` and throws `NotSupportedException`
("not yet supported by MonoGame exploration"). The script does not continue
silently.

## Decoding of ENCOUNTER and PARLAY (both fixed)

Both commands take a result address as the raw operand word, which
`ValuesEvent` would have resolved to the address's contents.

PARLAY is fixed: `EclVirtualMachine.Parlay` takes argument 6 raw (line 1434)
as `DestinationAddress` and resolves arguments 1-5 into `Values`. Evidence: the
six PARLAYs in the shipped scripts (ECL1 #33 at `$85C7`, ECL2 #48, ECL3 #80
twice, #82, #99, read-only scan) all have byte literals and a type-1 address
`$7F79`.

ENCOUNTER is fixed: `EclVirtualMachine.Encounter` takes argument 4 raw
(line 1264) as `DestinationAddress`, resolves arguments 10-12 as strings
(line 1266) into `Options`, and puts the other ten arguments, in order, in
`Values`. `EclEncounterMenuSetup.FromEvent` reads that event. Evidence: the
only ENCOUNTER in the shipped scripts (ECL1 #33, the cleric, at `$851E`) has a
type-1 address `$7F79`, three inline strings, and byte literals elsewhere
(read-only scan of `ECL1-3.DAX`).

Fixed: the messages are `gbStrings` entries 1-3, whatever the argument types.
`EclSession.StringSlots` keeps the source's 20 entries from command to
command, and each `LoadEclVars` call (`eclmenu.pas`, lines 206-241) puts its
string arguments into entries 1, 2, 3 and so on, in order:
- Every command with arguments fills them as it runs, and so does a command
  a false IF skips (`SkipEclCmd`, lines 1079-1095).
- VERTICAL MENU, HORIZONTAL MENU and ON GOTO/GOSUB load in two calls, so their
  options number from entry 1 again.
- PRINT of a number (`eclvm.pas`, line 418) and HORIZONTAL MENU's prompt
  rewrite (lines 675-676) write entry 1.

So a non-string in arguments 10-12 shows the entry an earlier command left,
and a later string argument moves up into an earlier entry.
- SOURCE DEFECT: a command with more than 20 string arguments writes past
  the array (lines 224, 233); the port drops those strings.
- WHO reads entry 1 too, and a string COMPARE compares entries 1 and 2
  (`eclvm.pas`, lines 102-105), so with one string argument it compares
  that string with what an earlier command left in entry 2.

## ENCOUNTER (`$29`, lines 1235-1416)

Shows the encountered monster and a menu until the meeting is settled.

### Arguments

| # | Use |
|---:|---|
| 1 | Monster sprite ID |
| 2 | Wanted distance (0-2) |
| 3 | Monster picture ID |
| 4 | Result address |
| 5-9 | Monster reaction (0-4) to Combat, Wait, Flee, Advance, Parlay |
| 10-12 | Message for distance 0, 1, 2 |
| 13 | Movement the party's slowest member needs to get away |
| 14 | Movement above which the monsters outrun the party when they flee |

### Setup

- Distance is the lower of argument 2 and the open squares ahead
  (`eclmenu.pas:343-377`; 2 outside the 3D view).
- Party movement extremes double for Haste and halve for Slow
  (`eclmenu.pas:1101-1120`).
- The message shown is the one for the current distance, or the next
  non-empty one.
- The menu is Combat, Wait, Flee, Advance. At distance 0, or outside the 3D
  view, the fourth entry is Parlay. The arrow keys change the current
  character.

### Outcomes

The value written to the result address: **0** monsters flee, **1** combat,
**2** party escapes, **3** parlay. "Approach" lowers the distance by one,
redraws and shows the menu again.

| Reaction | Combat | Wait | Flee | Advance | Parlay |
|---:|---|---|---|---|---|
| 0 | 1 | 1 | 2 if slowest >= arg 13, else 1 | 1 | 1 |
| 1 | 1 | "Both sides wait." | 2 | approach, or "Both sides wait." at 0 | 3 at 0, else approach |
| 2 | 0 if arg 14 > fastest movement, else 1 | 0 | 0 | 0 | 0 |
| 3 | 1 | approach, or "Both sides wait." at 0 | 2 | approach, or "Both sides wait." at 0 | 3 at 0, else approach |
| 4 | 1 | 3 at 0, else approach | 2 | 3 at 0, else approach | 3 at 0, else approach |

Reaction 2 against Combat writes 0 ("The monsters flee.") only when argument 14
is **greater** than the fastest member's movement (lines 1356-1363), and 1
otherwise. A reaction above 4 matches no case: nothing is written and the menu
ends. Line 1316 reads `resp[sel]` from `resp[0..4]`, and `sel` is always 0-4:
`MenuHorizontal` returns only menu hotkeys or extended keys, which the menu
loops on. Its timer answer is set only around the title menu
(`fixmain.pas`, lines 101-104 and 144-147). The hotkeys are distinct and Enter
alone is refused. The 255 "not on the menu" answer of
`MenuHorizontalCharacterSelect` therefore never reaches it. (An earlier
version of this document called it a source defect; it is unreachable.) The
port still ends the menu without a result for an answer outside 0-4.

### Ported

- Setup and answers: `EclEncounterEventHandler` takes the party's movement
  extremes, writes `distReq` ($580) and `monsterDist` ($582), keeps
  `EclEncounterState.Distance` in step (combat reads it), and holds the
  running `EclEncounterMenuState`. `AnswerMenu` resolves one answer and lowers
  the zone distance on an approach. `EclScriptCoordinator.Resume` writes the
  outcome to the result address, or nothing when no case matched.
- Interaction: `ExplorationEclEventHandler` pauses on `EncounterMenu`.
  `ExplorationSession` shows the menu as an `EclHorizontalMenu` (rebuilt when
  ADVANCE becomes PARLAY), so hotkeys, Enter on the highlight and the
  character keys work as in HORIZONTAL MENU. The message window is
  `SceneText`: the distance's message each pass, "Both sides wait." typed
  first (`EncounterWindowPending`, then `ShowEncounterWindow`), and "The
  monsters flee." left after the menu. MonoGame draws the 3D view, the window
  at rows 17-22 and the menu on row 24. `EclEncounterMenuHandlerTests` and
  `ExplorationEncounterMenuTests` cover it.
- `EclEncounterMenu` (Formats): `StartingDistance`, `Menu`/`ShowsParlay`,
  `SelectMessage`, `NormalizeSelection` and `Resolve`, which returns the value
  written, whether the menu repeats, the new distance, the message and whether
  the monster is redrawn. `EclEncounterMenuTests` covers every row above.
- `Party.MovementExtremes` (Core): `MoveExtremes`, covered by `PartyTests`.

Fixed: outside the 3D view `clearW` is false (line 1277), so the source
types the message over the window from row 17, column 1 without clearing it,
and the characters it does not reach stay (after Wait, "FAR" shows as
"FARh sides wait."). `EclEncounterMessageWindow.Compose` lays the earlier
window out in rows and types the message over it as
`textrend.pas:DisplayMessageWindow` does.
- [ ] PORT DEFECT: the screens retype the whole window when it changes, where
      the source types only the message; a row the message starts with a
      space loses that space when the screens lay the row out again.
- [ ] Unimplemented: a message of more than six rows is cut instead of
      pausing and clearing the window (`textrend.pas`, lines 395-401).

Fixed: `bottomClear` (line 1256). PRINT, VERTICAL MENU and ENCOUNTER set it
to 0 (`eclvm.pas`, lines 415, 616 and 1256), and the main menu clears the
message window when the player's command ends it only while it is 0, then
sets it to 1 (`explore.pas:MapMainMenu`, lines 464-467). It starts at 0, so
the first command always clears.
- `ExplorationEclEventHandler.BottomClear` keeps the flag across steps.
- `ExplorationSession.EndMainMenu` applies the clear on a 3D move, an overland
  step and Encamp.
- With the flag at 1 the window keeps what it shows. In the port that is the
  DAMAGE lines (`eclmenu.pas:EclInflictDamage`, line 1144, leaves the flag),
  which later runs show ahead of their own text. They are dropped by
  PRINTCLEAR, VERTICAL MENU, the end of an ENCOUNTER menu, and a fight (the
  screen redraw clears rows 1-22, `border.pas:DrawWindowFrame`).
- [ ] PORT DEFECT: a PRINTCLEAR or VERTICAL MENU clear drops only the lines
      carried from earlier runs; damage lines typed earlier in the same run
      stay in the text.

Fixed: ENCOUNTER never resets `horizontalChoice` (lines 1273-1314), so its
first pass starts on the option the last menu left, and each later pass on
the one just answered; when that is past the four options it starts on
Combat (`menucore.pas`, lines 209-210). The port reads and writes the shared
highlight (`ExplorationSession.SharedHorizontalChoice`), as PARLAY does.

### Needs

A paused interaction with a five-way menu, repeated redraws at the new
distance, encounter sprite and picture display, and the current-character keys.
`EclEncounterState` already holds distance and approach. In `eclmenu`,
`MaxMonsterDist` and `LoadEclVars` are Partial, `MoveExtremes` is Implemented
and `DisplayMonster` is Partial (see "eclmenu.pas gaps" in
[ecl-map.md](./ecl-map.md)).

### Monster sprite (`DisplayMonster`, `eclmenu.pas`, lines 379-424)

`EclMonsterDisplay` (Formats) ports the decisions and the shared flags
(`monFlags`, `spriteShown`, `eclGraphics`, `pictureIdShown`).
`EclEncounterEventHandler` calls it from SETUP MONSTER (line 223), APPROACH
when the distance falls (line 333), ENCOUNTER's setup (line 1272) and each
approach in the menu. It also passes PICTURE through it (line 349-376) and
handles SPRITE OFF. The first call loads `SPRIT<disk>.DAX` (`--sprite-archive`,
read by `DaxSpriteAnimationCodec`: per-frame size and origin, colour 0
transparent, 13 drawn black) and turns the automap off; later calls redraw the
view. `ExplorationSession.MonsterSpriteFrame` is frame distance + 1, and
MonoGame draws it masked at its origin in the view. A move or turn draws the
view over it.

Flag resets: EXIT, top-level RETURN and NEW ECL through the coordinator's
script-stopped callback (lines 63-64, 440, 487); COMBAT's end (line 999);
EclInit's `$7EE1 := 255` and monFlags reset when the scene script starts and
on NEW ECL (`eclmenu.pas`, lines 276-283).

At distance 0 outside the menu, with `$7EE1` = 255, the close-up is the first
frame of PIC `pictureId`, shown as the scene picture. SOURCE DEFECT, fixed on
the user's instruction (2026-12-18): line 412 tests `monsterPictureCount`, which nothing assigns
(`gdvars.pas`, line 218), so in the source the encounter menu never shows the
close-up. In the port, pictures always display (user instruction,
2026-12-18), so the encounter menu, SETUP MONSTER and APPROACH all show the
close-up at distance 0. Pool of Radiance's version of this routine tests its
pictures option here (`ovl07.c`, lines 306-308), but the DOS-era Pics option
(`camp.pas`, lines 941-957) is not implemented, so nothing hides the close-up.
With another value staged in `$7EE1`, the
close-up is that portrait head with PIC id `pictureId` as its body (lines
419-423, `DisplayPortrait`; see "Portraits" below). The 3D view and the
sprite are drawn from cell 3,3 of the inset, as in the source (map-menu task 12).

- [ ] PORT DEFECT: one 3D flag stands for both the VIEW_3D word and the
      interface state.
- [ ] PORT DEFECT: one script run's requests are applied in the order view
      redraw, ECL picture, close-up.

### Remaining

- [ ] Add the slow-text flag (line 1257); the exploration window always
      reveals text at the slow-text rate.
- [ ] Run the cleric encounter (ECL1 #33) in the game.

## PARLAY (`$2C`, lines 1419-1440)

Offers Haughty, Sly, Nice, Meek and Abusive. Arguments 1-5 are the values for
those attitudes; the chosen one is written to the address in argument 6.

Ported: the event carries the five values, the raw address, the one-space
query (line 1429) and the five words. `ExplorationSession` shows it through
`EclHorizontalMenu`, as HORIZONTAL MENU is shown. The menu starts one column
in after the query, has LightGreen entries with White hotkeys and refuses
Enter alone (line 1433). Up and Down change the current character. A hotkey
or Enter answers 0-4, and the coordinator writes the low byte of that value as
a word (`EclParlayMenu.Value`; `vals` is an array of Byte, lines 1424 and
1431).

### Remaining

- Fixed: the source does not reset `horizontalChoice`, so the highlight
  starts where the last horizontal menu left it, or on Haughty when that is
  past five. `ExplorationSession` keeps the shared value
  (`SharedHorizontalChoice`):
  - HORIZONTAL MENU, ENCOUNTER MENU and PARLAY leave the option that was
    highlighted when answered.
  - ENCOUNTER also starts each pass from it, as PARLAY does.
  - WHO leaves the first.
  - A main-loop step and Encamp reset it to the first, as the movement menu
    and `explore.pas`, lines 347-356 and 434 do.
  - After combat or an interrupted camp it also starts on the first; see the
    PORT DEFECT box below.
- [ ] PORT DEFECT: after combat or an interrupted camp the highlight starts on
      the first option, because the combat and camp screens' highlights are
      not shared.
- Fixed: the source leaves the menu on the bottom row after the answer, with
  the chosen attitude highlighted, under the reply the script prints. The
  port keeps it as `LeftoverBottomMenu` when the script runs on to its end.
  MonoGame draws it while the reply is typed, and the main menu takes the row
  back when the typing ends. A later pause (a full window or another menu)
  draws over it, as in the source.
- [ ] Run the cleric's parlay (ECL1 #33) in the game.

## WHO (`$39`, lines 1632-1645)

Clears rows 17-22, then asks the player to pick a party member with argument 1
as the prompt. The pick becomes the current character. The command is "Select"
only, with no Exit (`charhlp.pas:1683`, `allowExit` False).

Ported: `EclPartyEventHandler` clears `charNotFound` (line 1639) and passes
the event on. `ExplorationEclEventHandler` pauses for it, and
`ExplorationSession` shows an empty window. The bottom row is the query plus a
space (each a `TStr40`) in LightMagenta, then "Select"
(`CharacterPickQuery`). `selection` is `curChar` passed by reference, so Up
and Down (keypad 8 and 2) move `Party.Current` at once, wrapping both ways
(`charhlp.pas`, lines 1708-1723). S or Enter ends the pick and the script
continues with no answer. Escape does nothing: MenuHorizontal returns it as
key 0, which is not in SelectChar's end set without Exit. E does nothing
either, since "Select" has no E hotkey. Checked read-only against the eight
shipped WHOs (ECL1 #32, ECL2 #48, three in ECL2 #67, ECL3 #81, #97, #98): all
inline-string prompts.

### Remaining

- [ ] Mouse picks on the roster (`SelectChar`'s `mouseButtonSeen` Up and
      MenuHorizontal's party hit-test), not modeled, as elsewhere.
- Fixed: the query is `gbStrings` entry 1 whatever the operand type
  (line 1642), so a non-string operand asks with the string an earlier
  command left there (`EclSession.StringSlots`); none ships.
- [ ] Run a WHO in the game.

## SPRITE OFF (`$31`, lines 1578-1587)

If a monster sprite is shown: redraw the map view and clear the sprite-shown
and ECL-graphics flags. Otherwise do nothing. Ported as
`EclMonsterDisplay.SpriteOff`; the redraw also removes a picture in the 3D
view. Covered by `EclMonsterDisplayTests` and `ExplorationEncounterMenuTests`.

## DUMP (`$3E`, lines 1834-1842)

Removes the current character from the party, decrements the party size and
frees the icon (`chargen.pas:1242`). The previous member becomes current (the
next one if the first was removed), is kept as the saved character, and the
roster is redrawn.

Ported: `EclPartyEventHandler` removes the member through
`Party.RemoveCurrentCreature`, which selects the same member. It decrements
the party-size word, GBVM `$7F3E` (`chargen.pas`, lines 1256 and 1264;
wrapping at 0), and saves the new current member (line 1841). With an empty
party nothing is removed or decremented, but the save still runs.
- PORT DEFECT: `MapTiles.FreeIconAnim` (`chargen.pas`, lines 1252 and 1259)
  frees the member's order-numbered icon slot. The port has no such slots:
  combat builds each icon from the member's appearance, so the removed member
  is simply not drawn.
- [ ] PORT DEFECT: the roster redraw (line 1842) is the live roster the
      screens draw each frame. The 3D exploration screen does not draw the
      source roster yet (see the `charhlp` `DisplayParty` mapping row).
- The word is `Party.SizeWord`, which `AddCharToParty` raises for each
  member that joins or loads (`saveload.pas`, lines 620 and 676-683), and
  scripts read and write it through `EclCurrentCharacterWindow`.

### Saved character (`savedChar`, `restoreChar`, `gdvars.pas`, lines 24-35)

`EclSavedCharacter` (Formats), owned by `EclPartyEventHandler`, holds both.
- Saved: by DUMP (line 1841), at scene start (`GameLoop`, line 2057), when
  a main-menu command ends (lines 2104 and 2124,
  `ExplorationSession.EndMainMenu`) and when each NEW ECL block starts
  (`NewEclDone`, line 2029).
- `restoreChar` is set by LOAD CHARACTER (line 182) and cleared at scene
  start (line 2062).
- When `restoreChar` is set, EXIT (lines 59-62, through the coordinator's
  `scriptExited` callback; a top-level RETURN does not restore) and PROGRAM
  (lines 1802-1805) restore the saved character and clear the flag.
- NewEclDone restores it after the block's search script whatever the flag
  holds (line 2043).

So a script that LOAD CHARACTERs, DUMPs and EXITs leaves the member that
became current after the removal, not the freed record.
- SOURCE DEFECT: lines 60 and 2043 do not check that the saved member is
  still in the party. LOAD CHARACTER's removal (lines 199-201) clears only
  `restoreChar`, which line 2043 does not test, so curChar can point at a
  freed record. C# has no freed record, so the port keeps the current member.
- [ ] PORT DEFECT: the same check keeps the current member when `savedChar`
      was nil (an empty party) and members were added since.
- LOAD CHARACTER's bit-7 removal clears `restoreChar` when it removes the
  saved member (lines 200-201); see "LOAD CHARACTER removal" below.

Covered by `EclPartyEventHandlerTests`, `EclScriptCoordinatorTests` and
`ExplorationSessionTests`.

- [ ] Run DUMP and the saved-character restore in the game.

## LOAD CHARACTER removal (`$0A`, lines 199-206)

With bit 7 of the index set, and both `removeCharPending` and
`charNameCleared` set, LOAD CHARACTER removes the member it leaves current
through `RemoveCreature(False, True)`, after clearing `restoreChar` if that
member is `savedChar`. It then redraws the roster and clears both flags.
`charNameCleared` is set by a 0 written to zone-1 offset 0
(`eclmenu.pas:SpecialWriteZ1`, lines 584-585); EclInit clears both flags
(`eclmenu.pas`, lines 271-272).

Ported: `EclPartyEventHandler.LoadCharacter`, with the flags as
`EclPartyEventHandler.RemoveCharacterPending` and
`EclCurrentCharacterWindow.CharacterNameCleared`.
`ExplorationSession.InitializeEcl` clears both through
`EclPartyEventHandler.InitializeEcl` at scene start and on NEW ECL.
- SOURCE DEFECT: nothing in the CoK source sets `removeCharPending` to True,
  so the removal never runs in the game. The port keeps it; nothing in the
  port sets the flag either. DKK replaces both flags (see `docs/krynn/dkk/`).
- The removal does not test `charNotFound`: a position past the party
  removes the member that stayed current.
- Shares DUMP's two differences: no icon slot to free, and the roster redraw
  is the live roster (the roster box under DUMP covers it).

Covered by `EclPartyEventHandlerTests` and `EclCurrentCharacterWindowTests`.

## SPELL (`$3B`, lines 1670-1707)

Ported: `Party.FindMemorizedSpell` returns the first member and slot, skipping
pending spells; when none has it, slot 255 and the last member's position are
written. `EclPartyEventHandlerTests` covers both cases.

## Portraits (`DisplayPortrait`, `eclmenu.pas`, lines 370-377)

A script stages a portrait by writing a HEAD id to `$7EE1`
(`picLoading`, GBVM `$5C2`); `EclInit` sets it to 255 (none). While it is not
255, PICTURE takes its id as the BODY and draws the portrait instead of a PIC
or BIGPIC (`eclvm.pas`, lines 350 and 363-364), and `DisplayMonster` at
distance 0 does the same with its picture (lines 419-423). Every shipped use
is the PICTURE form: SAVE head `$44` or `$45` to `$7EE1`, PICTURE `$44`, SAVE
255 (ECL2 #50 three times, ECL2 #57, ECL3 #80 twice; read-only scan).
HEAD2/HEAD3 hold heads 68 and 69 (88x40) and BODY2/BODY3 body 68 (88x48),
together the whole 88x88 view box. There is no HEAD1 or BODY1.

Ported: `EclPortraitSlots` is `LoadPortraitBufs`. Each slot keeps its picture
for id 255 or for the id already loaded. A missing picture empties the slot
and reports "head not found", which is also the message for a missing body
(SOURCE DEFECT). `ExplorationSession` shows the head at cell 3,3 and the body
at 3,8 and clears the scene picture under them. Any later picture or view
redraw removes the portrait. The slots are freed after each exploration
command and after a fought combat. MonoGame takes `--head-archive` /
`--body-archive` (HEAD1/BODY1, absent from the game) and, for the demo
(ECL2 #57, a portrait script), `--demo-head-archive` / `--demo-body-archive`
(HEAD2/BODY2).

### Remaining

- [ ] PORT DEFECT: "head not found" goes to the status line with no pause.
- [ ] PORT DEFECT: the slots are freed as the next command starts, not after
      the step's main script, and after combat rather than at its start.
- [ ] Port the shop/temple redraw of the portrait in a 3D area
      (`charhlp.pas`, lines 1530-1533).
- [ ] Port `pictureDrawn` (menu animation).
- [ ] Add a MonoGame drawing test for portraits.
- [ ] See a portrait in the running game.

## Related

- PROTECTION (`$3C`, lines 1828-1831) is Implemented. SOURCE DEFECT: the
  handler is empty. It reads no operands and does not advance `eclIp`, so the
  source runs the same opcode forever and the game hangs. The port follows the
  source: it decodes `$3C` with no operands and leaves the pointer on it. C#
  requires stopping rather than spinning, so it then stops the script with an
  error. `SkipEclCmd` (`eclmenu.pas`, lines 1079-1081) still skips one argument
  for `$3C` after a false IF, which `EclSession.SkipCommand` keeps. A read-only
  scan of ECL1-3 found no `$3C` that decodes as an instruction, so no shipped
  script reaches it.

## Checklist, smallest first

- [x] Test SPELL's not-found case and mark it Implemented.
- [x] DUMP consumer.
- [x] DUMP saved-character update (`savedChar`/`restoreChar`).
- [x] Fix ENCOUNTER decoding.
- [x] ENCOUNTER menu rules and `MoveExtremes`.
- [x] Fix PARLAY decoding.
- [x] PARLAY menu.
- [x] WHO roster selection.
- [x] ENCOUNTER handler, interactive menu and distance writes.
- [x] ENCOUNTER monster sprite (`DisplayMonster`).
- [x] SPRITE OFF.
- [x] Portrait close-up (`DisplayPortrait`, HEAD/BODY loading).
- [x] LOAD CHARACTER bit-7 removal (`removeCharPending`, `charNameCleared`).

## Open question: ADD NPC with a full party (`$36`, lines 1649-1665)

Raised 2026-12-21 from play; the user will come back to it. No behavior has
changed.

- Case: CoK `ECL1.DAX` script 32, Sir Strangbourn (`$36` at `0x90A0`,
  creature 34). The party already holds eight (six characters, two NPCs).
- Source behavior, kept by the port: answering YES adds no one and shows no
  message (`saveload.pas` lines 577-591). Lines 1660-1663 of `eclvm.pas` still
  give the current member the NPC's morale, so a player character becomes an
  NPC (source defect). Both confirmed by running the scene with 6 and 8
  members. The script marks the encounter done before it plays.
- Proposed, awaiting the user's decision (CoK; DKK not compared): show "Your
  party is full", let the player dismiss an NPC to make room, and never change
  another member's NPC byte.
- Update, same day: the eight members in that play-through came from a port
  bug, now fixed. Combat setup put every party member on the player side, so
  the soldier who betrays the party just before this scene fought for it.
  `CombatTeamRules.SideOf` now reads the side byte (`combatst.pas` lines
  532-540). Replayed with eight members: the soldier leaves after the fight and
  Strangbourn joins. The full-party question above still applies to other cases.
