# `TCharRecord` Field Review

## How to use this table

Choose one primary classification for each field:

- **Persistent** — meaningful state that should survive save/load.
- **Runtime-only** — temporary state owned by a session, combat, or UI.
- **Derived/recalculated** — rebuild it from other state and rule tables.
- **Pointer/reconstructed** — do not store the Pascal address; rebuild the
  relationship or object reference.
- **Unknown/preserved bytes** — retain raw bytes until the meaning is established.
- **Split** — the Pascal field combines independent concepts that should become
  more than one C# field.

The **Suggested** column is provisional. Edit the **Your choice** column where
you disagree. “Low” or “Medium” confidence means source usage should be traced
more deeply before implementing the field.

The Pascal record is physically copied in full by `SaveChar` and `LoadChar`, so
these choices describe semantic ownership—not merely whether bytes appear in a
save file.

## Identity and character background

| Field | Pascal declaration | Information | Suggested | Your choice |
|---|---|---|---|---|
| `name` | `String[15]` | Character or creature display name and save-file stem source. | Persistent, High | `Persistent` |
| `race` | `ShortInt` | Race/table identifier used by character creation, limits, and rules. | Persistent, High | `Persistent` |
| `charClass` | `ShortInt` | Main class identity. Other class state also exists in `classLevels`. | Persistent, High | `Persistent` |
| `knightOrder` | `Byte` | Knight order: Crown, Sword, or Rose according to the source comment. | Persistent, High | `Persistent` |
| `deity` | `ShortInt` | Cleric patron/character deity identifier. | Persistent, High | `Persistent` |
| `robeOrder` | `Byte` | Robe/order value associated with character identity and display. | Persistent, Medium | `Persistent` |
| `gender` | `ShortInt` | Gender identifier used by age/ability limits and presentation text. | Persistent, High | `Persistent` |
| `alignment` | `ShortInt` | Alignment identifier used by rules and presentation. | Persistent, High | `Persistent` |
| `age` | `Word` | Character age. | Persistent, High | `Persistent` |
| `npc` | `Byte` | Packed NPC/out-of-party marker and morale information; `C_Npc` identifies its bit layout. | Persistent, High | `Persistent` |
| `creatureId` | `Byte` | Original creature definition ID for monsters. | Persistent, Medium | `Persistent` |
| `charType` | `Byte` | Additional character/creature type discriminator. Exact meanings still need all uses traced. | Unknown, Low | `Persistent` |

## Abilities, levels, and derived character statistics

| Field | Pascal declaration | Information | Suggested | Your choice |
|---|---|---|---|---|
| `stats` | `array[0..5] of TStatPair` | Each entry contains base and current Strength, Intelligence, Wisdom, Dexterity, Constitution, and Charisma. Base values are persistent; current values are recalculated/modified by effects. | Split, High | `Split` |
| `strExc` | `Byte` | Current exceptional Strength value used by calculations. | Derived/recalculated, Medium | `Derived/recalculated` |
| `strExcBase` | `Byte` | Base exceptional Strength value before temporary changes. | Persistent, High | `Persistent` |
| `thac0Base` | `Byte` | Base THAC0 value. | Persistent, High | `Persistent` |
| `levelBucket` | `Byte` | Knight-level bracket calculated as `(knight levels - 1) div 5 + 1`. | Derived/recalculated, High | `Derived/recalculated` |
| `hpMax` | `Byte` | Maximum hit points. Usually gameplay state, though class/level code may derive portions. | Persistent, High | `Persistent` |
| `attackLevel` | `Byte` | Sweep-attack budget according to the CbtActs source comment. | Runtime-only, High | `Runtime-only` |
| `saves` | `array[0..4] of Byte` | Five saving throws. `ClassCal.RecalcClassStats` rebuilds class-derived values. | Derived/recalculated, High | `Derived/recalculated` |
| `movementBase` | `Byte` | Base movement; character generation sets 12. | Persistent, High | `Persistent` |
| `levelHighest` | `ShortInt` | Highest current class/character level. Likely used as a compact rule input. | Persistent, Medium | `Persistent` |
| `dualClassThreshold` | `ShortInt` | Threshold/state used by dual-class progression. | Persistent, Medium | `Persistent` |
| `drainedLevels` | `Byte` | Levels lost to energy-drain effects. | Persistent, High | `Persistent` |
| `drainedHps` | `Byte` | Hit points lost with drained levels. | Persistent, High | `Persistent` |
| `levelUndead` | `ShortInt` | Undead-turning level/result state. | Derived/recalculated, Medium | `Derived/recalculated` |
| `thiefSkills` | `array[1..8] of Byte` | Eight thief skill values. `ClassCal.RecalcThiefSkills` can recompute them. | Derived/recalculated, High | `Derived/recalculated` |
| `classLevels` | `array[0..7] of ShortInt` | Levels in the eight class slots. | Persistent, High | `Persistent` |
| `classLevels2` | `array[0..7] of ShortInt` | Second class-level data set, likely progression/derived class state. Exact independent meaning needs focused tracing. | Split, Low | `Split` |
| `attacks` | `Byte` | Current primary attack count/rate after class, weapon, and effect calculations. | Derived/recalculated, High | `Derived/recalculated` |
| `attacks2` | `Byte` | Secondary attack count or rate. Used much less often than `attacks`. | Derived/recalculated, Medium | `Derived/recalculated` |
| `unarmedRolls` | `array[1..2] of Byte` | Unarmed damage roll count for two attack hands/forms. | Derived/recalculated, High | `Derived/recalculated` |
| `unarmedDice` | `array[1..2] of Byte` | Unarmed damage die size for two attack hands/forms. | Derived/recalculated, High | `Derived/recalculated` |
| `unarmedMod` | `array[1..2] of ShortInt` | Unarmed damage modifier for two attack hands/forms. | Derived/recalculated, High | `Derived/recalculated` |
| `acBase` | `Byte` | Base armor class; character generation sets `$32`. | Persistent, Medium | `Persistent` |
| `useStrength` | `Byte` | Flag controlling Strength contribution; generation sets it to 1. Meaning differs for generated creatures and players. | Persistent, Medium | `Persistent` |
| `classMask` | `Byte` | Derived class bitmask used with an item's class mask. | Derived/recalculated, High | `Derived/recalculated` |
| `hpRolled` | `Byte` | Hit points gained/rolled during progression. | Persistent, Medium | `Persistent` |
| `slots` | `array[0..3, 1..5] of Byte` | Spell slots for class paths and spell levels. Class calculations rebuild portions. | Derived/recalculated, High | `Derived/recalculated` |
| `saveBonus` | `ShortInt` | Saving-throw bonus currently attached to the creature after effects/equipment. | Derived/recalculated, Medium | `Derived/recalculated` |

## Spells and active effects

| Field | Pascal declaration | Information | Suggested | Your choice |
|---|---|---|---|---|
| `memorized` | `array[0..57] of Byte` | Spell IDs in 58 memorized slots; the high bit marks pending preparation in camp. | Persistent, High | `Persistent` |
| `spellPrep` | `ShortInt` | Signed cached/base spell-preparation time calculated by camp logic. | Derived/recalculated, High | `Derived/recalculated` |
| `spellsKnown` | `array[1..107] of Byte` | Per-spell known/learned flags or values. | Persistent, High | `Persistent` |
| `effects` | `PEffectRec` | Linked-list pointer to active effects. `.SFX` stores effect records; the pointer is rebuilt. | Pointer/reconstructed, High | `Pointer/reconstructed` |
| `magicResistance` | `Byte` | Magic-resistance percentage. Could be creature base data modified by rules. | Split, Medium | `Split` |

## Inventory, money, and encumbrance

| Field | Pascal declaration | Information | Suggested | Your choice |
|---|---|---|---|---|
| `coinsA` | `array[0..6] of Word` | Character coins for the seven money types. | Persistent, High | `Persistent` |
| `itemCount` | `Byte` | Number of inventory items; can be recalculated from the reconstructed item list. | Derived/recalculated, High | `Derived/recalculated` |
| `itemsAddr` | `PItemRec` | Process-local linked-list head. Items are loaded from `.STF`. | Pointer/reconstructed, High | `Pointer/reconstructed` |
| `equipped` | `array[0..12] of PItemRec` | Thirteen process-local pointers to equipped/readied items. Rebuild from item equipment state. | Pointer/reconstructed, High | `Pointer/reconstructed` |
| `handsEquipped` | `Byte` | Number/bits of occupied hands after equipment state is evaluated. | Derived/recalculated, High | `Derived/recalculated` |
| `encumbrance` | `Word` | Total carried weight, maintained by money/inventory operations. | Derived/recalculated, High | `Derived/recalculated` |

## Experience, reward, and modification metadata

| Field | Pascal declaration | Information | Suggested | Your choice |
|---|---|---|---|---|
| `experience` | `LongInt` | Accumulated experience. | Persistent, High | `Persistent` |
| `xpAward` | `Word` | Experience awarded by defeating this creature. | Persistent, High | `Persistent` |
| `xpBonusPerHp` | `Byte` | Additional XP per hit point for this creature. | Persistent, Medium | `Persistent` |
| `xpBonusPerHpTail` | `array[$133..$134] of Byte` | Tail bytes immediately following the XP bonus; no semantic name is assigned in source. | Unknown/preserved bytes, High | `Unknown/preserved bytes` |
| `modified` | `Byte` | Character modification flag set by character-generation workflows. It may be persistent save metadata or session-only edit state. | Split, Low | `Split` |
| `modifiedTail` | `array[$0E9..$0EA] of Byte` | Two unnamed bytes following `modified`. | Unknown/preserved bytes, High | `Unknown/preserved bytes` |

## Appearance and party presentation

| Field | Pascal declaration | Information | Suggested | Your choice |
|---|---|---|---|---|
| `iconDimensions` | `Byte` | Packed/icon dimensions used to load or position the character sprite. | Persistent, Medium | `Persistent` |
| `iconHead` | `Byte` | Head sprite identifier. | Persistent, High | `Persistent` |
| `iconBody` | `Byte` | Body sprite identifier. | Persistent, High | `Persistent` |
| `iconSize` | `Byte` | Combat icon size. | Persistent, Medium | `Persistent` |
| `iconColors` | `TIconColors` | Six saved character icon color bytes. | Persistent, High | `Persistent` |
| `orderNumber` | `Byte` | Character's party-order slot, rebuilt into party ordering. | Persistent, High | `Persistent` |

## Party, combat, and transient state

| Field | Pascal declaration | Information | Suggested | Your choice |
|---|---|---|---|---|
| `targetFlags` | `Byte` | Flags used by target selection/combat. | Runtime-only, High | `Runtime-only` |
| `targetFlagsTail` | `Byte` | Unnamed byte following target flags. It could be padding or related reserved state. | Unknown/preserved bytes, High | `Unknown/preserved bytes` |
| `next` | `PCharRecord` | Linked-list pointer to the next party/creature record. Party order is represented separately by order slots. | Pointer/reconstructed, High | `Pointer/reconstructed` |
| `combatAddr` | `PCombatRec` | Pointer to a separately allocated per-combat record. | Pointer/reconstructed, High | `Pointer/reconstructed` |
| `status` | `Byte` | Character/creature condition such as healthy, dead, or other source-defined states. | Persistent, High | `Persistent` |
| `inPlay` | `Byte` | Whether the creature is currently participating in an active scene/combat. | Runtime-only, High | `Runtime-only` |
| `hostile` | `ShortInt` | Current faction/hostility state. Encounter setup can set it. | Runtime-only, Medium | `Runtime-only` |
| `quickfight` | `Byte` | Quick-combat or automated-control flag. Whether it survives a save needs a focused trace. | Runtime-only, Low | `Runtime-only` |
| `thac0Adj` | `Byte` | Current THAC0 adjustment after character/combat modifiers. | Derived/recalculated, High | `Derived/recalculated` |
| `acCur` | `array[0..1] of Byte` | Current armor class from front and behind. `RecalcStats` and effects update it. | Derived/recalculated, High | `Derived/recalculated` |
| `curAtt` | `array[1..2] of Byte` | Current attack count/rate for two attack options. | Derived/recalculated, High | `Derived/recalculated` |
| `curRolls` | `array[1..2] of Byte` | Current damage roll count for two attack options. | Derived/recalculated, High | `Derived/recalculated` |
| `curDice` | `array[1..2] of Byte` | Current damage die size for two attack options. | Derived/recalculated, High | `Derived/recalculated` |
| `curMod` | `array[1..2] of ShortInt` | Current damage modifier for two attack options. | Derived/recalculated, High | `Derived/recalculated` |
| `hpCur` | `Byte` | Current hit points. This is important persistent gameplay state, despite also changing during combat. | Persistent, High | `Persistent` |
| `movementCur` | `Byte` | Current movement value after base values and modifiers. | Derived/recalculated, High | `Derived/recalculated` |

## Review checkpoints

- [ ] All 79 fields have a final selected classification.
- [ ] Every **Split** field has named replacement fields.
- [ ] Every **Pointer/reconstructed** field has a reconstruction source.
- [ ] Every **Derived/recalculated** field names its recalculation routine.
- [ ] Every **Unknown/preserved bytes** field has a documented opaque range.
- [ ] `hpCur`, `status`, `hostile`, `quickfight`, and `inPlay` are confirmed
      against save/reload scenarios.
- [ ] `classLevels2`, `modified`, `magicResistance`, and `charType` receive
      focused source-reference tracing because their proposed classifications
      currently have lower confidence.

