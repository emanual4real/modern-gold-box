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

**Compared 2026-12-21** (handlers in `effhndlr.pas` of both games)

| CoK number | Result |
|---:|---|
| 40 | **Only in CoK.** Its handler (`EffClearStinkingCloud`, `effhndlr.pas:227`) clears a cloud when the effect ends. DKK has no handler at 40 (`EffNoneB`); its clouds are `TCloudNode` records with a countdown (`magic.pas:1640-1665`, `FxEngine.CountDownAreaEffects`). Stays unified 126. |
| 68 | **CoK 68 is Feeblemind, DKK 61.** CoK's constant `FEEBLEMINDED = 68` has the handler `EffQueueExplosion` (`effhndlr.pas:2189`), which queues a creature that is out of play as exploded; CoK's exploding creatures use the same number. DKK keeps `FEEBLEMINDED = 61` and uses 68 for `DRAIN_TWO`. Translate CoK 68 to unified 61 and keep CoK's handler in CoK's rules. DKK 68 stays 68. |
| 93 | **Same number, same meaning, different test.** Both halve a weapon's damage; CoK tests `defenseFlags and $81` (`effhndlr.pas:1903`), DKK tests the weapon class is 0 or 1 (`effhndlr.pas:1597-1603`). Each game keeps its test. |
| 109 | **Same.** Both handlers do nothing (CoK `EffNoneC`, DKK `EffLayOnHandsUsed`); the effect is only a marker for a used daily ability. |
| 110 | **Same.** Knight's level bucket in CoK, paladin's cure-disease uses in DKK, both one per five levels; the class differs, the effect is one "reset daily uses". |

So CoK 68 becomes 61 in the translation, and CoK's own 61 (ring of fire
resistance) is 135 as listed above. No other new numbers.

Numbers without a handler can still be tested by number elsewhere.

**Sweep for ids without a handler** (2026-12-21, by script over the `.pas`
files, so it only finds the call shapes it looks for):

- Named ids (`C_Effect.X`) used with no handler: none in CoK; DKK has three,
  `STORED_FIREBALL` (78), `GAZE_CHARM` (81) and `BREATH_BOLT` (85), which are
  tags for other code (`fxengine.pas`, `magic.pas`).
- Numeric ids in `AddEffect`, `RemoveEffect`, `TriggerEffect`, `HasEffect` and
  `.id =` with no handler: CoK 4, 6, 78, 83, 84, 85, 90 and 104 (`fxengine.pas`,
  `magic.pas`, `effhndlr.pas`); DKK 90, 100 and 104 (`fxengine.pas`). These
  must be checked by hand when the list is written, since a number the
  translation does not name would be lost.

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

## Where the list is now

`ModernGoldBox.Engine.Magic.SpellKind` and `EffectKind` hold the shared
numbers and names, written by `tools/generate_unified_ids.py` from the tables
above and the Pascal constants and `spellNames`. DKK's numbers are the
shared numbers. `ChampionsOfKrynn.Core.Magic.ChampionsMagicIds` translates
CoK's numbers both ways. DKK numbers need no translation.

Names: spells come from DKK's `c_spell.pas` and `spellNames`, effects from
`c_effect.pas`; effects with no name there are `EffectN` until someone reads
their handler. The two existing CoK types, `SpellId` and `EffectId`, still wrap
CoK's own numbers; moving CoK onto the list is the next step.
