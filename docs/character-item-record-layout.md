# Character and Item Record Layout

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

| Offset | Width | Pascal field(s) | Initial classification |
|---:|---:|---|---|
| 0 | 16 | `name` | Persistent Pascal string `[15]`. |
| 16 | 12 | `stats[0..5]` | Split: each `TStatPair` has base/current bytes. |
| 28 | 1 | `strExc` | Derived/recalculated. |
| 29 | 1 | `strExcBase` | Persistent. |
| 30 | 58 | `memorized[0..57]` | Persistent spell slots with pending bits. |
| 88 | 1 | `spellPrep` | Derived/recalculated. |
| 89 | 1 | `thac0Base` | Persistent. |
| 90 | 1 | `race` | Persistent. |
| 91 | 1 | `charClass` | Persistent. |
| 92 | 1 | `knightOrder` | Persistent. |
| 93 | 1 | `deity` | Persistent. |
| 94 | 1 | `robeOrder` | Persistent. |
| 95 | 1 | `levelBucket` | Derived/recalculated. |
| 96 | 2 | `age` | Persistent little-endian Word. |
| 98 | 1 | `hpMax` | Persistent. |
| 99 | 107 | `spellsKnown[1..107]` | Persistent. |
| 206 | 1 | `attackLevel` | Runtime-only. |
| 207 | 1 | `iconDimensions` | Persistent. |
| 208 | 5 | `saves[0..4]` | Derived/recalculated. |
| 213 | 1 | `movementBase` | Persistent. |
| 214 | 1 | `levelHighest` | Persistent. |
| 215 | 1 | `dualClassThreshold` | Persistent. |
| 216 | 1 | `drainedLevels` | Persistent. |
| 217 | 1 | `drainedHps` | Persistent. |
| 218 | 1 | `levelUndead` | Derived/recalculated. |
| 219 | 8 | `thiefSkills[1..8]` | Derived/recalculated. |
| 227 | 4 | `effects` | Pointer/reconstructed. Rebuild from `.SFX`. |
| 231 | 1 | `npc` | Persistent packed NPC/morale byte. |
| 232 | 1 | `modified` | Split/pending focused trace. |
| 233 | 2 | `modifiedTail` | Unknown/preserved bytes. |
| 235 | 14 | `coinsA[0..6]` | Persistent little-endian Words. |
| 249 | 8 | `classLevels[0..7]` | Persistent. |
| 257 | 8 | `classLevels2[0..7]` | Split/pending focused trace. |
| 265 | 1 | `gender` | Persistent. |
| 266 | 1 | `alignment` | Persistent. |
| 267 | 1 | `attacks` | Derived/recalculated. |
| 268 | 1 | `attacks2` | Derived/recalculated. |
| 269 | 2 | `unarmedRolls[1..2]` | Derived/recalculated. |
| 271 | 2 | `unarmedDice[1..2]` | Derived/recalculated. |
| 273 | 2 | `unarmedMod[1..2]` | Derived/recalculated signed bytes. |
| 275 | 1 | `acBase` | Persistent. |
| 276 | 1 | `useStrength` | Persistent. |
| 277 | 1 | `creatureId` | Persistent. |
| 278 | 4 | `experience` | Persistent little-endian signed LongInt. |
| 282 | 1 | `classMask` | Derived/recalculated. |
| 283 | 1 | `hpRolled` | Persistent. |
| 284 | 20 | `slots[0..3,1..5]` | Derived/recalculated. |
| 304 | 2 | `xpAward` | Persistent little-endian Word. |
| 306 | 1 | `xpBonusPerHp` | Persistent. |
| 307 | 2 | `xpBonusPerHpTail` | Unknown/preserved bytes. |
| 309 | 1 | `iconHead` | Persistent. |
| 310 | 1 | `iconBody` | Persistent. |
| 311 | 1 | `orderNumber` | Persistent. |
| 312 | 1 | `iconSize` | Persistent. |
| 313 | 6 | `iconColors[1..6]` | Persistent. |
| 319 | 1 | `charType` | Chosen Persistent; semantics still need tracing. |
| 320 | 1 | `targetFlags` | Runtime-only. |
| 321 | 1 | `targetFlagsTail` | Unknown/preserved byte. |
| 322 | 1 | `itemCount` | Derived from reconstructed inventory. |
| 323 | 4 | `itemsAddr` | Pointer/reconstructed. Rebuild from `.STF`. |
| 327 | 52 | `equipped[0..12]` | Thirteen pointer/reconstructed values. |
| 379 | 1 | `handsEquipped` | Derived/recalculated. |
| 380 | 1 | `saveBonus` | Derived/recalculated signed byte. |
| 381 | 2 | `encumbrance` | Derived/recalculated little-endian Word. |
| 383 | 4 | `next` | Pointer/reconstructed. Rebuild party links. |
| 387 | 4 | `combatAddr` | Pointer/reconstructed. Combat-session lifetime. |
| 391 | 1 | `magicResistance` | Split/pending focused trace. |
| 392 | 1 | `status` | Chosen Persistent, requires load-state validation. |
| 393 | 1 | `inPlay` | Runtime-only. |
| 394 | 1 | `hostile` | Runtime-only. |
| 395 | 1 | `quickfight` | Runtime-only/needs focused trace. |
| 396 | 1 | `thac0Adj` | Derived/recalculated. |
| 397 | 2 | `acCur[0..1]` | Derived/recalculated. |
| 399 | 2 | `curAtt[1..2]` | Derived/recalculated. |
| 401 | 2 | `curRolls[1..2]` | Derived/recalculated. |
| 403 | 2 | `curDice[1..2]` | Derived/recalculated. |
| 405 | 2 | `curMod[1..2]` | Derived/recalculated signed bytes. |
| 407 | 1 | `hpCur` | Persistent. |
| 408 | 1 | `movementCur` | Derived/recalculated. |

The final offset plus width is 409, matching `GDConsts.recordSizes[0]`.

## Verification plan

1. Implement bounded synthetic readers using these offsets.
2. Add a test that consumes and writes exactly 409/63 bytes.
3. Add a guard for every offset and field boundary.
4. Compare a disposable, user-supplied character record's size and only
   normalized field metadata when user acceptance is required.
5. If a historical Pascal toolchain becomes available, build a small probe that
   emits `SizeOf(TItemRec)` and `SizeOf(TCharRecord)` without copying any game
   data. Until then, `TItemRec`'s 63-byte size is source-derived.

