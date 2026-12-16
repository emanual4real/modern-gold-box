# Effect handlers: pending work

Related: [completed](../completed/effect-handlers.md), [catalog](../reference/effect-handlers.md), [removal handlers](effect-on-remove.md).

96 routines of `effhndlr.pas` are **Partial**. The C# owner shown is the first
one in the mapping.

Statuses come from the `effhndlr` rows of the
[routine mapping](../pascal-routine-mapping.csv), which holds the full notes,
tests and source lines. The rows were not re-audited against the C# code when
this list was written. No row is **Verified**.

| ID | Handler | C# owner | Missing |
|---|---|---|---|
| 1 | `EffBless` | `EffectModifierService` | Shared attack-roll scratch |
| 2 | `EffCurse` | `EffectModifierService` | Shared attack-roll scratch |
| 3 | `EffSticksToSnakes` | `CombatEffectConditionService` | Flash animation |
| 7 | `EffSetAttackDamage` | `EffectModifierService.GetSetAttackDamageReplacement` | Complete item-plus sourcing and target setup |
| 8, 45 | `EffProtEvil` | `EffectModifierService` | Combined-call scratch |
| 9, 46 | `EffProtGood` | `EffectModifierService` | Combined-call scratch |
| 10 | `EffResistCold` | `EffectModifierService` | Handler timing, duplicate dispatch, byte scratch state |
| 11 | `EffCharm` | `EffectHandlerDispatcher` | Side and Target sync from conditions 15/19 and on removal; morale is per character (PORT DEFECT) |
| 12, 38 | `EffStrengthBonus` | `StrengthRecalculationService` | Complete application/removal behavior |
| 13 | `EffReviveAsMad` | `CombatHitPointZeroEffectService` | Death and UI callbacks |
| 14 | `EffFriends` | `EffectHandlerDispatcher` | Mapping covers Charisma recalculation; 2d4 is injected by the caller |
| 15 | `EffSlowPoisonHit` | `CampSession.AdvanceTime` | Lock-aware general dispatch, combat, presentation |
| 17 | `EffShield` | `EffectHandlerDispatcher` | Magic Missile cancellation; AC floor is wrong (PORT DEFECT) |
| 18 | `EffHalfElfResistance` | `CombatSpellEffectDispatcher` | Full target context |
| 20 | `EffResistFire` | `EffectModifierService` | Handler timing, duplicate dispatch, byte scratch state |
| 21 | `EffSilence` | `CombatEffectLifecycleService` | Message and noncombat adapters |
| 22 | `EffSlowPoisonEnd` | `CampSession.AdvanceTime` | Cleanup callbacks, condition handlers, downed-creature side effects |
| 23 | `EffSpiritualHammer` | `SpiritualHammerService` | Message on condition 19; item-name resources |
| 25 | `EffInvisible` | `CombatSpellEffectDispatcher` | Renewal, item context, shared movement-veto state |
| 26 | `EffDwarfHitBonus` | `EffectModifierService.GetModifier` | Complete target setup |
| 27, 31, 51, 52, 53 | `EffHelpless` | `CombatEffectLifecycleService` | Noncombat callers |
| 28 | `EffMirrorImage` | `CombatDefenderDamageEffectService` | currentSpell test on the weapon path |
| 29 | `EffEnfeeble` | `EffectModifierService.ModifyWeaponDamage` | Spell application/removal and byte scratch context |
| 30 | `EffCoughing` | `CombatEffectLifecycleService` | Full RecalcStats (PORT DEFECT), message on other paths, noncombat dispatch |
| 32 | `EffTransformOnDeath` | `CombatHitPointZeroEffectService` | Death presentation, noncombat callbacks |
| 33 | `EffBlind` | `EffectModifierService` | Scratch side effects, removal callbacks |
| 34 | `EffDiseased` | `DiseaseEffectHandler` | Damage conditions and other callers |
| 35 | `EffConfusion` | `CombatConfusionEffectService` | AI behavior, presentation |
| 36 | `EffBestowCurse` | `EffectModifierService` | Scratch side effects, other dispatch paths |
| 37 | `EffBlinking` | `CombatSpellEffectDispatcher` | Strength-bit round-zero handling, other contexts |
| 39 | `EffHasted` | `RateEffectService` | The round-rate path ages without the "ages" message |
| 40 | `EffClearStinkingCloud` | `SideEffectRemovalHandler` | Base-map persistence, presentation |
| 41 | `EffProtNormalMissiles` | `CombatDefenderDamageEffectService.Apply` | Free and single attack paths |
| 42 | `EffSlow` | `RateEffectService` | Removal callback, other paths |
| 43 | `EffDiseaseStrength` | `DiseaseEffectHandler` | Messages, other contexts |
| 44 | `EffDiseaseHitPoints` | `DiseaseEffectHandler` | Other conditions, combat interruption |
| 47 | `EffDwarfGiantDefense` | `CombatEffectConditionService.ApplyDefenderAttackRollCondition` | Complete external target setup |
| 48 | `EffImmolate` | `CombatAdjacencyEffectService` | Conditions 6 and 20; element mask (PORT DEFECT) |
| 49 | `EffPrayer` | `EffectModifierService` | Party/team composition, presentation |
| 50 | `EffFireVulnerable` | `EffectModifierService` | Combined element masks, scratch ordering |
| 54 | `EffColdVulnerable` | `EffectModifierService` | Combined element masks, recentlySaved global |
| 56 | `EffRenewInvisibility` | `CombatSpellEffectDispatcher` | Other callers, presentation |
| 57 | `EffCombatBonus` | `EffectModifierService` | Scratch state, removal callbacks |
| 58 | `EffEndTransformation` | `SideEffectRemovalHandler` | Combat transition timing, presentation |
| 59 | `EffCancelDamage` | `DiseaseEffectHandler` | Spell-only and removal-context dispatch |
| 60 | `EffExplodeOnRemoval` | `SideEffectRemovalHandler` | Conditions 6 and 20, "is stunned", element mask (PORT DEFECT) |
| 61 | `EffRingFireRes` | `EffectModifierService` | Handler timing, duplicate damage |
| 62 | `EffConRegeneration` | `CampSession.ApplyRegeneration` | Presentation |
| 63 | `EffMinorGlobe` | `CombatSpellEffectDispatcher` | Complete scratch and presentation state |
| 64 | `EffPoisonAttack` | `CombatPostHitEffectService` | Events trail the attack swing |
| 65 | `EffWeakPoisonAttack` | `CombatPostHitEffectService` | Events trail the attack swing |
| 66 | `EffZapNearbyEnemy` | `CombatAdjacencyEffectService` | Conditions 6 and 20; element mask (PORT DEFECT) |
| 67 | `EffDisarmAttacker` | `CombatHitPointZeroEffectService` | Message, noncombat spell contexts |
| 68 | `EffQueueExplosion` | `CombatHitPointZeroEffectService` | Presentation, body and arena cleanup |
| 69 | `EffParalyzingHit` | `CombatPostHitEffectService` | Message, complete helpless callback |
| 70 | `EffCreateAcidPool` | `CombatHitPointZeroEffectService` | Presentation |
| 71 | `EffReflectSpell` | `CombatSpellEffectDispatcher` | Animation, repeated dispatch, target-list replacement |
| 72 | `EffDragonFear` | `DragonFearEffectService` | Messages, combat AI |
| 73 | `EffImmuneBreath` | `CombatIncomingDamageEffectService` | Attack scratch and message |
| 74 | `EffRandomDispelMagic` | `CombatSpellEffectDispatcher` | Cloud pass, message, per-target loop |
| 76 | `EffGateInDeadAllies` | `CombatConditionFifteenTargetService` | Recentering, "gates in", CountTeams |
| 77 | `EffBerserk` | `BerserkEffectService` | Team/side sync, presentation |
| 79 | `EffEvilStench` | `CombatConditionFifteenTargetService` | Repeated penalty nodes, messages |
| 80 | `EffRemoveAcidPool` | `CampSession` | Base-map persistence, presentation |
| 81 | `EffParalyzingStrike` | `CombatPostHitEffectService` | Message, complete helpless callback |
| 82 | `EffFrightenAllEnemies` | `FrightenAllEnemiesEffectService` | Footprint, message, party-only targeting, AI |
| 86 | `EffStrongPoisonAttack` | `CombatPostHitEffectService` | Events trail the attack swing |
| 87 | `EffSlightPoisonAttack` | `CombatPostHitEffectService` | Events trail the attack swing |
| 88 | `EffGhoulPara` | `CombatAttackCommand` | Message, complete helpless callback |
| 89 | `EffDisplaced` | `Character.TryMarkEffectStrengthBit` | Zero-roll and round-zero timing |
| 91 | `EffTaunted` | `CombatTargetListRules` | AcquireTarget counting, presentation |
| 93 | `EffHalfPierceBash` | `CombatDefenderDamageEffectService.Apply` | Reads the readied weapon, not the ammunition (PORT DEFECT) |
| 95 | `EffElfResistance` | `CombatSpellEffectDispatcher` | Other attack/condition contexts |
| 96 | `EffImmuneSleepCharm` | `CombatSpellEffectDispatcher` | Direct combat and presentation |
| 97 | `EffImmuneParalysis` | `CombatSpellEffectDispatcher` | Direct combat |
| 98 | `EffImmuneCold` | `CombatIncomingDamageEffectService` | Element-mask scratch, presentation |
| 99 | `EffImmuneParalysisPoison` | `CombatSpellEffectDispatcher` | Direct hit and presentation contexts |
| 100 | `EffHalfSlashPierce` | `CombatDefenderDamageEffectService.Apply` | Reads the readied weapon, not the ammunition (PORT DEFECT) |
| 103 | `EffNeedMagicWeapon` | `CombatDefenderDamageEffectService` | Tests the readied weapon, not the ammunition (PORT DEFECT) |
| 107 | `EffConfusedBerserk` | `SideEffectRemovalHandler` | Nearest-target selection, side sync |
| 108 | `EffLastingInvisibility` | `CombatSpellEffectDispatcher` | Renewal/removal, other callers |
| 110 | `EffRecalcLevelBucket` | `CharacterDerivedStatCalculator` | Presentation |
| 111 | `EffFear` | `CombatEffectLifecycleService` | Full spell 84 dispatch, AI presentation |
| 112 | `EffZapAttacker` | `CombatDefenderDamageEffectService` | Conditions 6 and 20, footprint distance, phase end |
| 113 | `EffGiantStrength` | `StrengthRecalculationService` | Removal-time recalculation not re-verified |
| 117 | `EffDisruption` | `EffectModifierService.ModifyWeaponDamage` | Body cleanup |
| 118 | `EffAttackPenaltyTwo` | `EffectModifierService.GetModifier` | Scratch comparison against the source |
| 119 | `EffAttackPenaltyOne` | `EffectModifierService.GetModifier` | Scratch comparison against the source |
| – | `InitEffectHandlers` | `CombatSpellEffectDispatcher` | No table; dispatch is spread over services |
| – | `PrimeEffHndlr` | `CombatSpellEffectDispatcher` | No overlays in .NET |
| override | `EffGrantItemEffect` | `EquipmentItemEffect` | Effects with no implemented removal are rejected |
| – | `ParalyzeTarget` | `CombatAttackCommand.TryParalyzeTarget` | Message |
| – | `NullifyAttack` | `CombatDamageService.NullifyAttack` | Remaining call sites |
| – | `AddRollBonus` | `CharacterRuntimeState.AddRollBonus` | Presentation |
| – | `AvoidMissile` | `CombatDefenderDamageEffectService.AvoidMissile` | Footprint distance (PORT DEFECT), free-attack hit count |
| – | `FindDamagingWeapon` | `ReadiedItemQuery.FindDamagingWeapon` | Plus sourcing and remaining callers |
