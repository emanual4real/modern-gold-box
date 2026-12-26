# Effects: completed work

> 2026-12-26: CoK's camp spells now run on the shared spell caster (`CampCastCommand`, `ChampionsCampCaster`). `CampSpellHandlerDispatcher`, `AbilityEffectSpellService`, `NoncombatRemovalLayer` and `CombatEffectApplicationConditionService` are gone; text below naming them is history.

Related: [pending](../pending/effects.md), [notes and catalog](../reference/effects-notes.md).

Status values are defined in [PLAN.md](../../../PLAN.md#status-values).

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
the shared effect engine (`Character.CombatRemovalHandler`, since 2026-12-25;
used by the combat AI's equipment pass and the player's combat item menu): 3, 13, 15, 18, 28, 71, 76, 79, 80, 81, 82, 86,
87, 88, 95, 112 and 117. PORT DEFECTS: 73 and 112 read `currentDamage` and the
element mask as 0 when no damage is being dealt; 81 and 88 honor the
paralysis immunities. SOURCE DEFECT: 81, 86, 87, 88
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
