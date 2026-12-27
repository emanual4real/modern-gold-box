# `camp.pas`: Champions of Krynn and Death Knights of Krynn by routine

Sources compared:

- CoK: `origin source/champions-of-krynn/src/camp.pas` (1,202 lines)
- DKK: `origin source/death-knights-of-krynn/src/camp.pas` (1,359 lines)

Findings come from reading both units and the constants and callers named below. Nothing was run. The menu routines are
compared in "Menu level" below (second pass, 2026-12-24). The rest loop itself is in [gametime.pas](gametime.md).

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

Since 2026-12-27 both games share the list layout and the screen (`EffectListRows`, `EffectListScreen`); each keeps its own effect filter and
names, as the ids differ. CoK takes DKK's blank lines as headings (CA-10).

## Menu level (second pass, 2026-12-24)

Both games run the same camp tree: Save, View, Magic, Rest, Alter, Fix, Exit. The words are identical
(`Save View Magic Rest Alter Fix Exit`; Magic `Cast Memorize Scribe Display Rest Exit`). Differences the player sees:

| Menu | CoK | DKK |
| --- | --- | --- |
| Menu input | Letter keys through `MenuHorizontal`; no mouse | Index menu, remembers the last word, mouse; Escape on the camp menu is Exit |
| Camp Save | Quit prompt "Quit TO DOS " in yellow (`1175`) | "Quit to DOS " (`gdconsts.pas:527`) |
| Camp, extended keys | Select previous or next character | Same, with the roster highlight redrawn (`DisplayRoster`) |
| Alter words | `Order Drop Speed Icon Pics Level Exit` | `Order Drop Speed Icon Level Exit`, no Pics |
| Alter, Pics submenu | Toggles pictures and animation | None |
| Party Order | Query "Party Order: "; words `Select Exit` or `Place Exit`; `S`, `P` or Enter switch modes | Query "party order "; words `Select Place Exit`, Select disabled while selecting; Escape switches mode; the arrows move the character in Place mode |
| Drop | "will be gone"; the quit-to-DOS question is yellow | "will be gone forever"; plain Yes/No |
| Speed | "Game Speed = N (0=fastest 9=slowest)", label "Game Speed:" | "Game Speed (0=fastest 9=slowest) = N", label "game speed: " |
| Difficulty | Low byte of a zone-0 word; words Novice to Champion | Same words; a `difficulty` field; highlight starts on the current level |
| Camp message | "The party makes camp..." | "the party makes camp" |

The tree, the rules in each branch (order moves, drop rules, last-member quit) and the Speed arrow directions are the same.
Both games run the 10th-save copy protection check in Save (CA-9).

## Spell menus (third pass, 2026-12-24)

`ViewChar.SpellMenu` (CoK `viewchar.pas:1122-1150`, DKK `1144-1174`) and `Magic.SpellSelection` (CoK `magic.pas:489-547`, DKK `554-612`)
build the lists for Cast, Memorize, Scribe, Display and the pending lists.

| Part | CoK | DKK |
| --- | --- | --- |
| Words | Title word `Cast`, `Memorize`, `Scribe` or `Learn`, plus Next, Prev and Exit | Same words, from `castMenu`, `memorizeMenu`, `scribeMenu`, `learnMenu` |
| Question | "Choose Spell: " | "Choose Spell:" (`chooseSpellQuery`) |
| Ending keys | The loop also ends on C, E, L, M, S and Enter | Escape or Exit |
| Memorize confirmation | List (`SpellMenu(5, 0)`) then "Memorize These Spells? " Yes/No in yellow | `SpellMenu(5, 5)`: the list with "spells OK? " and the word `Keep`; Escape rejects (CA-7) |
| No spell block | Not checked | "cannot memorize any spells" (`camp.pas:442-444`) |
| First word | Whatever the last menu left | `selectedChoice := 1` (VC-11) |
| Spell levels | 1 to 5 | 1 to 8 (`GenerateSpellList` CoK `717-792`, DKK `775-869`) |

Decided (user, 2026-12-24): CoK matches the sources. When the player keeps the pending spells on the first list, both sources go back to the Magic menu
(`camp.pas` CoK 463-470, DKK 447-452), but CoK's port goes back to the camp menu (`ReturnAfterSpell` in `CampScreenSession`). The
port now returns to the Magic menu as well, on Memorize or Scribe.

Scribe differs from Memorize in DKK: its confirmation is not a Keep list. DKK shows the pending scrolls in a view-only list (Next, Prev,
Exit) and then asks `YesNoMenu('scribe these spells? ', yes)` with Yes as the default (`camp.pas:505-509, 558-565`); CoK asks 'Scribe
These Spells? ' in yellow (`536-541, 594-597`). The shared Scribe uses DKK's question and default (CA-10).

Since 2026-12-27 both games run one Rest and Fix screen (`ModernGoldBox.Presentation.RestScreen`), which shows each message as it happens
in Fix as well (DKK's port had run all of Fix's rests first). Each game keeps its own clock, rest steps and Fix stages.

Since 2026-12-27 both games run one screen for Memorize and Scribe (`ModernGoldBox.Presentation.SpellPreparationScreen`). Each game keeps its own slot table (CoK levels 1-5, DKK 1-8) and spell storage.

Since 2026-12-27 DKK's camp Cast runs on a shared screen (`ModernGoldBox.Presentation.CastScreen`), for casts from memory, scrolls, items and
the treasure menu's Detect, and CoK's Cast runs on it too (from the camp, from the map and from View, Items, Use). It asks Fire Shield's "Flame type: Hot Cold" (and "Abort spell? "), which DKK's
camp had never asked: the spell was spent and no shield went up.

The words and the confirmation fall under CA-7 and CA-10 (DKK, decided 2026-12-24). Display (`CampDisplayMenu`) is the shared vertical
menu with Next, Prev and Exit in both games; any way out ends it.

## Decisions

Fill in **Decision** with CoK, DKK or Both. A blank cell is undecided.

| ID | Difference | CoK | DKK | Decision |
| --- | --- | --- | --- | --- |
| CA-1 | What Fix does | Hit points | Hit points and conditions, including raising the dead | DKK (user, 2026-12-24) |
| CA-2 | Druid and level 6 slots in Fix | Not used | Used | DKK (user, 2026-12-24); CoK has no such spells, so its slots stay empty |
| CA-3 | Wisdom needed to use slots in Fix | None | Above 3 | DKK (user, 2026-12-24) |
| CA-4 | Fix in an anti-magic area | Works | Does nothing | DKK (user, 2026-12-24) |
| CA-5 | Pending spells on entering and leaving camp | Cleared | Kept | Both for memorized spells (2026-12-21); scribing still cleared |
| CA-6 | Preparation for members who are not enabled | Counted | Not counted | DKK (user, 2026-12-24) |
| CA-7 | Confirming memorized spells | Yes or No prompt | Spell list menu | DKK (user, 2026-12-24) |
| CA-8 | Pics and animation toggle | Yes | No | DKK (user, 2026-12-24): no Pics and animation toggle in either game |
| CA-10 | Menu text: Save quit prompt, Drop "gone forever", Speed prompt, camp message, Party Order words and keys | CoK wording | DKK wording | DKK (user, 2026-12-24). Drop's text reached CoK 2026-12-27, when Drop moved into the shared Alter menu, and the camp message the same day (written once on entry by the shared camp screens) |
| CA-11 | Camp menus take the mouse, remember the last word, Escape = Exit | No | Yes | DKK (user, 2026-12-24) |
| CA-12 | Cast target picker (charhlp.pas SelectChar): CoK words "Select Exit" under "Cast Spell on whom"; DKK one word "Select" under "cast spell on whom", Escape cancels | CoK | DKK | DKK (user, 2026-12-24); camp Cast, and View > Items > Use on a scroll (2026-12-24, same picker) |
| CA-13 | Cast "Lose it? " and "Use it? " Yes/No default | No (CoK menucore.pas:747) | Yes (DKK YesNoMenu(loseQuery, yesKey)) | No in both games (user, 2026-12-24): safer |
| CA-14 | Cast miscast: CoK has a 50% miscast for a caster with effect 74 (`magic.pas:933-941`); DKK has no such branch | Yes | No | Keep each game's own (user, 2026-12-24): CoK keeps it, DKK has none |
| CA-15 | Scribe refusal wording: 'You already know that spell', 'You are already scibing that spell', 'You can not scribe that spell.' | CoK wording | DKK lowercase wording, no full stops (`gdconsts.pas:1119-1127`) | DKK (user, 2026-12-24) |
| CA-16 | Spell refusal messages on the bottom line | Pause of GameDelay x 100 ms | Same | Both, with a 2-second minimum and shown again on repeats (user, 2026-12-24); a PORT DEFECT against the source's pause |
| CA-17 | Fire Shield "Abort spell? " default (Escape at the flame question) | No default set in the source | `YesNoMenu(..., yesKey)`, Yes | No in both (user, 2026-12-24): safer |
| CA-18 | Rest menu and Stop resting? (gametime.pas CampRestMenu, CampRest): other extended keys (Page Up, Home, function keys) and the question default | CoK: ignored; question "Stop Resting? " on No | DKK: leaves the menu; "Stop resting? " on Yes | Ignore other keys (user, 2026-12-24); DKK wording "Stop resting? "; both games start the question on No (safer, as CA-13) |
| CA-19 | A click on blank screen in a menu of several words (CoK `menucore.pas:608-610`, DKK 595-597) | Escape: leaves the menu | Escape | Does nothing (user, 2026-12-24), in every shared menu of both games: the menu stays open |
| CA-20 | Save slot question (CoK `saveload.pas:SaveGame` 715-731, DKK 836-860) | "Save Which Game: " | "save which game: " | DKK wording in both (user, 2026-12-24), as the shared `CampSlotMenu`; neither source asks before overwriting a slot, so the port's unreachable overwrite question was removed |
| CA-21 | View sheet target queries (CoK `viewchar.pas` Trade with Whom / Trade to / Heal whom; DKK `CampMoneyMenu.TradeToQuery`) | "Trade with Whom? ", "Trade to? ", "Heal whom? " | "Trade with Whom?", "trade to?", "Heal whom?" | DKK wording in both (user, 2026-12-24): only "trade to?" changes |
| CA-22 | Escape at the rule-book question (CoK `textrend.pas:438`, DKK `textrend.pas` ReadString): the source ends the input and submits what was typed as a try | Port: Escape abandons the check and the save (user, 2026-12-18) | Port: Escape submits the typed text as a try (the source) | Escape abandons the check and the save in both games (user, 2026-12-24); DKK now returns to its camp menu |
| CA-23 | Combat-only "Lose it? " lines (CoK `camp.pas:298`, DKK 288 clear rows 17 to 22 first) | Cleared | Cleared in the source; the DKK port did not | Clear in both (user, 2026-12-24) |
| CA-9 | Copy protection | 25 words | 5 headings of 5 words | Both (user, 2026-12-24): the rule-book check stays on in both games; one `appsettings.json` setting, `developer.skipCopyProtection` (or `--skip-copy-protection`), turns the rule-book check and the DKK startup question off for both, with no developer mode (the old `skipSaveRuleBookCheck` and `--skip-save-check` are gone). Each game keeps its own word table Since 2026-12-27 the same setting covers CoK's startup journal question (copyprot.pas), now asked as DKK's is, with one shared session and screen. |
| CA-24 | Camp activity messages (`CanDoSpellActivity`) | Full text | Cut off or misspelled: "…in this are", "is in no condition t", "scribe any scolls" (DKK `gdconsts.pas:1097-1105`) | CoK (user, 2026-12-26) |
| CA-28 | Messages during a rest (`CheckRestingHeal`, `CampRest`) | "The Whole Party Is Healed", "Your repose is suddenly interrupted!" | "The whole party is healed", "your repose is suddenly interrupted!" (`gdconsts.pas:935-941`) | DKK (user, 2026-12-27) |
| CA-29 | Rest countdown speed (port behavior; the sources' loop is not timed) | One five-minute step each update, so the time counts down visibly | 24 steps each update | DKK (user, 2026-12-27) |
| CA-30 | Cast combat-only warning capitals (`magic.pas`) | "can't be cast here...", "That Item" | "Can't be cast here...", "That item" | DKK (user, 2026-12-27) |
| CA-31 | Rest time for a member who is out of action (`CampSpellPrepTime`; CoK `camp.pas:64-70`, DKK `camp.pas:71`) | Their spells waiting to be memorized still add rest time, though none finishes | Those spells add no time | DKK (user, 2026-12-27) |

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
| CA-D11 | A click on a name in Order's Place mode or on the Speed menu is read as the Up arrow: it moves the current member up (CoK `menucore.pas:242-265`, DKK `camp.pas:779-784`) or slows the game a step (DKK `865-867`) | Both | Fix (user, 2026-12-27): the click does nothing |
CoK also tests for no missing hit points right after rolling the memorized cures (`1114`), before anyone is healed, so
that branch never runs. DKK removed it.

## Implications for sharing

- Spell preparation timing and slot counting can be shared, with the slot and level counts as game settings.
- Fix needs a per-game list of healing sources (spell or slot, dice, minutes). DKK's condition cures are a second stage
  that CoK's game settings would leave empty.
- Keeping or clearing pending spells is a single per-game rule.

## Not compared

- Screen layout beyond the table in "Menu level".
- The copy protection tables.
- `ViewChar.SpellMenu` and `Magic.SpellSelection`, beyond how the memorize menu confirms.
