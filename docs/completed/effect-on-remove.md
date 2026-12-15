# Effect OnRemove: completed work

Related: [pending](../pending/effect-on-remove.md), [notes](../reference/effect-on-remove-notes.md).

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
