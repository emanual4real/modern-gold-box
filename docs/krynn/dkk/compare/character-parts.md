# Character parts: CoK and DKK compared (2026-12-23)

Compared the Pascal records (`champions-of-krynn/src/types.pas` TCharRecord, TItemRec, TEffectRec; `death-knights-of-krynn/src/types.pas`
TCharacter, TItem, TEffect, TStatPair, TSpellBlock) and the C# types of both games, to decide which character parts can be shared in
`Krynn.Core`.

| Part | Pascal | C# today | Result |
|---|---|---|---|
| Ability score | `TStatPair`: base, cur (two bytes) in both | CoK record, DKK class | **Shared**: `Krynn.Core.Characters.AbilityScore` (mutable, `Clone()`). |
| Effect | CoK `TEffectRec` (id, duration Word, strength, onRemove) and DKK `TEffect` have the same four fields | CoK `ActiveEffect` uses a typed `EffectId` (`EffectKind` enum); DKK `Effect` a raw byte | Not shared. The record shape is the same, but CoK models the id as a game enum with handlers keyed on it (41 files use `ActiveEffect`). Sharing needs a decision on a common effect id type (see `../unified-ids.md`); until then each game keeps its own. |
| Item | `TItemRec` / `TItem`: same fields (name, type, nameIds, plus, saveBonus, equipped, unidentified mask, cursed, weight, quantity, value, then charges/effect/special or three scroll spells) | CoK `Item` is a domain class (`ItemId`, `ItemTypeId`, `ItemVariant`, init-only members); DKK `Item` a flat class | Not shared. A shared flat item would replace CoK's variants and ids across its item, shop and equipment code, which is a CoK redesign and not a move. DKK scroll spells carry a pending bit 7 (`ScrollSpell`), CoK's scroll data does not. |
| Money | CoK `coinsA`: 7 word coins (silver, copper, bronze, platinum, steel, gems, jewelry); DKK `coins[4..6]`: steel, gems, jewelry | CoK 7 `long` coins, DKK 3 `ushort` | Differs. Shared rules already use `IMoneyHolder` (`PartyMoneyRules`). |
| Hit points | CoK `hpMax`, `hpRolled`, drained fields; DKK `maxHitPoints`, `oldMaxHitPoints`, `baseMaxHitPoints`, `hpRolled` | CoK fields on `Character` and `CharacterProgression`; DKK `HitPoints` part | Differs: different field sets. |
| Progression | CoK `levelBucket`, `dualClassThreshold`, `drainedLevels`, `drainedHps`, `classLevels2`; DKK `oldLevels`, `oldExperience`, `levelUpReady` | CoK `CharacterProgression`; DKK `Progression` | Differs: different field sets. |
| Spell block | CoK `memorized[0..57]`, `spellsKnown[1..107]`, `slots[0..3,1..5]`; DKK `memorized[0..73]`, `known[1..114]`, `slots[0..3,1..8]` | CoK `SpellbookState`; DKK `SpellBlock` | Differs: other sizes. |

Decision (user, 2026-12-23): share what matches. Only the ability score matches in both records and both C# models. The rest stays per
game; the shared rules reach them through interfaces (`IMoneyHolder`, `ISavingThrower`, `ICasterLevelSubject`).

Deferred 2026-12-23 (user), a future TODO to do probably before Pools of Radiance: a common effect id type (so `Effect` could be shared) and whether CoK's item model should become the
flat part. Neither is needed by a shared rule today.
