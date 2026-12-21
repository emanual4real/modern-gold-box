# Character and Item Records

Byte layout and field classification for `TItemRec` (63 bytes) and
`TCharRecord` (409 bytes), the records stored in `.WHO`/`.SAV`, `.STF`, and
monster DAX character files. The C# codecs are `CharacterRecordCodec` and
`ItemRecordCodec` in `ChampionsOfKrynn.Formats`; the domain split is in
[types-pas-mapping.md](./types-pas-mapping.md).

## Evidence and assumptions

This layout is derived from v1.2 source revision
`bc5b8679b5ba2b5effa686de2ae07143c7019812`.

Source facts:

- `types.pas` uses `{$A-}`, disabling record alignment.
- `TPC.CFG` also specifies `/$A-`.
- `Byte`, `ShortInt`, and `Char` are 1 byte.
- `Word` and 16-bit `Integer` are 2 bytes.
- `LongInt` and Turbo Pascal far pointers are 4 bytes.
- Turbo Pascal `String[N]` occupies `N + 1` bytes.
- A variant record occupies the maximum variant size.
- `GDConsts.recordSizes` declares character-file format records as 409 bytes.

Offsets below are zero-based. A pointer field is included in the raw legacy
record for compatibility, but its stored address has no domain meaning.

## Base-item table observation

`gameinit.pas:222-225` skips two bytes and requests 129 packed 16-byte rows;
it records the returned byte count without checking it. One user-supplied
`ITEMS` file measured 2,050 bytes (SHA-256
`7e584796e84b5e6eb521804f67da5eb28c18ad5e8bd064928364ee65ccd3fd1a`):
two bytes followed by 128 complete rows. This is a length observation for
that file, not proof of every row's semantics or other releases.

The reader accepts 128 or 129 rows and does not synthesize row 128 for the
shorter form. A 128-row file is indistinguishable by length from a 129-row
file truncated by one full row. Item type 128 therefore fails explicitly
against the observed shorter table; reference runtime handling of that row
remains unverified. Reproduce the measurement with `wc -c` and `sha256sum`
on the user-supplied `ITEMS` file; compare runtime behavior before claiming
full compatibility.

## `TItemRec`

Calculated packed size: **63 bytes**.

| Offset | Width | Pascal field | C# boundary meaning |
|---:|---:|---|---|
| 0 | 41 | `name` | Pascal string with 1-byte length and 40 payload bytes. |
| 41 | 1 | `inUse` | In-use flag. |
| 42 | 4 | `next` | Reconstructed pointer; never use as a persistent link. |
| 46 | 1 | `itemType` | Index into `baseItems[0..128]`. |
| 47 | 3 | `nameIds` | Three name/table IDs. |
| 50 | 1 | `plus` | Signed modifier. |
| 51 | 1 | `saveBonus` | Signed save bonus. |
| 52 | 1 | `equipped` | Equipment-state byte. |
| 53 | 1 | `unidMask` | Unidentified mask. |
| 54 | 1 | `cursed` | Curse flag/state. |
| 55 | 2 | `weight` | Little-endian weight. |
| 57 | 1 | `quantity` | Stack quantity. |
| 58 | 2 | `value` | Little-endian value. |
| 60 | 3 | variant: `charges`, `effect`, `special` | Normal item payload. |
| 60 | 3 | variant: `spells[1..3]` | Scroll payload. Same bytes as the normal variant. |

The character list routines also interpret offsets 0, 41, and 42 as a
list-node name, in-use flag, and next pointer, respectively.

## `TCharRecord`

Confirmed total size: **409 bytes**.

### Field classifications

Each field has one primary classification:

| Classification | Meaning | C# treatment |
|---|---|---|
| **Persistent** | Meaningful player/creature state that survives save and load and is not reconstructed from another source. | Model it in the domain `Character` and map it explicitly through the format DTO. |
| **Runtime-only** | Coordinates UI, combat, effects, or temporary activity while the process runs; no established long-term meaning. | Store it in the owning session, combat, or UI object. Preserve raw bytes only where the format requires them. |
| **Derived/recalculated** | Computed again from persistent inputs and rule tables, typically by `CharHlp.RecalcStats` or `ClassCal.RecalcClassStats`. | Recompute after load rather than trusting the stored byte; diagnose unexpected values where compatibility matters. |
| **Pointer/reconstructed** | A process-local Pascal address or linked-list link. | Never serialize the C# reference. Rebuild items from `.STF`, effects from `.SFX`, equipment from item state, party links from session order, and combat state from the combat session. |
| **Unknown/preserved bytes** | Meaning not established well enough to edit. | Retain as bounded opaque data in `CharacterRecordDto`; do not modify. |
| **Split** | One Pascal field combines independent concepts. | Model as more than one C# field. |

Cautions:

- **Serialized is not the same as persistent.** `SaveChar` writes the whole
  record, including pointer and runtime fields. `LoadChar` clears `itemsAddr`,
  `effects`, `combatAddr`, and `next`, then rebuilds inventory and effects
  from `.STF` and `.SFX`.
- A "current" field can still be persistent: `hpCur` is saved gameplay state
  even though combat also changes it.
- A recalculated field can still matter for normalized compatibility checks.
- Meanings below come from source comments and usage; "needs tracing" marks a
  classification with low confidence.

### Layout

| Offset | Width | Field | Pascal type | Classification | Meaning |
|---:|---:|---|---|---|---|
| 0 | 16 | `name` | `String[15]` | Persistent Pascal string `[15]`. | Character or creature display name and save-file stem source. |
| 16 | 12 | `stats[0..5]` | `array[0..5] of TStatPair` | Split: each `TStatPair` has base/current bytes. | Each entry contains base and current Strength, Intelligence, Wisdom, Dexterity, Constitution, and Charisma. Base values are persistent; current values are recalculated/modified by effects. |
| 28 | 1 | `strExc` | `Byte` | Derived/recalculated. | Current exceptional Strength value used by calculations. |
| 29 | 1 | `strExcBase` | `Byte` | Persistent. | Base exceptional Strength value before temporary changes. |
| 30 | 58 | `memorized[0..57]` | `array[0..57] of Byte` | Persistent spell slots with pending bits. | Spell IDs in 58 memorized slots; the high bit marks pending preparation in camp. |
| 88 | 1 | `spellPrep` | `ShortInt` | Derived/recalculated. | Signed cached/base spell-preparation time calculated by camp logic. |
| 89 | 1 | `thac0Base` | `Byte` | Persistent. | Base THAC0 value. |
| 90 | 1 | `race` | `ShortInt` | Persistent. | Race/table identifier used by character creation, limits, and rules. |
| 91 | 1 | `charClass` | `ShortInt` | Persistent. | Main class identity. Other class state also exists in `classLevels`. |
| 92 | 1 | `knightOrder` | `Byte` | Persistent. | Knight order: Crown, Sword, or Rose according to the source comment. |
| 93 | 1 | `deity` | `ShortInt` | Persistent. | Cleric patron/character deity identifier. |
| 94 | 1 | `robeOrder` | `Byte` | Persistent. | Robe/order value associated with character identity and display. |
| 95 | 1 | `levelBucket` | `Byte` | Derived/recalculated. | Knight-level bracket calculated as `(knight levels - 1) div 5 + 1`. |
| 96 | 2 | `age` | `Word` | Persistent little-endian Word. | Character age. |
| 98 | 1 | `hpMax` | `Byte` | Persistent. | Maximum hit points. Usually gameplay state, though class/level code may derive portions. |
| 99 | 107 | `spellsKnown[1..107]` | `array[1..107] of Byte` | Persistent. | Per-spell known/learned flags or values. |
| 206 | 1 | `attackLevel` | `Byte` | Runtime-only. | Sweep-attack budget according to the CbtActs source comment. |
| 207 | 1 | `iconDimensions` | `Byte` | Persistent. | Packed/icon dimensions used to load or position the character sprite. |
| 208 | 5 | `saves[0..4]` | `array[0..4] of Byte` | Derived/recalculated. | Five saving throws. `ClassCal.RecalcClassStats` rebuilds class-derived values. |
| 213 | 1 | `movementBase` | `Byte` | Persistent. | Base movement; character generation sets 12. |
| 214 | 1 | `levelHighest` | `ShortInt` | Persistent. | Highest current class/character level. Likely used as a compact rule input. |
| 215 | 1 | `dualClassThreshold` | `ShortInt` | Persistent. | Threshold/state used by dual-class progression. |
| 216 | 1 | `drainedLevels` | `Byte` | Persistent. | Levels lost to energy-drain effects. |
| 217 | 1 | `drainedHps` | `Byte` | Persistent. | Hit points lost with drained levels. |
| 218 | 1 | `levelUndead` | `ShortInt` | Derived/recalculated. | Undead-turning level/result state. |
| 219 | 8 | `thiefSkills[1..8]` | `array[1..8] of Byte` | Derived/recalculated. | Eight thief skill values. `ClassCal.RecalcThiefSkills` can recompute them. |
| 227 | 4 | `effects` | `PEffectRec` | Pointer/reconstructed. Rebuild from `.SFX`. | Linked-list pointer to active effects. `.SFX` stores effect records; the pointer is rebuilt. |
| 231 | 1 | `npc` | `Byte` | Persistent packed NPC/morale byte. | Packed NPC/out-of-party marker and morale information; `C_Npc` identifies its bit layout. |
| 232 | 1 | `modified` | `Byte` | Split/pending focused trace. | Character modification flag set by character-generation workflows. It may be persistent save metadata or session-only edit state. |
| 233 | 2 | `modifiedTail` | `array[$0E9..$0EA] of Byte` | Unknown/preserved bytes. | Two unnamed bytes following `modified`. |
| 235 | 14 | `coinsA[0..6]` | `array[0..6] of Word` | Persistent little-endian Words. | Character coins for the seven money types. |
| 249 | 8 | `classLevels[0..7]` | `array[0..7] of ShortInt` | Persistent. | Levels in the eight class slots. |
| 257 | 8 | `classLevels2[0..7]` | `array[0..7] of ShortInt` | Split/pending focused trace. | Second class-level data set, likely progression/derived class state. Exact independent meaning needs focused tracing. |
| 265 | 1 | `gender` | `ShortInt` | Persistent. | Gender identifier used by age/ability limits and presentation text. |
| 266 | 1 | `alignment` | `ShortInt` | Persistent. | Alignment identifier used by rules and presentation. |
| 267 | 1 | `attacks` | `Byte` | Derived/recalculated. | Current primary attack count/rate after class, weapon, and effect calculations. |
| 268 | 1 | `attacks2` | `Byte` | Derived/recalculated. | Secondary attack count or rate. Used much less often than `attacks`. |
| 269 | 2 | `unarmedRolls[1..2]` | `array[1..2] of Byte` | Derived/recalculated. | Unarmed damage roll count for two attack hands/forms. |
| 271 | 2 | `unarmedDice[1..2]` | `array[1..2] of Byte` | Derived/recalculated. | Unarmed damage die size for two attack hands/forms. |
| 273 | 2 | `unarmedMod[1..2]` | `array[1..2] of ShortInt` | Derived/recalculated signed bytes. | Unarmed damage modifier for two attack hands/forms. |
| 275 | 1 | `acBase` | `Byte` | Persistent. | Base armor class; character generation sets `$32`. |
| 276 | 1 | `useStrength` | `Byte` | Persistent. | Flag controlling Strength contribution; generation sets it to 1. Meaning differs for generated creatures and players. |
| 277 | 1 | `creatureId` | `Byte` | Persistent. | Original creature definition ID for monsters. |
| 278 | 4 | `experience` | `LongInt` | Persistent little-endian signed LongInt. | Accumulated experience. |
| 282 | 1 | `classMask` | `Byte` | Derived/recalculated. | Derived class bitmask used with an item's class mask. |
| 283 | 1 | `hpRolled` | `Byte` | Persistent. | Hit points gained/rolled during progression. |
| 284 | 20 | `slots[0..3,1..5]` | `array[0..3, 1..5] of Byte` | Derived/recalculated. | Spell slots for class paths and spell levels. Class calculations rebuild portions. |
| 304 | 2 | `xpAward` | `Word` | Persistent little-endian Word. | Experience awarded by defeating this creature. |
| 306 | 1 | `xpBonusPerHp` | `Byte` | Persistent. | Additional XP per hit point for this creature. |
| 307 | 2 | `xpBonusPerHpTail` | `array[$133..$134] of Byte` | Unknown/preserved bytes. | Tail bytes immediately following the XP bonus; no semantic name is assigned in source. |
| 309 | 1 | `iconHead` | `Byte` | Persistent. | Head sprite identifier. |
| 310 | 1 | `iconBody` | `Byte` | Persistent. | Body sprite identifier. |
| 311 | 1 | `orderNumber` | `Byte` | Persistent. | Character's party-order slot, rebuilt into party ordering. |
| 312 | 1 | `iconSize` | `Byte` | Persistent. | Combat icon size. |
| 313 | 6 | `iconColors[1..6]` | `TIconColors` | Persistent. | Six saved character icon color bytes. |
| 319 | 1 | `charType` | `Byte` | Chosen Persistent; semantics still need tracing. | Additional character/creature type discriminator. Exact meanings still need all uses traced. |
| 320 | 1 | `targetFlags` | `Byte` | Runtime-only. | Flags used by target selection/combat. |
| 321 | 1 | `targetFlagsTail` | `Byte` | Unknown/preserved byte. | Unnamed byte following target flags. It could be padding or related reserved state. |
| 322 | 1 | `itemCount` | `Byte` | Derived from reconstructed inventory. | Number of inventory items; can be recalculated from the reconstructed item list. |
| 323 | 4 | `itemsAddr` | `PItemRec` | Pointer/reconstructed. Rebuild from `.STF`. | Process-local linked-list head. Items are loaded from `.STF`. |
| 327 | 52 | `equipped[0..12]` | `array[0..12] of PItemRec` | Thirteen pointer/reconstructed values. | Thirteen process-local pointers to equipped/readied items. Rebuild from item equipment state. |
| 379 | 1 | `handsEquipped` | `Byte` | Derived/recalculated. | Number/bits of occupied hands after equipment state is evaluated. |
| 380 | 1 | `saveBonus` | `ShortInt` | Derived/recalculated signed byte. | Saving-throw bonus currently attached to the creature after effects/equipment. |
| 381 | 2 | `encumbrance` | `Word` | Derived/recalculated little-endian Word. | Total carried weight, maintained by money/inventory operations. |
| 383 | 4 | `next` | `PCharRecord` | Pointer/reconstructed. Rebuild party links. | Linked-list pointer to the next party/creature record. Party order is represented separately by order slots. |
| 387 | 4 | `combatAddr` | `PCombatRec` | Pointer/reconstructed. Combat-session lifetime. | Pointer to a separately allocated per-combat record. |
| 391 | 1 | `magicResistance` | `Byte` | Split/pending focused trace. | Magic-resistance percentage. Could be creature base data modified by rules. |
| 392 | 1 | `status` | `Byte` | Chosen Persistent, requires load-state validation. | Character/creature condition such as healthy, dead, or other source-defined states. |
| 393 | 1 | `inPlay` | `Byte` | Runtime-only. | Whether the creature is currently participating in an active scene/combat. |
| 394 | 1 | `hostile` | `ShortInt` | Runtime-only. | Current faction/hostility state. Encounter setup can set it. |
| 395 | 1 | `quickfight` | `Byte` | Runtime-only/needs focused trace. | Quick-combat or automated-control flag. Whether it survives a save needs a focused trace. |
| 396 | 1 | `thac0Adj` | `Byte` | Derived/recalculated. | Current THAC0 adjustment after character/combat modifiers. |
| 397 | 2 | `acCur[0..1]` | `array[0..1] of Byte` | Derived/recalculated. | Current armor class from front and behind. `RecalcStats` and effects update it. |
| 399 | 2 | `curAtt[1..2]` | `array[1..2] of Byte` | Derived/recalculated. | Current attack count/rate for two attack options. |
| 401 | 2 | `curRolls[1..2]` | `array[1..2] of Byte` | Derived/recalculated. | Current damage roll count for two attack options. |
| 403 | 2 | `curDice[1..2]` | `array[1..2] of Byte` | Derived/recalculated. | Current damage die size for two attack options. |
| 405 | 2 | `curMod[1..2]` | `array[1..2] of ShortInt` | Derived/recalculated signed bytes. | Current damage modifier for two attack options. |
| 407 | 1 | `hpCur` | `Byte` | Persistent. | Current hit points. This is important persistent gameplay state, despite also changing during combat. |
| 408 | 1 | `movementCur` | `Byte` | Derived/recalculated. | Current movement value after base values and modifiers. |

The final offset plus width is 409, matching `GDConsts.recordSizes[0]`.

## Open questions

These classifications were chosen with low confidence and still need their
writes, reads, save/load use, and recalculation traced through the source:

- `classLevels2`, `modified`, and `magicResistance` (classified **Split**
  without named replacement fields);
- `charType` (chosen **Persistent**; meaning unknown);
- `quickfight` (chosen **Runtime-only**; save survival unconfirmed);
- `hpCur`, `status`, `hostile`, and `inPlay` against save/reload scenarios.

## Verification

Synthetic codec tests (`CharacterRecordCodecTests`, `ItemRecordCodecTests`)
consume and write exactly 409 and 63 bytes and check field offsets.

Not yet done: the exact Turbo Pascal 6.0 toolchain is now available (see
[M0 toolchain probe](../../../../evidence/m0-toolchain-probe.md)), so a small probe
emitting `SizeOf(TItemRec)` and `SizeOf(TCharRecord)` can confirm both sizes
without copying game data. Until then `TItemRec`'s 63-byte size is
source-derived. Compare a disposable, user-supplied record's size and
normalized field metadata only when user acceptance requires it.
