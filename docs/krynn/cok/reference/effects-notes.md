# Effects: notes and handler catalog

> 2026-12-26: CoK's camp spells now run on the shared spell caster (`CampCastCommand`, `ChampionsCampCaster`). `CampSpellHandlerDispatcher`, `AbilityEffectSpellService`, `NoncombatRemovalLayer` and `CombatEffectApplicationConditionService` are gone; text below naming them is history.

Related: [pending](../pending/effects.md), [completed](../completed/effects.md).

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

Since 2026-12-26 the camp clock ends effects with the shared effect engine
(`CampEffects`, the engine's host outside combat), so the paragraph above about
`CampSession` supplying 23, 30 and 60 is history. `KillCreature` outside combat
is the engine's: condition 13 (effects 68, 67, 13, 32, 70) and the downed
sound, `soundIds[1]` = 5. `CampEffects` keeps what differs without an arena:
no neighbours or target; 13 and 32 always revive (`cbtmap.pas:586, 616`); 67
only draws its d20 and 70 lists its pool in `CampSession.NoncombatAcidPools`
(owner and instance id only; SOURCE DEFECT, the freed arena). Removals by an action (temple, camp spells, developer commands, items) run
the same handlers on the character alone (`CampEffects.Remove`, from
`Character.RemoveEffectWithResult`), and the old `EffectHandlerDispatcher`,
`SideEffectRemovalHandler`, `NoncombatItemRemoval`,
`NoncombatHitPointZeroEffects` and `DiseaseEffectHandler` are gone; older text
here naming them is history. A spell that puts an effect on
outside combat (`CampEffects.Add`) runs the shared Charm and Shield handlers
and works Charisma or Strength out again for Friends and the Strength effects,
whose own handlers are empty (`effhndlr.pas:858, 877`). Only Dispel Magic and unreadying an item show what a handler
prints.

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
| 18 | `EffHalfElfResistance` | 900 | 9 | 30% to resist sleep and charm. **Implemented** 2026-12-19 |
| 20 | `EffResistFire` | 908 | 6, 12 | Fire: half damage, +3 save (not on removal) |
| 21 | `EffSilence` | 916 | 15 | Prints "is silenced" while item use is allowed; no casting or item use this round. Only the flags gate casting, not the effect itself. **Implemented** 2026-12-19 |
| 22 | `EffSlowPoisonEnd` | 924 | – | A still-poisoned creature dies; held-back damage effect removed. The port follows DKK (EH-11, 2026-12-25): it collapses unconscious, still poisoned |
| 23 | `EffSpiritualHammer` | 937 | 19 | Adds (and readies) a +1 hammer; removal takes it. SOURCE DEFECT: search can ready the wrong item |
| 25 | `EffInvisible` | 985 | 1, 16 | Without Detect Invisibility: cannot be targeted, -4 attack roll |
| 26 | `EffDwarfHitBonus` | 994 | 10 | Dwarf +1 attack roll against character type bit 7. **Implemented** 2026-12-19 |
| 27, 31, 51, 52, 53 | `EffHelpless` | 734 | 7 | Ends the creature's actions. A spell that adds it runs no handler: the actions end at the target's next turn start (condition 7). **Implemented** 2026-12-19 |
| 28 | `EffMirrorImage` | 1004 | 5, 6 | May hit an image instead, using one up; area spells never do |
| 29 | `EffEnfeeble` | 1016 | 4 | Damage loses a quarter |
| 30 | `EffCoughing` | 1021 | 11, 15 | Prints "is coughing" while item use is allowed; no casting or item use; AC worsens by 2. A spell that adds it runs no handler |
| 32 | `EffTransformOnDeath` | 1037 | 13 | A downed creature rises with 20 HP in a new form (59, 60, 66) |
| 33 | `EffBlind` | 1056 | 10, 11, 12 | -4 attack roll, both ACs and save |
| 34 | `EffDiseased` | 1064 | – | Runs handlers 43 and 44. **Implemented** 2026-12-19 |
| 35 | `EffConfusion` | 1070 | 21 | d100: flee, helpless, berserk or enraged; then a save ends it. **Implemented** 2026-12-19 |
| 36 | `EffBestowCurse` | 1110 | 10, 12 | -4 attack roll and save |
| 37 | `EffBlinking` | 1116 | 1, 16 | With no initiative left: untargetable, attacks miss. **Implemented** 2026-12-19 |
| 39 | `EffHasted` | 1124 | 18 | Doubles movement and attacks; ages one year the first time |
| 40 | `EffClearStinkingCloud` | 1138 | – | On ending, removes the cloud and restores terrain |
| 41 | `EffProtNormalMissiles` | 1234 | 5 | Avoids missiles without a plus |
| 42 | `EffSlow` | 1240 | 18 | Halves movement and attacks |
| 43 | `EffDiseaseStrength` | 1245 | – | Hourly: -1 Strength, helpless at 3. **Implemented** 2026-12-19 |
| 44 | `EffDiseaseHitPoints` | 1257 | – | Every 10 minutes: 1 damage, helpless at 1 HP. **Implemented** 2026-12-19 |
| 47 | `EffDwarfGiantDefense` | 1270 | 16 | Attacker of type bit 2 takes -4 attack roll. **Implemented** 2026-12-19 |
| 48 | `EffImmolate` | 1278 | 15 | 1d6 to each adjacent creature |
| 49 | `EffPrayer` | 1296 | 10, 12 | +1 to the named side's saves and attacks, -1 to the other |
| 50 | `EffFireVulnerable` | 1308 | 12, 20 | +2 save against cold; double fire damage on a failed save |
| 54 | `EffColdVulnerable` | 1316 | 12, 20 | +2 save against fire; double cold damage. SOURCE DEFECT: tests recentlySaved, not the save result |
| 55 | `EffPoisoned` | 1324 | – | Empty handler |
| 56 | `EffRenewInvisibility` | 1326 | 8, 19 | Re-adds invisibility for a minute |
| 57 | `EffCombatBonus` | 1331 | 10 | +2 attack roll and AC |
| 58 | `EffEndTransformation` | 1338 | – | On ending: adds 59 and 60, removes 4, 32, 48, 57 |
| 59 | `EffCancelDamage` | 1350 | 5, 6, 9 | Cancels pending damage and effect. **Implemented** 2026-12-19 |
| 60 | `EffExplodeOnRemoval` | 1356 | – | On ending: gone; 3d6 and stun to adjacent creatures |
| 61 | `EffRingFireRes` | 1382 | 6, 12 | Fire: -2 per die, +4 save; nonmagical fire has no effect |
| 62 | `EffConRegeneration` | 1395 | – | Constitution 20+: 1 HP per hour |
| 63 | `EffMinorGlobe` | 1402 | 6, 9 | Cancels spells below level 4. **Implemented** 2026-12-19 |
| 64 | `EffPoisonAttack` | 1430 | 2, 3 | On hit: save or die |
| 65 | `EffWeakPoisonAttack` | 1435 | 2, 3 | On hit: save at +4 or die |
| 66 | `EffZapNearbyEnemy` | 1440 | 15 | 2d6 to the first adjacent enemy; actions end |
| 67 | `EffDisarmAttacker` | 1471 | 13 | Melee attacker may lose its weapon until after battle |
| 68 | `EffQueueExplosion` | 1503 | 13 | An out-of-play creature is queued to explode |
| 69 | `EffParalyzingHit` | 1517 | 2, 3 | On hit: save or paralyzed 100 minutes |
| 70 | `EffCreateAcidPool` | 1522 | 13 | A fallen creature leaves an acid pool |
| 71 | `EffReflectSpell` | 1579 | 6, 9 | Reflects area type above 14 always, below 8 one time in ten |
| 72 | `EffDragonFear` | 1599 | 15 | Adjacent enemies save or are terrified. **Implemented** 2026-12-19 |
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
| 95 | `EffElfResistance` | 1922 | 9 | 90% to resist sleep and charm. **Implemented** 2026-12-19 |
| 96 | `EffImmuneSleepCharm` | 1930 | 9 | Cancels charm and sleep. **Implemented** 2026-12-19 |
| 97 | `EffImmuneParalysis` | 1936 | 9 | Cancels paralysis. **Implemented** 2026-12-19 |
| 98 | `EffImmuneCold` | 1941 | 6, 9 | Cancels cold attacks. **Implemented** 2026-12-19 |
| 99 | `EffImmuneParalysisPoison` | 1946 | 9, 12 | Cancels poison and paralysis; type-0 saves succeed. **Implemented** 2026-12-19 |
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
| 111 | `EffFear` | 2037 | – | On removal, returns player control and clears turned. **Implemented** 2026-12-19 |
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
[routine mapping](../pascal-routine-mapping.csv). All fire on condition 14.

| ID | Handler |
|---|---|
| 4 | `EffBlindBreathEnergyBolt` |
| 6, 83, 104 | `EffDragonBreath` |
| 78 | `EffThrowFireball` |
| 84 | `EffBreathePoison` |
| 85 | `EffBreatheLightning` |
| 90 | `EffBreatheAcid` |
