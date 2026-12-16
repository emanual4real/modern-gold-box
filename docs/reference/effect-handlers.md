# Effect handlers: catalog

Related: [pending](../pending/effect-handlers.md), [completed](../completed/effect-handlers.md), [removal handlers](effect-on-remove-notes.md).

Every routine of `effhndlr.pas`, with the effect IDs that `InitEffectHandlers`
(lines 2122-2236) assigns to it. "Conditions" lists the
`TriggerEffectsWithCondition` IDs that fire the effect
(`fxengine.pas:368-470`). "–" means no condition: the handler runs on add,
removal or a direct call, or is a helper.

## Conditions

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
carrier (`fxengine.pas:309-342`).

## Handlers in `effhndlr.pas`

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
| 75 | `EffDragonSlayer` | 1637 | 4, 10 | Against dragons: damage 3d12+4+Strength, +2 attack |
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

## Helpers and unit setup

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

## Handlers registered by `magic.pas`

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
