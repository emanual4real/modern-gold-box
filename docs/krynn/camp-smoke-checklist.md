# Camp smoke checklist

The shared camp screens are accepted once, in one game, in full. Each other game walks this list once: open the screen, use each
row once, leave. "Built" means the code and tests are done; nothing here has been checked by eye yet unless it is ticked.
Run `ModernGoldBox.Desktop --game cok` and `--game dkk`, enter camp, and tick each line per game.

Columns: **CoK** and **DKK**. Mark `x` when seen working.

## Camp menu and Alter

| Check | CoK | DKK |
| --- | --- | --- |
| Save View Magic Rest Alter Fix Exit: keys, arrows, Enter, a click on a word, Escape = Exit | [ ] | [ ] |
| A click on blank screen does nothing, in every menu below (CA-19) | [ ] | [ ] |
| The menu comes back on the word last chosen after a flow (CA-11) | [ ] | [ ] |
| Alter: Order (select, place, arrows), Speed, Level, Drop (Yes/No, default No), Icon (CoK only; no Pics toggle in either game) | [ ] | [ ] |

## Magic

| Check | CoK | DKK |
| --- | --- | --- |
| Magic menu: Cast Memorize Scribe Display Rest Exit | [ ] | [ ] |
| Memorize: list, pick spells, "spells OK? Keep" / Escape rejects (CA-7) | [ ] | [ ] |
| Scribe: list, refusals on row 24 for at least 2 seconds, again on a repeat (CA-15, CA-16), "scribe these spells? " | [ ] | [ ] |
| Display: the effects list, Next, Prev, Exit | [ ] | [ ] |
| Cast: list, "cast spell on whom " with Select (Escape cancels, Up/Down move), the creature messages | [ ] | [ ] |
| Cast a combat-only spell: "Lose it? " starts on No, No prints nothing (CA-13) | [ ] | [ ] |
| Fire Shield: "Flame type: " Hot Cold; Escape asks "Abort spell? " on No (CA-17) | [ ] | [ ] |
| Miscast (effect 74, monster SIR LEBAUM MON3SPC): CoK only (CA-14) | [ ] | n/a |

## Rest and Fix

| Check | CoK | DKK |
| --- | --- | --- |
| Rest from the camp menu starts on Rest; from Magic keeps Magic's highlight (CA-18) | [ ] | [ ] |
| Rest menu: Days Hours Mins, Add, Subtract, Up and Down, Escape = Exit; other function keys ignored | [ ] | [ ] |
| A key during the rest asks "Stop resting? " on No; No goes on, Yes stops | [ ] | [ ] |
| Fix with missing hit points: silent rest, then healed | [ ] | [ ] |
| Fix with a blind, poisoned, cursed, petrified (DKK) or dead member and a caster with the cure: cure messages, then the second rest (CA-1) | [ ] | [ ] |
| Fix in an anti-magic area and at full health: does nothing (CA-4, CA-D2) | [ ] | [ ] |

## View Character (from camp and from the main menu)

| Check | CoK | DKK |
| --- | --- | --- |
| The sheet's bottom line shows only the words that apply; a new View starts on the first word | [ ] | [ ] |
| Leave View with E, then View another character: the menu is drawn | [ ] | [ ] |
| Items list, item words, Ready, Drop (Yes/No), Trade with Whom? (Select, Up/Down, Escape) | [ ] | [ ] |
| Trade and Drop coins: coin list, amount, "Trade to?" | [ ] | [ ] |
| Paladin Heal: "Heal whom?" | [ ] | [ ] |
| Items > Use a Cure Light Wounds scroll: list, target, message; Escape at the target returns to the items | [ ] | [ ] |
| Items > Use a combat-only scroll or item: "Lose it? " / "Use it? " on No | [ ] | [ ] |

## Save and the rule-book check

| Check | CoK | DKK |
| --- | --- | --- |
| Save: "save which game: " A to J; Escape leaves, then "Quit to DOS " on No (CA-20) | [ ] | [ ] |
| "Saving...Please Wait", then the Quit question; a second save works | [ ] | [ ] |
| Every tenth save asks the rule-book question; right answer saves; three misses end the game (CA-9) | [ ] | [ ] |
| `developer.skipCopyProtection` leaves the question out | [ ] | [ ] |
| After the question the camp menu is fully drawn | [ ] | [ ] |
