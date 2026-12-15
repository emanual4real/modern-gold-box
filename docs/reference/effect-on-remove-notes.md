# Effect OnRemove: scope and source-table ownership

Related: [pending](../pending/effect-on-remove.md), [completed](../completed/effect-on-remove.md).

## Scope

An active effect with `OnRemove != 0` invokes its source handler before the
node is removed. The modern lifecycle exposes two outcomes:

- `HandlerApplied`: the portable part of the source handler ran.
- `HandlerIncomplete`: the node was removed, but an outer combat/map/action
  adapter is still required, or no matching handler exists.

Unknown handlers are never silently treated as successful.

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
