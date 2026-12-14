# Combat Port Status

## Scope

This document tracks the headless combat slice derived from
`combat.pas`, `combatst.pas`, `cbtacts.pas`, `combatai.pas`, `fxengine.pas`,
`pathing.pas`, and `charhlp.pas`.

The current slice owns deterministic state transitions and returns command
results. Rendering, sound, the remaining AI adapters, ECL encounter inputs,
and broad effect dispatch remain adapter or future-core concerns.

## Completed behavior

| Area | C# owner | Status | Scope |
|---|---|---|---|
| Combat lifecycle | `CombatSession` | Implemented | Start, initiative order, turns, rounds, side-empty/round-limit outcomes, cleanup |
| Combatant state | `CombatantState` | Implemented | Position, side, facing, target, initiative, attacks including explicit-zero rates, movement with explicit-zero source normalization, signed front/rear AC with the source 60-bias handled at record boundaries, guard, overkill, flanking |
| Combat record initialization | `CombatSession.Start` / `CombatantState.ClearTransientState` | Partial | Combat-local state is zeroed; source stat recalculation and map-derived facing remain composition responsibilities |
| Base arena terrain state | `CombatArenaState` / `SourceCombatTerrainCatalog` | Partial | Bounded 50×25 raw terrain storage, byte round trip, and all 65 source terrain movement/clearance/blocking/tile rows are ported; procedural dungeon/wilderness generation and production tile/resource loading remain |
| Wilderness arena generation | `WildernessArenaGenerator` | Partial | All 32 terrain classes plus river, tree, scatter, and final build ordering are source-derived; production zone selection, map persistence, and tile/resource loading remain |
| Dungeon arena generation | `DungeonArenaGenerator` / `GeoDungeonArenaSource` | Partial | Source 13×5 skewed wall/floor/corner/event generation consumes production GEO-compatible wall, barrier, and event planes; live exploration/ECL ownership, tile loading, and reference observation remain |
| Encounter placement | `CombatPlacementService` | Partial | Source 11×6 team bands, ring quadrant traversal, skewed origins, icon footprints, occupied-cell rejection against creatures on the arena, passability, wall-passage transitions, and Removed creatures put out of play are ported; corpse/downed handling and production ECL composition remain |
| Creature grid | `CombatCreatureGrid` / `CombatSession.ProbeDirection` | Partial | cbtmap.pas BuildArenaArrays/GetArenaContents/ProbeDirection: footprint occupancy in slot order, in-play or pending-Exploded membership, shifted-footprint probes with off-arena, impassable, costliest-tile, cloud and acid results; shared by player and AI movement, placement, revive fit checks, lightning and aim. Raw overlay terrain IDs and the IsValidCreatureLoc moving branch remain |
| Weighted pathing | `GridPathfinder` | Implemented | Eight-direction weighted paths with injected passability and occupancy |
| Direction cones | `GridDirectionPolicy` | Implemented | Source-accurate 90-degree target filtering, same/adjacent-cell inclusion, and 50×25 arena bounds; SouthWest exhaustively compared with the Pascal expression |
| Target footprints/list | `GridIconFootprint` / `GridTargetListBuilder` | Implemented | 1×1, 1×2, 2×1, 2×2 footprints, nearest doubled-distance selection, and the Pascal exchange-sort tie behavior |
| Target vetoes | `CombatEffectConditionService` / `CombatSession.CanTarget` | Implemented | Condition 1 checks Blink 37 then Invisibility 25 in source order; self-targeting bypasses eligibility/effect checks, zero-initiative Blink vetoes targeting, Detect Invisibility bypasses effect 25, and the source attacker-veto condition remains a no-op |
| Movement | `CombatMoveCommand` | Implemented | Terrain cost, diagonal cost, opportunity and guard attack integration |
| Basic attacks | `CombatAttackCommand` | Implemented | Natural rolls, source 60-minus-AC hit comparison (including zero adjusted THAC0), damage, status transitions, attack phases, and pre-resolution direction/flank/facing updates |
| Sweep attacks | `CombatSweepRules` / `CombatAttackCommand` / `CombatEncounterCoordinator` / `CombatScreenSession` | Partial | Source-ordered adjacent enemy list and configured-weapon sweep execution before AI and manual (MoveMenu bump, Aim, confirmed hostile-turned ally) melee attacks; one attack per selected low-level target and action completion; "sweeps" and per-target attack lines presented; launcher and no-weapon sweeps use the current damage profile (a runtime profile with no damage rolls does not sweep, PORT DEFECT); yell-target-specific ordering remains |
| Weapons | `CombatWeaponCatalog` / `CombatSession` / `EclCombatEventHandler` | Implemented, injected | Slot-zero readied-weapon profile lookup, source-aware round-start and explicit in-round ranged-rate/ammunition refresh, inventory fallback when runtime equipment is stale or uninitialized, and query-backed ranged ammunition; AI may swap through injected base-item and weapon catalogs |
| Base-item weapon profiles | `CombatWeaponProfileFactory` / `CombatWeaponCatalog.FromBaseItems` | Implemented, injected | Small/large damage, ranged-only rate-of-fire selection with the source minimum of two, range, ranged/ammunition bits, class-mask item rows, and source backstab-capable IDs |
| Large-target weapon damage | `CombatWeaponProfile` / `CombatAttackCommand` | Implemented | Icon-dimension selection, large dice/sides, and small-to-large modifier conversion |
| Flanking/backstab | Combat rules | Implemented | Facing, flank spread, rear AC, thief weapon eligibility, active earlier-class levels, and backstab multiplier; ordinary attacks apply source-ordered direction/facing changes before hit resolution |
| Opportunity attacks | `CombatMoveCommand` / `CombatAttackCommand` | Partial | Adjacency/front-arc checks, ranged throwable-weapon eligibility, target vetoes, selected-then-lower attack-phase consumption, stop-on-defeat behavior, target preservation, and action cleanup; production item/catalog provisioning and AI weapon selection remain deferred |
| Line walking | `GridLineWalker` / `CombatSession.WalkLine` | Implemented | Bresenham path, doubled distance, fixed-clearance blocking, range threshold, terrain-ignore mode |
| Ranged attacks | `CombatRangedAttackCommand` | Implemented | Line of sight/range, range bands, attack counts, and bounded ammunition consumption |
| Combat spell queue | `CombatSpellCommand` | Implemented | Memorized/combat/range checks, cast-time initiative delay, order reorder, completion, damage interruption |
| Saving throws and spell effects | `SavingThrowService` / `CombatSpellEffectDispatcher` | Partial | Natural 1/20, persisted save tables/bonus, healing/damage/timed-effect dispatch, save-negation |
| Safe effect handlers | `CombatSpellEffectDispatcher` | Partial | Explicit registry for portable timed/status/poison handlers, including Coughing action veto and AC floor; unknown IDs fail clearly |
| Active effect modifiers | `EffectModifierService` / `RateEffectService` / `ElementVulnerabilityService` | Partial | Attack roll, AC, saves, weapon damage, condition-18 Haste/Slow rates and one-time aging, and condition-20 failed-save elemental damage with Byte wrap; supported duplicate IDs apply once as in the source dispatcher |
| Combat action policy | `CombatActionPolicy` | Implemented, portable | Helpless/Silence/Turned vetoes plus one-minute timed-effect aging at round end |
| Turn undead and flee | `CombatTurnUndeadCommand` / `CombatFleeCommand` | Implemented | Highest-level targeting, source turn table, turn/destroy, affected counts, movement comparison, tie roll, Running status |
| Source turn-undead table | `SourceTurnUndeadTable` | Implemented | All 12×13 source requirements, including 99 impossible, zero automatic, and negative destroy entries |
| Morale | `CombatMoralePolicy` / `CombatEffectConditionService` / `CombatAiTurn` / `CombatEncounterCoordinator` | Partial | Once per computer turn (combatai.pas:85-90): PC immunity, turned flight with "is forced to flee", own/group HP checks, and condition-17 Bless/Curse/Charm effects in first-match source order; flight in panic ("flees in panic", effects 74/75 dropped), surrender through PutOutOfPlayWithStatus ("Surrenders"), or fighting on when neither applies; hostile HP percentage refreshes from live combat state using source Word arithmetic and 5% flooring. Zone movement modifier and reference comparison remain |
| Headless AI/presentation | `CombatAiPolicy` / `CombatAiTurn` / `CombatAiKeystrokeService` / `CombatComputerViewRules` / `ConsoleCombatPresentation` | Partial | Intent selection, source item/spell/equipment priority services, random two-pass target acquisition, condition-14 effects, the once-per-turn CombatAiControl opening (CheckKeystroke, approach pattern, morale), CheckKeystroke takeover at the source call sites with computer turns paced one pass at a time, AI ScrollView rules, the AI move line, bandaging, finish-round behavior, unarmored-Mage/NPC advance gates, and deterministic attack/round/end text; scroll reliability, taunt-yell selection, Alt-X, and reference capture remain |
| Encounter coordinator | `CombatEncounterCoordinator` | Partial, headless | Repeats up to 20 source move/attack policy passes per turn, tracks reversal/stuck state, dispatches item/spell/equipment/move/attack/ranged/turn/flee actions, and can walk fleeing creatures to the arena edge when `PartyFacing` is supplied; pure-missile edge cases and UI/runtime adapters remain |
| Condition dispatch | `CombatEffectConditionService` / `CombatSession` | Partial | Exact 0–24 table is represented; every nonempty family is wired and conditions 0/22/23 are explicit no-ops. Condition 14 now uses the ported `CollectConeTargets` geometry through a headless aim context; original cursor selection, shared scratch, animation, and reference-runtime verification remain adapter work. |
| Terrain effects | `CombatTerrainEffectService` | Partial | Movement and round-end footprint probes apply source cloud saves/coughing/helpless and acid 1d6 damage through combat state; cloud-owner lookup and original messages remain |
| Combat completion cleanup | `CombatSession.EndAndCleanup` | Partial | Clears cloud/acid runtime state, applies Charm's source end-state, removes HP-zero effects for every combatant, restores disarmed weapons, and clears transient action state; renderer/palette/menu lifecycle remains |
| Surprise and mapped runtime state | `CombatSession` / `CombatantState` | Partial | Source side bits (enemy 1, player 2), first-round surprise, runtime movement/AC/THAC0/attack/sweep/undead fields, and stinking-cloud casting veto across source icon footprints; arena terrain data and terrain-effect setup remain composition responsibilities |
| Console demo | `--combat-demo` | Implemented | Runs a synthetic encounter through the coordinator and prints decisions, results, rounds, and outcome |
| Hit-point-zero cleanup | `Character.RemoveHitPointZeroEffects` / `CombatHitPointZeroEffectService` / `CombatDownedBody` | Partial | Source list of 16 effects, removal callbacks, and condition-13 handlers run across combat damage. Revive/Transform validate footprint occupancy/passability; every CreatureDowned caller runs `CombatSession.CreatureDowned`, which records a `CombatCreatureDownedEvent`; party members get a body over the underlying terrain and Corpse unless covered by a stinking cloud. The source's duplicate check is a SOURCE DEFECT (uninitialized index), so a repeated down records a second body; the port's resolve path skips creatures already off the arena. MonoGame keeps the icon until the skull step, flashes the skull per footprint tile over the pre-corpse terrain, then draws the corpse |
| Post-combat cleanup | `Character.RemovePostCombatEffects` / `CombatSession.EndAndCleanup` | Partial | Source list of 11 effects is removed through the shared OnRemove dispatcher and combat lifecycle adapter; noncombat callers and team-list synchronization remain |
| Post-combat experience | `PostCombatExperienceCalculator` | Implemented | Duel share, defeated-enemy/coin/plus-item loot share, prime-ability bonuses, and 1/2/3-class awards |
| Post-combat party resolution | `PostCombatResolver` | Partial | Source-derived flee detection, victory/defeat checks, Running/Dying/Unconscious restoration, revive-zone behavior, and abandonment/destruction removal; effect cleanup remains incomplete |
| Acceptance scenario | `CombatAcceptanceScenarioTests` | Implemented | Move, attack, victory, and cleanup in one deterministic encounter |

Status values are defined in Step 13 of
[PORTING_README.md](../PORTING_README.md). No row is **Verified**. Rows marked
**Implemented** predate the requirement that test expectations cite Pascal
source lines and have not been re-audited against it.

## Stubbed prerequisites and unverified behavior

Combat was advanced before Step 9 items 1–3 were complete. The headless combat
slice is reproducible, but it does not yet use the source systems that normally
construct and populate its combatants:

Charm and Confused Berserk removal restore the character's hostile byte and
NPC fields, but do not change the separate immutable `CombatantState.Side` or
rebuild combat team lists. Combat cleanup now dispatches the shared removal
callbacks; unrelated explicit callers still need individual adapter audits.
The end-actions removal handlers have combatant adapters for HP-zero cleanup,
timed combat expiry, and combat completion; camp death and other removal paths
remain unconnected.
Silence removal in that same combat path clears item-use and casting flags;
the source's conditional "is silenced" message, other dispatch paths, and
the camp combat-state adapter remain unported.
Fear removal there clears turned state and restores NPC/quick-fight fields
for NPC `$B3`; other removal paths and application remain unported.
Attack-roll, Armor Class, saving-throw, and movement/attack-rate modifiers
invoke each supported effect ID once, matching the first node selected by
`TriggerEffect`.
For single-element saves, fire vulnerability adds 2 against cold and cold
vulnerability adds 2 against fire, once per effect ID. Saving throws still
omit other condition-12 effects, handler damage side effects, and robe/zone
modifiers; aura effects and runtime comparison remain outstanding. Combined
element masks are not represented. For the supported
additive modifiers, non-natural save totals wrap as a byte before comparison,
preserving the source defect where negative totals can succeed.
Shield (effect 17) adds 1 to saving throws once per effect ID. Its AC floor
and spell-15 cancellation remain unported.
Effect 99 (`Immune Paralysis/Poison`) sets save type 0 to 100 once per
non-natural roll, preserving duplicate-node dispatch; it does not affect
natural 1/20 or other save types.
Prayer (effect 49) adds +1 to attack and saving throws for the matching hostile
side and -1 otherwise, based on the first effect node's strength $10 bit.
Party/team composition and presented messages remain unported.
Protection From Evil/Good (effects 8/45 and 9/46) adds 2 to saving throws
against matching evil/good opposing alignment. Opposing alignment is supplied
for combat spell saves; damage/nullification and other call-site adapters
remain incomplete.
Haste precedes Slow and its byte multiplication wraps. The Haste handler's
first-trigger aging, strength-bit mutation, and message remain unported.
Effect 29 (Ray of Enfeeblement) subtracts `(damage shr 1) shr 1` once for
weapon-damage resolution, including duplicate nodes; combat hit and sweep
paths apply it before backstab. The spell/effect lifecycle and its damage
byte context remain partially modeled.
Effect 105 (Ranger Damage Bonus) adds the current Ranger level once to weapon
damage against targets with character type bit `$08`.
Effect 115 adds 3 to weapon damage once against targets with character type
bit `$20`.
Effect 114 (Dragonlance) replaces weapon damage with the wielder's current HP
once when the defender has target flag bit `$01`.
Effect 117 (Disruption) doubles weapon damage for level-zero undead with
character type bit `$02`; leveled undead destruction and Gone-status handling
remain unported.
Effect 7 (`SetAttackDamage`) replaces melee/ranged damage with source 1d6
and 1d4 formulas plus Strength/damage bonuses, and replaces THAC0 adjustment
with Strength/Dexterity; complete item-plus and ranged setup remain partial.
Effect 75 (Dragon Slayer) replaces weapon damage with `1d12*3+4+Strength`
and adds +2 to dragon-target attack rolls. Duplicate nodes dispatch once;
random and Strength integration remain test-bounded.
Other modifier categories have not yet been audited for duplicate-node
dispatch, aura effects, or full source ordering.
Effects 118/119 also modify the original global attack-roll scratch on removal;
that scratch state and its removal callbacks remain unmodeled.
`CombatSession.EndAndCleanup` runs the source HP-zero cleanup first.
`PostCombatResolver` tests each party member's side and NPC before removing
that member's post-combat effects, as in `postcbt.pas:180-193`. Hostile
party-member cleanup and the first-removed-creature bank flag are connected;
loot, XP award timing, and complete post-combat presentation remain partial.

| Missing prerequisite | Current stand-in | Behavior still unverified |
|---|---|---|
| Character generation, progression, and complete derived-stat recalculation | Tests and demos construct `Character`/`CombatantState` directly with THAC0, AC, movement, HP, and attack fields | Original class/race generation, class progression, complete recalculation, drained levels, encumbrance, and save-table ownership |
| Inventory and equipment | `CombatWeaponCatalog`, injected profiles, optional `ReadiedItemQuery`, `CombatAiEquipmentService`, `CombatAiItemSelectionService`, and `ItemUseService` | Production base-item catalog ownership, scroll AI reliability, quantities outside the injected query, thrown-item cleanup, armor/equipment presentation, and complete item-effect callbacks. The combat View path is only a minimal display/exit mode and must consume the same reusable View Character session as the main menu, camp, and post-combat. |
| Full spell and effect dispatch | Explicit spell profiles and a small `CombatSpellEffectDispatcher` registry | Portable and action-control `OnRemove` behavior is centralized and the remaining unsupported ID set is recorded in `effect-on-remove-status.md`; other trigger/callback ordering, transformations, clouds/pools, and broad targeting interactions remain |
| Encounter and arena setup from `combatst.pas` and `cbtmap.pas` | Injected positions, source-compatible raw arena storage, deterministic wilderness/dungeon generation, and icon-size inputs | Production creature placement, live map/resource ownership, visibility, icon footprint occupancy, downed creatures, and view/origin state |
| Zone/ECL policy | `CombatEncounterOptions`, encounter groups, and injected surprise/morale values | Production encounter thresholds, zone movement/modifier flags, surprise ownership, parlay/flee policy, ECL handoff, and post-combat zone results |
| Shops/economy and post-combat loot | `PostCombatExperienceCalculator` operates on supplied `Money` and `Item` values | Treasure generation, plus-value XP, NPC shares, pooled/bank money flow, loot menus, inventory capacity, and item ownership are not wired end to end |
| Production tables and data catalogs | Source turn-undead table, injected weapon/spell catalogs, and deterministic random | Deity/ClassCal mapping, full weapon/spell catalogs, and source-compatible `Randomize` behavior |
| Rendering/input/sound | `MonoGameCombat`, `CombatScreenSession`, `CombatViewportState`, `CombatPresentationCueService` | Partial | Aim uses Next/Prev/Manual/Target/Center/Exit with a focused name/HP/AC/status panel, source-ordered main and Done choices render horizontally, Move supports live arrow/diagonal input plus flee/ally prompts and undo, Yell applies taunts, Auto/quickfight and Alt-M magic use combat AI, command-letter shortcuts dispatch, attack budgets refresh after View/Use, Speed persists the source delay word, and natural-size party/enemy icons use source footprint visibility/clipping. Exact target-list scratch, ground one-side/multi-selection policy, cross-encounter yell ownership, full footprint terrain repaint, Tandy/reference audio, and reference capture of the Phase 4 source timing (attack frame Delay(100), missile flights, PauseOnly, Delay(200)) remain |

`EclCombatEventHandler` accepts per-event arena and placement policies. The
exploration demo uses a GEO-derived arena and the source ring/band placement
service. Production equipment, corpse/removal handling, and production tile
rendering still remain prerequisites.

No open defects are recorded for the reviewed pathing slice. Future
compatibility differences must be added here with source and
test evidence rather than hidden in the status table.

## Deferred

- Remaining autonomous AI adapters: scroll reliability, pure-missile
  re-equipping edge cases, effect-91 yell-target state, production
  `PartyFacing`/zone ownership, encounter setup, and ECL policy.
- Manual player sweep interaction, original narration and full action sound coverage, no-weapon attack-profile sourcing (PORT DEFECT: `CombatWeaponCatalog.Resolve` gives every unarmed creature one catalog-wide profile instead of its own current rolls/dice/modifier),
  and yell-target-specific ordering for sweep target lists.
- Encounters requiring map/ECL setup, inventory ammunition selection, and
  production turn-undead tables.
- Autonomous AI morale consumption and zone/ECL morale-threshold ownership.
- Deity/ClassCal turn-undead level ownership and production catalog wiring.
- Production base-arena terrain/resource loading, terrain persistence, and
  complete line-of-sight clearance. Runtime cloud and acid-pool overlays are
  owned by `CombatTerrainState`.
- Thrown-item cleanup and weapon-specific ammunition item selection.
- Full active-effect dispatch, other effect-condition dispatch, damage modifiers, and handlers
  requiring item, map, animation, or broader combat state.
- Exact ground multi-selection/one-side policy, ranged/ammunition gates, view scrolling,
  exact message delay calibration, and
  reference-audio comparison. Combat status reveal is implemented with a
  configurable characters-per-second adapter.

## Evidence

Primary source evidence:

- `combat.pas`: round order, side/round-limit completion, end-of-round dying,
  and attack-budget refresh after view/use-item actions.
- `combatst.pas`: transient combat-record initialization.
- `cbtacts.pas`: movement costs, attacks, sweep target selection and per-target
  attack setup, flanking, opportunity/backstab rules, and hostile HP percentage
  calculation.
- `combat.pas` and `combatai.pas`: sweep-before-ordinary-attack call order for
  player movement attacks and AI attacks.
- `charhlp.pas`: weapon adjustment reads the equipped item in slot zero.
- `combatst.pas` and `combat.pas`: hostile HP percentage setup and round
  refresh call sites.
- `fxengine.pas` and `effhndlr.pas`: target-veto condition dispatch and
  Invisibility/Blink handler behavior.
- `fxengine.pas`: attack rolls, hit/damage thresholds, and HP-zero effect list.
- `postcbt.pas` and `gdconsts.pas`: party-member-only post-combat effect list.
- `pathing.pas`: direction cones, target filtering, and line/terrain concepts.

The encounter acceptance test is synthetic and contains no original game data.

## Milestone assessment

The minimum **M4: Combat** statement in [PORTING_README.md](../PORTING_README.md)
is met: `UnifiedGameLoopAcceptanceTests` constructs a synthetic ECL encounter,
runs a combat encounter, resolves post-combat state, and returns to exploration
through a repeatable automated scenario. The broader combat port remains
**Partial** because setup, equipment, AI, effects, production tables, and the
known pathing/post-combat defects are not source-complete. M4 therefore means
the minimum synthetic vertical slice only, not verified or complete combat.

