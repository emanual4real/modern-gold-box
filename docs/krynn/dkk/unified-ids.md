# One list of spell and effect ids for both games

Research, 2026-12-21. Nothing here is implemented. The user wants a single list
for both games, made just before phase 4 of [PLAN.md](../../PLAN.md) (user
decision, 2026-12-21).

Sources: `spellTbl`/`spellTable` and `spellNames` (`gdconsts.pas`), the handler
registration and handler descriptions (`effhndlr.pas`), and `c_effect.pas`.
Effects were matched by what the handler descriptions say they do, with the
code checked only for 91 and 113. Each match needs a code comparison before it
is relied on.

## Answer

A single list is practical. Use DKK's numbers as they are and give what only
CoK has new numbers above them. Both lists then fit in a byte.

| | Spells | Effects |
|---|---|---|
| Highest DKK number | 114 | 120 |
| CoK entries that need a new number | 12 | 32 |
| Highest unified number | 126 | 152 |

One list means one **identity** per number. Each game still keeps its own spell
table and rules, because the same spell can differ.

## Spells

CoK numbers 1-107 are the same spell at the same number in DKK, except:

- **CoK 56 Restoration is DKK 17.** DKK uses 56 for Death Spell.
- **CoK 36** (Animate Dead) has the same class and level in DKK but no name.
- The entries below, whose numbers DKK reused for other spells:

| Unified | CoK number | Spell |
|---:|---:|---|
| 115 | 2 | Curse |
| 116 | 4 | Cause Light Wounds |
| 117 | 7 | Protection from Good (cleric) |
| 118 | 17 | Protection from Good (mage) |
| 119 | 40 | Cause Disease |
| 120 | 53 | Protection from Good, 10' radius |
| 121 | 60 | unnamed item spell |
| 122 | 63 | unnamed item spell (reflect spell) |
| 123 | 66 | Cause Serious Wounds |
| 124 | 72 | Cause Critical Wounds |
| 125 | 90 | Animate Dead (druid table, level 5) |
| 126 | 98 | unnamed item spell |

DKK 108-114 are new spells and keep their numbers.

Among spells with the same name, range, duration, saving throw and casting time
match. These differ and stay in each game's own table: AI priority (46 spells),
camp targeting (1, 42, 45, 48, 50, 105, 107), combat targeting (27, and an
encoding that differs throughout), where Blink (45) can be cast, and the effect
of Dispel Evil (73: none in CoK, 34 in DKK).

## Effects

Most numbers already agree, including all the racial ones (18, 26, 47, 92, 94,
95). Some agree in behavior under different names: CoK's fire and cold
vulnerability (50, 54) are DKK's hot and cold Fire Shield.

**Same meaning, different number**

| Unified | CoK number | Meaning |
|---:|---:|---|
| 70 | 48 | Burns every adjacent creature (check the damage type) |

**Only in CoK**

| Unified | CoK number | Meaning |
|---:|---:|---|
| 121 | 2 | Curse (-1 attack, -5 morale) |
| 122 | 9 | Protection from Good |
| 123 | 13 | Revive as mad |
| 124 | 32 | Animate Dead transformation |
| 125 | 34 | Disease |
| 126 | 40 | Clear stinking cloud when it ends |
| 127 | 43 | Disease, Strength loss |
| 128 | 44 | Disease, hit point loss |
| 129 | 46 | Protection from Good, 10' |
| 130 | 56 | Renew invisibility |
| 131 | 57 | +2 attack and armor class |
| 132 | 58 | End of transformation |
| 133 | 59 | Cancel damage |
| 134 | 60 | Explode when it ends |
| 135 | 61 | Ring of fire resistance |
| 136 | 65 | Weak poison attack |
| 137 | 66 | Zap an adjacent enemy |
| 138 | 67 | Disarm the attacker |
| 139 | 70 | Leave an acid pool on falling |
| 140 | 74 | Random Dispel Magic |
| 141 | 75 | Dragon slayer weapon |
| 142 | 76 | Gate in dead allies |
| 143 | 80 | Drain an acid pool when it ends |
| 144 | 81 | Paralyzing strike without damage |
| 145 | 82 | Frighten all enemies |
| 146 | 87 | Slight poison attack |
| 147 | 100 | Half damage from slashing and piercing |
| 148 | 101 | Holy water vulnerability |
| 149 | 106 | Stunned |
| 150 | 108 | Lasting invisibility |
| 151 | 116 | Poison resistance |
| 152 | 119 | -1 attack |

**Needs a code comparison**

| CoK number | Question |
|---:|---|
| 40 | DKK has no handler at 40. How does DKK clear a stinking cloud? |
| 68 | CoK uses it for Feeblemind and for exploding creatures. DKK's Feeblemind is 61 |
| 93 | Both halve some weapons' damage, but test different `ITEMS` fields |
| 109 | DKK uses it for a used lay on hands. What does CoK use it for? |
| 110 | Both reset a daily cure ability, for knights in CoK and paladins in DKK |

Numbers without a handler can still be tested by number elsewhere. A sweep of
those uses is part of the work.

## A likely DKK source defect

DKK's spell table gives Feeblemind (93) effect 68, which is CoK's number for it.
DKK moved "feebleminded" to 61 and uses 68 for draining two levels, and
`SpellFeeblemind` (`magic.pas`, lines 2493-2513) calls effect 68's handler. Not
observed in the running game.

## Where the numbers live

| Place | Holds | Effect of one list |
|---|---|---|
| DKK original data | DKK numbers | None |
| CoK original data: items, scrolls, monsters, scripts | CoK numbers | Translate as each is read |
| CoK code in the port | CoK numbers; `KnownEffectIds` and bare literals | Renumber, keeping behavior |
| The port's CoK JSON saves | CoK numbers | Convert by save version, or start over |
| The CoK importer | Copies numbers | Needs no translation of its own |

## Suggested design

- One `SpellId` and one `EffectId` list, named, in `ModernGoldBox.Engine`.
- JSON saves store names rather than numbers, so a later game cannot shift them.
- Each original-format reader translates its game's numbers to the list. Nothing
  past the reader sees an original number.
- Do it before the first DKK code that uses a spell or effect, so shared rules
  are written once.

The smaller alternative is to leave each game's numbers alone and translate only
in the importer. It is much less work, but shared spell and effect code would
then need per-game numbers.
