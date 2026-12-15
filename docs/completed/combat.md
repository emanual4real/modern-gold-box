# Combat: completed work

Related: [pending](../pending/combat.md), [notes](../reference/combat-notes.md), [update plan](../pending/combat-update-plan.md).

## Completed behavior

| Area | C# owner | Status | Scope |
|---|---|---|---|
| Combat lifecycle | `CombatSession` | Implemented | Start, initiative order, turns, rounds, side-empty/round-limit outcomes, cleanup |
| Combatant state | `CombatantState` | Implemented | Position, side, facing, target, initiative, attacks including explicit-zero rates, movement with explicit-zero source normalization, signed front/rear AC with the source 60-bias handled at record boundaries, guard, overkill, flanking |
| Weighted pathing | `GridPathfinder` | Implemented | Eight-direction weighted paths with injected passability and occupancy |
| Direction cones | `GridDirectionPolicy` | Implemented | Source-accurate 90-degree target filtering, same/adjacent-cell inclusion, and 50×25 arena bounds; SouthWest exhaustively compared with the Pascal expression |
| Target footprints/list | `GridIconFootprint` / `GridTargetListBuilder` | Implemented | 1×1, 1×2, 2×1, 2×2 footprints, nearest doubled-distance selection, and the Pascal exchange-sort tie behavior |
| Target vetoes | `CombatEffectConditionService` / `CombatSession.CanTarget` | Implemented | Condition 1 checks Blink 37 then Invisibility 25 in source order; self-targeting bypasses eligibility/effect checks, zero-initiative Blink vetoes targeting, Detect Invisibility bypasses effect 25, and the source attacker-veto condition remains a no-op |
| Movement | `CombatMoveCommand` | Implemented | Terrain cost, diagonal cost, opportunity and guard attack integration |
| Basic attacks | `CombatAttackCommand` | Implemented | Natural rolls, source 60-minus-AC hit comparison (including zero adjusted THAC0), damage, status transitions, attack phases, and pre-resolution direction/flank/facing updates |
| Weapons | `CombatWeaponCatalog` / `CombatSession` / `EclCombatEventHandler` | Implemented, injected | Slot-zero readied-weapon profile lookup, source-aware round-start and explicit in-round ranged-rate/ammunition refresh, inventory fallback when runtime equipment is stale or uninitialized, and query-backed ranged ammunition; AI may swap through injected base-item and weapon catalogs |
| Base-item weapon profiles | `CombatWeaponProfileFactory` / `CombatWeaponCatalog.FromBaseItems` | Implemented, injected | Small/large damage, ranged-only rate-of-fire selection with the source minimum of two, range, ranged/ammunition bits, class-mask item rows, and source backstab-capable IDs |
| Large-target weapon damage | `CombatWeaponProfile` / `CombatAttackCommand` | Implemented | Icon-dimension selection, large dice/sides, and small-to-large modifier conversion |
| Flanking/backstab | Combat rules | Implemented | Facing, flank spread, rear AC, thief weapon eligibility, active earlier-class levels, and backstab multiplier; ordinary attacks apply source-ordered direction/facing changes before hit resolution |
| Line walking | `GridLineWalker` / `CombatSession.WalkLine` | Implemented | Bresenham path, doubled distance, fixed-clearance blocking, range threshold, terrain-ignore mode |
| Ranged attacks | `CombatRangedAttackCommand` | Implemented | Line of sight/range, range bands, attack counts, and bounded ammunition consumption |
| Combat spell queue | `CombatSpellCommand` | Implemented | Memorized/combat/range checks, cast-time initiative delay, order reorder, completion, damage interruption |
| Combat action policy | `CombatActionPolicy` | Implemented, portable | Helpless/Silence/Turned vetoes plus one-minute timed-effect aging at round end |
| Source turn-undead table | `SourceTurnUndeadTable` | Implemented | All 12×13 source requirements, including 99 impossible, zero automatic, and negative destroy entries |
| Console demo | `--combat-demo` | Implemented | Runs a synthetic encounter through the coordinator and prints decisions, results, rounds, and outcome |
| Post-combat experience | `PostCombatExperienceCalculator` | Implemented | Duel share, defeated-enemy/coin/plus-item loot share, prime-ability bonuses, and 1/2/3-class awards |
| Acceptance scenario | `CombatAcceptanceScenarioTests` | Implemented | Move, attack, victory, and cleanup in one deterministic encounter |

Status values are defined in Step 13 of
[PORTING_README.md](../PORTING_README.md). No row is **Verified**.

## Milestone assessment

The minimum **M4: Combat** statement in [PORTING_README.md](../PORTING_README.md)
is met: `UnifiedGameLoopAcceptanceTests` constructs a synthetic ECL encounter,
runs a combat encounter, resolves post-combat state, and returns to exploration
through a repeatable automated scenario. The broader combat port remains
**Partial** because setup, equipment, AI, effects, production tables, and post-combat are not source-complete. M4 therefore means
the minimum synthetic vertical slice only, not verified or complete combat.
