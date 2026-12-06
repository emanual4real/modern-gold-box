# Effect OnRemove Status

## Scope

An active effect with `OnRemove != 0` invokes its source handler before the
node is removed. The modern lifecycle exposes two outcomes:

- `HandlerApplied`: the portable part of the source handler ran.
- `HandlerIncomplete`: the node was removed, but an outer combat/map/action
  adapter is still required, or no matching handler exists.

Unknown handlers are never silently treated as successful.

## Portable handlers

| Source IDs | C# owner | Status |
|---|---|---|
| 1, 2, 5, 6, 7, 8, 9, 10, 16, 17, 19, 20, 24, 25, 36, 55, 91, 92, 102, 109, 113, 116 | `EffectHandlerDispatcher` | Implemented as the source's no-state removal behavior |
| 12, 38 | `EffectHandlerDispatcher` / `StrengthRecalculationService` | Implemented |
| 14 | `EffectHandlerDispatcher` / `AbilityRecalculationService` | Implemented |
| 23 | `SideEffectRemovalHandler` | Implemented Spiritual Hammer item removal |
| 56, 108 | `SideEffectRemovalHandler` | Implemented visibility renewal |
| 58 | `SideEffectRemovalHandler` | Implemented transformation cleanup |
| 110, 118, 119 | `SideEffectRemovalHandler` | Implemented character runtime update |
| 21, 27, 30, 31, 51, 52, 53, 106, 111 | `CombatEffectLifecycleService` | Implemented combat action-state removal |

The camp expiration path now calls the same dispatcher used by explicit
`RemoveEffect` operations. That closes the previous gap where source no-op
handlers appeared unimplemented only during camp aging.

## Camp-specific handlers

| Source ID | C# owner | Missing scope |
|---|---|---|
| 15 | `CampSession.ApplyPoisonDamageEnd` | Combat interruption and full damage callback ordering |
| 22 | `CampSession.ApplySlowPoisonEnd` | Broader HP-zero cleanup and combat/presentation adapters |
| 34, 43, 44 | `DiseaseEffectHandler` | Other removal callers and presentation |
| 62 | `CampSession.ApplyRegeneration` | Full effect/clock dispatch outside camp aging |
| 80 | `CombatTerrainState` through `CampSession` / `CombatSession` | Production base-arena and persistence ownership |

## Applied but adapter-incomplete

| Source IDs | Portable result | Remaining adapter requirement |
|---|---|---|
| 11 Charm | Character hostile/NPC state restored | Synchronize immutable combat side/team lists |
| 23 Spiritual Hammer | Generated hammer item is removed | Recalculate production equipment-derived combat stats |
| 40 Clear Stinking Cloud | Owned runtime terrain clears its cloud and answers casting probes | Production base-arena and persistence ownership |
| 60 Explode On Removal | Character becomes Gone | Adjacent 3d6 damage, saves, stun, and exploding-creature cleanup |
| 107 Confused Berserk | Character side/NPC state restored | Synchronize combatant side and target |
| 111 Fear | Character NPC/quick-fight and combat `Turned` state restored | Noncombat callers have no combat action adapter |

Combat expiration now also completes the remaining source state for IDs 80 and
62 through `CombatSession` and marks the result applied. `CombatTerrainState`
owns cloud/acid runtime overlays while `CombatArenaState` owns the bounded
50×25 base terrain IDs and the full 65-row source terrain table. Production
dungeon/wilderness generation, tile loading, save persistence, and
presentation still require composition adapters.

## Production caller audit

`SourceCombatSpellCatalog` currently contains no production combat profile
with `OnRemove != 0`. The explicit production callback paths that do create
removal-bearing effects use IDs already owned by the current registry:

- item grants use the effect's registered removal path;
- Enlarge/Friends and transformation handling use IDs 12/14/58;
- camp Slow Poison, disease, regeneration, and visibility renewal are
  represented by their camp-specific handlers; and
- combat expiration routes terrain/action cleanup through `CombatSession`.

No current production spell profile silently reaches the unsupported-ID set.
Original save files and future spell-profile additions still require explicit
validation because their `OnRemove` bytes are externally supplied.

## Complete source-table ownership

`EffectHandlerDispatcher` now contains the complete 111-entry set from
`InitEffectHandlers`. Every source-registered ID has an explicit removal
ownership result:

- portable behavior is dispatched by `Call`;
- combat/map/item-dependent behavior is marked as requiring an outer layer.

There is no longer an unowned registered ID. A removal with an outer-layer
requirement is still reported `HandlerIncomplete` until that caller supplies
`outerLayerHandled=true`. This preserves the safety boundary without
misclassifying a known handler as an unknown one.

The source table deliberately does not register IDs
`4, 6, 78, 83, 84, 85, 90, 104`. These remain outside `CanDispatch`.

The 66 IDs without a portable character-local handler are:

`3, 13, 15, 18, 22, 26, 28, 29, 32, 33, 34, 35, 37, 39, 41, 42,
43, 44, 45, 46, 47, 48, 49, 50, 54, 57, 59, 61, 62, 63, 64, 65, 66,
67, 68, 69, 70, 71, 72, 73, 74, 75, 76, 79, 80, 81, 82, 86, 87, 88,
89, 93, 94, 95, 96, 97, 98, 99, 100, 101, 103, 105, 112, 114, 115,
117`.

Some of these are only synchronization callbacks, not independent
character-state handlers. A portable handler can therefore also report an
outer-layer requirement when its surrounding combat or camp state must be
updated. Fourteen additional portable handlers report this synchronization
requirement: `11, 21, 23, 27, 30, 31, 40, 51, 52, 53, 60, 106, 107, 111`.

`EffectHandlerDispatcherTests` asserts that every registered ID is either
portable or owned by an outer layer, and asserts the gaps in the original
source table.

Source routine definitions and dispatch order are in
`origin source/champions-of-krynn/src/effhndlr.pas`. Wilderness and dungeon
arena generation are source-derived and the ECL combat bridge now resolves an
arena per encounter from live GEO/resource state, and source ring/band
placement, initiative ordering, turn-undead data, attack-result arithmetic, and
combat completion cleanup and cloud/acid terrain effects are now source-derived.
The remaining combat work is blocked by production tile/resource persistence
and UI/AI adapters rather than by more portable rules.
