# `effhndlr.pas` and `fxengine.pas`: Champions of Krynn and Death Knights of Krynn (the effects engine)

Sources compared 2026-12-24: CoK `effhndlr.pas` (2238 lines), `fxengine.pas` (1146); DKK `effhndlr.pas` (1958), `fxengine.pas` (1184).
Method: `tools/pascal_routine_compare.py effhndlr fxengine`, the registration tables of both `InitEffectHandlers`, then every handler
pair read statement by statement. Part of the shared combat plan ([../../shared-combat-plan.md](../../shared-combat-plan.md));
the spell routines of `magic.pas` are compared separately, and `fxengine.md` (rolls and `DAMAGE`) stays as written.

## How the engine is built (same in both games)

- 120-odd effects, each with a handler `procedure Eff...(creature, effect record, removed)`, registered by id in `InitEffectHandlers`.
- `TriggerEffectsWithCondition(condition, creature)` runs the handlers of one list of effect ids, in order, for each of the 25 conditions
  (0 to 24: attacker veto, saving throw, damage taken, turn start, and so on). The condition numbers and meanings are the same in
  both games; **what differs is which effects each game puts in each list**, because the games have different effects.
- Shared mechanism, per-game data: the engine, the conditions and the common handlers can be shared; each game registers its own
  handlers and its own condition lists. The effect ids are already one list in the port (`unified-ids.md`).

## Handlers that behave the same

About 70 handlers are the same logic under renamed fields and constants (same ids, same dice, same messages): Bless, Sticks to Snakes,
Set Attack Damage, Protection from Evil, Resist Cold and Fire, Charm, Slow Poison hit, Shield, Half-elf and Elf resistance,
Spiritual Hammer, Invisible, Dwarf hit and defense bonuses, Helpless, Mirror Image, Blind, Blinking, Confusion, Minor Globe,
Poison and Strong Poison attack, Paralyzing hit, Ghoul paralysis, Displaced, Berserk, Confused Berserk, Evil Stench, Fear, Dragon Fear,
Reflect Spell, Con save and regeneration, Immune to cold, breath, paralysis, sleep and charm, Zap Attacker, Prayer, Ranger and type damage
bonuses, Grant Item Effect, Half Damage From Weapon Class (CoK "half pierce and bash"; the test differs, see `unified-ids.md`),
Fire and Cold Shield (CoK "fire and cold vulnerable"), Protection from Normal Missiles, Weapon Resistance, Haste ages the creature once.
These handlers are one implementation, `Krynn.Core.Combat.Effects.KrynnEffectEngine`, since 2026-12-25 (C5b), when each pair was read again
statement by statement. That reading found the end of Slow Poison, listed here until then, and Immolate to differ (EH-11, EH-12).
Differences that matter are listed below. DKK's handlers also skip when the interface is not "in combat" (`IN_COMBAT`); that changes
nothing for a player because the conditions only fire in combat.

## Decisions

Proposed default: DKK, as for the rest of the plan. Fill in **Decision** with the user's answer.

| ID | Where | CoK | DKK | Effect on the player | Proposed | Decision |
|---|---|---|---|---|---|---|
| EH-1 | Silence (`effhndlr.pas` CoK 916, DKK 846) | Sets "can cast" to 0 | Also cancels a spell already queued: "lost a spell", the spell is removed and the turn ends | A caster silenced after choosing a spell loses it in DKK; in CoK the queued spell still resolves | DKK |  **DKK** (user, 2026-12-24) |
| EH-2 | Stinking cloud cough (`ConsiderTerrainEffects`, CoK `fxengine.pas:506`, DKK `515`) | A creature that saves starts coughing; coughing blocks casting and items | Same, and a spell already queued is lost ("lost a spell") | The same cancel-the-queued-spell rule as EH-1 | DKK |  **DKK** (user, 2026-12-24) |
| EH-3 | Coughing armor class (`EffCoughing`, CoK 1021, DKK 952) | Front and rear armor class both become the rear value minus 2, with a floor at 50 | Both drop by 2, no floor | In CoK a coughing creature loses its Dexterity and shield bonus to front armor class as well; in DKK it only takes 2 off each | DKK |  **DKK** (user, 2026-12-24) |
| EH-4 | Disruption (`EffDisruption`, CoK 2086, DKK 1807) | A creature whose type bit 2 is set is destroyed if undead, else takes double damage; a creature without bit 2 is unaffected | Bit 2 set: double damage. Bit 2 clear and undead: destroyed | A weapon of disruption destroys different undead in each game; DKK also destroys undead without bit 2 and no longer destroys undead that have it | Per game | **Each game keeps its own rule** (user, 2026-12-25; replaces "DKK", 2026-12-24). See "EH-4 evidence" below |
| EH-5 | Poison hit (`PoisonTarget`, CoK 1412, DKK 1209) | Kills on a failed save | A creature with the poison-immune flag (bit $08) is not killed | Constructs and similar monsters shrug off poison attacks in DKK | DKK |  **DKK** (user, 2026-12-24). No CoK monster has the flag, so CoK is unaffected today |
| EH-6 | "Goes Down" line (`InflictNonWeaponDamage`, CoK `fxengine.pas:974`, DKK `1004`) | Adds ", and is Dying" or replaces it with "is killed" | Only for creatures without the immune flag $08 | Creatures with that flag just "Go Down" | DKK | **DKK** (user, 2026-12-25). CoK's byte is `targetFlags`; no monster in `MON1CHA` to `MON3CHA` has bit $08, so CoK is unaffected today |
| EH-7 | Harmful terrain cloud (same routine) | An acid pool (CoK's second cloud kind) burns 1d6 per round | A cloudkill cloud kills levels 0 to 4, saves at level 5 (-4 on the roll) and level 6, and leaves level 7 and above alone | The hazard is different content: CoK has acid pools (effects 70 and 80); DKK has the Cloudkill cloud (spell 91 is a no-op placeholder in CoK, `magic.pas:330`). Both hazards stay, each in its own game, unless you want one in both | Keep both, per game |  **Both** (user, 2026-12-24): acid pools stay in CoK content and Cloudkill clouds in DKK content; the shared engine supports both hazards |
| EH-8 | Saving throw while Dancing (`RollSavingThrow`) | No effect | A dancing creature's roll is 1: the save fails even on a 20 | A creature under the Dancing effect (DKK content) cannot save. CoK has no Dancing | DKK (already in `fxengine.md`) |  **DKK** (user, 2026-12-24, also so that Dancing works in CoK if it is ever added); CoK is unaffected today: CoK's own effect 57 is a different effect (+2 attack and armor class, unified id 131), so no CoK creature is "Dancing" |
| EH-9 | Stinking cloud lookup of the caster | Finds which creature cast the cloud (`FindCreatureAtCell`) before applying cough and nausea | Does not | The caster of the cloud is the "current character" for the effect's messages and flags in CoK; DKK uses whoever is acting | Check in `magic.pas`, then DKK |  **Decided** (user, 2026-12-24) by MG-5: DKK's cloud record |
| EH-10 | Spell resistance (`CheckSpellResistance`, CoK `fxengine.pas:347-370`, DKK `311-329`), found 2026-12-25 | Runs only while an effect id is set. A spell that only does damage (Magic Missile) reads whatever id was left over, so resistance works or not by accident | Also runs for any magical damage | A creature with magic resistance can always resist damage spells in DKK. CoK's port already does this (`CombatIncomingDamageEffectService`), so choosing DKK changes nothing in play | DKK | **DKK** (user, 2026-12-25) |
| EH-11 | End of Slow Poison (`EffSlowPoisonEnd`, CoK 924, DKK 864), found 2026-12-25 | A creature still poisoned dies ("dies from poison") and the poison is taken away | It falls unconscious ("collapses from poison") and stays poisoned | When Slow Poison runs out before a cure, the member is dead in CoK and needs raising; in DKK it is unconscious and can still be cured. Slow Poison is cast in camp in CoK, so this shows while resting or travelling. CoK plays DKK's way since C5c, in a fight and outside one | DKK | **DKK** in both games (user, 2026-12-25) |
| EH-12 | Immolate (`EffImmolate`, effect 70, CoK 1278, DKK 1387), found 2026-12-25 | Prints "immolates"; the 1d6 to each neighbor has no element of its own (the source uses the last one set); skips creatures already out of play | No message, but a fireball picture and sound around the creature; the 1d6 is fire damage | It runs at the start of each of the creature's turns (condition 15), not when it goes down. In both games it hits only the 8 squares touching the creature (range 1), friend or foe. Fire resistance protects them in DKK, not reliably in CoK. DKK's picture is the small burst (radius 1 of `ScatterCombatIcon`, 4 rings, about the creature and the squares touching it); a Fireball uses radius 2 or 3 and hits range 2 outdoors. In CoK an Aurak or Myrtani that "goes mad" has it (`effhndlr.pas:868`); in DKK the Fire Minion (`MON1SPC` 25) | DKK's fire damage and small burst, and keep CoK's "immolates" line in CoK | **Fire damage, small burst and sound in both games; CoK still says "immolates"** (user, 2026-12-25). CoK gets them with C5c |

### EH-4 evidence (monster files of both games, read 2026-12-25)

The flag is `$02` of CoK `charType` and DKK `typeFlags`. The games set it on different undead, so DKK's rule on CoK's monsters nearly
reverses the weapon. CoK has one: the +1 mace in `ITEM2` entry 68 (effect 117).

| CoK monster | `$02` | Undead level | CoK rule | DKK rule |
|---|---|---|---|---|
| Skeleton, Zombie, Ghoul, Ghast, Skeletal Dragon | set | 1, 2, 3, 6, 12 | Destroyed | Double damage |
| Skeletal Knight | clear | 9 | Normal damage | Destroyed |
| Spectral Minion, Sir Lebaum | set | 0 | Double damage | Double damage |

## Effects only one game has (content, no decision unless you want them in both)

Each game keeps its own handlers; the shared engine registers them from the game's module.

- **Only in CoK:** Curse, Protection from Good (and its 10' radius), Revive as Mad, Friends, Read Magic, Strength bonus, Animate Dead
  transformation and its ending, Disease (Strength loss, hit-point loss), Clear Stinking Cloud, Renew Invisibility, +2 combat bonus, Cancel Damage,
  Explode on Removal (and its queue), Ring of Fire Resistance, Weak and Slight Poison attack, Zap Nearby Enemy, Disarm Attacker, Create and
  Remove Acid Pool, Random Dispel Magic, Dragon Slayer, Gate in Dead Allies, Paralyzing Strike, Frighten All Enemies, Taunted, Half Slash and Pierce,
  Holy Water, Lasting Invisibility, Poison Resistance, attack penalties -1 and -2, Level Bucket.
- **Only in DKK:** Stun on Hit, Dispel Evil (and its touch), Magical Boots, Magically Highlighted, Weakened, Invisible by Flag, Cursed (as a
  status), Barkskin, Dancing, Mind Blank, Major Globe, Iron Skin, Immune to Electricity, Confusion and Fear, Resist Cold and Electricity, Requires a +3
  Weapon, Drain One and Two Levels (`DrainLevels`), Fire Touch, Healed by Fire, Regenerate Three, Iron Golem, Wants to Kill, Frost Giant Strength,
  Shock Heals Fire and Slows, Smoke Blinds, Blinded by Smoke, Evil Stench Penalty, Lay on Hands Used, Paladin Cure Reset.

Rules that move with them and need a decision when they are shared (they are part of the character and magic comparisons):
- Draining levels (DKK) has no CoK equivalent in the source. Disease (CoK) has none in DKK.
- DKK's Cloudkill spell is real; CoK has the spell number but it does nothing. Decided with the spell comparison.

## Engine routines

| Routine | CoK | DKK | Result |
|---|---|---|---|
| `RollSavingThrow`, `AttackRoll`, `RollDice`, `AddEffect`, `RemoveEffect`, `TriggerEffect`, `PutOutOfPlayWithStatus`, `RestoreHitPoints` | | | Same logic, renamed (apart from EH-8) |
| `CheckSpellResistance` | | | EH-10 |
| `TriggerEffectsWithCondition` | 25 lists of CoK's ids | 25 lists of DKK's ids | Shared mechanism; the lists are per-game data (they name different effects) |
| `ConsiderTerrainEffects` | acid pool damage; caster lookup | cloudkill kills; queued spell lost | EH-2, EH-7, EH-9 |
| `InflictNonWeaponDamage` | | | EH-6 |
| `ReviveDeadCreature`, `ProcessExplodingCreatures`, `FindCreatureAtCell` | CoK only | | CoK content (revive, exploding creatures, cloud caster lookup) |
| `RefreshExplosionMap`, `CountDownAreaEffects`, `DrainLevels` | | DKK only | DKK content (clouds as timed area records, level drain) |

Not yet read in full: `RecalcAbility` and `AdjustForNewStrength` (90% alike; the Strength rules), the cloud and explosion routines that
only one game has, and the spell handlers called from the effect table (`magic.pas`). They are covered in the `magic.pas` comparison.

CB-12 (from `cbtacts.md`): CoK's morale flight removes effects 74 and 75, the two "random Dispel Magic" and "Dragon Slayer" ids in
CoK's own numbering (not DKK's Fire Touch and Cold Vulnerable). The user decided DKK for CB-12, so nothing is removed on panic flight.
