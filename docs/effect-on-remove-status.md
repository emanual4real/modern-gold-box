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
| 80 | `CombatTerrainState` through `CampSession` | Production arena ownership |

## Applied but adapter-incomplete

| Source IDs | Portable result | Remaining adapter requirement |
|---|---|---|
| 11 Charm | Character hostile/NPC state restored | Synchronize immutable combat side/team lists |
| 23 Spiritual Hammer | Generated hammer item is removed | Recalculate production equipment-derived combat stats |
| 40 Clear Stinking Cloud | Camp terrain clears its cloud | Other removal callers need a terrain adapter |
| 60 Explode On Removal | Character becomes Gone | Adjacent 3d6 damage, saves, stun, and exploding-creature cleanup |
| 107 Confused Berserk | Character side/NPC state restored | Synchronize combatant side and target |
| 111 Fear | Character NPC/quick-fight state restored | Clear the combatant's turned state |

## Recorded missing removal handlers

The following registered source handlers are not accepted by the removal
registry yet. Their source routines are trigger-, combat-, item-, or
presentation-dependent:

`3, 13, 18, 21, 26, 27, 28, 29, 30, 31, 32, 33, 35, 37, 39, 41, 42, 45, 46,
47, 48, 49, 50, 51, 52, 53, 54, 57, 59, 61, 63, 64, 65, 66, 67, 68, 69, 70,
71, 72, 73, 74, 75, 76, 77, 79, 81, 82, 86, 87, 88, 89, 93, 94, 95, 96, 97,
98, 99, 100, 101, 103, 105, 106, 112, 114, 115, 117`.

If one of these IDs has `OnRemove != 0`, the node is removed but
`HandlerIncomplete` is true. This explicit failure boundary prevents a
handler-dependent spell or save state from being mistaken for complete
portable behavior.

Source routine definitions and dispatch order are in
`origin source/champions-of-krynn/src/effhndlr.pas`. The smallest next steps
are:

1. implement the combat-action adapters for effects 21, 27, 30, 31, 51, 52,
   53, 106, and 111;
2. connect arena terrain cleanup for effects 40 and 80; and
3. audit production spell definitions before enabling remaining trigger
   handlers as accepted `OnRemove` behavior.
