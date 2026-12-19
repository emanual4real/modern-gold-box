# Effects: handlers and removal

Status of `effhndlr.pas` and of the effect removal (`OnRemove`) handlers.
Status values are defined in [Step 13 of PORTING_README.md](./PORTING_README.md#status-values).
Routine-level status, tests and source lines are in the
[routine mapping](./pascal-routine-mapping.csv), including the handlers already
**Implemented**. No row is **Verified**.

## Open: handlers

96 routines of `effhndlr.pas` are **Partial**. The C# owner shown is the first
one in the mapping.

The rows were not re-audited against the C# code when this list was written.

| ID | Handler | C# owner | Missing |
|---|---|---|---|
| 1 | `EffBless` | `EffectModifierService` | Shared attack-roll scratch |
| 2 | `EffCurse` | `EffectModifierService` | Shared attack-roll scratch |
| 3 | `EffSticksToSnakes` | `CombatEffectConditionService` | Flash animation |
| 7 | `EffSetAttackDamage` | `CombatAttackCommand.TriggerSetAttackDamage`; `EffectModifierService.GetSetAttackDamageReplacement` | Footprint distance and `diceCount` (PORT DEFECTS); spell-hit target distance |
| 8, 45 | `EffProtEvil` | `EffectModifierService` | Stale `curChar` in the effect-60 explosion save (PORT DEFECT) |
| 9, 46 | `EffProtGood` | `EffectModifierService` | Stale `curChar` in the effect-60 explosion save (PORT DEFECT) |
| 10 | `EffResistCold` | `EffectModifierService` | Handler timing, duplicate dispatch, byte scratch state |
| 11 | `EffCharm` | `EffectHandlerDispatcher` | Side and Target sync from conditions 15/19 and on removal; morale is per character (PORT DEFECT) |
| 12, 38 | `EffStrengthBonus` | `StrengthRecalculationService` | Complete application/removal behavior |
| 13 | `EffReviveAsMad` | `CombatHitPointZeroEffectService` | Death and UI callbacks |
| 14 | `EffFriends` | `EffectHandlerDispatcher` | Mapping covers Charisma recalculation; 2d4 is injected by the caller |
| 15 | `EffSlowPoisonHit` | `CampSession.AdvanceTime` | Lock-aware general dispatch, combat, presentation |
| 17 | `EffShield` | `EffectHandlerDispatcher` | Magic Missile cancellation |
| 18 | `EffHalfElfResistance` | `CombatSpellEffectDispatcher` | Full target context |
| 20 | `EffResistFire` | `EffectModifierService` | Handler timing, duplicate dispatch, byte scratch state |
| 21 | `EffSilence` | `CombatEffectLifecycleService` | Message and noncombat adapters |
| 22 | `EffSlowPoisonEnd` | `CampSession.AdvanceTime` | Cleanup callbacks, condition handlers, downed-creature side effects |
| 23 | `EffSpiritualHammer` | `SpiritualHammerService` | Message on condition 19; item-name resources |
| 25 | `EffInvisible` | `CombatSpellEffectDispatcher` | Renewal, item context, shared movement-veto state |
| 26 | `EffDwarfHitBonus` | `EffectModifierService.GetModifier` | Complete target setup |
| 27, 31, 51, 52, 53 | `EffHelpless` | `CombatEffectLifecycleService` | Noncombat callers |
| 28 | `EffMirrorImage` | `CombatDefenderDamageEffectService` | currentSpell test on the weapon path |
| 29 | `EffEnfeeble` | `EffectModifierService.ModifyWeaponDamage` | None |
| 30 | `EffCoughing` | `CombatEffectLifecycleService` | RecalcStats without an item catalog (PORT DEFECT), message on other paths, noncombat dispatch |
| 32 | `EffTransformOnDeath` | `CombatHitPointZeroEffectService` | Death presentation, noncombat callbacks |
| 33 | `EffBlind` | `EffectModifierService` | Scratch side effects, removal callbacks |
| 34 | `EffDiseased` | `DiseaseEffectHandler` | Damage conditions and other callers |
| 35 | `EffConfusion` | `CombatConfusionEffectService` | AI behavior, presentation |
| 36 | `EffBestowCurse` | `EffectModifierService` | Scratch side effects, other dispatch paths |
| 37 | `EffBlinking` | `CombatSpellEffectDispatcher` | Strength-bit round-zero handling, other contexts |
| 39 | `EffHasted` | `RateEffectService` | None |
| 40 | `EffClearStinkingCloud` | `SideEffectRemovalHandler` | Base-map persistence, presentation |
| 41 | `EffProtNormalMissiles` | `CombatDefenderDamageEffectService.Apply` | Free and single attack paths |
| 42 | `EffSlow` | `RateEffectService` | Removal callback, other paths |
| 43 | `EffDiseaseStrength` | `DiseaseEffectHandler` | Messages, other contexts |
| 44 | `EffDiseaseHitPoints` | `DiseaseEffectHandler` | Other conditions, combat interruption |
| 47 | `EffDwarfGiantDefense` | `CombatEffectConditionService.ApplyDefenderAttackRollCondition` | Complete external target setup |
| 48 | `EffImmolate` | `CombatAdjacencyEffectService` | Conditions 6 and 20; element mask (PORT DEFECT) |
| 49 | `EffPrayer` | `EffectModifierService` | None; handler has no message (cast message lives in `SpellPrayer`) |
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
| 111 | `EffFear` | `CombatEffectLifecycleService` | Full spell 84 dispatch, AI presentation |
| 112 | `EffZapAttacker` | `CombatDefenderDamageEffectService` | Conditions 6 and 20, footprint distance, phase end |
| 113 | `EffGiantStrength` | `StrengthRecalculationService` | Removal-time recalculation not re-verified |
| 117 | `EffDisruption` | `EffectModifierService.ModifyWeaponDamage`; `CombatAttackCommand.TryDisrupt`; `CombatSession.ApplyItemRemovalOuterLayer` | None; the removal-time kill (SOURCE DEFECT) is kept |
| 118 | `EffAttackPenaltyTwo` | `EffectModifierService.GetModifier`; `SideEffectRemovalHandler` | None |
| 119 | `EffAttackPenaltyOne` | `EffectModifierService.GetModifier`; `SideEffectRemovalHandler` | None |
| – | `InitEffectHandlers` | `CombatSpellEffectDispatcher` | No table; dispatch is spread over services |
| – | `PrimeEffHndlr` | `CombatSpellEffectDispatcher` | No overlays in .NET |
| override | `EffGrantItemEffect` | `EquipmentItemEffect` | Removal handlers run in combat for every flagged effect (`CombatSession.ApplyItemRemovalOuterLayer`); scratch-only ones need no code. Outside combat the character views run `NoncombatItemRemoval` for 3, 13, 15, 18, 28, 71 and 95; the rest read combat state: see the item-removal notes below |
| – | `ParalyzeTarget` | `CombatAttackCommand.TryParalyzeTarget` | Message |
| – | `NullifyAttack` | `CombatDamageService.NullifyAttack` | Remaining call sites |
| – | `AddRollBonus` | `CharacterRuntimeState.AddRollBonus` | Presentation |
| – | `AvoidMissile` | `CombatDefenderDamageEffectService.AvoidMissile` | Footprint distance (PORT DEFECT), free-attack hit count |
| – | `FindDamagingWeapon` | `ReadiedItemQuery.FindDamagingWeapon` | Plus sourcing and remaining callers |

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
| 111 Fear | Character NPC/quick-fight and combat `Turned` state restored; camp-clock expiry completes (`turned` is a nil or stale write outside combat, SOURCE DEFECT) | Complete outside combat |

Combat expiration now also completes the remaining source state for IDs 80 and
62 through `CombatSession` and marks the result applied. `CombatTerrainState`
owns cloud/acid runtime overlays while `CombatArenaState` owns the bounded
50×25 base terrain IDs and the full 65-row source terrain table. Production
dungeon/wilderness generation, tile loading, save persistence, and
presentation still require composition adapters.

ID 23 (Spiritual Hammer) expiry removes the hammer, then runs `RecalcStats`
(`effhndlr.pas:982`) in `CombatEffectLifecycleService` and `CampSession`,
and marks the result complete. Without an item catalog it stays incomplete.

## Done: removal handlers

### Portable handlers

| Source IDs | C# owner | Status |
|---|---|---|
| 1, 2, 5, 6, 7, 8, 9, 10, 16, 17, 19, 20, 24, 25, 36, 55, 91, 92, 102, 109, 113, 116 | `EffectHandlerDispatcher` | Implemented as the source's no-state removal behavior |
| 14 | `EffectHandlerDispatcher` / `AbilityRecalculationService` | Implemented |
| 56 | `SideEffectRemovalHandler` | Implemented visibility renewal |
| 58 | `SideEffectRemovalHandler` | Implemented transformation cleanup |
| 110 | `SideEffectRemovalHandler` | Implemented character runtime update |
| 118, 119 | `SideEffectRemovalHandler` | Implemented: the removal changes only the global `gAttackRoll`, which nothing reads before the next roll overwrites it |
| 21, 27, 30, 31, 51, 52, 53, 106 | `CombatEffectLifecycleService` | Implemented combat action-state removal |
| 11, 21, 27, 31, 51, 52, 53, 106, 107, 111 | `EffectHandlerDispatcher.NoncombatRemovalNeedsOuterLayer` / `CampSession` | Camp-clock expiry completes: the outer layer is combat state only |
| 30 | `CampSession.ApplyNoncombatRemovalLayer` | Camp-clock expiry and noncombat death run `RecalcStats` and the armor-class change; incomplete without an item catalog |
| Condition 13 outside combat (68, 67, 13, 32, 70) | `NoncombatHitPointZeroEffects` | Deaths during camp-clock aging (22, 60) run them; 67 and 70 need `CampSession.EffectRandom` |

The camp expiration path now calls the same dispatcher used by explicit
`RemoveEffect` operations. That closes the previous gap where source no-op
handlers appeared unimplemented only during camp aging.

### Item removal in combat

Unreadying an item that grants an effect runs the effect's handler with the
removed flag ignored by the source. The port runs it in combat through
`CombatSession.ApplyItemRemovalOuterLayer` (the combat AI's equipment pass and
the player's combat item menu): 3, 13, 15, 18, 28, 71, 76, 79, 80, 81, 82, 86,
87, 88, 95, 112 and 117. PORT DEFECTS: 73 and 112 read `currentDamage` and the
element mask as 0 (the port keeps no such globals); 81 and 88 honor the
paralysis immunities; 82 prints no "is terrified" or "is afraid"; 80's
expiry path prints no "The acid drains away..". SOURCE DEFECT: 81, 86, 87, 88
and 117 read the wielder's target with no nil check; with no target, nothing
happens.

Outside combat the character views (camp, post-combat, main menu, shop) run
`NoncombatItemRemoval` (2026-12-19): effect 3's removal of another effect 3
and 'is fighting with snakes' (EndActions writes through a nil or stale
combatAddr^, SOURCE DEFECT, not run), effect 13's revive of a down wielder,
effect 15's fresh poison node and 1 damage, and the dice and messages of 18,
28, 71 and 95. PORT DEFECT: 28 and 71 treat no spell as in progress, and the
messages are one status line. A host without dice spends none
(Unimplemented). 76, 79, 81, 82, 86-88 and 112 read nil or stale combat
state in the source, and 80 and 82 have nothing to act on. Details are in the
`EffectHandlerDispatcher` comments.

## Notes: removal scope and ownership

### Scope

An active effect with `OnRemove != 0` invokes its source handler before the
node is removed. The modern lifecycle exposes two outcomes:

- `HandlerApplied`: the portable part of the source handler ran.
- `HandlerIncomplete`: the node was removed, but an outer combat/map/action
  adapter is still required, or no matching handler exists.

Unknown handlers are never silently treated as successful.

### Production caller audit

`SourceCombatSpellCatalog` currently contains no production combat profile
with `OnRemove != 0`. The explicit production callback paths that do create
removal-bearing effects use IDs already owned by the current registry:

- item grants use the effect's registered removal path;
- Enlarge/Friends and transformation handling use IDs 12/14/58;
- camp Slow Poison, disease, regeneration, and visibility renewal are
  represented by their camp-specific handlers; and
- combat expiration routes terrain/action cleanup through `CombatSession`.

No current production spell profile silently reaches the unsupported-ID set.
Original save files and future spell-profile additions still require explicit
validation because their `OnRemove` bytes are externally supplied.

### Complete source-table ownership

`EffectHandlerDispatcher` now contains the complete 111-entry set from
`InitEffectHandlers`. Every source-registered ID has an explicit removal
ownership result:

- portable behavior is dispatched by `Call`;
- combat/map/item-dependent behavior is marked as requiring an outer layer.

There is no longer an unowned registered ID. A removal with an outer-layer
requirement is still reported `HandlerIncomplete` until that caller supplies
`outerLayerHandled=true`. This preserves the safety boundary without
misclassifying a known handler as an unknown one.

The source table deliberately does not register IDs
`4, 6, 78, 83, 84, 85, 90, 104`. These remain outside `CanDispatch`.

The 66 IDs without a portable character-local handler are:

`3, 13, 15, 18, 22, 26, 28, 29, 32, 33, 34, 35, 37, 39, 41, 42,
43, 44, 45, 46, 47, 48, 49, 50, 54, 57, 59, 61, 62, 63, 64, 65, 66,
67, 68, 69, 70, 71, 72, 73, 74, 75, 76, 79, 80, 81, 82, 86, 87, 88,
89, 93, 94, 95, 96, 97, 98, 99, 100, 101, 103, 105, 112, 114, 115,
117`.

Some of these are only synchronization callbacks, not independent
character-state handlers. A portable handler can therefore also report an
outer-layer requirement when its surrounding combat or camp state must be
updated. Fourteen additional portable handlers report this synchronization
requirement: `11, 21, 23, 27, 30, 31, 40, 51, 52, 53, 60, 106, 107, 111`.

### Removal outside combat

`EffectHandlerDispatcher.NoncombatRemovalNeedsOuterLayer` is the
outer-layer test for a removal outside combat. It drops 11, 21, 27, 31,
51-53, 106, 107, 111, 40 and 117, whose outer layer is combat state that a
noncombat removal has nothing to act on (writes through a nil or stale
`combatAddr`, SOURCE DEFECT, or an empty cloud list). 23 and 30 still need
`RecalcStats` and 60 its kill; `CampSession` supplies them. Camp-clock
expiry (`CampSession.AdvanceTime`, the Rest loop) uses this test.

`KillCreature` outside combat (`CampSession.KillOutsideCombat`) now runs
condition 13 (`fxengine.pas:255`, effects 68, 67, 13, 32, 70) through
`NoncombatHitPointZeroEffects`, and the `RecalcStats` of 23 and 30 after
`RemoveEffectsHp0`. Outside combat `ReviveDeadCreature` always succeeds
(`cbtmap.pas:586, 616`), so 13 and 32 revive the creature. 67 draws its d20
and stops (the distance reads the freed arena, SOURCE DEFECT). 70 links a pool
node into `CampSession.NoncombatAcidPools` (owner and instance id only;
its cell and terrain come from the freed arena, SOURCE DEFECT), adds effect
80 and prints "dissolves into acid!". A later effect 80 expiry outside
combat finds the node and prints the bottom line "The acid drains away.."
(`effhndlr.pas:1787`); combat start drops the list (`combatst.pas:839`,
`CampSession.BeginCombat`). A creature the kill leaves out of play and not
exploded gets `CreatureDowned`'s sound, `soundIds[1]` = 5, and a pause
(`fxengine.pas:256-257`, `cbtmap.pas:529-531`).

`CreatureMessage.Kind` carries these in order with the creature
messages: `BottomLine` (`charhlp.pas:965-971`, drawn on row 24) and `Sound`
(played as its pause starts, with the kill message still in the window).
Exploration and the camp Rest loop show both.

Explicit removals outside combat read
`EffectRemovalResult.NoncombatHandlerIncomplete`, which applies the same
test (2026-12-18). The character view out of combat passes only those
removals to its host. Camp Dispel Magic (`magic.pas:1650`) runs
`NoncombatRemovalLayer` for a removed 23 or 30, as camp aging does. The
temple, Remove Curse and the other camp spells remove nodes through
`RemoveEffect` and discard the result. None of them removes 23, 30 or 60
with `onRemove` set.

Still open outside combat:

- `DisplayParty` after a noncombat kill (the hosts redraw the party after
  the messages).
- Item removal outside combat still does not run 3, 13 and 15 or the dice
  and messages of 18, 28, 71 and 95 (see "Item removal in combat").

`EffectHandlerDispatcherTests` asserts that every registered ID is either
portable or owned by an outer layer, and asserts the gaps in the original
source table.

Source routine definitions and dispatch order are in
`origin source/champions-of-krynn/src/effhndlr.pas`. Wilderness and dungeon
arena generation are source-derived and the ECL combat bridge now resolves an
arena per encounter from live GEO/resource state, and source ring/band
placement, initiative ordering, turn-undead data, attack-result arithmetic, and
combat completion cleanup and cloud/acid terrain effects are now source-derived.
The remaining combat work is blocked by production tile/resource persistence
and UI/AI adapters rather than by more portable rules.

## Catalog

Empty handlers only preserve the effect node.

Every routine of `effhndlr.pas`, with the effect IDs that `InitEffectHandlers`
(lines 2122-2236) assigns to it. "Conditions" lists the
`TriggerEffectsWithCondition` IDs that fire the effect
(`fxengine.pas:368-470`). "–" means no condition: the handler runs on add,
removal or a direct call, or is a helper.

### Conditions

| ID | When | Caller |
|---:|---|---|
| 0 | Attacker veto (no effect answers) | `cbtacts.pas:670` |
| 1 | Target veto | `cbtacts.pas:666` |
| 2, 3 | After a hit, attack phase 1 or 2 | `cbtacts.pas:850` |
| 4, 5 | Weapon damage: attacker, defender | `cbtacts.pas:279-280` |
| 6 | Before non-weapon damage | `fxengine.pas:981` |
| 7 | Turn start | `combat.pas:200` |
| 8, 22 | Combat start | `combatst.pas:859-860` |
| 9 | Effect application | `fxengine.pas:1043`, `magic.pas:2035` |
| 10, 16 | Attack roll: attacker, defender | `fxengine.pas:555-572` |
| 11 | Defender armor class | `cbtacts.pas:817`, `magic.pas:859` |
| 12 | Saving throw | `fxengine.pas:609` |
| 13 | Hit points reach zero | `fxengine.pas:255`, `cbtacts.pas:357` |
| 14 | Computer turn | `combatai.pas:492` |
| 15, 21 | Turn start | `combat.pas:211-213` |
| 17 | Morale | `combatai.pas:681-688` |
| 18 | Movement and attack rate | `cbtacts.pas:225`, `magic.pas:1790` |
| 19 | End of round | `combat.pas:379` |
| 20 | Failed save against damage | `fxengine.pas:988` |
| 23 | Empty | none |
| 24 | Second combat-start pass | `combat.pas:111` |

Conditions 6 and 9 first run `CheckSpellResistance` (`fxengine.pas:348-366`).
`TriggerEffect` also applies effects 21, 45, 46 and 49 as auras from a nearby
carrier (`fxengine.pas:309-342`). The port resolves them through
`Character.FindTriggerNode`. In combat that is `CombatEffectAuraScope`:
partyHead order, BuildTargetList range 6 for Prayer and 1 otherwise, and the
carrier's node. Outside combat it is `Party`, where any member counts.

### Handlers in `effhndlr.pas`

| ID | Handler | Line | Conditions | Source behavior |
|---|---|---|---|---|
| 1 | `EffBless` | 752 | 10, 17 | +5 morale, +1 attack roll |
| 2 | `EffCurse` | 758 | 10, 17 | -5 morale (floor 0), -1 attack roll |
| 3 | `EffSticksToSnakes` | 767 | 7 | Snakes use up the round's attacks from the effect's strength; actions end |
| 5, 19, 24, 92 | `EffNone` | 2109 | 9 | Empty handler |
| 7 | `EffSetAttackDamage` | 784 | 4, 10 | Replaces damage and THAC0: melee 1d6+2+Strength+plus, ranged 1d4+1+plus. SOURCE DEFECT: plus is unset with no readied weapon |
| 8, 45 | `EffProtEvil` | 809 | 11, 12 | Against an evil attacker: +2 save, -2 attack roll |
| 9, 46 | `EffProtGood` | 818 | 11, 12 | Against a good attacker: +2 save, -2 attack roll |
| 10 | `EffResistCold` | 827 | 6, 12 | Cold: half damage, +3 save |
| 11 | `EffCharm` | 835 | 15, 17, 19 | Switches side, makes an AI quick fighter, drops target, morale 100; removal restores |
| 12, 38 | `EffStrengthBonus` | 858 | – | Empty handler (enlarge and strength) |
| 13 | `EffReviveAsMad` | 860 | 13 | A downed creature rises with 20 HP, animated (32, 48, 57, 58), loses spells |
| 14 | `EffFriends` | 877 | – | Empty handler |
| 15 | `EffSlowPoisonHit` | 879 | – | Every 10 minutes renews and costs 1 HP while above 1 |
| 16 | `EffReadMagic` | 890 | – | Empty handler |
| 17 | `EffShield` | 892 | 6, 11, 12 | AC 3 or better, +1 save, stops Magic Missile |
| 18 | `EffHalfElfResistance` | 900 | 9 | 30% to resist sleep and charm |
| 20 | `EffResistFire` | 908 | 6, 12 | Fire: half damage, +3 save (not on removal) |
| 21 | `EffSilence` | 916 | 15 | No casting or item use this round; "is silenced" |
| 22 | `EffSlowPoisonEnd` | 924 | – | A still-poisoned creature dies; held-back damage effect removed |
| 23 | `EffSpiritualHammer` | 937 | 19 | Adds (and readies) a +1 hammer; removal takes it. SOURCE DEFECT: search can ready the wrong item |
| 25 | `EffInvisible` | 985 | 1, 16 | Without Detect Invisibility: cannot be targeted, -4 attack roll |
| 26 | `EffDwarfHitBonus` | 994 | 10 | Dwarf +1 attack roll against character type bit 7 |
| 27, 31, 51, 52, 53 | `EffHelpless` | 734 | 7 | Ends the creature's actions |
| 28 | `EffMirrorImage` | 1004 | 5, 6 | May hit an image instead, using one up; area spells never do |
| 29 | `EffEnfeeble` | 1016 | 4 | Damage loses a quarter |
| 30 | `EffCoughing` | 1021 | 11, 15 | No casting or item use; AC worsens by 2 |
| 32 | `EffTransformOnDeath` | 1037 | 13 | A downed creature rises with 20 HP in a new form (59, 60, 66) |
| 33 | `EffBlind` | 1056 | 10, 11, 12 | -4 attack roll, both ACs and save |
| 34 | `EffDiseased` | 1064 | – | Runs handlers 43 and 44 |
| 35 | `EffConfusion` | 1070 | 21 | d100: flee, helpless, berserk or enraged; then a save ends it |
| 36 | `EffBestowCurse` | 1110 | 10, 12 | -4 attack roll and save |
| 37 | `EffBlinking` | 1116 | 1, 16 | With no initiative left: untargetable, attacks miss |
| 39 | `EffHasted` | 1124 | 18 | Doubles movement and attacks; ages one year the first time |
| 40 | `EffClearStinkingCloud` | 1138 | – | On ending, removes the cloud and restores terrain |
| 41 | `EffProtNormalMissiles` | 1234 | 5 | Avoids missiles without a plus |
| 42 | `EffSlow` | 1240 | 18 | Halves movement and attacks |
| 43 | `EffDiseaseStrength` | 1245 | – | Hourly: -1 Strength, helpless at 3 |
| 44 | `EffDiseaseHitPoints` | 1257 | – | Every 10 minutes: 1 damage, helpless at 1 HP |
| 47 | `EffDwarfGiantDefense` | 1270 | 16 | Attacker of type bit 2 takes -4 attack roll |
| 48 | `EffImmolate` | 1278 | 15 | 1d6 to each adjacent creature |
| 49 | `EffPrayer` | 1296 | 10, 12 | +1 to the named side's saves and attacks, -1 to the other |
| 50 | `EffFireVulnerable` | 1308 | 12, 20 | +2 save against cold; double fire damage on a failed save |
| 54 | `EffColdVulnerable` | 1316 | 12, 20 | +2 save against fire; double cold damage. SOURCE DEFECT: tests recentlySaved, not the save result |
| 55 | `EffPoisoned` | 1324 | – | Empty handler |
| 56 | `EffRenewInvisibility` | 1326 | 8, 19 | Re-adds invisibility for a minute |
| 57 | `EffCombatBonus` | 1331 | 10 | +2 attack roll and AC |
| 58 | `EffEndTransformation` | 1338 | – | On ending: adds 59 and 60, removes 4, 32, 48, 57 |
| 59 | `EffCancelDamage` | 1350 | 5, 6, 9 | Cancels pending damage and effect |
| 60 | `EffExplodeOnRemoval` | 1356 | – | On ending: gone; 3d6 and stun to adjacent creatures |
| 61 | `EffRingFireRes` | 1382 | 6, 12 | Fire: -2 per die, +4 save; nonmagical fire has no effect |
| 62 | `EffConRegeneration` | 1395 | – | Constitution 20+: 1 HP per hour |
| 63 | `EffMinorGlobe` | 1402 | 6, 9 | Cancels spells below level 4 |
| 64 | `EffPoisonAttack` | 1430 | 2, 3 | On hit: save or die |
| 65 | `EffWeakPoisonAttack` | 1435 | 2, 3 | On hit: save at +4 or die |
| 66 | `EffZapNearbyEnemy` | 1440 | 15 | 2d6 to the first adjacent enemy; actions end |
| 67 | `EffDisarmAttacker` | 1471 | 13 | Melee attacker may lose its weapon until after battle |
| 68 | `EffQueueExplosion` | 1503 | 13 | An out-of-play creature is queued to explode |
| 69 | `EffParalyzingHit` | 1517 | 2, 3 | On hit: save or paralyzed 100 minutes |
| 70 | `EffCreateAcidPool` | 1522 | 13 | A fallen creature leaves an acid pool |
| 71 | `EffReflectSpell` | 1579 | 6, 9 | Reflects area type above 14 always, below 8 one time in ten |
| 72 | `EffDragonFear` | 1599 | 15 | Adjacent enemies save or are terrified |
| 73 | `EffImmuneBreath` | 1624 | 6 | Cancels breath weapons |
| 74 | `EffRandomDispelMagic` | 1632 | 14 | 1 in 20: casts Dispel Magic |
| 75 | `EffDragonSlayer` | 1637 | 4, 10 | Against dragons (targetFlags $01): damage 1d12×3+4+Strength, +2 attack; both conditions draw the d12 |
| 76 | `EffGateInDeadAllies` | 1646 | 15 | Below half HP: removed allies return. SOURCE DEFECT: can loop forever at the arena edge |
| 77 | `EffBerserk` | 1717 | 15 | AI control against the nearest creature; removal restores |
| 79 | `EffEvilStench` | 1747 | 15 | Adjacent enemies save or "are affected". SOURCE DEFECT: penalty goes on the emitter |
| 80 | `EffRemoveAcidPool` | 1767 | – | On ending, drains the pool and restores terrain |
| 81 | `EffParalyzingStrike` | 1833 | 2, 3 | No damage; save or paralyzed 100 minutes |
| 82 | `EffFrightenAllEnemies` | 1839 | 8, 24 | All enemies: low level terrified, others save or afraid |
| 86 | `EffStrongPoisonAttack` | 1870 | 2, 3 | On hit: save at -2 or die |
| 87 | `EffSlightPoisonAttack` | 1875 | 2, 3 | On hit: save at +1 or die |
| 88 | `EffGhoulPara` | 1880 | 2 | On hit: save or paralyzed 100 minutes; Silvanesti and Qualinesti elves are immune |
| 89 | `EffDisplaced` | 1887 | 8, 16 | The first attack on the creature misses |
| 91 | `EffTaunted` | 1897 | – | Empty handler; target selection reads effect 91 |
| 93 | `EffHalfPierceBash` | 1899 | 5 | Halves damage from weapons with defense flags $81 |
| 94 | `EffConSpellSave` | 1907 | 12 | Constitution bonus 1-5 on save types 0, 2, 4. SOURCE DEFECT: undefined outside 4-20 |
| 95 | `EffElfResistance` | 1922 | 9 | 90% to resist sleep and charm |
| 96 | `EffImmuneSleepCharm` | 1930 | 9 | Cancels charm and sleep |
| 97 | `EffImmuneParalysis` | 1936 | 9 | Cancels paralysis |
| 98 | `EffImmuneCold` | 1941 | 6, 9 | Cancels cold attacks |
| 99 | `EffImmuneParalysisPoison` | 1946 | 9, 12 | Cancels poison and paralysis; type-0 saves succeed |
| 100 | `EffHalfSlashPierce` | 1953 | 5 | Halves slashing or piercing weapon damage |
| 101 | `EffHolyWater` | 1963 | 5 | A holy water vial does 1d6+1 |
| 102 | `EffNoneB` | 1971 | 6 | Empty handler |
| 103 | `EffNeedMagicWeapon` | 1973 | 5 | Cancels damage from a weapon without a plus, except level 4+ monsters |
| 105 | `EffRangerDamageBonus` | 1982 | 4 | Adds Ranger level against type bit 3 |
| 106 | `EffEndActions` | 1989 | – | Ends the creature's actions |
| 107 | `EffConfusedBerserk` | 1997 | – | Like Berserk; removal restores side from strength |
| 108 | `EffLastingInvisibility` | 2021 | – | Permanent invisibility |
| 109 | `EffNoneC` | 2026 | – | Empty handler |
| 110 | `EffRecalcLevelBucket` | 2028 | – | On removal, recomputes level bucket from Knight levels |
| 111 | `EffFear` | 2037 | – | On removal, returns player control and clears turned |
| 112 | `EffZapAttacker` | 2048 | 5 | Adjacent attacker takes twice the damage as magic |
| 113 | `EffGiantStrength` | 2065 | – | Empty handler; RecalcAbility reads its strength |
| 114 | `EffDragonlance` | 2067 | 4 | Against dragons: damage equals wielder's current HP |
| 115 | `EffTypeDamageBonus` | 2076 | 4 | +3 damage against type bit 5 |
| 116 | `EffPoisonResistance` | 2084 | 9 | Empty handler; PoisonTarget reads its strength |
| 117 | `EffDisruption` | 2086 | 4 | Against type bit 1: undead destroyed, others take double |
| 118 | `EffAttackPenaltyTwo` | 2099 | 10 | -2 attack roll |
| 119 | `EffAttackPenaltyOne` | 2104 | 10 | -1 attack roll |
| override | `EffGrantItemEffect` | 2111 | – | Item override: adds or removes the item's effect |

### Helpers and unit setup

| Routine | Line | Behavior |
|---|---|---|
| `InitEffectHandlers` | 2122 | Fills the handler table |
| `PrimeEffHndlr` | 700 | Loads overlays |
| `AddEffectIfNoLock` | 724 | Helper: adds an effect unless the lock is set |
| `ParalyzeTarget` | 691 | Helper: save type 0 or add effect 52 |
| `NullifyAttack` | 710 | Helper: cancels pending damage and effect |
| `AddRollBonus` | 746 | Helper: +1 save and attack roll |
| `AvoidMissile` | 1206 | Helper: d100 to avoid a ranged attack |
| `FindDamagingWeapon` | 1221 | Helper: ammunition, else readied weapon |
| `PoisonTarget` | 1412 | Helper: save or poisoned and killed |

### Handlers registered by `magic.pas`

These monster abilities use the same handler table (`magic.pas:2736-2743`) but
belong to `magic.pas`. Their status is on the `magic` rows of the
[routine mapping](pascal-routine-mapping.csv). All fire on condition 14.

| ID | Handler |
|---|---|
| 4 | `EffBlindBreathEnergyBolt` |
| 6, 83, 104 | `EffDragonBreath` |
| 78 | `EffThrowFireball` |
| 84 | `EffBreathePoison` |
| 85 | `EffBreatheLightning` |
| 90 | `EffBreatheAcid` |
