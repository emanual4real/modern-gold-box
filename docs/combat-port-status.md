# Combat Port Status

## Scope

This document tracks the headless combat slice derived from
`combat.pas`, `combatst.pas`, `cbtacts.pas`, `fxengine.pas`, `pathing.pas`,
and `charhlp.pas`.

The current slice owns deterministic state transitions and returns command
results. Rendering, sound, AI policy, ECL encounter inputs, morale, terrain
effects, and broad effect dispatch remain adapter or future-core concerns.

## Completed behavior

| Area | C# owner | Status | Scope |
|---|---|---|---|
| Combat lifecycle | `CombatSession` | Implemented | Start, initiative order, turns, rounds, side-empty/round-limit outcomes, cleanup |
| Combatant state | `CombatantState` | Implemented | Position, side, facing, target, initiative, attacks, movement, guard, overkill, flanking |
| Weighted pathing | `GridPathfinder` | Implemented | Eight-direction weighted paths with injected passability and occupancy |
| Direction cones | `GridDirectionPolicy` | Implemented | Source-accurate 90-degree target filtering, same/adjacent-cell inclusion, 50×25 arena bounds |
| Target footprints/list | `GridIconFootprint` / `GridTargetListBuilder` | Implemented | 1×1, 1×2, 2×1, 2×2 footprints, nearest doubled-distance selection, and source tie ordering |
| Movement | `CombatMoveCommand` | Implemented | Terrain cost, diagonal cost, opportunity and guard attack integration |
| Basic attacks | `CombatAttackCommand` | Implemented | Natural rolls, THAC0/AC, damage, status transitions, attack phases |
| Weapons | `CombatWeaponCatalog` | Implemented, injected | Equipment-selected profiles and explicit unarmed fallback |
| Large-target weapon damage | `CombatWeaponProfile` / `CombatAttackCommand` | Implemented | Icon-dimension selection, large dice/sides, and small-to-large modifier conversion |
| Flanking/backstab | Combat rules | Implemented | Facing, flank spread, rear AC, thief weapon eligibility, active earlier-class levels, and backstab multiplier |
| Opportunity attacks | `CombatMoveCommand` | Partial | Eligibility and execution; ranged/effect vetoes remain deferred |
| Line walking | `GridLineWalker` / `CombatSession.WalkLine` | Implemented | Bresenham path, doubled distance, fixed-clearance blocking, range threshold, terrain-ignore mode |
| Ranged attacks | `CombatRangedAttackCommand` | Implemented | Line of sight/range, range bands, attack counts, and bounded ammunition consumption |
| Combat spell queue | `CombatSpellCommand` | Implemented | Memorized/combat/range checks, cast-time initiative delay, order reorder, completion, damage interruption |
| Saving throws and spell effects | `SavingThrowService` / `CombatSpellEffectDispatcher` | Partial | Natural 1/20, persisted save tables/bonus, healing/damage/timed-effect dispatch, save-negation |
| Safe effect handlers | `CombatSpellEffectDispatcher` | Partial | Explicit registry for portable timed/status/poison handlers; unknown IDs fail clearly |
| Active effect modifiers | `EffectModifierService` | Partial | Attack roll, AC, saves, weapon damage, Haste/Slow rates, and fire/cold resistance/vulnerability |
| Combat action policy | `CombatActionPolicy` | Implemented, portable | Helpless/Silence/Turned vetoes plus one-minute timed-effect aging at round end |
| Turn undead and flee | `CombatTurnUndeadCommand` / `CombatFleeCommand` | Implemented, injected table | Highest-level targeting, turn/destroy, affected counts, movement comparison, tie roll, Running status |
| Morale | `CombatMoralePolicy` | Implemented, policy-only | PC immunity, turned flight, own/group HP checks, Bless/Curse, flee/surrender outcomes |
| Headless AI/presentation | `CombatAiPolicy` / `ConsoleCombatPresentation` | Implemented, minimal | Intent selection and deterministic attack/round/end text; no renderer or autonomous loop |
| Encounter coordinator | `CombatEncounterCoordinator` | Implemented, headless | Dispatches AI intents across moves, attacks, ranged, spells, turning, flee, rounds, and cleanup |
| Surprise and mapped runtime state | `CombatSession` / `CombatantState` | Implemented | Source side bits (enemy 1, player 2), first-round surprise, runtime movement/AC/THAC0/attack/sweep/undead fields |
| Console demo | `--combat-demo` | Implemented | Runs a synthetic encounter through the coordinator and prints decisions, results, rounds, and outcome |
| Hit-point-zero cleanup | `Character.RemoveHitPointZeroEffects` | Implemented | Source list of 16 effects, one-copy removal, result reporting |
| Post-combat cleanup | `Character.RemovePostCombatEffects` | Implemented | Source list of 11 effects removed from party members; results reported per character |
| Post-combat experience | `PostCombatExperienceCalculator` | Implemented | Duel share, defeated-enemy/coin/plus-item loot share, prime-ability bonuses, and 1/2/3-class awards |
| Post-combat party resolution | `PostCombatResolver` | Implemented | Victory/defeat/flee outcomes, Running/Dying/Unconscious restoration, revive-zone behavior, and post-combat effect cleanup |
| Acceptance scenario | `CombatAcceptanceScenarioTests` | Implemented | Move, attack, victory, and cleanup in one deterministic encounter |

## Deferred

- Full autonomous AI tactics, encounter setup, and ECL policy.
- Encounters requiring map/ECL setup, inventory ammunition selection, and
  production turn-undead tables.
- Autonomous AI morale consumption and zone/ECL morale-threshold ownership.
- Actual turn-undead 12x13 production table and deity/ClassCal level mapping.
- Terrain clouds, acid pools, and line-of-sight clearance.
- Thrown-item cleanup and weapon-specific ammunition item selection.
- Full active-effect dispatch, effect vetoes, damage modifiers, and handlers
  requiring item, map, animation, or broader combat state.
- Rendering, animation, sound, input, and message presentation.

## Evidence

Primary source evidence:

- `combat.pas`: round order, side/round-limit completion, end-of-round dying.
- `combatst.pas`: transient combat-record initialization.
- `cbtacts.pas`: movement costs, attacks, flanking, opportunity/backstab rules.
- `fxengine.pas`: attack rolls, hit/damage thresholds, and HP-zero effect list.
- `postcbt.pas` and `gdconsts.pas`: party-member-only post-combat effect list.
- `pathing.pas`: direction cones, target filtering, and line/terrain concepts.

The encounter acceptance test is synthetic and contains no original game data.

