# Effects: pending work

Related: [completed](../completed/effects.md), [notes and catalog](../reference/effects-notes.md).

Status of `effhndlr.pas` and of the effect removal (`OnRemove`) handlers.
Status values are defined in [Step 13 of PORTING_README.md](../PORTING_README.md#status-values).
Routine-level status, tests and source lines are in the
[routine mapping](../pascal-routine-mapping.csv), including the handlers already
**Implemented**. No row is **Verified**.

## Open: handlers

76 routines of `effhndlr.pas` are **Partial**. The C# owner shown is the first
one in the mapping.

The list was reconciled with the routine mapping on 2026-12-19: it now holds
exactly the Partial rows. The Missing column was re-audited against the C# code
and the Pascal source only for effects 10, 20, 33, 36, 50, 54, 57 and 61 (the
modifier-model rows, 2026-12-19): the condition tables in
`CombatEffectConditionService.GetEffectIds` match
`TriggerEffectsWithCondition` (fxengine.pas:368-470) for conditions 6, 9, 10,
11, 12 and 20; what differs is each handler body, which the port splits into
per-roll modifiers.

| ID | Handler | C# owner | Missing |
|---|---|---|---|
| 1 | `EffBless` | `EffectModifierService` | Shared attack-roll scratch |
| 2 | `EffCurse` | `EffectModifierService` | Shared attack-roll scratch |
| 3 | `EffSticksToSnakes` | `CombatEffectConditionService` | Flash animation |
| 10 | `EffResistCold` | `EffectModifierService` | One body (effhndlr.pas:827-833) halves `currentDamage` and adds 3 to `saveRoll` under both conditions 6 and 12; the port splits them into a damage modifier and a save modifier, so the source's second halving during the save is not modeled. Runs on removal too (scratch only) |
| 11 | `EffCharm` | `EffectHandlerDispatcher` | Side and Target sync from conditions 15/19 and on removal; morale is per character (PORT DEFECT) |
| 12, 38 | `EffStrengthBonus` | `StrengthRecalculationService` | Complete application/removal behavior |
| 13 | `EffReviveAsMad` | `CombatHitPointZeroEffectService` | Death and UI callbacks |
| 14 | `EffFriends` | `EffectHandlerDispatcher` | Mapping covers Charisma recalculation; 2d4 is injected by the caller |
| 15 | `EffSlowPoisonHit` | `CampSession.AdvanceTime` | Lock-aware general dispatch, combat, presentation |
| 17 | `EffShield` | `EffectHandlerDispatcher` | Magic Missile cancellation |
| 18 | `EffHalfElfResistance` | `CombatSpellEffectDispatcher` | Full target context |
| 20 | `EffResistFire` | `EffectModifierService` | As effect 10 (effhndlr.pas:908-914), except the body is skipped when `removed` |
| 22 | `EffSlowPoisonEnd` | `CampSession.AdvanceTime` | Cleanup callbacks, condition handlers, downed-creature side effects |
| 23 | `EffSpiritualHammer` | `SpiritualHammerService` | Message on condition 19; item-name resources |
| 25 | `EffInvisible` | `CombatSpellEffectDispatcher` | Renewal, item context, shared movement-veto state |
| 28 | `EffMirrorImage` | `CombatDefenderDamageEffectService` | currentSpell test on the weapon path |
| 30 | `EffCoughing` | `CombatEffectLifecycleService` | `CombatPrintCreatureInfo` for `curChar` (not tracked); RecalcStats without an item catalog (PORT DEFECT); camp-clock expiry is incomplete without an item catalog |
| 32 | `EffTransformOnDeath` | `CombatHitPointZeroEffectService` | Death presentation, noncombat callbacks |
| 33 | `EffBlind` | `EffectModifierService` | One body (effhndlr.pas:1056-1062) lowers `gAttackRoll`, `acCur[0..1]` and `saveRoll` by 4 under conditions 10, 11 and 12; the port applies each to its own roll only, so the source's writes to the wielder's `acCur` from conditions 10 and 12 are not modeled. Runs on removal too (scratch only) |
| 36 | `EffBestowCurse` | `EffectModifierService` | One body (effhndlr.pas:1110-1114) lowers `gAttackRoll` and `saveRoll` by 4 under conditions 10 and 12; the port applies each to its own roll only |
| 37 | `EffBlinking` | `CombatSpellEffectDispatcher` | Strength-bit round-zero handling, other contexts |
| 40 | `EffClearStinkingCloud` | `SideEffectRemovalHandler` | Base-map persistence, presentation |
| 41 | `EffProtNormalMissiles` | `CombatDefenderDamageEffectService.Apply` | Free and single attack paths |
| 42 | `EffSlow` | `RateEffectService` | Removal callback, other paths |
| 48 | `EffImmolate` | `CombatAdjacencyEffectService` | Conditions 6 and 20; element mask (PORT DEFECT) |
| 50 | `EffFireVulnerable` | `EffectModifierService` | The source tests the masks as `if $02 ... else if $01` (effhndlr.pas:1308-1314); `ElementVulnerabilityService` models one element, so a combined mask is not modeled |
| 54 | `EffColdVulnerable` | `EffectModifierService` | As effect 50 (effhndlr.pas:1316-1322); the doubling reads `recentlySaved` instead of `saveResult`, a global the port does not track |
| 56 | `EffRenewInvisibility` | `CombatSpellEffectDispatcher` | Other callers, presentation |
| 57 | `EffCombatBonus` | `EffectModifierService` | One body (effhndlr.pas:1331-1336) adds 2 to `gAttackRoll` and `acCur[0..1]` under condition 10 only; the AC half is the PORT DEFECT in the mapping row (the port applies it whenever the AC is read) |
| 58 | `EffEndTransformation` | `SideEffectRemovalHandler` | Combat transition timing, presentation |
| 59 | `EffCancelDamage` | `DiseaseEffectHandler` | Spell-only and removal-context dispatch |
| 60 | `EffExplodeOnRemoval` | `SideEffectRemovalHandler` | Conditions 6 and 20, "is stunned", element mask (PORT DEFECT); the explosion save (`effhndlr.pas:1373`) reads a stale `curChar` the port does not track (PORT DEFECT, `CombatSession`) |
| 61 | `EffRingFireRes` | `EffectModifierService` | One body (effhndlr.pas:1382-1392) under conditions 6 and 12: per-die damage reduction, +4 `saveRoll`, and `NullifyAttack` without mask `$08`; the reduction also runs in condition 12, which the port does not model |
| 62 | `EffConRegeneration` | `CampSession.ApplyRegeneration` | Presentation |
| 63 | `EffMinorGlobe` | `CombatSpellEffectDispatcher` | Complete scratch and presentation state |
| 64 | `EffPoisonAttack` | `CombatPostHitEffectService` | Events trail the attack swing |
| 65 | `EffWeakPoisonAttack` | `CombatPostHitEffectService` | Events trail the attack swing |
| 66 | `EffZapNearbyEnemy` | `CombatAdjacencyEffectService` | Conditions 6 and 20; element mask (PORT DEFECT) |
| 67 | `EffDisarmAttacker` | `CombatHitPointZeroEffectService` | Message, noncombat spell contexts |
| 68 | `EffQueueExplosion` | `CombatHitPointZeroEffectService` | Presentation, body and arena cleanup |
| 69 | `EffParalyzingHit` | `CombatPostHitEffectService` | Message, complete helpless callback |
| 70 | `EffCreateAcidPool` | `CombatHitPointZeroEffectService` | Presentation |
| 71 | `EffReflectSpell` | `CombatSpellEffectDispatcher` | Presentation of `CombatReflectedSpellFlightEvent`; flight ends at the caster, not `spellTargets[1]` (PORT DEFECT) |
| 73 | `EffImmuneBreath` | `CombatIncomingDamageEffectService` | Attack scratch and message |
| 74 | `EffRandomDispelMagic` | `CombatSpellEffectDispatcher` | Cloud pass, message, per-target loop |
| 76 | `EffGateInDeadAllies` | `CombatConditionFifteenTargetService` | Recentering, "gates in", CountTeams |
| 77 | `EffBerserk` | `BerserkEffectService` | Team/side sync, presentation |
| 79 | `EffEvilStench` | `CombatConditionFifteenTargetService` | Repeated penalty nodes, messages |
| 80 | `EffRemoveAcidPool` | `CampSession` | Base-map persistence, presentation |
| 81 | `EffParalyzingStrike` | `CombatPostHitEffectService` | Message, complete helpless callback |
| 82 | `EffFrightenAllEnemies` | `FrightenAllEnemiesEffectService` | Footprint and party-only targeting |
| 86 | `EffStrongPoisonAttack` | `CombatPostHitEffectService` | Events trail the attack swing |
| 87 | `EffSlightPoisonAttack` | `CombatPostHitEffectService` | Events trail the attack swing |
| 88 | `EffGhoulPara` | `CombatAttackCommand` | Message, complete helpless callback |
| 89 | `EffDisplaced` | `Character.TryMarkEffectStrengthBit` | Zero-roll and round-zero timing; removal in combat leaves `gAttackRoll` at -1 in the source; the port keeps no global because nothing reads it before the next roll (PORT DEFECT, unobservable) |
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
| 112 | `EffZapAttacker` | `CombatDefenderDamageEffectService` | Conditions 6 and 20, footprint distance, phase end |
| 113 | `EffGiantStrength` | `StrengthRecalculationService` | Removal-time recalculation not re-verified |
| – | `InitEffectHandlers` | `CombatSpellEffectDispatcher` | No table; dispatch is spread over services |
| – | `PrimeEffHndlr` | `CombatSpellEffectDispatcher` | No overlays in .NET |
| override | `EffGrantItemEffect` | `EquipmentItemEffect` | Removal handlers run in combat for every flagged effect (`CombatSession.ApplyItemRemovalOuterLayer`); scratch-only ones need no code. Outside combat the character views run `NoncombatItemRemoval` for 3, 13, 15, 18, 28, 71 and 95; the rest read combat state: see the item-removal notes below |
| – | `ParalyzeTarget` | `CombatAttackCommand.TryParalyzeTarget` | Message |
| – | `NullifyAttack` | `CombatDamageService.NullifyAttack` | Remaining call sites |
| – | `AvoidMissile` | `CombatDefenderDamageEffectService.AvoidMissile` | Footprint distance (PORT DEFECT), free-attack hit count |
| – | `FindDamagingWeapon` | `ReadiedItemQuery.FindDamagingWeapon` | Plus sourcing and remaining callers |

### Implemented with port defects

These routines are **Implemented** in the mapping. Their differences from the
source are recorded in code and in the mapping notes, not as open work:

- `EffSetAttackDamage` (7): cell distance instead of the footprint
  `CalcDistance`; no global `diceCount`; the touch-spell roll measures to the
  spell target, not the caster's combat target. SOURCE DEFECT: no readied
  weapon leaves `itemPlus` uninitialized, and the port reads 0.
- `EffProtEvil` (8, 45) and `EffProtGood` (9, 46): the -2 attack-roll change
  is kept but never reaches a hit test (SOURCE DEFECT, `fxengine.pas:568`).
  The stale `curChar` in the effect-60 explosion save is listed under
  `EffExplodeOnRemoval` above.
- `EffDragonFear` (72): adjacency comes from the session's targets with a
  Chebyshev fallback and compares `Side`, not the hostile byte; the dragon
  stands in for `curChar`.
- `EffDiseased` (34), `EffDiseaseStrength` (43) and `EffDiseaseHitPoints`
  (44): the one-point damage runs only effect 59 of condition 6 (reflection
  has no `curChar`); the lock is false in camp and combat, where the source
  reads `effectBusy`.
- `EffDwarfGiantDefense` (47): the ECL no-attacker roll
  (`AttackRollNoAttacker`) reads the script's `curChar`, which the port does
  not track, so the effect does not apply there.

## Open: removal handlers

### Camp-specific handlers

| Source ID | C# owner | Missing scope |
|---|---|---|
| 15 | `CampSession.ApplyPoisonDamageEnd` | Combat interruption and full damage callback ordering |
| 22 | `CampSession.ApplySlowPoisonEnd` | Combat caller (`effhndlr.pas:929` in combat); the noncombat kill, including the `CreatureDowned` sound, is complete |
| 34, 43, 44 | `DiseaseEffectHandler` | Other removal callers and presentation |
| 62 | `CampSession.ApplyRegeneration` | Full effect/clock dispatch outside camp aging |
| 80 | `CombatTerrainState` through `CampSession` / `CombatSession` | Production base-arena and persistence ownership |

### Applied but adapter-incomplete

| Source IDs | Portable result | Remaining adapter requirement |
|---|---|---|
| 12, 38 Strength bonus | Strength is recalculated | Complete application and removal behavior |
| 108 Lasting invisibility | Invisibility is renewed | Full lasting-effect renewal and removal |
| 11 Charm | Character hostile/NPC state restored; the Charm Person cast moves `CombatantState.Side` and clears `Target`; combat removal moves `Side` back; conditions 15, 17 and 19 move `Side` and clear `Target` on a first call | Complete for combat and for camp-clock expiry |
| 40 Clear Stinking Cloud | Owned runtime terrain clears its cloud and answers casting probes | Production base-arena and persistence ownership |
| 60 Explode On Removal | Character becomes Gone; outside combat the kill, its hit-point-zero removals and condition 13 run (`NoncombatHitPointZeroEffects`) and the expiry completes | In combat: adjacent 3d6 damage, saves, stun, and exploding-creature cleanup. Outside combat the neighbours come from the freed arena (SOURCE DEFECT) |
| 107 Confused Berserk | Character side/NPC state restored; combat removal moves `CombatantState.Side`; camp-clock expiry completes | Synchronize combatant target |

Combat expiration now also completes the remaining source state for IDs 80 and
62 through `CombatSession` and marks the result applied. `CombatTerrainState`
owns cloud/acid runtime overlays while `CombatArenaState` owns the bounded
50×25 base terrain IDs and the full 65-row source terrain table. Production
dungeon/wilderness generation, tile loading, save persistence, and
presentation still require composition adapters.

ID 23 (Spiritual Hammer) expiry removes the hammer, then runs `RecalcStats`
(`effhndlr.pas:982`) in `CombatEffectLifecycleService` and `CampSession`,
and marks the result complete. Without an item catalog it stays incomplete.
