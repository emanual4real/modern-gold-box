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
`StandInCombatServices`: every service does nothing, a party member's turn puts every monster out of the fight, and a
monster's turn does nothing. So the party still wins, but through real rounds: initiative is rolled, a surprised party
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
`EquipWeaponAndArmor` and `CalcWeaponPriority` (the item
tables), `PickCastableSpell` with its sort helpers (the spell table), and `CheckKeystroke`. Nothing calls `CombatAi` yet; the
stand-in turn is still `StandInCombatServices.Act`.

Unimplemented:

- The members of `ICombatAiServices`: the arena, pathing and attack routines behind the move and attack.
- The members of `ICombatLoopServices`, the largest being the player's turn (`ManualControl`, `MoveMenu`, `MeleeAttack`) and the AI.
- The four `IRoundStartServices` members above.
- The combat start effects (`COMBAT_START` and 22, `combatst.pas:858-859`) and the screen of `CombatStart`.
- The creatures' turns of the fight (`Combat.CreatureAction`'s player and AI choices). A party member's turn defeats every
  monster (`PORT DEFECT` in `StandInCombatServices`), so the party wins every fight. This replaces a fight that is not
  ported, and is the largest gap.
- `DetermineCombatResults` (`postcbt.pas:140-232`): who ran, who lives and revives, the
  party's defeat, experience and loot. `PartyDefeated` is only what `$2E` set.
- `RecalcStats` of each member, the loot menu, the vault, shop and temple screens.
- The interface state, redraws and the overland cursor, which the host owns.
