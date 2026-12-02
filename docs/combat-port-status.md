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
| Direction cones | `GridDirectionPolicy` | Partial | 90-degree target filtering, same/adjacent-cell inclusion, 50×25 arena bounds. The SouthWest cone differs from `pathing.pas`; see Known defects |
| Target footprints/list | `GridIconFootprint` / `GridTargetListBuilder` | Partial | 1×1, 1×2, 2×1, 2×2 footprints and nearest doubled-distance selection. Tie ordering does not reproduce `SortTargets`; see Known defects |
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
| Post-combat party resolution | `PostCombatResolver` | Partial | Victory/defeat outcomes, Running/Dying/Unconscious restoration, revive-zone behavior, and post-combat effect cleanup. Flee handling and defeat conditions depart from `DetermineCombatResults`; see Known defects |
| Acceptance scenario | `CombatAcceptanceScenarioTests` | Implemented | Move, attack, victory, and cleanup in one deterministic encounter |

Status values are defined in Step 13 of
[PORTING_README.md](./PORTING_README.md). No row is **Verified**. Rows marked
**Implemented** predate the requirement that test expectations cite Pascal
source lines and have not been re-audited against it.

## Stubbed prerequisites and unverified behavior

Combat was advanced before Step 9 items 1–3 were complete. The headless combat
slice is reproducible, but it does not yet use the source systems that normally
construct and populate its combatants:

| Missing prerequisite | Current stand-in | Behavior still unverified |
|---|---|---|
| Character generation, progression, and complete derived-stat recalculation | Tests and demos construct `Character`/`CombatantState` directly with THAC0, AC, movement, HP, and attack fields | Original class/race generation, class progression, complete recalculation, drained levels, encumbrance, and save-table ownership |
| Inventory and equipment | `CombatWeaponCatalog`, injected profiles, and test/demo-owned fixed 1d4/1d8 policies | Readied-weapon selection, weapon item types, large/small damage tables for production weapons, quantities, thrown-item cleanup, ammunition selection, armor/equipment state |
| Full spell and effect dispatch | Explicit spell profiles and a small `CombatSpellEffectDispatcher` registry | Most effect IDs/handlers, callback ordering, `OnRemove` effects, transformations, item-backed effects, clouds/pools, and broad save/targeting interactions |
| Encounter and arena setup from `combatst.pas` and `cbtmap.pas` | Injected positions, a synthetic flat arena, and icon-size inputs | Source creature placement, arena generation, map terrain, visibility, icon footprint occupancy, downed creatures, and view/origin state |
| Zone/ECL policy | `CombatEncounterOptions`, encounter groups, and injected surprise/morale values | Production encounter thresholds, zone movement/modifier flags, surprise ownership, parlay/flee policy, ECL handoff, and post-combat zone results |
| Shops/economy and post-combat loot | `PostCombatExperienceCalculator` operates on supplied `Money` and `Item` values | Treasure generation, plus-value XP, NPC shares, pooled/bank money flow, loot menus, inventory capacity, and item ownership are not wired end to end |
| Production tables and data catalogs | Injected turn-undead table, weapon catalog, spell catalog, and deterministic random | The 12×13 turn-undead table, deity/ClassCal mapping, full weapon/spell catalogs, and source-compatible `Randomize` behavior |
| Rendering/input/sound | Console and event/result types | Manual player commands, animations, sound timing, map cursor, and visual targeting |

`EclCombatEventHandler` is no longer a source of fixed placement or weapon
scaffolding: every caller supplies those policies. The exploration demo and
tests still use synthetic policies, and a system claim that depends on their
values must remain **Partial** until the prerequisite owners provide
production equipment and placement data.

## Known defects

Found by the 2026-12-02 process review. Each was confirmed by reading the C#
against the Pascal; none is covered by an existing test.

1. **SouthWest direction cone.** `pathing.pas` `IsDirToward` (lines 236–237)
   tests `tx <= (nx + ny) - ty` in its second clause.
   `GridDirectionPolicy.IsToward` tests `targetX <= nextX + targetY - nextY`.
   From start cell (10,10), 91 arena cells get a different answer; for
   example (10,13) is outside the Pascal cone and inside the C# one. The
   existing test uses one sample per direction, which the other clause
   satisfies. The other seven directions match the source.
2. **Target-list ordering.** `pathing.pas` `SortTargets` (line 81) is an
   exchange sort: a later entry is swapped forward when it is nearer, or
   equally distant with a lower direction unless that direction is diagonal
   and the other is not. The tie rule is not a strict weak ordering, so the
   result depends on the original positions and on this specific algorithm.
   `GridTargetListBuilder` uses `List.Sort`, which is unstable and requires a
   consistent comparator, with a comparator whose tie branch returns only `1`
   or `0`. No test covers equal distances.
3. **Post-combat resolution.** Compared with `postcbt.pas`
   `DetermineCombatResults` (line 153):
   - The source sets "party fled" when any member is Running, and a win
     clears it. `PostCombatResolver` takes `flee` from the caller.
   - When the party fled, the source records combat result `$81` and removes
     members who are not Running. The C# keeps them.
   - The source's win test is status Okay or Animated only. The C# also
     requires `InPlay` and `Npc == 0`. The source's "not defeated" test uses
     `npc < C_Npc.NON_PLAYER` and does not test `inPlay`.
   - The source restores Running, Dying, and Unconscious members only when the
     party is not defeated. The C# changes those statuses before it returns a
     defeat.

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

## Milestone assessment

The minimum **M4: Combat** statement in [PORTING_README.md](./PORTING_README.md)
is met: `UnifiedGameLoopAcceptanceTests` constructs a synthetic ECL encounter,
runs a combat encounter, resolves post-combat state, and returns to exploration
through a repeatable automated scenario. The broader combat port remains
**Partial** because setup, equipment, AI, effects, production tables, and the
known pathing/post-combat defects are not source-complete. M4 therefore means
the minimum synthetic vertical slice only, not verified or complete combat.

