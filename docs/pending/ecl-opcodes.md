# ECL opcodes without a handler: pending work

Related: [ECL and map pending work](ecl-map.md), [ECL notes](../reference/ecl-map-notes.md).

Source line numbers are in `origin source/champions-of-krynn/src/eclvm.pas`
unless another unit is named. Findings come from reading the code; nothing was
run.

## Current state

`EclVirtualMachine` decodes all of these and emits an event.

| Opcode | Name | C# event | Handled | Mapping |
|---|---|---|---|---|
| `$29` | ENCOUNTER | `EncounterMenu` (10 values, address, 3 messages) | Yes, `EclEncounterEventHandler` + `ExplorationSession` | Partial (no monster sprite) |
| `$2C` | PARLAY | `Parlay` (6 values) | No; also a decoding bug | Not started |
| `$31` | SPRITE OFF | `SpriteOff` | No | Not started |
| `$39` | WHO | `SelectCharacter` (prompt text) | No | Not started |
| `$3E` | DUMP | `DumpCharacter` | Yes, `EclPartyEventHandler` | Partial (saved character) |
| `$3B` | SPELL | `FindMemorizedSpell` | Yes, `EclPartyEventHandler` | Implemented |

For the unhandled events, `ExplorationEclEventHandler.Handle` reaches its
default case, sets `UnsupportedEvent` and throws `NotSupportedException`
("not yet supported by MonoGame exploration"). The script does not continue
silently.

## Decoding bug in PARLAY (ENCOUNTER fixed)

`EclVirtualMachine.ValuesEvent` passes every operand through `ResolveOperand`.
PARLAY's result address (argument 6) is the raw operand word in the source
(line 1437), but `ResolveOperand` returns the contents at that address, so the
destination is lost. It needs the address taken raw (`RequireWord`), and
`EmitsExternalDomainEvents` should then drop PARLAY as it dropped ENCOUNTER.

ENCOUNTER is fixed: `EclVirtualMachine.Encounter` takes argument 4 raw
(line 1264) as `DestinationAddress`, resolves arguments 10-12 as strings
(line 1266) into `Options`, and puts the other ten arguments, in order, in
`Values`. `EclEncounterMenuSetup.FromEvent` reads that event. Evidence: the
only ENCOUNTER in the shipped scripts (ECL1 #33, the cleric, at `$851E`) has a
type-1 address `$7F79`, three inline strings, and byte literals elsewhere
(read-only scan of `ECL1-3.DAX`). PORT DEFECT: a non-string argument 10-12 is
rejected; the source would show a stale `gbStrings` entry.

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
ends. SOURCE DEFECT: a letter or digit not in the menu answers 255 and line
1316 reads `resp[255]`, past `resp[0..4]`; the port treats it as a reaction no
case matches.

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

PORT DEFECT: outside the 3D view `clearW` is false (line 1277), so the source
types the message over the window from row 17 without clearing it; the port
shows the message alone.

### Needs

A paused interaction with a five-way menu, repeated redraws at the new
distance, encounter sprite and picture display, and the current-character keys.
`EclEncounterState` already holds distance and approach. In `eclmenu`,
`MaxMonsterDist` and `LoadEclVars` are Partial, `MoveExtremes` is Implemented
and `DisplayMonster` is Not started (see "eclmenu.pas gaps" in
[ecl-map.md](./ecl-map.md)).

Remaining: `DisplayMonster` (line 1272 and each approach), which draws the
monster sprite at distance + 1 or its close-up at distance 0, together with
`inEncounterMenu` (line 1255), which only `DisplayMonster` reads
(`eclmenu.pas`, line 412). `bottomClear` (line 1256) is read only by the
overland main menu's window clear (`explore.pas`, lines 464-467), which is
not modeled. The port has no slow-text flag (line 1257); the exploration
window always reveals text at the slow-text rate. Not yet run against the
cleric encounter (ECL1 #33) in the game.

## PARLAY (`$2C`, lines 1419-1440)

Offers Haughty, Sly, Nice, Meek and Abusive. Arguments 1-5 are the values for
those attitudes; the chosen one is written to the address in argument 6. Needs
a paused menu like HORIZONTAL MENU, plus the decoding fix.

## WHO (`$39`, lines 1632-1645)

Clears rows 17-22, then asks the player to pick a party member with argument 1
as the prompt. The pick becomes the current character. The command is "Select"
only, with no Exit (`charhlp.pas:1683`, `allowExit` False). Needs a paused
roster selection that changes `Party.Current`.

## SPRITE OFF (`$31`, lines 1578-1586)

If a monster sprite is shown: redraw the map view and clear the sprite-shown
and ECL-graphics flags. Otherwise do nothing. No sprite-shown state was found
in the C# code, so this depends on the sprite display ENCOUNTER needs.

## DUMP (`$3E`, lines 1834-1842)

Removes the current character from the party, decrements the party size and
frees the icon (`chargen.pas:1242`). The previous member becomes current (the
next one if the first was removed), is kept as the saved character, and the
roster is redrawn.

Ported: `EclPartyEventHandler` removes the member through
`Party.RemoveCurrentCreature`, which selects the same member. Remaining: the
saved-character update (line 1841). The port has no `savedChar`/`restoreChar`
state, which EXIT (lines 59-62), NewEclDone (line 2043) and LOAD CHARACTER
(line 182) also use. Icon release and the redraw are presentation.

## SPELL (`$3B`, lines 1670-1707)

Ported: `Party.FindMemorizedSpell` returns the first member and slot, skipping
pending spells; when none has it, slot 255 and the last member's position are
written. `EclPartyEventHandlerTests` covers both cases.

## Related

- PROTECTION (`$3C`, lines 1828-1831) is mapped Not started. SOURCE DEFECT
  (inferred): the handler does not advance `eclIp`, so the source would run the
  same opcode forever. The port consumes one operand and continues.

## Checklist, smallest first

- [x] Test SPELL's not-found case and mark it Implemented.
- [x] DUMP consumer (saved-character update remains).
- [x] Fix ENCOUNTER decoding.
- [x] ENCOUNTER menu rules and `MoveExtremes`.
- [ ] Fix PARLAY decoding.
- [ ] PARLAY menu.
- [ ] WHO roster selection.
- [x] ENCOUNTER handler, interactive menu and distance writes.
- [ ] ENCOUNTER monster sprite (`DisplayMonster`).
- [ ] SPRITE OFF.
