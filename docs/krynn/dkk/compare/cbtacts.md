# `cbtacts.pas` and `combat.pas`: Champions of Krynn and Death Knights of Krynn (combat actions)

Sources compared 2026-12-24 (`tools/pascal_routine_compare.py cbtacts combat combatai`, then the routines read):

- CoK: `origin source/champions-of-krynn/src/cbtacts.pas` (1988 lines), `combat.pas` (614)
- DKK: `origin source/death-knights-of-krynn/src/cbtacts.pas` (2248), `combat.pas` (599)

Part of the shared combat plan ([../../shared-combat-plan.md](../../shared-combat-plan.md)). This first pass covers the player-visible
differences found in `cbtacts.pas` and `combat.pas`; `combatai.pas`, `effhndlr.pas`, `magic.pas`, `cbtmap.pas` and
`postcbt.pas` are compared separately. Most other routines differ only by renamed fields and constants (damage rolls, the helpless
"slays" path, guarders' attacks, flee, ranged penalty).

Same behavior, no decision needed: weapon damage and the backstab multiplier (CoK's dual-class term aside), `AttemptFlee`
(movement comes from `CalcCreatureMovement` in CoK and `RecalcMovement` in DKK, see `charhlp.md`), `GuardersAttack`,
`RecalcAttacksLeft`, `AttacksFromRate`, `SweepAttack` (the budget is CH-D2 in `charhlp.md`, already decided: DKK gets CoK's limit).

## Decisions

All answered by the user on 2026-12-24 unless marked. DKK is the shared behavior; CoK changes.

| ID | Difference | CoK | DKK | Effect on the player | Decision |
|---|---|---|---|---|---|
| CB-1 | Attacking an ally (`CheckAttackAlly`, CoK `cbtacts.pas:1456`, DKK `:1382`) | After "Attack Ally" is answered yes, every healthy NPC in the party turns hostile and drops its target | Only the ally-attacked flags are set | One mistaken yes no longer turns all NPC allies against the party | **DKK**. Built 2026-12-25 (C4a) |
| CB-2 | Turn undead column (`CombatTurnUndead`, CoK `:676`, DKK `:681`) | Cleric level (with a dual class), +2 for deity 2 | Higher of Cleric level and Paladin level - 2, +2 for deity 2; above 8 maps to column 9 or 10; the zone's column offset lowers it | Paladins turn undead; high levels turn more reliably; some zones weaken turning | **DKK**. Built 2026-12-25 (C4a); in CoK only, undead of level 12 stay immune (user, 2026-12-25) |
| CB-3 | Turn undead count | 1d12 affected | A destroy entry (negative) affects 1d6+6, else 1d12 | Destroying undead can hit more at once | **DKK**. Built 2026-12-25 (C4a) |
| CB-4 | Turn command shown (`CombatMenu`, CoK `combat.pas:326`, DKK `:375`) | Cleric (or a dual-class Cleric) | Cleric, or Paladin above level 2 | The Paladin gets the Turn command | **DKK**. Built 2026-12-25 (C4a) |
| CB-5 | Combat commands | `Move View Aim Use Cast Turn Yell Done`; Done opens Guard, Delay, Quit, Bandage, Auto, Speed, Exit (`DoneMenu`, CoK `:528`) | One list: `Move Aim Use Cast Turn Guard Quick Delay Bandage Yell View Speed End` | The Done sub-menu goes away; Guard, Quick, Delay and Bandage are on the main line | **DKK** |
| CB-6 | Which creatures get no free attack when you step away (`AttacksOfOpportunity`, CoK `:437`, DKK `:464`) | Not helpless, not `turned` | Not helpless, not `panicked`, not Entangled | `turned` (CoK) and `panicked` (DKK) are the same field renamed (set by the fear and turn effects, `effhndlr.pas` CoK 1080, DKK 1009; read at the same places). Only DKK's Entangled exclusion is new: an entangled creature gets no free attack | **DKK** (user, 2026-12-24). Built 2026-12-25 (C4a) |
| CB-7 | Backstab (`IsBackstab`, CoK `:1320`, DKK `:1255`) | Thief level, or Thief level of an earlier class | Thief level only | A dual-class Thief cannot backstab; dual classing is already removed. The Hoopak still backstabs: `C_Item.HOOPAK` is 67 (`c_item.pas:8`) and DKK writes 67 directly, so the allowed weapons (none, Hoopak, types 3, 4, 17 to 19) are the same | **DKK** (user, 2026-12-24). Built 2026-12-25 (C4a) |
| CB-8 | Computer spell choice, see the CB-8 table below | | | | **Reviewed 2026-12-24, CB-8a to CB-8f decided 2026-12-24** |
| CB-9 | Knight leadership (`UseLeadership`, DKK `cbtacts.pas:2179`) | None | At the start of combat each Knight rolls (d100 under 20, 40 or 80 by order, +5 per Charisma above 13) to take manual control of each healthy NPC ally | CoK Knights gain leadership | **DKK**. Built 2026-12-25 (C4a); CoK party members also leave quick fight as each fight starts, as in DKK (user, 2026-12-25) |
| CB-10 | Aging deaths (`AgingDeaths`, DKK `combat.pas:123`) | None | After a fight, a member near the race's age limit is warned and one past it dies of age | CoK characters can die of old age after combat | **DKK** |

Built 2026-12-25 (C4b): the attack and damage routines are shared (`ModernGoldBox.Core.Combat.AttackRules`); see "C4 progress" in the plan.
Decided (user, 2026-12-25), both games: weapon damage below 0 is 0; both sources wrap it to about 250.

Notes for the implementation: CB-9 and CB-10 add behavior to CoK (a `Krynn.Core` rule, since both are Krynn games); CB-1 and CB-5
remove CoK behavior. Each gets a `DECIDED (user, 2026-12-24, CB-n)` comment where the code differs from CoK's Pascal.

## CB-8: computer spell choice, full review

Read: `combatai.pas` CoK 67-298 and DKK 30-249, `cbtacts.pas` CoK 1049-1112 and DKK 985-2177, both `CombatAiControl`.
The turn order of `CombatAiControl` is the same in both games (check keys, morale, item, queued spell, turn undead, spell, then
equip and move or attack); DKK first picks a target when it has none and again before a queued spell resolves. Only the spell
and item steps differ.

| ID | Step | CoK | DKK | Effect on the player | Proposed |
|---|---|---|---|---|---|
| CB-8a | Computer-controlled item use (`SelectItemToUse`, CoK `combatai.pas:199`, DKK `:104`) | Works: an equipped magic item that is not readable and has a spell is used when `DecideCastSpell` accepts it, over 1d7 passes of falling priority | Never: nothing sets `chosen`, so it always returns False. **SOURCE DEFECT**, `combatai.pas:104-141`; the port keeps it (it still rolls its die) | In CoK, monsters and NPC allies fire wands and use rings and the like. In DKK they never do | **CoK for both games** (user, 2026-12-24): DKK's `SelectItemToUse` defect is fixed with CoK's working logic; tag `DECIDED` where DKK differs from its Pascal |
| CB-8b | Which spell is chosen (`SelectSpellToCast`, CoK `:251`, DKK `:224`) | Up to 1d7 passes with the minimum AI priority falling from 7; each pass makes three random picks among memorized spells; the first that `DecideCastSpell` accepts is cast. Entry 0 is never considered | Sorts the castable memorized spells by AI priority, highest first, repeats skipped, and takes the first one `RateSpell` rates above 0 (the sort skips the first slot) | DKK casters cast their best-priority spell that can have an effect. CoK casters cast a random acceptable one, so they often cast weaker spells first | **DKK** (user, 2026-12-24) |
| CB-8c | Whether it casts this turn | Casts whenever a spell is accepted and magic is allowed | Casts only if d100 beats 4 x (Fighter + Knight + Paladin + Ranger levels) and the spell's priority is at least a d5 | In DKK, fighting classes (Knights, Paladins, Rangers, fighting NPCs) cast less often, and low-priority spells are cast less often | **DKK** (user, 2026-12-24) |
| CB-8d | What counts as a useful target | Buffs and healing always accepted; Cure Light Wounds needs a hurt adjacent ally (`FindCureTarget`); an area spell is refused if any possible aim point could hit a non-enemy who fails a saving throw rolled at once; others need an enemy in range | `RateSpellTarget` per spell: 1 if the spell would affect the target, 0 if not, -10 if it is on the wrong team; checks existing effects, immunities (sleep, hold, charm, fear, confusion, poison, electricity, fire), a level cap on Sleep and Cloudkill, minor and major globes by spell level, and spell resistance above 50 | DKK spells are not wasted on targets that are immune, already blessed or already asleep. CoK may cast Sleep on a sleeper or a bolt on an immune creature | **DKK** (user, 2026-12-24) |
| CB-8e | Area spell aiming (`AimAreaSpell`, DKK `cbtacts.pas:2063`) | No search: the aim comes from a random target; the CoK check only refuses a spell that could hurt a friend | Scores every cell, sums `RateSpellTarget` over the creatures the area covers (friends count -10), and aims at the best cell reachable along a clear line, a tie taken 1 time in 4; a fireball's radius shrinks by one outside a dungeon | DKK monsters and NPCs place fireballs and similar spells on the best group and avoid hitting friends. CoK avoids friends by refusing, not by aiming | **DKK** (user, 2026-12-24) |
| CB-8f | Healing aim | Cure Light Wounds goes to the most hurt adjacent ally, or a fallen ally on a corpse square unless a creature is below 8 hit points | Cure spells (Light, Serious, Critical, Heal) are rated 1 for any target below maximum hit points; the target is the nearest suitable ally picked by `AcquireTarget` | CoK heals the most hurt adjacent ally and can raise a fallen one; DKK heals the nearest hurt ally | **CoK** (user, 2026-12-24; taken as CoK's `FindCureTarget` for both games, as in 8a; the rating of DKK's other cure spells stays 8d) |

Other differences found in `combatai.pas` (less visible):

| ID | Routine | CoK | DKK | Effect | Proposed |
|---|---|---|---|---|---|
| CB-11 | Weapon range of the computer (`AiMoveAttack`, CoK `:471`) and the player's aim menu (`CombatAimMenu`, CoK `cbtacts.pas:1802`, DKK `:1748`) | Uses the weapon's table `range` minus 1 | Uses the table `range` | If the two item tables store range the same way, every ranged weapon reaches one square farther in DKK. The range penalty itself uses range - 1 in both (`ApplyRangePenalty`). To check against the item data in the base-items comparison | **DKK** (user, 2026-12-24); table check done 2026-12-24: the two local `ITEMS` files have identical `range` bytes (byte 12 of every record; they differ only in type 39 byte 13, class mask 1 vs 5, and type 45 byte 6, 0 vs 128). So every ranged weapon's computer reach and aim-menu range is one square longer in the shared (DKK) rule: for example a type 2 or 3 weapon with table range 4 reaches 3 squares in CoK and 4 in DKK, a type 22 weapon with table range 22 reaches 21 and 22. Melee is unchanged. Built 2026-12-25 (C4a) |
| CB-12 | Morale flight (`CheckMorale`, CoK `:659`, DKK `:542`) | A creature that flees in panic also loses effects 74 and 75 | Does not | CoK removes two status effects when a creature runs away; the ids are CoK's own numbers: 74 is Random Dispel Magic and 75 is Dragon Slayer (`effhndlr.pas` CoK registration), not DKK's Fire Touch and Cold Vulnerable. Nothing is removed in the shared rule (DKK) | **DKK** (user, 2026-12-24): nothing is removed; the `effhndlr` comparison still lists what CoK removed |
| CB-13 | Direction a fleeing creature heads (`AiMoveStep`, CoK `:371`, DKK `:311`) | `facing - ((facing + 2) mod 4) div 2` | The same, plus 1 | Fleeing creatures head one direction step different, which changes which arena edge they run to | **DKK** (user, 2026-12-24) |
| CB-14 | Turn undead AI (`TurnUndeadAi`, CoK `:119`, DKK `:87`) | Cleric, or a dual-class Cleric above the threshold | Cleric, or Paladin above level 2 (follows CB-2 and CB-4) | Computer-controlled Paladins turn undead | **DKK** (user, 2026-12-24). Built 2026-12-25 (C4a) |

Same in both: `AiCanStep` (the effects checked are the same ids, 32, 30, 99 and 63, under different names), `CalcWeaponPriority`,
`EquipWeaponAndArmor`'s logic, `FinishRound`, the approach pattern roll, the 20-pass limit in `AiMoveAttack`, `CheckKeystroke`
(the magic toggle is key 2 / Alt-M in both). The dual-class terms disappear (already decided).

## Thrown Spiritual Hammer

Decided by the user on 2026-12-26, for CoK and DKK: a thrown Spiritual Hammer comes back and stays readied. It replaces the behavior of
`MakeAttack` (CoK `cbtacts.pas:925-949`, DKK `:927-956`), which removes it after one throw without dropping it into the treasure.
