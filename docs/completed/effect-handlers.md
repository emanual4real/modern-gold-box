# Effect handlers: completed

Related: [pending](../pending/effect-handlers.md), [catalog](../reference/effect-handlers.md).

15 routines of `effhndlr.pas` are **Implemented**. "Empty handler" rows in the
[catalog](../reference/effect-handlers.md) only preserve the effect node.

Statuses come from the `effhndlr` rows of the
[routine mapping](../pascal-routine-mapping.csv), which holds the full notes,
tests and source lines. The rows were not re-audited against the C# code when
this list was written. No row is **Verified**.

| ID | Handler | C# owner |
|---|---|---|
| 5, 19, 24, 92 | `EffNone` | `Generic no-op known IDs` |
| 16 | `EffReadMagic` | `KnownEffectIds.ReadMagic` |
| 55 | `EffPoisoned` | `KnownEffectIds.Poisoned` |
| 75 | `EffDragonSlayer` | `EffectModifierService.GetModifier` |
| 94 | `EffConSpellSave` | `EffectModifierService` |
| 101 | `EffHolyWater` | `CombatDefenderDamageEffectService` |
| 102 | `EffNoneB` | `KnownEffectIds.NoneB` |
| 105 | `EffRangerDamageBonus` | `EffectModifierService.ModifyWeaponDamage` |
| 106 | `EffEndActions` | `CombatEffectLifecycleService` |
| 109 | `EffNoneC` | `KnownEffectIds.GenericNoOpOneHundredNine` |
| 114 | `EffDragonlance` | `EffectModifierService.ModifyWeaponDamage` |
| 115 | `EffTypeDamageBonus` | `EffectModifierService.ModifyWeaponDamage` |
| 116 | `EffPoisonResistance` | `KnownEffectIds.PoisonResistance` |
| – | `AddEffectIfNoLock` | `Character.AddEffectIfNoLock` |
| – | `PoisonTarget` | `CombatPoisonTarget` |
