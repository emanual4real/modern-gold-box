# Combat: completed work

Related: [pending](../pending/combat.md), [notes](../reference/combat-notes.md), [update plan](../pending/combat-update-plan.md).

## Completed behavior

| Area | C# owner | Status | Scope |
|---|---|---|---|
| Combatant state | `CombatantState` | Implemented | Position, side, facing, target, initiative, attacks including explicit-zero rates, movement with explicit-zero source normalization, signed front/rear AC with the source 60-bias handled at record boundaries, guard, overkill, flanking |
| Weighted pathing | `GridPathfinder` | Implemented | Eight-direction weighted paths with injected passability and occupancy |
| Direction cones | `GridDirectionPolicy` | Implemented | Source-accurate 90-degree target filtering, same/adjacent-cell inclusion, and 50×25 arena bounds; SouthWest exhaustively compared with the Pascal expression |
| Target footprints/list | `GridIconFootprint` / `GridTargetListBuilder` | Implemented | 1×1, 1×2, 2×1, 2×2 footprints, nearest doubled-distance selection, and the Pascal exchange-sort tie behavior |
| Target vetoes | `CombatEffectConditionService` / `CombatSession.CanTarget` | Implemented | Condition 1 checks Blink 37 then Invisibility 25 in source order; self-targeting bypasses eligibility/effect checks, zero-initiative Blink vetoes targeting, Detect Invisibility bypasses effect 25, and the source attacker-veto condition remains a no-op |
| Base-item weapon profiles | `CombatWeaponProfileFactory` / `CombatWeaponCatalog.FromBaseItems` | Implemented, injected | Small/large damage, ranged-only rate-of-fire selection with the source minimum of two, range, ranged/ammunition bits, class-mask item rows, and source backstab-capable IDs |
| Large-target weapon damage | `CombatWeaponProfile` / `CombatAttackCommand` | Implemented | Icon-dimension selection, large dice/sides, and small-to-large modifier conversion |
| Flanking/backstab | Shared `AttackRules` / `AttackFacing` | Implemented | Facing, flank spread, rear AC, thief weapon eligibility, active earlier-class levels, and backstab multiplier; ordinary attacks apply source-ordered direction/facing changes before hit resolution; a defender faces its first attacker; guard attacks count and turn the defender, opportunity attacks do neither; empty hands and hoopak backstab, hand axe does not. A defender outside the view is treated as visible (port defect) |
| Line walking | `GridLineWalker` / `CombatSession.WalkLine` | Implemented | Bresenham path, doubled distance, fixed-clearance blocking, range threshold, terrain-ignore mode |
| Combat action policy | `CombatActionPolicy` | Implemented, portable | Helpless/Silence/Turned vetoes plus one-minute timed-effect aging at round end |
| Turn-undead table | `Krynn.Core` `TurnUndeadTable` | Implemented | DKK's 13×11 table for both games (CB-2); undead of level 12 stay immune in CoK only (user, 2026-12-25) |
| Post-combat experience | `PostCombatExperienceCalculator` | Implemented | Duel share, defeated-enemy/coin/plus-item loot share, prime-ability bonuses, and 1/2/3-class awards |
| Player spell aim | `CombatScreenSession` (`OpenSpellAim`, `TargetOffered`, `SpellManualCellValid`) | Implemented, adapter | `SelectSpellTarget` (`cbtacts.pas:1069-1072`) opens `CombatAimMenu` for every spell and item aim: the `BuildAimTargets` list opening on the aimer, Target gated on `ShortInt(CalcSpellRange)` and the menu's `ground` flag, ground spells (areas 8-14) aimed at a listed creature's cell or a bare manual cell, the manual cursor's range/terrain/CanTarget/attackGate checks, and the aim menus' recentring `ScrollView` calls. Animated target flights remain |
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
