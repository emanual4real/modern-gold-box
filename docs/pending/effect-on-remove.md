# Effect OnRemove: pending work

Related: [completed](../completed/effect-on-remove.md), [notes](../reference/effect-on-remove-notes.md).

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
| 11 Charm | Character hostile/NPC state restored; the Charm Person cast moves `CombatantState.Side` and clears `Target` | Synchronize `CombatantState.Side` on removal and on condition 15/19 calls |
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
