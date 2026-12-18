# ECL opcodes without a handler: pending work

Related: [ECL and map pending work](ecl-map.md), [ECL notes](../reference/ecl-map-notes.md).

Source line numbers are in `origin source/champions-of-krynn/src/eclvm.pas`
unless another unit is named. Findings come from reading the code; nothing was
run.

## Current state

`EclVirtualMachine` decodes all of these and emits an event.

| Opcode | Name | C# event | Handled | Mapping |
|---|---|---|---|---|
| `$29` | ENCOUNTER | `EncounterMenu` (14 values) | No; also a decoding bug | Not started |
| `$2C` | PARLAY | `Parlay` (6 values) | No; also a decoding bug | Not started |
| `$31` | SPRITE OFF | `SpriteOff` | No | Not started |
| `$39` | WHO | `SelectCharacter` (prompt text) | No | Not started |
| `$3E` | DUMP | `DumpCharacter` | Yes, `EclPartyEventHandler` | Partial (saved character) |
| `$3B` | SPELL | `FindMemorizedSpell` | Yes, `EclPartyEventHandler` | Implemented |

For the four unhandled events, `ExplorationEclEventHandler.Handle` reaches its
default case, sets `UnsupportedEvent` and throws `NotSupportedException`
("not yet supported by MonoGame exploration"). The script does not continue
silently.

## Decoding bug in ENCOUNTER and PARLAY

`EclVirtualMachine.ValuesEvent` passes every operand through `ResolveOperand`.

- ENCOUNTER arguments 10-12 are message strings. `ResolveOperand` throws
  `NotSupportedException` for string operands, so a real script fails while
  decoding.
- The result address (ENCOUNTER argument 4, PARLAY argument 6) is the raw
  operand word in the source (lines 1269, 1437). `ResolveOperand` returns the
  contents at that address, so the destination is lost.

Both events need strings resolved as text and the address taken raw
(`RequireWord`). The existing `EmitsExternalDomainEvents` test should be
rechecked against this.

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
| 2 | 0 if arg 14 <= fastest movement, else 1 | 0 | 0 | 0 | 0 |
| 3 | 1 | approach, or "Both sides wait." at 0 | 2 | approach, or "Both sides wait." at 0 | 3 at 0, else approach |
| 4 | 1 | 3 at 0, else approach | 2 | 3 at 0, else approach | 3 at 0, else approach |

Reaction 2 against Combat writes 0 ("The monsters flee.") only when argument 14
is **greater** than the fastest member's movement (lines 1356-1362), and 1
otherwise.

### Needs

A paused interaction with a five-way menu, repeated redraws at the new
distance, encounter sprite and picture display, and the current-character keys.
`EclEncounterState` already holds distance and approach. In `eclmenu`,
`MaxMonsterDist` and `LoadEclVars` are Partial, and `MoveExtremes` and
`DisplayMonster` are Not started (see "eclmenu.pas gaps" in
[ecl-map.md](./ecl-map.md)).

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
- [ ] Fix ENCOUNTER and PARLAY decoding.
- [ ] PARLAY menu.
- [ ] WHO roster selection.
- [ ] ENCOUNTER menu, sprites and distance.
- [ ] SPRITE OFF.
