# ECL and map: pending work

Related: [completed](../completed/ecl-map.md), [notes and evidence](../reference/ecl-map-notes.md).

## Partially implemented

| Format | C# owner | Status | Boundaries |
|---|---|---|---|
| Core ECL opcodes | `EclVirtualMachine` | Implemented, partial | EXIT, GOTO, GOSUB/RETURN, numeric/string COMPARE, arithmetic, RANDOM, SAVE, input, PRINT, menus, WHO, NEW ECL, SURPRISE, COMBAT, conditional skips, ON GOTO/ON GOSUB, bitwise AND/OR, indexed tables, CLOCK and presentation/state events |
| ECL map/encounter boundary | `ExplorationMapState` / ECL events | Implemented, partial | Cardinal wrapped movement, GEO wall/event/barrier reads, map/piece/monster setup requests, and known CALL routing |
| ECL resource consumer | `EclResourceState` / `EclResourceEventHandler` | Implemented, partial | Consumes LOAD FILES/PIECES through injected map/wall loader with 3D, area-graphics, 127, and 255 rules |
| Original exploration asset activation | `ExplorationEclEventHandler` / `ExplorationSession` | Implemented, partial | LOAD PIECES observes zone0 gfx1/gfx2; PICTURE 255 clears/redraws rather than loading a DAX entry, allowing scene 32's WALLDEF 1 multi-block asset set to reach the renderer |
| Encounter event consumer | `EclEncounterState` / `EclEncounterEventHandler` | Implemented, partial | 63-creature cap, zero-count normalization, setup distance, approach, clear, and open-map distance |
| Encounter-to-combat bridge | `EclCombatEncounterFactory` | Implemented, partial | Expands recorded groups through `IEclCreatureCatalog`; enemy placement remains injected |
| ECL party consumer | `EclPartyEventHandler` | Implemented, partial | Selection, strength, CHECK PARTY, surprise, item/effect search, item destruction, XP, and catalog-backed ADD NPC |
| End-to-end encounter slice | ECL coordinator + DAX catalog + combat screen | Partial, application-connected | ECL monster group → paused COMBAT state → mapped original/synthetic creatures → deterministic encounter outcome → cleanup → script continuation |
| MonoGame combat presentation | `CombatScreenSession` / `MonoGameCombat` | Partial | Dedicated combat screen, original ITEMS/MONx/DUNGCOM/RANDCOM resources, six-pair CHEAD/CBODY party color remapping, CPIC enemy frames with COMSPR fallback, source 7x7 camera, timed actor/target feedback, creature and ground-area cursors, item/spell/downed moving icons, and action PC-speaker cues; WILDCOM art, full area/multi-target policy, exact four-facing setup, and reference timing remain |
| Reusable ECL combat bridge | `EclCombatEventHandler` / `EclCombatArenaProvider` | Partial | Per-event arena resolution from current GEO/resource state or a wilderness terrain policy, encounter-to-party expansion, injected placement/weapon policies, autonomous outcome, and retained arena/terrain state. Production equipment and encounter setup remain unported |
| MonoGame post-combat return | `PostCombatScreenSession` / `MonoGamePostCombat` | Partial | Resolves party survival/effects, awards defeated-enemy experience, displays HP/status/outcome, transitions through `GameLoopSession`, and resumes ECL after confirmation; treasure and NPC shares are applied through the loot screens (Partial, see the `postcbt` mapping rows); original summary layout remains |

## Deferred

- Shared clock ownership is **Partial**: the exploration demo retains its
  loaded `CampSession`, but movement, ECL callbacks, camp, and saves do not
  all share one `GameClock`.
- Zone-1 current-character-name mapping.
- `ENCOUNTER`, `PARLAY`, `WHO`, `SPELL`, `SPRITE OFF`, and `DUMP` have no
  handler (**Not started** in the mapping). Events are emitted for `ENCOUNTER`
  and `PARLAY`, but nothing consumes them.
- `TREASURE`, `ROB`, `PROGRAM`, and `DAMAGE` are handled but **Partial**; see
  their `eclvm` mapping rows.
- All dispatch-listed opcodes decode. `PROTECTION` preserves the original
  no-op behavior.
- Party surprise modifier ownership is **Partial**.

## Stubbed prerequisites and unverified behavior

ECL and map integration were advanced before Step 9 items 1–3 were complete.
The VM and selected event consumers can execute synthetic and bounded
production slices, but the following prerequisites are still explicit:

| Missing prerequisite | Current stand-in | Behavior still unverified |
|---|---|---|
| Character generation and progression | Party members are loaded from character saves or constructed directly; monster records are mapped from DAX catalogs | ADD CHARACTER/NPC semantics that require generation, complete progression/recalculation, current-character-name mapping, and original NPC setup |
| Inventory and equipment | Party event handlers inspect domain `Item` records; the headless combat bridge takes an injected weapon policy | Source item destruction, special-item effects, scroll semantics, equipped/cursed-item interactions, and production combat weapons/ammunition in the headless bridge |
| Complete magic/effects | A partial dispatcher and known effects exist in Core | Spell callbacks, broad effect application/removal, damage semantics, transformations, item-backed effects, and combat/map presentation side effects |
| Resource and map ownership | MonoGame loads user-supplied GEO, ECL, PIC, WALLDEF, ITEM, and monster archives; tests use synthetic data | Production area/map switching in every case, and original resource lifetime |
| Combat setup | `EclCombatEventHandler` resolves source-derived dungeon/wilderness arenas per encounter and accepts source ring/band placement from the live demo | Production equipment selection and corpse/removal handling in the headless handler; MonoGame draws combat through its own screen (see above) |
| Game/session state | One `KrynnWorldState` holds the zones shared by exploration, ECL, camp, and saves; clocks are still separate | Shared clock ownership and remaining zone variables |
| ECL callbacks requiring external subsystems | `TREASURE`, `ROB`, `PROGRAM`, `DAMAGE`, and presentation events are consumed; `ENCOUNTER` and `PARLAY` are only emitted | `ENCOUNTER`/`PARLAY` state transitions and UI, and the Partial parts of the consumed callbacks |
| Production presentation/input | `ExplorationSession` / `MonoGameExploration` consume ECL text, menu, input, picture, clear, delay, and sound events | Mouse flow, original layout, and original timing |

The production opcode scan and synthetic acceptance scenarios do **not**
remove these prerequisites. They demonstrate the bounded ECL/format slice
only; any ECL path that reaches a stubbed callback remains **Partial** even if
the pure VM instruction sequence executes.

Status values are defined in Step 13 of
[PORTING_README.md](../PORTING_README.md). No row in this document is
**Verified**.
