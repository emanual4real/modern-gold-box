# One list of spell and effect ids for both games

Research, 2026-12-21. Nothing here is implemented. The user wants a single list
for both games, made just before phase 4 of the former project plan (user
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
| Highest unified number | 126 | 154 |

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
| 153 | 121 (port) | Invisible to animals: DQK's effect 69, added by spell 80 (decided 2026-12-25) |
| 154 | 68 | Explodes a downed creature (`EffQueueExplosion`) |
| 156 | 6 | Cold breath, one use (`EffDragonBreath`; DKK's 6 is Entangled) |
| 157 | 83 | Cold breath, three uses (DKK's 83 is resist cold and electricity) |
| 158 | 84 | Poison breath (DKK's 84 is regenerate three) |

Until 2026-12-26 these three shared DKK's numbers, so a creature entangled by the
spell could breathe cold, and a cold dragon counted as entangled (no free
attacks). CoK's Entangle (MG-1) now uses the port's CoK number 125, listed under
condition 7 and in the effects that end at 0 hit points.

Since 2026-12-25 CoK 68 is unified 154, not 61: Feeblemind (61) has DQK's rule,
and CoK's exploding creatures must not get it. CoK spell 93 adds 61 under the
port's CoK number 122. This replaces the "CoK 68 becomes 61" note below.

The port also gives unified 13 (Magically Highlighted, DQK's Faerie Fire effect)
the CoK number 120. CoK's source and data use neither 120 nor 121.

**Compared 2026-12-21** (handlers in `effhndlr.pas` of both games)

| CoK number | Result |
|---:|---|
| 40 | **Only in CoK.** Its handler (`EffClearStinkingCloud`, `effhndlr.pas:227`) clears a cloud when the effect ends. DKK has no handler at 40 (`EffNoneB`); its clouds are `TCloudNode` records with a countdown (`magic.pas:1640-1665`, `FxEngine.CountDownAreaEffects`). Stays unified 126. |
| 68 | **CoK 68 is Feeblemind, DKK 61.** CoK's constant `FEEBLEMINDED = 68` has the handler `EffQueueExplosion` (`effhndlr.pas:2189`), which queues a creature that is out of play as exploded; CoK's exploding creatures use the same number. DKK keeps `FEEBLEMINDED = 61` and uses 68 for `DRAIN_TWO`. Translate CoK 68 to unified 61 and keep CoK's handler in CoK's rules. DKK 68 stays 68. |
| 93 | **Same number, same meaning, different test.** Both halve a weapon's damage; CoK tests `defenseFlags and $81` (`effhndlr.pas:1903`), DKK tests the weapon class is 0 or 1 (`effhndlr.pas:1597-1603`). Each game keeps its test. |
| 109 | **Same.** Both handlers do nothing (CoK `EffNoneC`, DKK `EffLayOnHandsUsed`); the effect is only a marker for a used daily ability. |
| 110 | **Same.** Knight's level bucket in CoK, paladin's cure-disease uses in DKK, both one per five levels; the class differs, the effect is one "reset daily uses". |

CoK's 4 is a monster's blinding breath or energy bolt, so it has its own number, 155; 4 is DKK's Dispelling Evil.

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
| CoK code in the port | Kinds (`SpellId`, `EffectId`); `ChampionsNumber` where the Pascal tests or indexes by number | Done 2026-12-22 |
| The port's CoK JSON saves | Names of the kinds (version 2) | Done; version 1 is converted on load (`KrynnSaveUpgrades`) |
| The CoK importer | Writes back CoK's number for each name | See "Import" below |

## Suggested design

- One `SpellId` and one `EffectId` list, named, in `ModernGoldBox.Core`.
- JSON saves store names rather than numbers, so a later game cannot shift them.
- Each original-format reader translates its game's numbers to the list. Nothing
  past the reader sees an original number.
- Do it before the first DKK code that uses a spell or effect, so shared rules
  are written once.

The smaller alternative is to leave each game's numbers alone and translate only
in the importer. It is much less work, but shared spell and effect code would
then need per-game numbers.

## Where the list is now

`ModernGoldBox.Core.Magic.SpellKind` and `EffectKind` hold the shared
numbers and names, written by `tools/generate_unified_ids.py` from the tables
above and the Pascal constants and `spellNames`. DKK's numbers are the
shared numbers. `ChampionsOfKrynn.Core.Magic.ChampionsMagicIds` translates
CoK's numbers both ways. DKK numbers need no translation.

Since 2026-12-23 the list is the Gold Box spell list, which other games
share. Numbers 101 to 107 are the cleric deity gifts, which only the Krynn
games have. They are not in `SpellKind`; `Krynn.Core.Spells.KrynnSpells`
defines them as `SpellKind` constants with the same numbers, and the saves
still write them by name (`KrynnMagicNames`).

Names: spells come from DKK's `c_spell.pas` and `spellNames`, effects from
`c_effect.pas`; effects with no name there are `EffectN` until someone reads
their handler.

## How CoK uses it (done 2026-12-22)

- `SpellId(SpellKind Kind)` and `EffectId(EffectKind Kind)` in
  `ChampionsOfKrynn.Core.Magic`. `FromChampions(byte)` reads a CoK number;
  `ChampionsNumber` gives it back. A number the game does not use (above 107
  for spells, 119 for effects) reads as `None`.
- Original records, scripts and the developer commands translate with
  `FromChampions`. The spell table's `Effect` column is an `EffectKind`.
- **Item bytes stay numbers.** `StandardItemData.Effect` is the record's raw
  `effect` byte, which the source reads three ways (effect, spell and bit 7
  "pending scribe", alignment mask; `combatai.pas:225, 736-738`). The three
  random-item spells are `ScrollSpell`s, with the pending bit as a flag.
- **Saves.** Version 2 of the character file and the slot save writes the name
  of each spell and effect. The JSON item `effect` byte is still a number.
  `SaveEnvelope.Read` takes an optional `upgrade` function; CoK's converts the
  version 1 numbers by finding each character (`identity`, `spells`, `effects`)
  anywhere in the file.

## Import

DKK's `LoadChar` copies the CoK bytes unchanged (`saveload.pas`, lines
466-470 and 523-546), so a CoK Curse spell (2) arrives as DKK's spell 2 and a
CoK Restoration (56) as DKK's Death Spell. That is a source defect.

User decision, 2026-12-22: the import translates through the shared list
(`ChampionsCharacterImporter`, marked `PORT DEFECT`). The shared numbers are
DKK's, so a spell or effect DKK has keeps its meaning (CoK's Restoration
becomes 17, CoK's Feeblemind effect becomes 61). The 12 CoK-only spells and 32
CoK-only effects have no DKK number: they are dropped and named in the
character's changes report. A standard item's `effect` byte is translated by
what the special byte makes of it (2026-12-31): a spell below $80, an effect
for a worn item of kind 0 or 2, and otherwise copied (an ability, a strength or
an alignment). An item with a power DKK does not have loses it (effect and
special 0) and is reported.

## Dark Queen of Krynn (looked at 2026-12-22, not planned)

User decision, 2026-12-22: keep DKK's numbers as the base and ignore *The Dark
Queen of Krynn* for now. What the look found, for when it is taken up
(`origin source/dark-queen-of-krynn/src/c/spelltab.c`):

- 137 named spells in ids 1-141. It has every CoK and DKK spell except CoK's
  Animate Dead, and adds Meteor Swarm, Power Word Kill and Monster Summoning
  (level 9 mage), Blade Barrier, Energy Drain, Destruction, Hold Animal and
  Protection from Fire, plus item "spells" at 127-137.
- Its numbering is a third scheme: it matches CoK's in 83 of ids 1-107 and
  DKK's in 76 of ids 1-114. It would need its own mapping table, like CoK's.
- Adding it means about 20 new `SpellKind` entries (roughly 146 in all, still a
  byte) and a table; CoK and DKK mappings do not change. Its effect ids have
  not been compared.

## Pool of Radiance (2026-12-29)

Pool of Radiance keeps its characters' effects under these numbers too. Its
spells 1 to 56 are Champions of Krynn's numbers. An effect that is the same in
kind as a Krynn one takes that number, and Pool of Radiance registers its own
rule where its `OVL12.PAS` handler differs; effects only it has are numbered
from 159. `PoolOfRadiance.Core.Magic.PoolMagicIds` translates both ways, and is
written by `tools/generate_unified_ids.py` from its `POR_SHARED` and `POR_ONLY`
tables. Its character-record and monster readers translate as they read; an
item's three effect bytes keep the game's numbers.
