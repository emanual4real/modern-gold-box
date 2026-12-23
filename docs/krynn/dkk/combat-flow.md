# The COMBAT command (`$24`): Champions of Krynn and Death Knights of Krynn

Compared on 2026-12-22: CoK `eclvm.pas:909-1007` and DKK `eclvm.pas:955-1001`
(`tools/pascal_routine_compare.py`, 56% alike), plus the post-combat comparison in
[postcbt.md](./postcbt.md).

## Differences

| | CoK | DKK |
| --- | --- | --- |
| No monsters, vault | none | zone 0 `enterVault` (`$4D00`) opens the vault (`Vault.PoolVault`) before the shop |
| Shop and temple flags | `enterShop`, `enterTemple` | same; the shop is `$7F6C`, the temple `$7EE2` |
| Sound and overlays | stops and restarts the sound driver and primes the overlay of each unit around every branch | none (DKK has no overlays) |
| After a fight | `NpcTreasureShare` and `BankPoolClone` in `PostCombat` | neither exists |

The order inside the command is otherwise the same: no monsters and no duel picks
the vault, shop, temple or the settle step; otherwise the monsters are brought no
nearer than the wall ahead, the fight is run, then the settle step, then the duel
flag is cleared. The search flags then keep only bit 0.

## Port state (`ScriptMachine.Combat`)

Runs: the branch choice and its flags; `MonstersLoaded` (set by `$0B`, cleared only
by `$1C`) and `DuelFlag` (set by the host); the monster distance clamp; the settle
step's resets (`$7F70`, `$7F71`, `$7F72`, `$7EE3`, `$7EE6`, mirror duel) and result
byte (`$7EC7`: 0 won, 1 a monster got away, `$80` lost); the cleanup that counts
the monsters not up into `$7EC8`, sets `firstMonsterDown` and empties
`ScriptMachine.Monsters`.

It raises `VaultEvent`, `ShopEvent`, `TempleEvent`, `CombatEvent` (with the monsters)
and `PostCombatEvent` for the host. On the user's data, a walk through map 36 reaches
the vault, the temple and fights, and the opening's vision fight (12 monsters).

Done 2026-12-22: before the fight stand-in, `$24` builds the arena (the wilderness one overland, the dungeon one from
the map around the party) and starts the fight with `CombatStart.Begin`: creatures past the party size are not party
members, a friendly non-party creature without morale takes the zone's base, everyone is placed
(`CombatPlacement`), and the round counters and the hostile hit point percent are set. The result is
`CombatEvent.Start`. A monster that finds no square leaves the encounter. A dungeon fight with no map loaded has no
`Start`.

Done 2026-12-22: `CombatOrder.Order` (`OrderCreatures`, `combat.pas:191-231`), the round's turn order. It is the same
logic as CoK's (`combat.pas:141-184`, "renamed" in the comparison) and keeps its limits: the insertion search stops at
slot 65 and the shift at slot 72, so a creature with initiative below -1 ends in slot 65 and never acts. Nothing calls it
yet; initiative itself is set by `CbtActs.BeginRound`.

Done 2026-12-22: `RoundStart.BeginRound` (`cbtacts.pas:269-300`), with `AttacksFromRate` and `DexMissileAdjust`, on a new
per-creature `RoundCreature` (the source's `combat^` record). DKK differs from CoK here: no `sweepBudget`, and the movement
comes from `CharHlp.RecalcMovement`, not `CalcCreatureMovement`. What it needs and the port lacks is behind
`IRoundStartServices`: the stinking-cloud check (`ProbeDirection`), `RecalcAttacksLeft`, the `MOVE_ATTACK_RATE` effects and
`RecalcMovement`. Nothing calls it yet.

Done 2026-12-22: `CombatLoop` (`CombatMain`, `CreatureAction`, `EndOfRound`, `CombatDoneCleanup`, `combat.pas:43-70,
98-136, 239-266, 417-449`) over `RoundCreature`s in party order. It keeps the source's quirks: `finished` stays set once the
fight has ended, so a "continue the battle" yes plays on without the in-round end check; a creature past the 72nd slot or
below -1 initiative never acts; `CountTeams` counts only enabled creatures; a dying creature dies when its dying turns
pass 9; a charmed member that is okay runs while more than one monster stands. Everything the loop calls that the port
lacks is behind `ICombatLoopServices` (which includes `IRoundStartServices`): the effects engine and its conditions (7, 15,
19, 21, 24), the clock, area and terrain effects, bandaging, the view, the continue menu, `CombatAiControl` and
`ManualControl`, `RecalcStats`, and the cloud and arena cleanup. The host also owns the interface state, the cast-target
menu and `slowText`.

Done 2026-12-22: `$24` runs the loop (`ScriptMachine.RunFight`) over the creatures `CombatStart` placed, with
`StandInCombatServices` (replaced by `FightServices` the same day, E1): every service did nothing and a party member's turn put every
monster out of the fight, so the party won through real rounds: initiative is rolled, a surprised party
(`$7ECB`, cleared afterwards) loses round 1, `CombatState.RoundNumber` counts the rounds, and the party and monsters take
back what the loop changed. With no party in play the loop plays no round and the monsters stay up (the earlier stand-in
defeated them anyway). Without an arena (a dungeon fight with no map) the monsters are still just defeated.

Done 2026-12-22: `CombatAi` (`combatai.pas:41-99,104-141,224-249,487-493,542-575`): `CombatAiControl`, `TurnUndeadAi`,
`SelectItemToUse` (always false, a SOURCE DEFECT, but it rolls its die), `SelectSpellToCast`, `FinishRound` and `CheckMorale`,
with `CharHlp.EndActions` and `Guard`. What they call that the port lacks is behind `ICombatAiServices`. Done the same day: `AiMoveAttack`, `AiMoveStep` and `AiCanStep` (`combatai.pas:261-482`), with the
game state they keep (`LastMoveDirection`, `StuckCount`, `MovementOption`, `MoraleValue`). They run over
`ICombatAiServices`: the probe of a cell, the saving throw, facing, attacks of opportunity, the move, targets and lines,
sweep and attack. Two SOURCE DEFECTs are kept in C# form: attempt 5 reads one past a row of `aiDirOffsets` (the table is
kept flat, so the next row's first byte, or the tail byte, is read as before), and `AiMoveAttack` reads a nil target
(here a missing target counts as one that is not enabled). Not ported:
`PickCastableSpell` with its sort helpers (the spell table), and `CheckKeystroke`. A monster's turn in `$24` now runs `CombatAi.Control` (see below); a party member's turn is still the stand-in.

Done 2026-12-22 (items): `RangedWeapons`, `AttackRates.RecalcAttacksLeft` and `WeaponPriority` now answer the AI's
`HasRangedWeapon`, `HasThrowableWeapon`, `FindDamagingRangedWeapon` and `RecalcAttacksLeft` calls once the host passes them
the base-item table; see [base-items.md](base-items.md).

Unimplemented:

- The members of `ICombatAiServices`: the arena, pathing and attack routines behind the move and attack.
- The members of `ICombatLoopServices`, the largest being the player's turn (`ManualControl`, `MoveMenu`, `MeleeAttack`) and the AI.
- The four `IRoundStartServices` members above.
- The combat start effects (`COMBAT_START` and 22, `combatst.pas:858-859`) and the screen of `CombatStart`.
- A party member's manual turn (`ManualControl`, the combat menu, E2). `FightServices` plays it through `CombatAi` as if everyone were quick-fighting
  (`PORT DEFECT` in `FightServices`). Done 2026-12-22 (E1): the effects, the clock, the clouds, the terrain, the bandaging and the hostile hit-point percentage run
  for real; `StandInCombatServices` is gone.
- `DetermineCombatResults` (`postcbt.pas:140-232`): who ran, who lives and revives, the
  party's defeat, experience and loot. `PartyDefeated` is only what `$2E` set.
- `RecalcStats` of each member, the loot menu, the vault, shop and temple screens.
- The interface state, redraws and the overland cursor, which the host owns.

Done 2026-12-22 (equipping): `WeaponAndArmorEquipper.Equip` ports `EquipWeaponAndArmor` (`combatai.pas:608-722`): the
best weapon and shield, the ranged-or-melee pick, cursed items kept, and the hand count settled. It runs over
`IEquipmentServices`, which owns the live `equipped[]` and `handsEquipped` and supplies `ToggleReadyItem`, `RecalcStats`,
`CountTargets`, `RecalcAttacksLeft` and the info redraw (none ported). A nil `ToggleReadyItem` call at 700-703 is
documented as a SOURCE DEFECT. `ICombatAiServices.EquipWeaponAndArmor` can now be implemented with it.

Done 2026-12-22 (equipment services): `CreatureEquipment` implements `IEquipmentServices` for a `RoundCreature`. It keeps the
source's `equipped[]` cache and `handsEquipped`, refreshed only by `RecalcStats` (`CharacterStats.Recalculate`), so the
cache is no longer derived on demand in this path. `ToggleReadyItem` (`viewchar.pas:610-678`) is ported with its error
order (a later error replaces an earlier one, so "already using" wins over "hands full"). `ICreatureEquipmentHost` supplies
what is not ported: `CountTargets`, `ToggleItemEffect` (`viewchar.pas:569-608`), the bottom-line messages, the combat flag,
`RecalcAttacksLeft` and the info redraw. `CreatureEquipment.Equip` is the call for `ICombatAiServices.EquipWeaponAndArmor`.

Done 2026-12-22 (`$24` and the AI): `ScriptMachine.RunFight` gives a monster's turn to `CombatAi.Control` over
`FightAiServices`; a party member's turn is `CombatAi` too (`FightServices`; the player's `ManualControl` is not ported).
`FightAiServices` answers what is ported: the team counts, `IsHelpless`, the ranged-weapon helpers, equipping
(`CreatureEquipment` with `RecalcStats`), movement (`CharacterMovement`, `HighestEnemyMovement`) and `PutOutOfPlayWithStatus`
(partial). The arena part is not ported: `AcquireTarget` finds no target, so a monster takes its morale check, equips itself
and guards (`FinishRound`); it never moves or attacks. Missing too: spells, turning undead, the effects engine, the keyboard,
`AttemptFlee` and the zone's antiMagic flag. Without the `ITEMS` table (a machine whose host did not load it) the monster
equips nothing. The fight still ends in the party's first turn.

Done 2026-12-22 (positions and targets): `RoundCreature` now holds its arena place (`X`, `Y`, `IconSize`, `Facing`; icon size 0
means out of the arena), which `ScriptMachine.RunFight` fills from the placement. `TargetFinder` ports `BuildTargetList`,
`CountTargets`, `CalcDistance`, `CanTarget` and `AcquireTarget` over the engine's `GridTargetListBuilder` (shared with CoK).
`FightAiServices` uses it, so a monster now finds a target and `CreatureEquipment` sees the adjacent enemies (a bow loses
to the sword when one stands beside the creature). Still stubbed: the veto effects, effect 91, and `AiMoveAttack` itself,
which ends the turn, so nothing moves or attacks yet.

Done 2026-12-22 (attacks): `AttackResolver` ports `MakeAttack` and `RollAttacks` (`cbtacts.pas:781-966`) with `AttackRoll`,
`CalcWeaponDamage`, `ProcessAttackResult`, `IsBackstab`, `ApplyRangePenalty`, `NoteAttackDirection`, the combat form of
`InflictDamage` and `DirTowardTarget` (`CombatGeometry`). The facing the source sets (`SetCreatureFacing` always writes
`combat.direction`) is kept on `RoundCreature.Facing`; a thrown weapon that is used up drops into `CombatState.Treasure`.
What is not ported is behind `IAttackServices`: the effect conditions (the attack roll, the weapon damage, the defender's
armor class, hit points zero, one per attack form), invisibility, the zone's THAC0 modifiers (read from `$7F70` and
`$7F71`), the displays and the missile animation. `FightAiServices` forwards `MakeAttack`, `NoteAttackDirection` and the
rest, but `AiMoveAttack` is still the stub that ends the turn, so no monster attacks in `$24` yet.

While porting I found `CharacterStats` stored the raw armor class where the character holds it as shown (60 minus the byte,
as `DeathKnightsRecordReader` reads it); fixed, with the tests.

Done 2026-12-22 (the move): `CombatMovement` ports `ProbeDirection` (`cbtmap.pas:495-534`, over the creatures' places in place of
`arenaIndex`, the later slot winning a shared cell as `BuildArenaArrays` does), `WalkLine` (`pathing.pas:166-200`, the engine's
`GridLineWalker`, the terrain blocking) and the rules part of `CombatMoveCreature` (`cbtacts.pas:425-472`: the cost of the new
cell times 2 or 3, the attack counters). `FightAiServices` adds `GuardersAttack` (`cbtacts.pas:402-423`), `SetCreatureFacing`
(it always writes `combat.direction`, kept on `RoundCreature.Facing`), `DirectionToward`, `MapFacing` (the party's facing, from the
script machine) and forwards `AiMoveAttack` to the `CombatAi` it is given (`Ai`, set by `ScriptMachine.RunFight`). A monster in
`$24` now walks toward its target and attacks. Still not done: the display of the move (view, scroll, step sound), the terrain effects after a step
(`FxEngine.ConsiderTerrainEffects`) and `MONSTER_SPECIAL`, `AttemptFlee`, and the party's turn.

Done 2026-12-22 (attacks of opportunity): `FightAiServices.AttacksOfOpportunity` (`cbtacts.pas:474-558`) runs from `BeginStep`, in the new
facing. The foes adjacent now that are not helpless, panicked or entangled (effect 6) are the candidates; those still adjacent
from the cell the step reaches (counted with the creature moved, then put back) are dropped. Each of the rest that can target
the creature, and has no ranged weapon or a throwable one, and has initiative, no attacks taken, or a direction scan from its
facing (+6 to +10) that points at the creature, makes one attack from behind with the attack form that has attacks left. Not
ported: the display; and, without the `ITEMS` table, no free attack is made.

Done 2026-12-22 (`AttemptFlee`): `FightAiServices.AttemptFlee` (`cbtacts.pas:541-562`): a creature with no enemy in reach gets away; otherwise it does
when the fastest enemy (`HighestEnemyMovement`) is slower than its own `RecalcMovement div 2`, or as fast and `RollDice(1, 2)` is 1.
Getting away is `PutOutOfPlayWithStatus` as Running; either way the actions end, so it always answers true (the `ICombatAiServices`
comment said "true when got away" before). `Surrender` now also takes the creature out of the arena (`arenaLoc.size := 0`,
`fxengine.pas:717`), which it left in place before. Not ported: the "escape blocked" line.

Done 2026-12-22 (terrain effects): `TerrainEffects.Consider` (`fxengine.pas:515-586`) runs after every AI step (`ConsiderTerrainEffects(creature, 1)`). In
a stinking cloud a creature that is not undead, helpless or immune to poison and hold makes a saving throw: made, it coughs (effect 30,
1d4+1 minutes; no items, no casting, armor class 2 worse, a spell being cast is lost and the actions end); failed, it is helpless (effect
31). In a cloudkill a creature of level 0 to 4 dies, one of level 5 saves at -4 and one of level 6 saves, or dies (level 7 and up are
safe). `RemoveAiEffects` is an empty procedure in DKK (`fxengine.pas:744-749`), so there was nothing to port. `FxEngine.RollSavingThrow`
is now wired to `FightAiServices` (the AI's `AiCanStep` used a stand-in that always failed), and `RemoveEffectsHp0` is real
(`TerrainEffects.RemoveEffectsAtZeroHitPoints`, also used by `AttackResolver`). A creature that goes down in a cloud leaves the arena with
no initiative or movement; not ported: its body record (`GDVars.downed`, the corpse terrain), the messages, the effect handlers an effect
runs on removal, and the `EFFECT_ADDED` and `HIT_POINTS_ZERO` conditions. The save at -4 keeps the source's byte wrap (a negative total passes).

Done 2026-12-22 (the effect engine): `EffectEngine` (`Combat/Effects/`) ports `TriggerEffectsWithCondition` (`fxengine.pas:331-514`) as a table of which
effects each condition fires, in order (conditions 0, 13 and 22-24 fire none), `TriggerEffect` (aura effects Silence 21, Protection from Evil
radius 45, 46 and Prayer 49 are found on a party member in range, 6 cells for Prayer, else 1; outside combat on any), `CheckSpellResistance`
(conditions 6 and 9), `CallEffectHandler`, `AddEffect`, `RemoveEffect` (with the on-remove handler), `AddEffectWithMessage` (asks condition 9, which may
zero the effect), `RemoveEffectsHp0` and `KillCreature`. The handlers are a registry by effect id; ported so far: Bless, Charm, Befuddled, Helpless, Held, Sleep
(end the actions) and Coughing. An effect with no handler does nothing when it fires, so most of the 119 effects still have no effect.
Wired in: the attack resolver's conditions (`IAttackServices.TriggerEffects`), `MONSTER_SPECIAL` in `AiMoveAttack`, the morale check (`AdjustMorale`: Bless +5,
Charm 100), the two vetoes of `CanTarget` (`EffectVeto`), and the combat loop's turn start, action start, not-casting and round end (the stand-in loop services
take the engine's `Trigger`). `TerrainEffects` now runs over the engine. PORT DEFECT: the caster level of spell resistance is 6 (`GetCasterLevel` needs the spell table).
Not ported: `RecalcAbility` after Friends, Enlarge and Strength end, the item-handler override, and all other handlers.

Done 2026-12-22 (the veto handlers): Invisible (25), Invisible-by-flag (32) and Blinking (37) (`effhndlr.pas:915-923, 966-974, 1042-1048`). Invisible refuses the target and takes
4 off the attack roll unless the current character has See Invisible (24); Blinking refuses a creature in combat with no initiative left and makes the roll -1; the flag
effect does the first for a creature whose type flags hold $40. `GDVars.currentCharacter` is now tracked: it is the creature whose turn it is (`BeginTurn`,
`combat.pas:251`) and, while `MakeAttack` rolls its attacks, the attacker (`cbtacts.pas:923, 951`; `IAttackServices.SetCurrentCreature`); `CanTarget` already made the attacker current.
SOURCE DEFECT kept: `EffInvisibleByFlag` asks the target for See Invisible (`effhndlr.pas:970`), though its comment says the attacker, so an attacker that sees invisible does
not lift the flag. With the vetoes real, a monster no longer picks an invisible or blinking party member as a target.

Done 2026-12-22 (the attack roll and saving throw handlers): conditions 10 (attacker's roll), 16 (defender's roll) and 12 (saving throw) now have their handlers:
Fixed dice attack (7), Protection from Evil (8, 45), Resist Cold (10), Shield (17), Resist Fire (20), Dwarf THAC0 (26), Blind (33), Cursed (36), Dwarf armor class (47),
Barkskin (48), Prayer (49), Fire Shield hot and cold (50, 54), Magic Cloak (89), Constitution save bonus (94), Immune to poison and hold (99), Blinded by smoke (108) and
Evil stench penalty (118). The attack roll is the fight's `CurrentAttackRoll`; the save is `EffectState.CurrentSaveRoll`, with `CurrentSaveType`, `CurrentSaveResult`
(the save's result, which Fire Shield (hot) reads on condition 20) and `RecentlySaved`. `RollSavingThrow` in a fight (`FightAiServices`) runs condition 12 on the total
before comparing it with the save, and the weapon damage conditions (4 and 5) now carry the resolver's damage through the engine, so Fixed dice attack sets it. SOURCE DEFECTS
kept: Fire Shield (cold) tests `recentlySaved`; Con save bonus and the Fixed dice attack's `weaponPlus` are unset in places (the port reads 0); the save roll is a byte, so it wraps.
PORT DEFECT: Barkskin's spell save type is not known (the spell table is not ported). Not ported: Dancing (57), whose handler only makes armor class 4 worse on every condition it
answers; the armor class condition (11), so Shield, Barkskin and Blind change armor class only when a saving throw runs, until the next `RecalcStats`; the damage side of
conditions 6 and 20 (the spell damage that would consume `CurrentDamage`).

Done 2026-12-22 (the immunity and resistance handlers, effhndlr batch 1): `ResistanceEffectHandlers` ports Protection from Missiles (41), Immune to electricity (65), dragon breath (73), Cold vulnerable (75),
Healed by fire (76), Immune to confusion (80), Resist cold and electricity (83), Immune to fear (92), Half damage from weapon class (93), Elf resistance (95, 90%), Immune to charm and sleep (96), Immune to hold (97),
Immune to cold (98), Needs magic weapon (103) and Half-elf resistance (18, 30%), with `EffectEngine.NullifyAttack` (`effhndlr.pas:646-652`), `AvoidMissile` (1071-1084) and `FindDamagingWeapon` (1087-1100; the
ranged item through `RangedWeapons`, `IEffectServices.FindDamagingWeapon`). The condition-9 handlers (the immunities, Elf and Half-elf) and the weapon damage ones (41, 93, 103) already fire from `AddEffectWithMessage`
and the attack resolver; the elemental ones (65, 73, 75, 76, 83, 98, and Resist cold and fire from the last slice) wait on condition 6, which has no caller until the spell code (magic.pas) is ported. Not ported: the
creature messages ("unaffected", "healed", "avoids it") and `Dec(hitsMade[1])` in `AvoidMissile`, which nothing reads after `RollAttacks` resets it. The hit point sum of Healed by fire and the doubled cold damage are Bytes and wrap as in the source.

Done 2026-12-22 (the damage handlers, effhndlr batch 2): `DamageEffectHandlers` ports Stun on hit (2), Needs plus-three weapon (66), Paralyzing touch (69, with `ParalyzeTarget`), Ranger bonus damage (105),
Damage equals hit points (114) and Bonus damage against a type (115); Frost giant strength (113) is an empty procedure (`effhndlr.pas:1784-1786`), so it has no handler. `ImproveRolls` is shared with Prayer.
`IEffectServices.RollSavingThrow(creature, saveType)` makes the type-1 save of Stun on hit (the fight's save routine took only type 0). SOURCE DEFECT kept: Damage equals hit points sets the damage to the hit points of the
creature that has the effect, not the target's. Not ported: Fire touch (74) and Shock attacker (112), which need `InflictNonWeaponDamage` and `RollDamageDice` (`fxengine.pas:84, 139`); the "stunned" and "paralyzed" texts.

Done 2026-12-22 (the poison handlers, effhndlr batch 3): `PoisonEffectHandlers` ports Poison attack (64) and Strong poison attack (86) with `PoisonTarget` (`effhndlr.pas:1209-1225`: the target saves or dies, unless it
has immunity flag $08; effect 116 adds its strength to the save; the strong poison sends -2 as a byte), Slow poison end (22), Regenerate three (84) and `AddEffectIfNoLock` with `EffectState.EffectLock`. Poisoned (55) is an empty
procedure in the source, so it has no handler. `IEffectServices.RollSavingThrow` now takes the save modifier. Not ported (left for the slice that ports them): Slow poison hit (15) needs `InflictNonWeaponDamage`; Constitution
regeneration (62) needs `RestoreHitPoints` and `AnnounceHealStatus`; Drain one and two (67, 68) with `DrainLevels` need the class progression table, `AdjustLevelHitPoints`, `RecalcClassStats` and the spell lists. The poison and killed messages.

Done 2026-12-22 (the status handlers, effhndlr batch 4): `StatusEffectHandlers` ports Silence (21), Weakened (29), Confusion (35), Hasted (39), Slowed (42), Dragon fear (72), Berserk (77), Ghoul paralysis (88), Smoke blinds (106),
Confused berserk (107) and Fear (111). Hasted and Slowed (condition 18, `MOVE_ATTACK_RATE`) change `EffectState.AdjustedAttackRate` and `MovementRate`, which nothing sets or reads until the round start calls condition 18. New
`IEffectServices.BuildTargetList` (the creature first, then the rest nearest first; `GDVars.targetList`) and `RemoveSpell` (a no-op until the spell lists are ported). SOURCE DEFECT (C# requirement): the berserk handlers
take `targetList[2]`; with no other creature in the arena the source reads a stale entry, and C# keeps the creature's target and side. Not ported: Dancing (57), which lowers the armor class by 4 on every condition it answers and
depends on `RecalcStats` putting it back; the messages; `CharHlp.RemoveSpell`.

Done 2026-12-22 (the spell effect handlers, effhndlr batch 5): `SpellEffectHandlers` ports Sticks to snakes (3), Dispelling evil (4), Dispel evil touch (34), Mind blank (58), Iron skin (60), Fire heals shock slows (87, the iron golem)
and Disruption (117). SOURCE DEFECT kept: no condition fires effect 58 (`fxengine.pas:331-514`), so Mind blank's handler (registered at `effhndlr.pas:1898`) never runs in play. Not ported: Spiritual hammer (63; it adds the hammer
item and readies it), Immolate (needs `InflictNonWeaponDamage`), Mirror image, Minor and Major globe and Reflect spell (they read the spell table and the spell being cast), Dancing; the messages.

Done 2026-12-22 (the remaining small handlers, effhndlr batch 6): `MiscEffectHandlers` ports Highlighted (13), Evil stench (79), Shock heals fire slows (101) and Paladin cure reset (110). The empty procedures (`EffNone`, `EffNoneB`,
`EffNoneC`, `EffMagicalBoots`, `EffLayOnHandsUsed`, `EffWantsToKill`) have no handler: an effect with no handler does nothing. SOURCE DEFECTS kept: Evil stench adds its penalty (118) to the creature with the stench, not the
affected target (`effhndlr.pas:1527`); Shock heals fire slows heals by `currentDiceCount` (the dice count of the last `RollDamageDice`, `fxengine.pas:679`) where the iron golem heals by the damage.
Still without a handler (the effect handler queue is otherwise done): Slow poison hit (15), Constitution regeneration (62), Drain one and two (67, 68) with `DrainLevels`, Fire touch (74) and Shock attacker (112), Spiritual hammer,
Immolate, Mirror image, Minor and Major globe, Reflect spell, Dancing and Grant item effect. Most wait on three unported routines: `FxEngine.InflictNonWeaponDamage` / `RollDamageDice` / `RestoreHitPoints`
(`fxengine.pas:84, 139, 163`), the spell table (`GDConsts.spellTable`, `magic.pas`), and the item-handler override.

Done 2026-12-22 (non-weapon damage): `EffectEngine` now has `RollDamageDice` (`fxengine.pas:677-681`; keeps the dice count in `EffectState.CurrentDiceCount`, which Shock heals fire slows reads),
`InflictNonWeaponDamage` (1004-1064: conditions 6 and, without a save, 20 change the damage; a made save takes none (reduction 1) or half (2); damage in a fight breaks a spell being cast; a creature that
goes down in a fight has its hit point effects ended, condition 13 run and `CreatureDowned` called) and `RestoreHitPoints` (1086-1111; a dying creature becomes unconscious and an unconscious one out of a fight gets up).
`IEffectServices` gained `InflictDamage` (`charhlp.pas:1323-1351`, shared with the attack resolver through `AttackResolver.InflictDamage`) and `CreatureDowned`. Not ported: the damage, "goes down" and "killed" messages (with the element
suffixes) and the pauses; `CharHlp.RemoveSpell` and `CbtMap.CreatureDowned` do nothing yet. These unblock Slow poison hit (15), Constitution regeneration (62), Fire touch (74), Shock attacker (112) and Immolate, whose
handlers are not ported yet.

Done 2026-12-22 (the damaging handlers): Slow poison hit (15), Constitution regeneration (62), Fire touch (74), Immolate (70) and Shock attacker (112) now have handlers, on `InflictNonWeaponDamage`, `RollDamageDice` and
`RestoreHitPoints`. Slow poison hit and Constitution regeneration put themselves back (10 and 60 minutes, unless the effect lock is set) and cost or heal 1 hit point (a creature on its last hit point is spared); Fire touch burns the
target for 2d6, half on a made type 4 save; Immolate burns every creature next to the one with it, friend or foe, for 1d6 of fire; Shock attacker gives an adjacent attacker twice its own damage as magical damage, putting the
damage and element in play back afterwards. Not ported: the messages, the roster redraw, the fireball icon and sound. Still without a handler: Drain one and two, Spiritual hammer, Mirror image, the globes, Reflect spell, Dancing and Grant item effect.

Done 2026-12-22 (the spell table and the spell protections): `GDConsts.spellTable` (`gdconsts.pas:1656-`, 114 rows of `TSpell`) is now `SpellTable` in `DeathKnightsOfKrynn.Core/Magic`, generated from the Pascal by script and checked
against the rows for Bless, Mirror Image, Snake Charm (targeting `$F0`) and the two globes. `FightAiServices.SpellSaveType` and `SpellAiPriority` read it (the first was a stub before). Mirror image (28), Major globe (59), Minor globe (63)
and Reflect spell (71) now have handlers. `EffectState` gained `AreaSpellActive`, `SpellTargets`, `TargetX/TargetY` and `Redirect`: Reflect spell replaces the `var character` its caller holds, so `Trigger` swaps the creature for the
effects after it. Source defect recorded: Mirror image takes 1 off the strength per image struck while the images are strength div 16, so below 16 no image is struck again. A spell outside the table (0 or past 114) cancels and
reflects nothing here, where the Pascal reads past the table (a C# requirement). Not ported: the lost-image and reflect messages, and the reflected spell's moving icon. Still without a handler: Drain one and two, Spiritual hammer,
Dancing and Grant item effect.

Done 2026-12-22 (Spiritual hammer and Dancing): Dancing (57) makes both armor classes 4 worse on each call (`RecalcStats` puts them right). Spiritual hammer (23) adds a +1 hammer (type 6, name ids 0/6/121, effect 23, special `$80`) unless the creature has one or
carries 16 items, takes it away on removal, and recalculates the statistics. Source defect recorded: the source's search for the new hammer steps past it, so the hammer is never readied (`effhndlr.pas:896-905`). Not ported: the "gains an item" message.
Still without a handler: Drain one and two and Grant item effect.

Done 2026-12-22 (Drain one and two): Drain one (67) and Drain two (68) now drain the attacker's target through `DrainEffectHandlers.DrainLevels`. It needed the class tables of `gdconsts.pas` (`ClassTables`, generated from the Pascal:
`classProgression`, THAC0, saving throws, the thief skill tables, the Constitution hit-point table, the training bits and the first-level hit dice) and the routines that use them, now `ClassCalculator`: `ClassSuborderIndex`, `ClassConAdj`,
`ClassConHpBonus`, `HitPointCap`, `AdjustLevelHitPoints`, `RecalcClassStats`, `RecalcSpellSlots`, `RecalcClericSlots`, `RecalcSaves` and `RecalcThiefSkills`. `IEffectServices` gained `ItemTable` and `RobeMoonPhase`. Each pass takes a level from the
highest class (on a tie the class with more experience for its level), moves the experience halfway into the level below, takes hit points by the same rules as a level loss (limited by `HitPointCap`), recalculates the class figures and forgets the
spells beyond the slots, a mage keeping its moon bonus. A creature with no levels or no maximum hit points is gone, and one with none left collapses. Source defects handled as C# requirements: a pass with no level above 0 does nothing,
the experience of level 1 (below the table) reads as 0, and the thief and Constitution tables read as 0 outside their ranges. Not ported: the drain messages and pause. Still without a handler: Grant item effect. `RecalcClassStats` is also what
the CoK importer's note says is missing after a load; wiring it into the import is not done.

Done 2026-12-22 (Grant item effect): the item handler override of `fxengine.pas:CallEffectHandler` is in `EffectEngine`: `State.HandlerOverrideActive` sends the next `CallHandler` to `EffGrantItemEffect`, which clears the flag and adds the item's
effect (strength 255, no end, run again on removal) or, on removal, takes it away. `CallItemHandler(creature, item, removed)` is the entry the callers use (`ViewChar.ToggleItemEffect`, Magic's curse removal), which are not ported yet.
Every DKK effect handler now has a port; the effect messages, pauses and animations are still to do.

Done 2026-12-22 (queue A1, the strength and ability rules): `StrengthEffects` (StrengthModifier, StrengthEffectToStrength, AdjustForNewStrength) and `EffectEngine.RecalcAbility` (`AbilityRecalculator`, with StrClamp and StatBonus) work an ability out again from its base, the
readied items and the effects: Strength (items, Strength, Frost giant strength and Enlarge effects; a fighter class gains exceptional Strength from a Strength effect past 18), Constitution (items, the class hit-point bonus, the maximum and current hit
points, and the Constitution regeneration effect from 20), Dexterity and Charisma (items, Friends). `RemoveEffect` now recalculates Charisma after Friends and Strength after Enlarge or Strength, as `fxengine.pas:257-260` does. Source defects kept:
Intelligence and Wisdom are never stored, and removing Constitution regeneration puts it back unless the effect lock is set. A creature with no class levels gets no Constitution bonus where the source divides by zero.

Done 2026-12-22 (queue A2, effect removal, taunt and clouds): `EffectEngine` gained `RemoveInvisibility`, `RemoveEffectWithMessage`, `IsHelpless` (effects 31, 52, 53) and `YellTaunt` (every okay creature of Intelligence above 3 on another side, not helpless,
failing a type 4 save, gets effect 91; `IEffectServices.Creatures` is the whole fight). `CombatState` gained `Clouds` (`SpellCloud`, GDVars.cloudList) and `Downed` (`DownedBody`, the creatures that went down in the fight), and `AreaEffects` ports
`RefreshExplosionMap` and `CountDownAreaEffects`: a cloud at 1 or less (or marked -1 when dispelled, which counts nothing down) gives back the terrain it covered, or the occupied marker where a body lies, and the rest are repainted. Not ported:
the is-cured, wants-to-kill and "the air clears a little" messages. Cells of a cloud outside the arena are skipped, where the Pascal writes past it.

Done 2026-12-22 (queue A3, the character rules): `CharacterRules` ports `PercentileRoll`, `HasEffect`, `EnemyTeam`, `GetCasterLevel`, `CanLevelUp`, `RemoveSpell` and `AddItemCopy`; `CountTeams` was already `CombatLoop.CountTeams`. `GetCasterLevel` is by the spell's class
(cleric or knight, ranger less 7, mage changed by the robe's moon, 12), 6 with no casting class, 15 for Fireball with a Stored fireball and 6 from an item (`EffectState.UsingItem`); `FightAiServices.CasterLevel` now uses it for the current creature in place of
its stub of 6, which gives Spell resistance's caster level a real value. `RemoveSpell` marks the first unused memorized copy used and is now wired into both service interfaces. `ClassTables` gained `RacialLevelCaps`. Not ported: the slot pool and heap
allocation of `AddItemCopy`. A spell outside the table gives caster level 0, and a monster race counts as at its cap, where the source reads past its tables.

Done 2026-12-22 (queue A4, the combat map rules): `CombatMap` (from `FightAiServices.Map`) ports `CombatSlot` (a creature's place in the fight from 1), `CombatCellX/Y` and `GetIconSize` (the creature holds its cell and icon size), `ViewCoordsValid` (the 7 by 7 view),
`GetIconTileDelta` (`iconDelta`), `CalcGridDeltas` (view cells from the view origin), `ClampIconPosition`, `ResolveTerrain` (the terrain under a cloud or a body), `IsValidCreatureLoc` (a footprint with no other creature and enterable terrain; a party creature
that moves takes its body off the downed and writes the terrain the body covered) and the bookkeeping of `CreatureDowned` (a party creature joins the downed with the terrain under it and leaves a corpse unless it lies in a cloud; every creature leaves the
arena and its initiative, movement and guard end). `CreatureDowned` is wired into the attack and effect services, so `InflictNonWeaponDamage` and the attack resolver now take a fallen creature off the map. Not ported: `BuildArenaArrays`, the fall animation,
the scroll, the sound and the pauses. The downed list is not limited to 8 as the Pascal array is. Whether a creature is a party creature (`combat.notPcNpc = 0`) comes from the fight's combatant list, or from its side when that list does not match.

Done 2026-12-22 (queue A5, the item rules): `EffectEngine.ToggleItemEffect` ports `ViewChar.ToggleItemEffect`: an item of special 0 or 2 grants or takes away its effect through the item handler (`CallItemHandler`), 3 and 5 work Strength out again, and 9 ends the Spiritual
hammer effect when unreadied. `ItemRules` ports `JoinItem` (merging stacks, filling to 255 and carrying the excess on), `HalveItem`, `CheckItemAvail` (the question about losing a spell scroll is a callback), `CannotCarryItem` (more than 15 items unless it stacks, or
the load over the weight allowance plus 1500) and `Magic.ItemReadable` (scrolls and cases). Source defect recorded: `JoinItem` compares charges, effect and special with themselves, so those never keep stacks apart. Not ported: the messages and the question screen.

Done 2026-12-22 (queue A6, viewchar healing rules). `PaladinAbilities` ports `CanHeal` (an Okay paladin, out of combat, without effect 109), `CanCure` (the same with cure ability left), `PaladinLayOnHands` (heals twice the paladin's level, then adds effect 109 for 1440 minutes) and `PaladinCureDisease`. `CombatMap.BandageDying` ports the charhlp scan for a dying party member and lets the AI's bandage check use it. Source defect recorded: `PaladinCureDisease` does nothing with the answer. Not ported: the "Heal whom?" and "Cure whom?" questions, the messages and the sheet redraw.

Done 2026-12-22 (queue B1, spell lookups). `SpellRules` ports `SpellKnown` (a deity gift among the memorized spells; the source never searches the first slot, kept as a source defect), `ClassCanCastSpell` (by cast class: wisdom and cleric, knight or paladin levels; ranger above 7 for druid spells; intelligence and mage or ranger above 8 for mage spells, with the body-armor rule for a human in combat), `CalcSpellRange` (an item casts at level 6; 0 with targeting becomes 1, 255 becomes 1) and `CalcSpellDuration` (Slow Poison 3780, 5d4 for 57 and 61, 1d4 x 10 + 40 for 59). `SelectSpells` makes the choice for `GenerateSpellList` modes 0, 1, 4 and 5. Not ported: scroll modes 2, 3 and 6, the level-sorted insert and headings (B4), and the `SpellSelection` menu (screens). A spell id outside the table reads outside the array in the source; C# gives "cannot cast", range 0 and duration 0.

Done 2026-12-22 (queue B2, target shapes). `SpellShapes` ports `ClampCell`, `SetLine`, `CollectAlong` and `CollectConeTargets` (the aimed line is extended to the cone's length in half-cells, cut short by terrain through the same walk the AI uses, then one or two extra lines or an area of 3 cells collect more creatures; it returns slots without the caster's), and `LightningAttackAt` and `LightningPath` (the bolt runs away from the caster, rebounds off impassable dungeon terrain, and doubles its length once after a near rebound; each creature struck goes to a callback). Source defects recorded: `found` is never cleared, so once a creature is met twice no later one on the line is added; the area list overwrites the line list without ending it; unset locals read 0 (C# requirement). Not ported: the missile animations. The callers (the spells themselves, queue B5 onward) supply the slot-to-creature mapping and the damage and save.

Done 2026-12-22 (queue B3, casting core). `SpellCaster` ports `ResolveSpell` (per target: a save when the spell has a save effect, damage halved or spared by it, then the effect for the spell's duration and the casting level or a given strength; a spell with range 255 makes an attack roll against the target and a miss counts as a save), `ApplyEffectToTargets` (last to first; Hold Person never works on a monster; Charm Monsters adds the caster's side times 128), `CastOneSide`, `HasteSlowLogic` and `SpellNoEffect`. `CastSpell` keeps the rules and takes the questions as callbacks: outside a fight a spell with no camp target may be lost (or an item used anyway), the caster turns visible, the memorized spell is spent unless an item is used, the handler runs with the spell current and is then cleared, and a failed aim in a fight is repeated until the player (or `noPrompt`) aborts, which spends the spell. `InitSpellFns` is only the handler registry (`Register`) and the unused slot; each spell registers as it is ported. `EffectState.SpellTargets` now holds nulls, as the source's nil targets do. Source defect recorded: Faerie Fire's and Charm Monsters' last target is given a made save that the effect adder reads as unaffected, though the header says it never saves. Not ported: the messages, the missile animations and sounds, and the screens of `CastSpell`.

Done 2026-12-22 (queue B4, scrolls and the spell list). `SpellNames` holds `GDConsts.spellNames` and the level labels, generated from the Pascal. `SpellList` is the list the menu shows: `Insert` (InsertSpellEntry: sorted by level, a repeat counts up "(N)", bit 7 gives a star), `AddScrollLine` (AddScrollSpellLine: scroll order, a level heading when the level changes) and `AddHeadings` (the grouping step). `ScrollRules` ports `RemoveSpellFromScroll` (the last match goes, the count drops, the scroll goes below 100), `AddScrollSpells` (identified under Read Magic, or for a cleric with a priest scroll; marked-only takes entries above $80) and `AddAllScrollSpells` (by robe order, $20 for order 1 and $10 for order 2). Scrolls are items in an immutable list, so the functions return the character with the changes. `SpellRules.GenerateSpellList` now builds the whole list for every mode (mode 6 and the others leave at once with no spell block, as the source does). `SpellCaster.SpellRemoveCurse` lifts Bestow Curse, else un-equips the first cursed item (it stays cursed, as in the source) and runs the item handler for a special effect above $7F. Not ported: the messages and the `SpellSelection` menu.

Done 2026-12-22 (queue B5, cures and healing spells). `SpellCaster` (now partial, in `SpellCasterHealing.cs`) ports Cure Light (1d8), Serious (2d8 + 1) and Critical Wounds (3d8 + 3), each with 1d8 more for deity 4 (Critical rolls its bonus before it looks at the targets), Heal (cures blindness and feeblemindedness, then restores all but 1d4 of the lost hit points, so a target within that of full is not healed), Heal Self and the Potion of Healing (2d4 + 2), Resurrection (a dead non-elf with Constitution left, full hit points), Raise Dead (dead or animated, 1 hit point, a point of base Constitution lost), Neutralize Poison (animated targets drop out of the spell), Cure Blindness, Cure Disease and `CuredDisease` (no disease exists in the game), and Restoration (the lost level that needs the least experience, a share of the lost hit points, experience back to the old total when it was the only lost level). `InitSpellFns` registers all twelve under their spell ids (3, 7, 17, 37, 39, 53, 58, 62, 67, 71, 75, 99). Source defects recorded: the handlers read the first target without checking it (C# does nothing without one); Restoration reads the experience table past its end for a class at level 17 or 18 (taken as -1). Not ported: the messages and the party-panel redraw.

Done 2026-12-22 (queue B6, protection spells). `SpellCaster` (in `SpellCasterProtection.cs`) ports Bless (the caster's own side only), Barkskin, Protection (spells 6, 16, 52, 54, 69, 101 and 112), Shield, Iron Skin, Resist Cold, Resist Fire, Globe and Minor Globe of Invulnerability, Blink and Immune Breath (each resolves its spell on the targets), Mirror Image (1d4 images in the high nibble of the strength, the casting level in the low one), Prayer (casting level plus 16 for the caster's side) and Fire Shield (the hot or cold shield and Shock attacker for the spell's duration; a quick-fight caster rolls 1d2 - 1, anyone else uses the menu). `InitSpellFns` registers them under their spell ids. The Fire Shield menu is two callbacks (`FlameChoice`, `ConfirmFlameAbort`); the source loops until the player picks or aborts, so with no menu set the spell is abandoned (a C# requirement, noted in the code). Not ported: the messages ("is Protected", "is Shielded", "is blinking" and the like) and the menu screens.

Done 2026-12-22 (queue B7, damage spells). `SpellCaster` (in `SpellCasterDamage.cs`) ports Burning Hands (the level in fire damage), Magic Missile ((level + 1) div 2 missiles of 1d4 + 1), Shocking Grasp (1d8 + level), Flame Strike (6d8), the Wand of Magic Missiles (2d4 + 2), Ice Storm (3d10), Fire Touch (no damage), Fireball (level d6; spell 64 rolls 1d3 x 2 + 1 dice; Delay Blast Fireball adds the level; outside a dungeon the targets are everyone within 2 cells of the aimed cell, the caster too), Lightning Bolt (the aimed cell, then the path away from the caster through `SpellShapes.LightningPath`), Cone of Cold (a 2-ray cone half the level long through `CollectConeTargets`), Harm, Slay Living, Disintegrate and Death Spell. `Shapes` and `InDungeon` are set with the fight. `InitSpellFns` registers all of them under their ids. Source defects: Harm on a target at or below the die wraps its Byte and kills it; the spells that do not go through `ResolveSpell` leave the element mask set, as in the source. Not ported: the messages, the view scroll to a fireball and the bolt's animation.

Done 2026-12-22 (queue B8, disabling spells). `SpellCaster` (in `SpellCasterDisabling.cs`) ports Charm Person/Mammal and Charm Person (a monster needs the charmable flag, and a creature bigger than one cell is refused; the charm records the caster's side in bit 7 and then runs the charm effect's handler), Charm Monsters, Mass Charm (targets in order while their highest levels add up to twice the caster level; each saves), Hold (the save modifier by the number of targets: -2 or -3 for one, -1 for two, 0 for three or four), Sleep (a 4d4 pool spent in target order, costs 1, 2, 4, 6, 10 or 20), Confusion (at most 2d8 targets), Fear (a 3-ray cone 6 cells long; a target that fails its save panics, goes on quick fight and loses its target), Feeblemind (the first target's save worsened for the cast), Power Word Stun (4d4, 2d4 or 1d4 by hit points) and Blind (while the maxima add up to 100), Faerie Fire, Entangle (outside a dungeon), Irresistible Dance (an attack roll, then entangled and dancing), Haste and Slow (through `HasteSlowLogic`), the Potion of Speed, and the plain Silence, Cause Blindness and Wand of Paralyzation. `InitSpellFns` registers all of them under their ids. Source defects recorded: Hold's modifier is unset for no targets or more than four (0 here); Power Word Blind rolls a threshold it never uses; Feeblemind's save is a Byte; Charm Monsters reads targets that may be nil (they are skipped). Not ported: the messages.

Done 2026-12-22 (queue B9, area and summon spells). `SpellCaster` (in `SpellCasterArea.cs`) ports Stinking Cloud and Cloudkill (a cloud of 4 or 9 cells in patchDir order around the target, terrain 29 or 28, the terrain under each cell remembered, walls skipped, the cloud put first in the list, every creature in the area handed to the terrain-effects routine once), Snake Charm (nothing), Knock, Spiritual Hammer (the effect, then its handler), Sticks to Snakes (only a first target under level 6), Dimension Door (through `IsValidCreatureLoc`), Flesh to Stone (the save decides) and Stone to Flesh (target back to Okay with 1 hit point; in combat its Downed record goes and its terrain returns), plus `CloudDispelled`. `EffectState` gains `SpellCost` and `SpellBudget` so the dispel chance can read the leftover spell cost like the source. Source defect recorded: `CloudDispelled` reads a `spellCost` that is stale outside Sleep and Power Word spells. Dispel Magic itself is B10. Not ported: messages and sounds.

Done 2026-12-22 (queue B10, changing spells). `SpellCaster` (in `SpellCasterChanging.cs`) ports Enlarge (Strength 18 with exceptional 0 to 100 by caster level 1 to 6, then 19 to 22), Reduce, Friends, Slow Poison, Strength (1d4, 1d6 or 1d8 by class), Giant Strength, Poison, Dispel Evil, Fumble (befuddled on a failed save, slowed on a made one), Youth, Dispel Magic (each effect under strength 255 on a d100 against 50 plus 5 a level above and minus 2 a level below its low nibble, then the clouds around the aimed cell) and the plain Detection, Invisibility, Ray of Enfeeblement, Bestow Curse, Invisibility to Animals and Turn Invisible, registered under their ids. Source defects recorded: Enlarge, Poison and the others read a nil target (C# returns); Strength leaves `bonus` unset for other classes (0) and stores bonus + 100 rather than the worked-out Strength; Giant Strength adds the effect even when it is no improvement, with an unset strength (0); Dispel Magic takes targets[1] on every pass. Not ported: messages and CbtMap.ScrollView.

Done 2026-12-22 (queue B11, monster attacks). `SpellCaster` (in `SpellCasterMonster.cs`) registers the effect handlers on the effect engine: Stored Fireball (78; casts Fireball with no prompt and ends the effect once it is cast), Gaze Charm (81; picks a target for Charm Person, turns toward it and runs the spell), the lightning breath (85; three breaths set at round 0, the monster's maximum hit points as damage with a type 3 save, along a bolt from the aimed cell that rebounds in dungeons) and the dragon breaths (90 acid, 100 death, 104 fire; a cone of 1, 1 or 3 rays and 6, 8 or 9 cells; it holds back when anyone in the cone is on its own side). Each breath ends the creature's actions. The monster's targeting is the `SelectTargets` callback and its facing the `DirectionToward` callback. Not ported: the messages, the creature info line and the breath and gaze animations. A missing effect node, which the source would read as nil, ends the handler.

Done 2026-12-22 (queue C1, spell rating for the AI). `SpellRating` ports RateSpellTarget (-10 for the wrong team, 1 when the spell would affect the creature by its own test or by lacking the spell's effect, then zeroed by a minor globe below level 4, a major globe below level 5 or spell resistance over 50), RateSpell (the caster itself for a self spell, else the creatures in range, nearest first, until one rates above 0) and PickSpellTarget (the nearest suitable creature through AcquireTarget, taken when it rates above 0). `AimTargetList` ports BuildAimTargets and AdvanceAimTarget: the creatures a player's aim may cycle through, nearest first, starting at the current target, wrapping, and staying put when the next one is off the arena. Source defect recorded: RateSpell returns its ShortInt score as a Byte, so -10 comes back as 246. Not ported: the moving icon between selections, the menu choice BuildAimTargets presets, and the yell target. AimAreaSpell and SelectSpellTarget belong to C2.

Done 2026-12-22 (queue C2, combat spell casting). `CombatSpellActions` ports SelectSpellTarget (a player aims through a menu callback; the computer picks the nearest suitable creature, or for an area spell the best cell), SelectCombatTargets (the targeting kinds: 0 the caster, 5 a pool of creatures against the caster level or 2d4, 8 to 14 an area around the aimed cell, 15 the aimed creature or else an area, and the rest 1 to 4 distinct picks, Hold Person never the caster), CastSpellCombat (a camp-only spell is refused; casting time under 3 casts at once through `SpellCaster.CastSpell` and ends the caster's actions; a longer one notes the spell, lowers the initiative by a third of the casting time to 1 at least and moves the caster later in the round through the new `CombatLoop.DelayTurn`), CheckAttackAlly (a yes records `CombatState.AttackedAlly`) and AimAreaSpell (each cell scored by the creatures its area covers using the areaHalfWidths table, the best one the caster reaches along a clear line, a tie one time in four, Fireball's radius one less outside a dungeon). `CombatLoop` now keeps its order as a list and steps by its turn index so the delay works. Source defects recorded: AimAreaSpell reads areaHalfWidths past its 3 columns for bigger areas (read as one run, with 0 past the end) and accepts rows under 24 only. Not ported: the messages, the combat interface redraws, the zone's attackedAllies flag. The spell menu, the aim menu and the yes/no question are callbacks the screens fill in (section F); wiring `CastSpellCombat` into `ICombatAiServices` is left to that work.

Done 2026-12-22 (queue C3, turn undead and leadership). `CombatSpecialActions` ports FindTurnUndeadTarget (the highest-level unpanicked undead at or below the cap in any range, the earlier of equals kept, the cap left at the level found), CombatTurnUndead (a d20 against the turning table; the column is the cleric level or the paladin level less 2, plus 2 for deity 2, levels over 8 folded into columns 9 and 10, less the zone's column offset; a positive entry makes the undead run, a negative one destroys it; the first success sets d12 affected, or d6 + 6 when destroying, with at least 6 destroyed guaranteed; a failed level lowers the cap; the turn ends and the attempts count goes up), LeadershipRoll (the order's base 20, 40 or 80 plus 5 a point of Charisma over 13 against d100) and UseLeadership (NPCs and monsters go on quick fight, then each conscious non-NPC knight may take each NPC off it; the pairs are returned for the screen to announce) and SweepAttack (one attack on each of up to the sweep budget of adjacent level-0 foes, the chosen one first). Source defects recorded: sweepTargets is never set above 0 anywhere in the source (cbtacts.pas:870 only clears it), so SweepAttack never sweeps as shipped; a knight order outside 1 to 3 leaves the leadership base unset (0 here). `RoundCreature.SweepTargets` is added. Not ported: the messages, the map centering and the leadership window; putting a turned undead out of play and downing a destroyed one are callbacks until the engine's PutOutOfPlayWithStatus is wired.

Done 2026-12-22 (queue C4, combat rules). `CombatRules` ports AgingDeaths (a living roster member within 10 years of its race's limit gets a warning and one past it dies of age as status Gone, with the witnesses counted afterwards; limits: elves 1600, half-elves 325, dwarves 525, kender 199, humans 120; the events are returned for the screens), MeleeAttack (refused with a ranged weapon that cannot be thrown or when an attack on an ally is declined; otherwise the target is locked, a sweep is tried, then a normal attack), ClearTarget (quick fight on, an ally target dropped), the move menu's UndoMove (movement, cell and facing restored; done when the old cell cannot be taken) with a `BeginMove` snapshot, and VictoryCheat (every enemy dead and off the map, every action ended; the caller checks the password). Source defect recorded: AgingDeaths never zeroes its witness count and does not reset it between deaths, so it starts at 0 here and accumulates. Not ported: the messages, the age windows and the map redraws.

Done 2026-12-22 (queue C5, after combat). `PostCombat` and `PostCombatState` port DetermineLootExp (a duel gives the current character's highest level x 100; otherwise each downed enemy adds its experience award plus hit dice x base maximum hit points, its money is pooled when it is not on the roster, its items go at the head of the treasure unless the zone says none, then pooled steel x 2, gems x 250, jewelry x 2200 and 400 per plus of the new items, divided by the party size less the members out of the fight), AwardExperience (10 percent more for a single-class character with a high prime requisite, a half for two classes, a third for three; none after a mirror duel; the level-up flag set) and DetermineCombatResults (fled, won or defeated; the 19 end-of-fight effects cleared; experience on a win; running members Okay again, unconscious ones back if they have hit points, dying and hitless ones at 1 hit point with the revive flag; a fled party keeps only its runners; a defeated party is removed whole and the party size zeroed; a demo duel settles only the winners). `TreasurePile` gains AddAtHead, Take and Clear. Source defect recorded: the share divides by the party size less nonAnimCount, which the Pascal would stop on at 0 (0 here). The source's own note: a cleric's Wisdom threshold is 14 where the others' is 15. Not ported: the summary screen, the treasure menus, the rejoice screen, PrintItemString and the monsters' cleanup; CharGen.RemoveCreature is a callback until chargen (D6).

Done 2026-12-22 (queue C6, messages): `ICombatMessages` (CreatureMessage, NameAnimation, SpellLine) with a null sink, `CombatMessageText` (the GDConsts texts), `CombatMessageRules.AnnounceHealStatus` and `PrintCastSpellMessage`. `EffectEngine.Messages` is the sink; `AddEffectWithMessage` prints "is unaffected" and takes an optional effect message; `SpellCaster.CastSpell` announces the cast in combat. Partial: the roster redraw, the out-of-combat cast form, the pause and ClearMessageWindow, wiring AnnounceHealStatus into the three cure spells, and the per-spell effect messages (still `// Unimplemented` at their spells) are left for the screens. Tests: CombatMessagesTests (6).

Done 2026-12-22 (queue D1, money): `MoneyRules` and `MoneyPool` (Characters/MoneyRules.cs) port all 16 `money` routines' rules with Word wraparound: CheckOverload, GiveSteel, TradeMoney, PoolMoney, CountPoolers, ShareMoney, DropMoney, TakeMoney, ParseMoneyType, DetermineTreasure, the appraisal values and keep-or-sell, and `NumberInput` for InputNumberMax. Source defects kept: ShareMoney's divisor counts animated members the first pass skips, its second pass wraps for an over-capacity member, TakeMoney tests the overload at the amount asked, kept stones are not counted or weighed (and lost when the character has no items). Partial: the overload messages, the take menu, the Sell/Keep and appraisal screens, and RecalcStats after appraising are screens. `PostCombatState.PooledMoney` is not yet the same object as `MoneyPool`. Tests: MoneyRulesTests (32).

Done 2026-12-22 (queue D2, time): `GameTime` and `MoonCalendar` (Core/Camp/GameTime.cs) port the 12 `gametime` routines plus the nested moon step: ValidateClock (Word clock; a year carry ages the party), ValidateRestTime, AdvanceTime, TimeOutEffects (the source's pointer walk, including its restart-at-the-first-effect quirk), DecrementRestTime, the rest menu's choices, CheckRestingHeal, CheckMemorizeDone, CheckScribeDone, AdvanceSpellPrep(Base) and CampRest. `ICampRestHost` is what the screens fill in (rest-time display, stop question, rest menu, announcements, interruption message). Source defects kept: the year aging each call at 256; the memorize and scribe loops finishing every pending spell in one call; the second-effect restart that ages the first effect twice. `PartyMovement` (script host) still keeps its own byte-memory clock; unify when the session is wired. Tests: GameTimeTests (18).

Done 2026-12-22 (queue D3, camp): `CampRules` and `CampFix` (Core/Camp) port the rules of 31 of the 36 `camp` routines: spell preparation time, resets, spell slots and the moon bonus, can-do checks, memorize and scribe rules, sorting, the spell-effects list, party order moves, the difficulty and speed settings, the save counter, and the whole Fix (cure rolls, fix and cure times, healing, status cures, counting needs) over `GameTime.CampRest` and `ICampFixHost`. Source defects kept: Fix's cure blindness acts on the current character and never spends a cure; ComputeFixTime's carried-over minutes; the mislabelled effect names; the unset special-slot count and score start at 0 (C# requirement). Not ported: RuleBookCheck and DecodeAnswer (the copy-protection question asked every tenth save; needs a user decision: the port skips it), and the menu flows CampMagicMenu, CampAlterMenu and NoncombatCastMenu (screens, section F). Open: CharGen.RemoveCreature for CampDropMenu (D6). Tests: CampRulesTests (29).

Done 2026-12-22 (queue D4, save and load, gameio, daxio): most of these routines are DOS plumbing, so they are classified, not ported. Ported (Core): `FileNames` (SanitizeString and SanitizeFileName with the source's skip-after-delete quirk), `GameKeyRules` (the Ctrl-S, Ctrl-U, Ctrl-D, Ctrl-C keys, TranslateJoystick, TranslateMouse, InputPending), `SaveRules` (ScanSaveFiles filter, AddCharToParty, AddCreatureToParty, SaveSize, the vault from the funds word, vault file size, MergeIcon). Marked Not applicable with reasons: disk prompts, BIOS text writes, volume labels, overlay reads, item-pool slots and the file-system wrappers. The DAX reader is the shared `ModernGoldBox.Formats.DaxArchiveCodec` (Partial: it rejects control $7F and overruns and reads $80 as a run of 128, where the source makes no progress on either). Still Not started: SaveChar, DeleteCharacterFiles and LoadCharIconAnim (need the decision on the port's own character file format; the party save is the JSON `DkkGameSaveCodec`) . Tests: SaveRulesTests (15).

Done 2026-12-22 (queue D5, shop, temple, vault): `ShopRules` (price at the zone's price level, GiveItemCopy, Buy from steel then the pool, the menu's enabled choices), `TempleServices` (the eleven services over `ITempleHost` for the questions and the Raise Dead, Remove Curse and Restoration spell handlers) and `VaultRules.MenuChoices` (Core/Camp/TownRules.cs). Source defects kept: the shop's price is unset for a price level outside its eight (the plain value here, C# requirement), and the stack join in GiveItemCopy is skipped for a character with no items. Partial: all menus and drawings, the buy messages, the vault file and the vault menu loop. Tests: TownRulesTests (31).

Done 2026-12-22 (queue D6, character creation): `CharGenRules` (Core/Characters) ports RemoveCreature, SetDefaultIcon, HpMinimum, CreateStartingItems (over a template lookup), the knight's petition result and AdvanceKnightOrder. `ChampionsCharacterImporter` takes an optional base item table; with it an imported character is worked out again with RecalcStats and RecalcClassStats as saveload.pas:551-553 does (RecalcAbility for Strength is still unimplemented: it needs the effect engine). FreeCreature, InitMouseJoystick and CalibrateJoystickInWindow are Not applicable. Still Not started (screens and the creation flow, section F): MainMenu, CreateCharacterMenu, DropCharacterMenu, ModifyCharacterMenu (with DisplayModifyField), TrainingMenu, AddCharacterMenu, CustomizeIcon (SetIconMenu, ShowIconFrames, CopyIconPics). `CampRules.DropFarewell` and the camp drop now have `RemoveCreature`. Tests: CharGenRulesTests (26).

Done 2026-12-22 (queue E1, partial): `PathingRules` (SignOf, IsDirToward), `ViewColorRules` (the three CGA color selectors, Valid3DCoords); PathFind and NextPathStep are the shared `GridPathStepper`. Not done, deferred to the screen batches (F): maptiles, mapcurs, DrawAutoMap, Load3DMap, DisplayMapView, SetViewColors wiring, MovePartyWilderness and the rest of the Partial view3d/explore rows.

Done 2026-12-22 (queue E2, partial): `ScriptRobberyRules` (RobMoney, RobItems, PartyIndexOf, MenuToOptions). The Partial eclvm/eclmenu rows stay Partial: they are ported in `ScriptMachine` for the opening and wait on the host screens (messages, menus, DisplayMonster, MenuHorizontalCharacterSelect, EclVerticalMenu, EclInputNumber) in batch F.

Done 2026-12-22 (queue F1, partial): `HorizontalMenu` (menucore.pas MenuHorizontal's keyboard rules: NormalizeMenu, spans, hotkeys, wrap, two-row moves, allow-exit digits). Not done: all of `textrend` (rendering, fonts, message window, input fields), `border` (frames), MenuVertical and its page/line movement, the mouse click handlers, and MenuHorizontal's drawing, timeout and portrait animation. These need the renderer and input hosts.

Done 2026-12-22 (queue F2, partial): `CombatMap.GetArenaContents`, `CombatIconVisible` and `ScrollViewTo` (the view-origin rules of ScrollView/BuildViewBuffer), with `CombatViewTests`. The three number-to-text helpers and RightAlignField are Not applicable. Not done: every drawing and menu routine in cbtmap, charhlp (DisplayParty, DisplayRoster, PrintHitPoints, PrintArmorClass, interfaces), combat (CombatMenu, MoveMenu, SpeedMenu, ManualControl), cbtacts (aim menus, missile animation), postcbt (loot and summary menus) and viewchar (DisplayChar, ViewCharMenu, item, spell, money and trade menus); they need the renderer and input hosts.

Done 2026-12-22 (queue F3, partial): `PictureBits` (ComputeMask, SrcNibble, MirrorBits, MirrorPairs, MirrorNibbles) and `PictureBitsTests`; SetVideoMode and RestoreVideoMode are Not applicable. Not done: the per-adapter tile blitters (CGA, EGA, Tandy), MirrorPic, RemapPic, GrabPic, ShowPic, FlushView, AllocPic, the portrait routines and the 8x8 symbol drawing. The shared renderer uses an indexed canvas, so these become canvas operations in the screen work.

Done 2026-12-22 (queue F4): `PointerRules` (MouseDirection, JoyZone, the button choice of GetJoystick) with `PointerRulesTests`. The INT 33h mouse routines and the game-port probe and read are Not applicable (the host window and its input supply them). Not done: CalibrateJoystick and JoyButton (they depend on the game-port read); the host would feed calibrated thresholds into JoyZone if joystick support is wanted.

Done 2026-12-22 (queue F5, partial): `MusicSwitch` (which driver owns the speaker; SendSoundCommand, RestoreSoundDriver, StartMusic, StopMusic) over an `ISoundDrivers` seam, with `MusicSwitchTests`. Not done: sounddrv (SoundCommand, StartSound, the timer hooks, the voice writes) and musdrv (DriverCall, StartDriver, StartPlayback, StopHook), plus loading the driver image and music banks from MUSIC.DAX; they run the original 8086 drivers and belong in `ModernGoldBox.Emulation` behind `ISoundDrivers`.

Done 2026-12-22 (queue F6, partial): `GameConfig` (the dkk.cfg reader: display, sound and input letters, the two save paths, joystick calibration; the path check; ReadMenuChoice's key test) with `GameConfigTests`; HeapErrorHandler is Not applicable. Not done: the first-start questions, overlay and heap set-up and video-mode start (DOS), `intro` (Introduction, DelayOrKey, FinishIntroduction, Credits: screens), `gameinit` (InitializeGame, ResetGameState, LoadItems) and `copyprot` (CopyProtection, Decode). Copy protection needs a user decision (see D3): the port skips it, and the rows stay Not started until the user decides.

Done 2026-12-22 (combat display, missiles): `MissileFlight` (Core/Combat) ports `AnimateMissile`'s choice of pictures, pace and sounds by item type, with `CopyIconFacing`/`BuildIconFacings` and the path of `CombatAnimateMovingIcon` (the icon steps a third of a cell, 8 pixels, along the same line `PathFind` walks). `FightAiServices.AnimateMissile` plans the flight; `FightSession.TakeFlights` hands them to the screen, and `CombatView.BeginFlight`/`AdvanceFlight` play them after the attacker's pose, a step a frame at the weapon's pace. Not done: the missile sounds (no DKK sound is wired), the multi-pass camera of a long shot (the view centres between the ends when they are within 6 cells), and the flight before the rolls (it plays after the turn's step, as the pose does). Tests: `MissileFlightTests`. Still open in the display: the move animation (scroll and step sound), the spell and damage flashes, `PrintNameStringAnim`.

Done 2026-12-23 (combat display, the move): `BeginStep` sets `ShowTurn` (movementOption, an icon in view, or the party's side; combatai.pas:367-369) and `MoveCreature` keeps each shown step as a `MoveStep` (`FightSession.TakeMoves`). `CombatView.QueueSteps`/`AdvanceSteps` show them one at a time: a quick fighter whose new cell is out of the view first scrolls to the cell it leaves (delta 2), then the view follows the creature (delta 1, or 3 for a quick fighter) and the creature is drawn on its new cell (cbtacts.pas:425-472). A step that is out of sight is not shown. The player's own move now scrolls with delta 1 as the source does (it was 3). Pose and missile of the same turn wait until the steps are shown. Not done: the step sound (no DKK sound is wired), the free attacks and guards that happen between steps are shown after the walk (the turn is played whole), and a step is held 120 ms where the source draws and goes on (`PORT DEFECT` on `CombatView.StepMilliseconds`). Tests: `CombatMovementTests` (two new).

Done 2026-12-23 (combat display, messages and flashes): `InflictNonWeaponDamage` now says what the source says (fxengine.pas:1017-1064): "takes N points of damage" with the element text, "lost a spell", and "goes down" (", and is dying", or "is killed") through `ICombatMessages`, which a fight fills with a `CombatCueLog` (`FightAiServices.Cues`, `FightSession.TakeCues`). Every effect that already called `NameAnimation` or `CreatureMessage` (an effect added, uncurse, unaffected) is shown too. `CombatCuePlayer` (Presentation) shows each cue: the name and the message in the panel at column 23, and for `PrintNameStringAnim` the flash over the creature, COMSPR slot 22 for an effect (round textDelay + 1 times) or 24 for damage (once, then the text delay), four frames of 70 ms (charhlp.pas:1266-1305). A creature out of the view is scrolled to first. SOURCE DEFECT kept: the element texts have no space before them ("damagefrom fire", gdconsts.pas:733-747), and a mask of 0 reads "from magic" (fxengine.pas:1030-1031). Not done: the effect and damage sounds; the messages are shown after the turn, not as each effect happens; the spell bolts and other `CombatAnimateMovingIcon` calls of `magic.pas` (the spells' own pictures). Tests: `NonWeaponDamageTests` (11 new).

Done 2026-12-23 (combat display, spell bolts): a spell cast in combat now sends its bolt, `MissileFlight.PlanSpell` (magic.pas:1033-1062): four pictures of animation slot 18 at pace 30 from the caster to the aimed cell, then for the area spells the burst of `ScatterBurst` (charhlp.pas:ScatterCombatIcon 1808-1853): stinking cloud and cloudkill 1 radius (slots 26, 27), fireball and delay blast 3 in a dungeon and 2 on the overland map, delayed fireball always 2 (slot 24), ice storm 2 (slot 25), rings of `radius * 3 + 1` strewn pictures with the view centred on the target. Each target after the first of Faerie Fire, Charm Monsters and the other `ApplyEffectToTargets` spells gets its own bolt (1259-1264, no burst); a lightning bolt's stretches (`SpellShapes.LightningPath`, 1990, pace 50) and the monsters' gaze (cell 18, 50), lightning breath (cell 19, 50) and dragon breath (cell 18, one picture, 30) fly too. They ride `FightSession.TakeFlights` with the missiles. Not done: the spell sounds (the sounds are carried but not played), the bolt shown before the spell's rules run, the reflected-spell icon (`SpellEffectHandlers`, effhndlr.pas:1416) and the aim cursor's hop between targets (cbtacts.pas:1711), the multi-pass camera of a long shot, the "gazes" and "breathes" messages. A ring is held 60 ms (`PORT DEFECT` on `CombatView.RingMilliseconds`). Tests: `MissileFlightTests` (14 new).

Done 2026-12-23 (sound effects): `DeathKnightsOfKrynn.Audio` holds the driver's data, generated by `tools/emit_dkk_sound_driver.py` from the data region of `origin source/death-knights-of-krynn/src/sounddrv.asm`. It is the same driver as Champions of Krynn's (the same voices, script opcodes and table layout; the code is the same bytes with the data linked 0EFh bytes into the segment, not 120h), so the shared `SoundDriverPlayer` plays it with `LinkedBase = 0xEF`. `DkkSoundEffects` (MonoGame) renders a sound and plays it as `SoundCommand` is told (sounddrv.pas:46-74: 0 enables, 1 and 255 silence, 2 to 14 play sound command - 1 on the Tandy voices in Tandy mode and the speaker otherwise). The device is `sound.device` in appsettings.json or `--sound-device` (Off, Tandy, any other card is the speaker). It sounds: the step in exploration (3D and overland step, turns) and in combat (a creature's walk and the player's), a hit or a miss (cbtacts.pas:803, 849, 864), a creature's fall (cbtmap.pas:549, 561), the effect and damage flashes (charhlp.pas:1283-1286), the missiles' and spell bolts' sounds, a burst's, and the ECL SOUND command's cue 1 to 6 (eclvm.pas:1566-1575). Not done: music (`StartMusic`, cues past $7F, MUSIC.DAX and the AdLib, CMS and Roland drivers), the sound on/off key (fixmain.pas:89, 100), `callSoundMode` of the ECL call selector $3204 (eclvm.pas:1368), the 50 ms pause after an exploration step, and the sounds of spells cast from the camp. Tests: `DeathKnightsSoundDriverTests` (31), `CombatSoundTests`.
