# ECL and map: pending work

Related: [completed](../completed/ecl-map.md), [notes and evidence](../reference/ecl-map-notes.md),
[map menu](../completed/map-menu.md) (`explore.pas:MapMainMenu`, implemented in 3D and overland).

Each `- [ ]` box is one open item. Plain bullets need no work: status that is
tracked elsewhere, kept source defects and context. The tables describe what
exists; their open parts are the boxes under them.

## Found by the script sweep (2026-12-21)

`dotnet run --project tools/ModernGoldBox.EclSweep -- <game-data-directory>`
starts the exploration session at every reachable script instruction. It reads
local game data, so it is an optional check. It does not check drawing.

- [ ] Play across a disk change in the running game; disk switching is so far
      tested with synthetic data and a scan of the script writes.
- [ ] Missing PIC 9 and SPRIT 9 (ECL1 16), WALLDEF 18 (ECL1 18) and 22
      (ECL2 66), reached from script entry points; not yet examined.

## Planned changes

- [ ] Area map shows only explored cells (user decision 2026-12-21; CoK and
      DKK). It replaces drawing every cell of the 11x11 window whether or not
      the party has been there (`view3d.pas:DrawAutoMap`, CoK lines 87-123,
      DKK lines 71-111). Not yet defined: what counts as explored (entered
      cells only, or also cells seen in the 3D view). When implemented, mark
      it `// PORT DEFECT:`; explored cells must be saved with the game.

## Partially implemented

| Format | C# owner | Status | Boundaries |
|---|---|---|---|
| Core ECL opcodes | `EclVirtualMachine` | Partial | EXIT, GOTO, GOSUB/RETURN, numeric/string COMPARE, arithmetic, RANDOM, SAVE, input, PRINT, menus, NEW ECL, SURPRISE, COMBAT, conditional skips, ON GOTO/ON GOSUB, bitwise AND/OR, indexed tables, CLOCK and presentation/state events |
| ECL map/encounter boundary | `ExplorationMapState` / ECL events | Partial | Cardinal wrapped movement, GEO wall/event/barrier reads, map/piece/monster setup requests, known CALL routing, and script access to the party position through `$C04B`..`$C04F` |
| GBVM read/write side effects | `GbvmMemory` | Partial | See "eclmenu.pas gaps" below |
| ECL resource consumer | `EclResourceState` / `EclResourceEventHandler` | Partial | Consumes LOAD FILES/PIECES through injected map/wall loader with 3D, area-graphics, 127, and 255 rules |
| Original exploration asset activation | `ExplorationEclEventHandler` / `ExplorationSession` | Partial | LOAD PIECES observes zone0 gfx1/gfx2; PICTURE 255 clears/redraws rather than loading a DAX entry, allowing scene 32's WALLDEF 1 multi-block asset set to reach the renderer |
| Encounter event consumer | `EclEncounterState` / `EclEncounterEventHandler` | Partial | 63-creature cap, zero-count normalization, setup distance, approach, clear, and open-map distance |
| Encounter-to-combat bridge | `EclCombatEncounterFactory` | Partial | Expands recorded groups through `IEclCreatureCatalog`; enemy placement remains injected |
| ECL party consumer | `EclPartyEventHandler` | Partial | Selection, strength, CHECK PARTY, surprise, item/effect search, item destruction, XP, SPELL, DUMP removal and saved character, and catalog-backed ADD NPC |
| End-to-end encounter slice | ECL coordinator + DAX catalog + combat screen | Partial, application-connected | ECL monster group → paused COMBAT state → mapped original/synthetic creatures → deterministic encounter outcome → cleanup → script continuation |
| MonoGame combat presentation | `CombatScreenSession` / `MonoGameCombat` | Partial | Dedicated combat screen, original ITEMS/MONx/DUNGCOM/RANDCOM resources, six-pair CHEAD/CBODY party color remapping, CPIC enemy frames with COMSPR fallback, source 7x7 camera, timed actor/target feedback, creature and ground-area cursors, item/spell/downed moving icons, and action PC-speaker cues; WILDCOM art, full area/multi-target policy, exact four-facing setup, and reference timing remain |
| Reusable ECL combat bridge | `EclCombatEventHandler` / `EclCombatArenaProvider` | Partial | Per-event arena resolution from current GEO/resource state or a wilderness terrain policy, encounter-to-party expansion, injected placement/weapon policies, autonomous outcome, and retained arena/terrain state. Production equipment and encounter setup remain unported |
| MonoGame post-combat return | `PostCombatScreenSession` / `MonoGamePostCombat` | Partial | Resolves party survival/effects, awards defeated-enemy experience, displays HP/status/outcome, transitions through `GameLoopSession`, and resumes ECL after confirmation; treasure and NPC shares are applied through the loot screens (Partial, see the `postcbt` mapping rows); original summary layout remains |

Open parts of the table:

- [ ] MonoGame combat presentation: WILDCOM art, full area/multi-target
      policy, exact four-facing setup, and reference timing.
- [ ] Reusable ECL combat bridge: production equipment and encounter setup
      (see [encounter-setup.md](./encounter-setup.md)).
- [ ] Encounter-to-combat bridge: production enemy placement (still
      injected).
- [ ] MonoGame post-combat return: original summary layout.
- [ ] Core ECL opcodes and the map/encounter boundary: the remaining Partial
      opcode and callback rows in the `eclvm` and `eclmenu` sections of the
      [routine mapping](../pascal-routine-mapping.csv).

## Deferred

- [ ] Mouse input for the map menu (`menucore.pas:MenuHorizontal` lines
      278-361): row-24 option hotspots, party-row picks and map clicks, plus
      the `mouseOn` / `mouseButtonSeen` guard in
      `viewchar.pas:SelectPrevNextChar` (line 1090). All are
      `// Unimplemented:`; see task 13 in
      [completed/map-menu.md](../completed/map-menu.md).
- [ ] Zone-1 current-character-name mapping (see the `$7C00` item under
      "eclmenu.pas gaps").
- [ ] Finish `TREASURE`, `ROB`, `PROGRAM`, and `DAMAGE`, which are handled
      but **Partial**; see their `eclvm` mapping rows.
- [ ] Party surprise modifier ownership (**Partial**).
- Effects that run out during ECL `CLOCK` are not displayed; tracked under
  "Remaining camp work" in [camp.md](./camp.md).
- `WHO` is handled (**Implemented**, no mouse picks). `PARLAY` is handled (**Implemented**). `ENCOUNTER`, SETUP MONSTER and APPROACH draw the monster sprite
  (`DisplayMonster`, **Partial**: port defects only), and `SPRITE OFF` is
  handled. `DUMP` is **Implemented**, with the saved character
  (`savedChar`/`restoreChar`, `EclSavedCharacter`) and the `$7F3E`
  party-size decrement (`Party.SizeWord`). ADD NPC counts the NPC in that
  word, makes it current and, at a word above 7, follows the source in
  changing the current member's NPC byte instead (SOURCE DEFECT). See
  [ecl-opcodes.md](./ecl-opcodes.md).
- Every dispatch-listed opcode has a decoder entry. `PROTECTION` stops the
  script where the source hangs (SOURCE DEFECT); see
  [ecl-opcodes.md](./ecl-opcodes.md).

## eclmenu.pas gaps

From the 2026-12-18 evidence pass. Each routine's state is in its `eclmenu`
row of the [routine mapping](../pascal-routine-mapping.csv).

- [ ] Track the redraw requests set by script writes: `partyMoved`
      (`eclmenu.pas:688`, `694`, `711`, `1031`), `viewColorsChanged` (716,
      721). `CALL $AE11` (`eclvm.pas:1726-1737`) consumes them. `redrawSky`
      (`$4BFD`/`$4BFE`) needs no flag: the sky color is read every frame. The port always refreshes the
      wall ahead there. Done 2026-12-20: `partyMoved` (`GbvmMemory.PartyMoved`)
      and `eclGraphics` (`ExplorationEclEventHandler`) make `RefreshMap`
      redraw the map view over a shown picture and clear the monster flags
      (`EclMonsterDisplay.MapRedrawn`, eclvm.pas:1728), which the demo needs
      (ECL2 #57). Open: `viewColorsChanged`, `spriteShown` and the
      `eclmenu.pas:1031` write.
- Drawing the view with the floor/horizon colour selections written to
  `$C059`/`$C05F` (`mapview.pas:83-86`) is Intentionally deferred: the source
  applies them in CGA mode only (operator decision, 2026-12-20).
- [ ] `EclInit` (263-305): only the entry points are read. Port the state
      resets, the GBVM starting values (`$7EE1`, `$7ED2`, `$7ED3`,
      ANTI_MAGIC) and the new-game zeroing of `$4C00`..`$4C1F` and
      `$7F79`..`$7F82`.
- [ ] The zone-1 base address (`$7C00`) as the current character's name in
      `WriteGbvmString` (797-798) and `DerefGbString` (898-899).
- [ ] String operands as numbers in `GetEclVar` (types `$80`/`$81`,
      258-259), and a COMPARE with one string argument
      (`eclvm.pas:102-105`). The port rejects both.
- [ ] `EclVerticalMenu` (Not started). VERTICAL MENU is decoded but has no
      exploration consumer, and no production script uses it.
- [ ] `RobMoney` uses double, where the source uses the 6-byte Real; verify
      truncation at exact products.
- `MoveExtremes` is Implemented as `Party.MovementExtremes`, used by
  ENCOUNTER (see [ecl-opcodes.md](./ecl-opcodes.md)).
- `DisplayMonster` is **Partial**; its port defects are boxes in
  [ecl-opcodes.md](./ecl-opcodes.md). `DisplayPortrait` is Implemented
  (portraits from PICTURE and `DisplayMonster`).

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
| Game/session state | One `KrynnWorldState` holds the zones shared by exploration, ECL, camp, and saves; the session clock is bound to its Zone 0 clock words | Remaining zone variables |
| ECL callbacks requiring external subsystems | `TREASURE`, `ROB`, `PROGRAM`, `DAMAGE`, and presentation events are consumed; `ENCOUNTER` is handled with its monster sprite, `PARLAY` with its menu, and `WHO` with its roster pick | The Partial parts of the consumed callbacks |
| Production presentation/input | `ExplorationSession` / `MonoGameExploration` consume ECL text, menu, input, picture, clear, delay, and sound events | Mouse flow, original layout, and original timing |

This table is not a list of boxes: each row clears when its prerequisite's own
document does.

The production opcode scan and synthetic acceptance scenarios do **not**
remove these prerequisites. They demonstrate the bounded ECL/format slice
only; any ECL path that reaches a stubbed callback remains **Partial** even if
the pure VM instruction sequence executes.

Status values are defined in Step 13 of
[PORTING_README.md](../PORTING_README.md). No row in this document is
**Verified**.
