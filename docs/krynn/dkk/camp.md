# `camp.pas`: Champions of Krynn and Death Knights of Krynn by routine

Sources compared:

- CoK: `origin source/champions-of-krynn/src/camp.pas` (1,202 lines)
- DKK: `origin source/death-knights-of-krynn/src/camp.pas` (1,359 lines)

Findings come from reading both units and the constants and callers named below. Nothing was run. Menu and drawing
routines are compared only briefly. The rest loop itself is in [gametime.pas](gametime.md).

## Differences that matter most

- **Fix** in DKK also cures conditions and raises the dead, using a second rest. CoK's Fix only restores hit points.
- **Pending spells** survive leaving camp in DKK. CoK clears them on entering and leaving.
- **Fix in an anti-magic area** does nothing in DKK. CoK does not check.

## Summary

| Routine | CoK lines | DKK lines | Result | C# today |
| --- | --- | --- | --- | --- |
| `CampFixMenu` and its local routines | 969-1129 | 926-1290 | Different | Partial |
| `ResetPartySpellActivities` | 201-211 | 193-201 | Different | Implemented |
| `CampSpellPrepTime` | 52-92 | 54-93 | DKK skips members who are not enabled | Implemented |
| `ResetMemorize`, `ResetScribe` | 174-198 | 168-190 | Same | Implemented |
| `SpellSlotsRemaining`, `SortMemorizedSpells` | 221-251, 435-448 | 211-243, 413-428 | Same rules, more slots | Implemented |
| `DisplaySpellSlots` | 316-405 | 301-386 | Levels 1-8 in DKK, 1-5 in CoK | Partial |
| `CanDoSpellActivity`, `NoncombatCastMenu`, `RestForSpellPrep` | various | various | Same | Implemented or Partial |
| `CampMemorizeMenu` | 454-513 | 433-482 | Confirmation differs | Partial |
| `CampScribeMenu` | 520-601 | 489-567 | Same | Partial |
| `RuleBookCheck`, `DecodeAnswer` | 98-170 | 98-164 | Different word table | Partial |
| `CampDisplayMenu` | 607-704 | 572-667 | Different effect list | Partial |
| `OrderMoveUp`, `OrderMoveDown`, `CampDropMenu` | various | various | Same | Implemented |
| `CampDifficultyMenu`, `CampSpeedMenu`, `PartyOrderMenu`, `CampMagicMenu`, `CampMainMenu` | various | various | Same choices, new menu calls | Implemented or Partial |
| `CampAlterMenu` | 916-960 | 877-911 | DKK has no Pics choice | Partial |
| `Smaller` | none | 42-46 | DKK only | none |

## Shared routines

### Fix: healing hit points

Both games add the healing of memorized cure spells to a pool, rest, then add one roll for each cure slot and share the
pool out in party order. Memorized spells are not used up. Only members whose status is Okay take part; DKK also
requires a spell block.

Healing from memorized spells:

| Spell | CoK | DKK |
| --- | --- | --- |
| Cure Light Wounds (3) | 1d8 | 2d8 + 1 |
| Cure Serious Wounds (58) | 2d8 + 1 | 2d8 + 1 |
| Cure Critical Wounds (71) | 3d8 + 3 | 3d8 + 3 |
| Heal (53) | Not a Heal spell in CoK | 4d8 + 5 |

Healing from slots, and the rest each slot adds:

| Slot | CoK | DKK |
| --- | --- | --- |
| Cleric level 1 | 1d8, 15 minutes | Same |
| Druid level 2 | Not used | 1d8, 30 minutes |
| Cleric level 4 | 2d8 + 1, 60 minutes | Same |
| Cleric level 5 | 3d8 + 3, 75 minutes | Same |
| Cleric level 6 | Not used | 4d8 + 3, 90 minutes |
| Wisdom needed | None | Above 3 |

The rest time is the longest member's total: the slot minutes plus 4 hours for level 1 slots, 6 for level 4 or 5, and in
DKK 8 for level 6. Both shorten it when the party is missing few hit points.

### Fix: conditions (DKK only)

DKK cures conditions twice: after the healing rest from memorized spells, then after a second rest from slots.

| Condition | Memorized spell | Slot used in the second pass | Minutes each | Effect |
| --- | --- | --- | --- | --- |
| Feebleminded | Heal (53) | Cleric 6 | 90 | Removes it, and blindness |
| Petrified | Stone to Flesh (66) | Magic-user 6 | 90 | Okay with 1 hit point |
| Poisoned | Neutralize Poison (67) | Cleric 4 | 60 | Removes it; Okay |
| Dead | Raise Dead (75) | Cleric 5 | 75 | Okay with 1 hit point, loses 1 Constitution and hit points |
| Cursed | Remove Curse (43, 89) | Cleric 3, magic-user 4 | 45 | See CA-D4 |
| Blind | Cure Blindness (37) | Cleric 3 | 45 | See CA-D3 |

Elves and half-elves are not raised. One slot can be counted more than once: a cleric level 6 slot gives both a healing
roll and a Heal, and a level 3 slot counts for both curses and blindness. The second pass needs only the slot, not a
memorized spell.

The second rest runs only if the first was not interrupted. `campRestActive` stops memorizing and scribing during both
(see [gametime.pas](gametime.md)).

### `ResetPartySpellActivities`

| | CoK | DKK |
| --- | --- | --- |
| Pending memorized spells | Cleared | Kept |
| Pending scrolls | Cleared | Cleared |

It runs when the party enters and leaves camp. In DKK a memorization that was not finished stays pending, and so do
the spells that casting queued again (see [charhlp.pas](charhlp.md), CH-10). Rejecting the list in the memorize menu
still clears every pending spell, including those.

### `CampSpellPrepTime`

The formula is the same: 4 hours, or 6 above level 2, plus 15 minutes per spell level, stored in 74 slots in DKK and 58
in CoK. DKK leaves out the memorized spells of a member who is not enabled; their scrolls still count.

### `CampMemorizeMenu`

CoK asks "Memorize These Spells?" with Yes or No. DKK confirms through the spell list's own menu. A member with no spell
block is told they cannot memorize.

### `RuleBookCheck`

Both give three tries and run on the tenth save. CoK picks one of 25 words; its journal wording is unreachable. DKK
picks one of 5 headings and one of 5 words under it, from the rule book only, using a different encoding.

### `CampDisplayMenu`

DKK lists effects CoK does not, such as Boots Of Speed (9), Olin's quarterstaff (2), iron skin (60) and fire touch (74),
and drops some CoK entries. The names are display only.

## Decisions

Fill in **Decision** with CoK, DKK or Both. A blank cell is undecided.

| ID | Difference | CoK | DKK | Decision |
| --- | --- | --- | --- | --- |
| CA-1 | What Fix does | Hit points | Hit points and conditions, including raising the dead | |
| CA-2 | Druid and level 6 slots in Fix | Not used | Used | |
| CA-3 | Wisdom needed to use slots in Fix | None | Above 3 | |
| CA-4 | Fix in an anti-magic area | Works | Does nothing | |
| CA-5 | Pending spells on entering and leaving camp | Cleared | Kept | Both for memorized spells (2026-12-21); scribing still cleared |
| CA-6 | Preparation for members who are not enabled | Counted | Not counted | |
| CA-7 | Confirming memorized spells | Yes or No prompt | Spell list menu | |
| CA-8 | Pics and animation toggle | Yes | No | |
| CA-9 | Copy protection | 25 words | 5 headings of 5 words | TBD (2026-12-22); the port skips it until decided |

### Source defects

Fill in **Decision** with Keep or Fix. Line numbers are in `camp.pas` unless another file is named.

| ID | Defect | Game | Decision |
| --- | --- | --- | --- |
| CA-D1 | A memorized Cure Light Wounds heals 2d8 + 1 in Fix; the spell itself heals 1d8 (`camp.pas:965`, `magic.pas:1313`) | DKK | Fix (user, 2026-12-23): copies CoK; Cure Light Wounds rolls 1d8 in Fix |
| CA-D2 | A party at full hit points gets no condition cures, for example a petrified member at full hit points (`1261`) | DKK | Fix (user, 2026-12-23): the Fix also runs for a condition cure at full hit points; with nothing to heal, the healing stage takes no time |
| CA-D3 | Curing blindness acts on the current character instead of the blind one, and does not use up a cure (`1219-1223`) | DKK | Fix (user, 2026-12-23): the blind member is cured and a cure is used up |
| CA-D4 | Removing a curse calls `SpellRemoveCurse`, which removes effect 43 and leaves the cursed effect (36), yet reports success (`1213-1217`, `magic.pas:1845`) | DKK | Fix (user, 2026-12-23): copies CoK; Remove Curse removes the Cursed effect (36). Camp Fix and the temple now look for 36 too |
| CA-D5 | The raise-dead hit point loss counts classes 0 to 6 and skips Knight, so a single-class Knight loses the whole Constitution bonus; CoK's temple counts 0 to 7 (`1193`, CoK `temple.pas:241`) | DKK | Fix (user, 2026-12-23): Knight counts in the Constitution bonus, as in CoK |
| CA-D6 | A dead half-elf is counted as needing Raise Dead, which adds rest time, but is never raised (`1180`, `1242`) | DKK | Fix (user, 2026-12-23): a half-elf is raised |
| CA-D7 | The rest-shortening total is never set to 0 before adding to it (CoK `1065`, DKK `1057`) | Both | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |
| CA-D8 | A member who cannot cast reuses the previous caster's cure minutes and score, so the rest is cut more than it should be (CoK `1046-1077`, DKK `1040-1073`) | Both | Fix (user, 2026-12-23): both games count only real casters |
| CA-D9 | Scribing marks the first matching spell on any item, without checking that it is a readable scroll (CoK `575-586`, DKK `540-550`) | Both | Fix (user, 2026-12-23): both games mark only a readable scroll |
| CA-D10 | The special spell count is unset for a character with no Cleric level (CoK `227-238`, DKK `218-229`) | Both | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |
CoK also tests for no missing hit points right after rolling the memorized cures (`1114`), before anyone is healed, so
that branch never runs. DKK removed it.

## Implications for sharing

- Spell preparation timing and slot counting can be shared, with the slot and level counts as game settings.
- Fix needs a per-game list of healing sources (spell or slot, dice, minutes). DKK's condition cures are a second stage
  that CoK's game settings would leave empty.
- Keeping or clearing pending spells is a single per-game rule.

## Not compared

- The menu calls, screen layout and message text.
- The copy protection tables.
- `ViewChar.SpellMenu` and `Magic.SpellSelection`, beyond how the memorize menu confirms.
