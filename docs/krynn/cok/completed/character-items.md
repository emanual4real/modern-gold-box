# Character, items and stats: completed

Related: [pending](../pending/character-items.md).

Scope: `chargen.pas`, `classcal.pas`, `viewchar.pas`, `charhlp.pas`,
`money.pas` and the ability recalculation in `fxengine.pas`. Shops and temples
have their own documents ([shop](../shop.md), [temple](../temple.md)).

Statuses come from the [routine mapping](../pascal-routine-mapping.csv), which
holds the full notes, tests and source lines. They were not re-audited against
the C# code when this list was written. The C# owner shown is the first one in
the mapping. No row is **Verified**.

## Character creation and party management

| Routine | What it does | C# owner |
|---|---|---|
| `chargen.SetDefaultIcon` | Default icon | `CharacterIconRules` |

## Classes, progression and training

| Routine | What it does | C# owner |
|---|---|---|
| `chargen.TrainingMenu` | Training and level-up | `CharacterTrainingService` |
| `chargen.RollFirstLevelHp` | First-level hit points | `CharacterHitPointRules.RollLevelHitPoints` |
| `chargen.ConHpBonus` | Constitution HP bonus | `CharacterHitPointRules.ConstitutionBonus` |
| `chargen.ClassConHpBonus` | Per-class Constitution bonus | `CharacterHitPointRules.ClassConstitutionBonus` |
| `chargen.HpMinimum` | HP minimum | `CharacterHitPointRules.Minimum` |
| `chargen.HpMaximum` | HP maximum | `CharacterHitPointRules.Maximum` |
| `chargen.InitStartingMoney` | Knight starting equipment | `KnightStartingEquipmentService` |
| `chargen.AdvanceKnightOrder` | Change knight order | `KnightPromotionService` |
| `classcal.RecalcClassStats` | THAC0, attacks, saves, slots | `CharacterDerivedStatCalculator` |
| `classcal.RecalcClericSlots` | Cleric slots | `CharacterDerivedStatCalculator` |
| `classcal.RecalcSpellSlots` | Spell slots and known spells for every caster | `CharacterDerivedStatCalculator` |
| `classcal.RecalcSaves` | Saving throws | `CharacterDerivedStatCalculator` |
| `classcal.RecalcThiefSkills` | Thief skills | `ThiefSkillCalculator` |
| `classcal.FirstEarlierClass` | Dual-class helper | `ClassSelectionRules.FirstEarlierClass` |
| `classcal.FirstCurrentClass` | Dual-class helper | `ClassSelectionRules.FirstCurrentClass` |
| `classcal.CurrentDualClassLevel` | Dual-class helper | `ClassSelectionRules.CurrentDualClassLevel` |
| `classcal.EarlierClassActive` | Dual-class helper | `CharacterProgression.EarlierClassActive` |

## Ability scores and derived statistics

| Routine | What it does | C# owner |
|---|---|---|
| `fxengine.RecalcAbility` | Ability scores with effects and items | `AbilityRecalculationService` |
| `fxengine.StatBonus` | Constitution hit-point bonus | `AbilityRecalculationService` |
| `charhlp.TranslatedStrength` | Exceptional strength scale | `CharacterCombatAdjustments.TranslatedStrength` |
| `charhlp.StrToHitAdjust` | Strength to hit | `CharacterCombatAdjustments.StrengthToHit` |
| `charhlp.StrDamageAdjust` | Strength damage | `CharacterCombatAdjustments.StrengthDamage` |
| `charhlp.DexMissileAdjust` | Dexterity missile bonus | `CharacterCombatAdjustments.DexterityMissile` |
| `charhlp.DexterityArmorAdjustment` | Dexterity armor bonus | `CharacterCombatAdjustments.DexterityArmor` |
| `charhlp.WeaponAdjust` | Weapon adjustment | `WeaponAdjustmentService` |
| `charhlp.ArmorMoveAdjust` | Armor movement | `MovementAdjustmentService.AdjustArmor` |
| `charhlp.AddItemArmorAdjust` | Item armor bonus | `ArmorAdjustments` |
| `charhlp.EncumbranceAdjust` | Encumbrance movement | `MovementAdjustmentService.AdjustEncumbrance` |
| `charhlp.WeightAllowance` | Weight allowance | `MoneyRules.WeightAllowance` |
| `charhlp.ClassSuborderIndex` | Robe/order index | `ClassSuborderRules` |
| `charhlp.HasEffect` | Effect lookup | `Character.HasEffect` |
| `charhlp.RecalcStats` | Recalculate from equipment | `EquipmentRecalculationService` (skipped without an item catalog: PORT DEFECT) |

## Items and equipment

| Routine | What it does | C# owner |
|---|---|---|
| `viewchar.HalveItem` | Halve a stack | `ItemInventoryService` |
| `viewchar.JoinItem` | Join stacks | `ItemInventoryService`. CoK override (2026-12-21): weight is not compared (the source requires equal weight); the merged stack keeps the chosen item's weight and value. PORT DEFECT |
| `viewchar.CannotCarryItem` | Carry check | `ItemInventoryService` |
| `charhlp.RemoveItem` | Remove an item | `ItemInventoryService` |
| `charhlp.AddItemCopy` | Add an item copy | `ItemInventoryService.AddCopy` |
| `charhlp.HasRangedWeapon` | Ranged weapon test | `ReadiedItemQuery.HasRangedWeapon` |
| `charhlp.HasThrowableWeapon` | Thrown weapon test | `ReadiedItemQuery.HasThrowableWeapon` |
| `charhlp.FindDamagingRangedWeapon` | Ammunition selection | `ReadiedItemQuery` |
| `charhlp.HasReadiedHoopak` | Hoopak test | `ReadiedItemQuery.HasReadiedHoopak` |
| `viewchar.ToggleItemEffect` (combat removal) | Run the handler of every special effect an unreadied item grants | The shared effect engine, through `Character.CombatRemovalHandler`; camp and post-combat removal is pending |

## Money and treasure

| Routine | What it does | C# owner |
|---|---|---|
| `money.PoolMoney` | Pool | `PartyMoneyService.Pool` |
| `money.ShareMoney` | Share | `PartyMoneyService.Share` |
| `money.TradeMoney` | Trade | `PartyMoneyService.Trade` |
| `money.DropMoney` | Drop | `PartyMoneyService.Drop` |
| `money.TakeMoney` | Take | `PartyMoneyService.Take` |
| `money.GiveSteel` | Give steel | `PartyMoneyService.GiveSteel` |
| `money.CountPoolers` | Count pool members | `PartyMoneyService.CountPoolers` |
| `money.CheckOverload` | Overload check | `MoneyRules.CheckOverload` |
| `money.CarryingCapacity` | Carrying capacity | `MoneyRules.CarryingCapacity` |
| `money.AddWeight` | Add coin weight | `PartyMoneyService` |
| `money.RemoveWeight` | Remove coin weight | `PartyMoneyService` |
| `money.ParseMoneyType` | Coin type parsing | `MoneyTypeParser` |
| `money.SetCreatureCoinsInSteel` | Coin total | `MoneyRules.CoinsInSteel` |
| `money.SetTreasureCoinsInSteel` | Treasure total | `MoneyRules.CoinsInSteel` |
| `money.CoinValueInSteel` | Coin value | `MoneyRules.CoinValueInSteel` |
| `money.DetermineTreasure` | Is there treasure | `MoneyRules.DetermineTreasure` |
| `money.RandomBonus` | Random plus | `MoneyRules.RandomBonus` |
| `money.GenerateRandomItem` | Random item | `RandomItemGenerator` |
| `viewchar.CreatureCoinValueInSteel` | Character's coin value | `MoneyRules.CoinValueInSteel` |

## Character sheet, spells and paladin abilities

| Routine | What it does | C# owner |
|---|---|---|
| `viewchar.PrintStat` | Ability line | `CharacterSheetBuilder` |
| `viewchar.PrintMoney` | Money lines | `CharacterSheetBuilder` |
| `viewchar.RightAlignField` | Field alignment | `CharacterSheetBuilder.RightAlign` |
| `viewchar.CanHeal` | Lay on hands availability (always false in this release) | `PaladinCharacterService` |
| `viewchar.CanCure` | Cure disease availability (always false in this release) | `PaladinCharacterService` |
| `viewchar.PaladinLayOnHands` | Lay on hands | `PaladinCharacterService` |
| `viewchar.PaladinCureDisease` | Cure disease | `PaladinCharacterService` |

## Shared combat and roster helpers (charhlp.pas)

| Routine | What it does | C# owner |
|---|---|---|
| `charhlp.IsHelpless` | Helpless test | `Character.IsHelpless` |
| `charhlp.RemoveSpell` | Remove a memorized spell | `SpellbookState.RemoveFirstMemorized` |
| `charhlp.AnnounceHealStatus` | Healing message | `CombatSpellEffectDispatcher.DispatchHealing` |
| `charhlp.EnemyTeam` | Enemy side | `CombatTeamRules.Enemy` |
| `charhlp.CountTeams` | Count sides | `CombatTeamRules.Count` |
| `charhlp.EndActions` | End actions | `CombatantState.EndActions` |
| `charhlp.DirTowardTarget` | Direction to target | `CombatGeometry.DirectionToward` |

## Shared display helpers (charhlp.pas)

| Routine | What it does | C# owner |
|---|---|---|
| `charhlp.PrintArmorClass` | AC text | `CombatCreatureInfoLayout.ArmorClassText` |

## Not applicable

No .NET equivalent is needed: `money.PrimeMoney`, `viewchar.PrimeViewChar`.
