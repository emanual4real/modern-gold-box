# Camp: pending work

> 2026-12-26: CoK's camp spells now run on the shared spell caster (`CampCastCommand`, `ChampionsCampCaster`). `CampSpellHandlerDispatcher`, `AbilityEffectSpellService`, `NoncombatRemovalLayer` and `CombatEffectApplicationConditionService` are gone; text below naming them is history.

Related: [completed](../completed/camp.md), [notes and defects](../reference/camp-notes.md).

Each `- [ ]` box is one open item. `- [x]` marks a finished item kept until it
moves to the completed doc. Plain bullets need no work: items tracked in
another document, and context. The tables describe what exists; their open
parts are the boxes under them.

## Partially implemented

| Pascal routine/concept | C# owner | Status | Tests |
|---|---|---|---|
| `RestForSpellPrep` | `CampRestProcess.BeginSpellPreparation` / `CampScreenSession` / `MonoGameCamp` | Partial | Longest member preparation fills the rest time, the interactive `CampRest` runs, and the rest time is cleared afterwards; each rest restarts the base wait. The position/time line is printed after every rest, interrupted or not (`camp.pas:430`), and keeps the pre-rest time while resting, as `CampRest` never prints it |
| `CampRest` loop and spell timers | `CampRestProcess` / `RestTime` / `CampSession` | Partial | Source-ordered five-minute steps: rest-time decrement, redraw every fifth step, clock and effect aging, daily heal, per-member timers at three steps per spell level (scribing before memorizing, one spell per timer), base-hour ticks every twelfth step, and the rest-period interruption roll. Fix now uses the same silent stepped process |
| `CampScribeMenu` rule portion | `CampScribeCommand` | Partial | Known/pending checks, slot access and marking of the first item (any variant) whose spell-slot bytes match are implemented (`camp.pas:575-586`) |
| `CampFixMenu` / `ComputeFixTime` rule portion | `CampFixPlan` over the shared `CampFixRules` (Krynn.Core) / `CampScreenSession` / `CampRestProcess` | Partial | A member who cannot cast repeats the previous member's cure minutes as in `camp.pas:1046-1077`. Cure rolls, party-order healing and the Fix rest loop are implemented |
| `CampRestMenu` and Stop Resting prompt | `CampScreenSession` / `MonoGameCamp` | Partial | Rest/Days/Hours/Mins/Add/Subtract/Exit with the highlight kept between menus, up/down as Add/Subtract, source borrow and clear rules, and the No-first Stop Resting prompt fed by the pending key. Mouse and joystick input are not ported |
| MonoGame camp adapter | `CampScreenSession` / `MonoGameCamp` | Partial | Original PIC 59 camp scene; source-ordered Camp/Magic/Alter menus; shared View; source Memorize and Scribe pending/final confirmation flows, split spell frames, level headers, robe bonus slot display, duplicate Cast grouping, remembered Cast targets, exact Display effect visibility/fallback, a dedicated 19-row Display window with Next/Prev/Exit paging (the source highlight on the blank first row is fixed, see SOURCE DEFECT in `CampScreenSession`), and the source Rest loop with messages shown for the game-speed pause. Fix runs through the same silent stepped rest process, and Icon opens the shared parts/color/size editor with old/new sprite previews. Audio is ported: the Rest and Fix `CreatureDowned` sound, and the disk-load silence pair on entry and exit (`CampPictureLoadSounds`), whose PORT DEFECT is that the loaded picture is not tracked. Pics/Animation will not be implemented (see [completed](../completed/camp.md)) |
| Camp ECL lifecycle | `ExplorationSession` / `MonoGameExploration` / `KrynnGame` | Partial | `PreCampCheck` runs before camp and can pause/resume through existing ECL prompts; `CampInterrupted` runs after interrupted Rest. The `EnterCamp` epilogue (`ExplorationSession.EndCamp`) redraws the map view, clears recently-saved and draws the overland cursor. The `picArcId = 9` skip and the `bigPicBuf` redraw wait on loaded-picture tracking |
| Timed-effect duration aging | `Character.TimeOutEffects` / `CampSession.AdvanceTime` | Partial | Permanent effects preserved; timed effects decremented/removed; poison, disease, regeneration, and invisibility-renewal handlers implemented. Every timed removal the source creates (11, 12, 14, 15, 22, 23, 27, 34, 38, 40, 43, 44, 58, 60, 62, 77, 80, 111, 113) completes on the camp clock when the host supplies the item catalog and `EffectRandom`; deaths during aging run condition 13. |
| Natural rest healing | `CampSession.CheckRestingHeal` / `CampRestProcess` | Implemented | The Rest loop heals on the 288th step, resets the count and announces it as the source does (`gametime.pas:337-357`). The batch `AdvanceRestTime` path was removed on 2026-12-19, so every camp rest takes this path |
| Base-item definitions | `BaseItemRecordCodec` / `BaseItemCatalogBuilder` | Partial | 16-byte rows; 128-row observed and 129-row source-sized tables accepted without synthesizing missing definitions; see `character-item-record-layout.md` |
| Ready/unready item rules | `EquipmentCommand` / `CharacterViewSession` | Partial | Core follows viewchar.pas:596-609 for every special kind: kinds 0/2 grant and remove the item's effect, 3/5 recalculate Strength, 9 removes effect 23 on unready, and the rest do nothing; no item is refused. Effect 24's detect-invisibility targeting is tested. Removal handlers not ported for effects no shipped item grants leave HandlerIncomplete set; see [character-items](character-items.md). |
| Item capacity/trade/splitting/merging | `ItemInventoryService` | Partial | Pascal capacity check, character transfer, same-character reordering, linked-list-equivalent stack insertion, and 255-boundary stack joining are implemented; selection/UI remain deferred |
| Item removal availability | `ItemInventoryService` / `CharacterViewSession` | Partial | Unequipped and readable-scroll pending-scribe checks and their source message and layout are implemented (`viewchar.CheckItemAvail`); a repeated 'Must be unreadied' is not shown again |
| Successful item use consumption | `ItemUseService` | Partial | Last scroll-match removal and quantity/charge consumption are implemented; selection, class checks, casting, random reliability, and UI remain deferred |
| Item sale | `ItemSaleService` | Partial | Pascal half-value stack quote, 16-bit overflow, item removal, and overflow-aware steel payout are implemented; shop UI remains deferred |
| Item identification | `ItemIdentificationService` | Partial | 100-steel character/pool payment, coin consolidation, and low-three-bit reveal are implemented; shop UI remains deferred |
| Character navigation | `Party.SelectPrevious` / `Party.SelectNext` | Partial | Pascal previous/next wrap selection is implemented without presentation input handling |
| `CampMemorizeMenu` rule portion | `CampMemorizeCommand` / `CampScreenSession` / `KrynnWorldState` | Partial | Slots, bonus path from the persistent zone-0 phase word, unknown spell, empty slot and sorting are implemented. User override (CoK, 2026-12-21): the robe line reads `Bonus Spells:`; the source has no colon (`camp.pas:400`) |
| `RuleBookCheck` | `RuleBookCheck` / `RuleBookPromptSession` / `RuleBookTable` / `CampScreenSession` / `MonoGameCamp` | Partial | Source heading/word tables decoded at run time, one `Random(25) + 1` question for all three tries, `ReadString` upper-casing and key range, window frame with the question on rows 2-8 and the `Enter ` prompt on row 24. **PORT DEFECT:** Escape cancels instead of submitting (`textrend.pas:438`), deliberately. A failed check ends the game without saving (`camp.pas:1163-1164`, `CampScreenSession.QuitRequested`). **PORT DEFECT:** `developer.skipSaveRuleBookCheck` skips the check in developer mode (user decision, 2026-12-21). |
| `CampMainMenu` rule portion | `CampSession` / `CampCommandService` / `CampScreenSession` / `CampPictureAnimation` / `MonoGameCamp` | Partial | Lifecycle, request dispatch and exit cleanup; the camp picture's frame timing in animating menus; the Quit TO DOS question after every SaveGame. The loaded-picture frame carry-over remains |
| First-level ability spells | `AbilityEffectSpellService` / `CampSpellHandlerDispatcher` | Partial | Enlarge, Reduce and Friends work in camp; `SpellEnlarge` and `SpellReduce` stay Partial for a combat PORT DEFECT (Minor Globe pre-check), see [combat-spells.md](./combat-spells.md) |
| Character save files | `CreatedCharacterSaveService` / `CharacterSaveReader` | Partial | One `NAME.cok-character.json` per roster character; round trip and overwrite guards are implemented. `saveload.SaveChar` gaps are listed in [save-world.md](./save-world.md) |

Open parts of the table. Every DOS or running-game check of camp is in the
Camp part of "Pending DOS acceptance" in `User Acceptance.md`:

- [x] Scribe marking now searches every item variant's spell-slot bytes
      (`camp.pas:575-586`; `CampScribeCommand`).
- [x] Fix repeats the previous member's cure minutes for a member who cannot
      cast (`camp.pas:1046-1077`; `CampFixRules`).
- [ ] Mouse and joystick input for the rest menu and the Stop Resting prompt.
- [x] Removed the batch rest stand-in (`CampRestCommand`, `CampRestResult`,
      `CampSpellPreparation.Advance` and `CalculateMinutes`, the batch
      `CampSession.AdvanceRestTime`). Rest and Fix use only the stepped
      `CampRestProcess`.
- [x] Removed the modern `SpellbookState.SpellPreparationElapsedMinutes`
      field and its `.cok` sidecar map. Written sidecars stay version 1
      without it, and older version-1 sidecars that still hold it load.
- [x] Exact camp audio in the MonoGame adapter (2026-12-19). Camp has no
      sound of its own (`camp.pas`). `CreatureDowned` (`cbtmap.pas:530`)
      plays in Rest and Fix. `MonoGameCamp` sends LoadDax's silence then
      output-on (`daxio.pas:340-363`) for PIC 59 on entry (`camp.pas:1145`,
      `charhlp.pas:1540`). It sends them again on exit when exploration
      showed a PIC picture (`camp.pas:1191-1192`). PORT DEFECT: the loaded
      animation (`picArcName`/`picArcId`) is not tracked, so the
      already-loaded skip (`portrait.pas:122`) and a PIC loaded then
      cleared before camp are not modeled. The spell sounds in
      `magic.pas:958-961` and `1148` are combat-only.
- [x] Camp ECL lifecycle: original redraw, recently-saved and cursor details
      (2026-12-19). `ExplorationSession.EndCamp` is `eclvm.pas:EnterCamp`,
      lines 1781-1784. It runs when camp ends without an interruption, or
      once the `CampInterrupted` script ends, also after the prompts,
      combat, shop or temple it pauses for. Unless an area view is up,
      `DisplayMapView` runs: in the 3D view it draws the view over the
      picture box and sprite; on the overland the row divider replaces
      CLEAR BOX's frame; after a defeat it does nothing. `recentlySaved` is
      now one flag, `CampSession.RecentlySaved`: camp Save sets it
      (`saveload.pas:829`), the main menu reads and clears it
      (`chargen.pas:184`, `231`), and the epilogue clears it. On the
      overland without an area view the party cursor is drawn, also over a
      big picture, until the next big picture covers it. PORT DEFECT: the
      port keeps that cursor shown where a later redraw without a cursor
      would hide it in the source.
- [ ] `EnterCamp` overland redraw: the `picArcId = 9` skip
      (`mapview.pas:74`) and the `bigPicBuf` redraw over a small picture
      (`portrait.pas:255-261`). Both are PORT DEFECTs in
      `ExplorationSession.DisplayMapViewAfterCamp` until the loaded picture
      (`picArcName`/`picArcId`) and the last big picture are tracked.
- [x] `CampMemorizeMenu`: persistent bonus-world validation (2026-12-19).
      The robe bonus is `zone0^.vars[robeOrder + $4CF8]`
      (`camp.pas:360-365`), the top-border phase word the clock steps
      (`gametime.pas:55-68`), shared with scripts and saved with zone 0.
      `KrynnWorldState.MageRobeBonusSpells` now reads it for every robe
      order byte (all inside zone 0) instead of refusing orders above 2.
      A camp with no world yet reads a new game's words, 2
      (`gameinit.pas:122-124`), instead of no bonus. The Memorize list
      after a choice no longer drops spells whose level is full: it keeps
      every castable known spell but a memorized special spell
      (`magic.pas:742-745`), so the bonus can be spent on a full level
      (`camp.pas:488-490`), and choosing ends on Exit or an empty list.
- [x] `CampMainMenu`: timing, graphics effects and the save-then-quit
      prompt (2026-12-19). The camp picture (PIC 59) animates as
      `MenuHorizontal` times it (`menucore.pas:215`, `222-237`): each frame
      waits `duration * 10` hundredths of a second (`GetTicks`,
      `textrend.pas:475-484`), one frame a pass, the timer restarting from
      the change and at each menu call (any key that ends the menu, not
      Left/Right), and the frame kept between menus (`CampPictureAnimation`,
      `CampScreenSession.AdvancePicture`). The port showed frames ten times
      too fast before. Only the camp, Magic, Alter, Party Order, Level,
      Game Speed and save-slot menus animate (`camp.pas:717`, `803`, `866`,
      `899`, `926`, `1153`; `saveload.pas:762-763`); Yes/No questions, the
      rest menu, View and spell lists keep the frame. `Quit TO DOS`
      (`camp.pas:1169`) now follows every SaveGame: also after Escape in
      the slot menu (`saveload.pas:765`) and after a failed write, whose
      message shows in yellow on row 24 until a key
      (`DisplayAndPause`). Escape does not leave the question
      (`menucore.pas:748-750`), and No returns to the camp menu with View
      highlighted (`menucore.pas:747`). PORT DEFECTs: every camp starts on
      the first frame (the loaded picture is not tracked,
      `portrait.pas:122`); a duration-0 frame advances once per host update;
      the midnight wrap of `GetTicks` (a SOURCE DEFECT) is not reproduced;
      the failure message is the .NET error, not `Can't save.  No room on
      this disk.` or `Unexpected error during save: ` with the DOS code.
- [ ] Item selection and UI for capacity, trade, splitting and merging
      (`ItemInventoryService`).
- [ ] Item use: selection, class checks, casting, random reliability and UI
      (`ItemUseService`).
- [ ] Shop UI for item sale and identification (`ItemSaleService`,
      `ItemIdentificationService`); see [shop.md](../shop.md).
- [ ] Input handling for character navigation (`Party.SelectPrevious` /
      `Party.SelectNext`).
- Ready/unready removal handlers and the repeated 'Must be unreadied' message
  are tracked in [character-items.md](./character-items.md).
- The Minor Globe pre-check that keeps `SpellEnlarge` and `SpellReduce`
  Partial is tracked in [combat-spells.md](./combat-spells.md).
- `saveload.SaveChar` gaps are tracked in [save-world.md](./save-world.md).

## Stubbed prerequisites and unverified behavior

Camp was ported before the Step 9 items for complete character generation,
inventory/economy, and effects/spells were complete. The current slice is
therefore valid only within these explicit boundaries:

| Missing prerequisite | Current stand-in | Behavior still unverified |
|---|---|---|
| Effect and item callbacks behind `magic.pas` spells | Every camp-capable spell definition has a handler or an exact source no-op (`CampSpellHandlerDispatcher`) | Remaining item-backed callback kinds, caster state, animation, and stat recalculation after effects |
| Equipment and item semantics from `viewchar.pas`, `charhlp.pas`, and `money.pas` | Synthetic or loaded `Item` records; readiness, Remove Curse, and camp callback paths share the implemented item-effect grant/removal dispatcher; Scribe's pending check examines `ScrollData` and its marking step examines every item variant; save/load preserves supported record bytes | Unimplemented item-effect handlers and full ability recalculation, scroll-item edge cases, encumbrance, appraisal/value, shops, trading, and item use outside the implemented handlers |
| Complete character generation/progression from `chargen.pas` and `classcal.pas` | `Character`, `CharacterProgression`, ability scores, and selected class/spell calculations are constructed directly or mapped from save records | Level-up, training, generation, icon editing, complete derived-stat recalculation, and all former/current class combinations in camp commands |
| Effect aging dispatch from `effhndlr.pas` | No stand-in since 2026-12-18: `CampSession.AdvanceTime` handles poison, disease, regeneration and invisibility renewal, and every timed removal completes outside combat | Message timing (see the effect-handler message item below) |
| Legacy game state from `saveload.pas` | Original-layout `SAVGAMx.DAT` plus `SAV/STF/SFX` load and save (removed 2026-12-20; JSON slot files via `PartySaveService`/`PartySaveReader`); `.COK` owns modern sidecar state | Full opaque zone/map/ECL interpretation |
| Production presentation/device flow | `CampScreenSession` / `MonoGameCamp` drive the source-ordered menus, View, Memorize, Scribe, Cast, Display, Rest, Fix and Icon on the DesktopGL shell; headless tests still use `CampRequest` values | The loaded-picture frame carry-over of the camp animation and the loaded-picture skip of the disk-load sounds (`portrait.pas:122`), and mouse/joystick and DOS input |

This table is not a list of boxes: each row clears when its prerequisite's own
document does.

These stand-ins make headless camp scenarios deterministic, but they do not
justify claiming complete `camp.pas` behavior. Adding a new camp command
that depends on an item above requires either porting the prerequisite or
recording a new stand-in here.

## Remaining camp work

- [x] Camp pending-spell lists on `MenuVertical` (`camp.pas:468`, `505`,
      `536`, `594`, `SpellMenu(5, 0)` and `(6, 0)`), done 2026-12-19.
      `CampScreenSession.PendingMenu` is a `LabeledVerticalMenu` in an 18-row
      window with Next/Prev/Exit and no query; the Yes/No prompt waits until
      the list is left (Exit, E or Escape), and the list stays drawn under
      the prompt. Also covers Cast, Memorize and Scribe selection lists
      (`CastMenu`, `SpellMenu`).
- [ ] Show exploration effect-handler messages while the command runs.
      Every handler message that can print outside combat is now reported
      (2026-12-18): poison, disease, regeneration and effect 60's
      `explodes!`, and the acid-pool bottom line and `CreatureDowned` sound
      after a noncombat death. The stinking-cloud text cannot print outside
      combat (`combat.pas:71-75` empties its list and nothing refills it). **PORT
      DEFECT:** exploration queues them and shows them after the move, Look
      or ECL `CLOCK` returns; the source prints them mid-command, so after an
      ECL `CLOCK` they can follow script text the source printed later.
- [ ] Add a focused MonoGame rest-time drawing test for source columns,
      colors, and highlighted field.
- [x] Implement the remaining `OnRemove` handlers that require combat-map,
      item, map, animation, or broader character-state adapters before
      claiming full effect aging (2026-12-18). Camp-clock expiry now
      completes every timed removal the source creates: the combat-only
      layers (11, 21, 27, 31, 51-53, 106, 107, 111) have nothing to act on
      outside combat, 30 runs its `RecalcStats` and armor-class change, and
      a death during aging (22, 60) runs condition 13 (68, 67, 13, 32, 70)
      through `NoncombatHitPointZeroEffects`. See "Removal outside combat"
      in [effects.md](effects.md).
- [x] Make explicit noncombat removals (temple, dispel, item views) use the
      noncombat outer-layer test (2026-12-18):
      `EffectRemovalResult.NoncombatHandlerIncomplete`, read by the
      out-of-combat character view; camp Dispel Magic also runs
      `NoncombatRemovalLayer` for 23 and 30.
- [x] Noncombat `CreatureDowned` sound (`cbtmap.pas:529-531`) and the
      acid-drain message after a noncombat acid pool (2026-12-18):
      `CreatureMessage` kinds `Sound` and `BottomLine`, shown by
      exploration and the Rest loop; `NoncombatAcidPoolList` keeps the
      pools until combat start (`CampSession.BeginCombat`).

## Spell re-memorizing (CoK)

User override, 2026-12-21: CoK takes DKK's behavior. It applies to CoK and
matches DKK.

- A cast, aborted, interrupted or lost spell stays in its slot, queued to be
  memorized at the next rest. Before, the slot was emptied
  (`charhlp.pas:908-920`). The locked-door Knock does the same
  (`explore.pas:221`).
- Entering and leaving camp keeps the queue, including spells picked in
  Memorize but not rested for. Before, they were cleared (`camp.pas:201-211`).
  Choosing to clear or reject the list in Memorize still drops them.
- Fix's rest does not memorize queued spells, as in DKK
  (`camp.pas:1265-1280` of DKK), and a queued cure spell does not heal.
- Scroll scribing marks are still cleared, in both games.
- Decided 2026-12-27 (user), DKK's rule for CoK: Fix's rest does not scribe either (replaces CoK scribing
  during Fix), and a disabled member memorizes nothing (GT-4; replaces CoK memorizing while disabled).

## Future upgrades

None pending.

## State of the slice

The headless camp flow and the MonoGame camp adapter are executable and
deterministic; the console adapter has been removed. Camp-time effect expiry
covers poison, disease, regeneration and invisibility renewal, and every
camp-clock removal callback completes outside combat, including explicit
noncombat removal reporting (2026-12-18). Every camp-capable spell definition
has a handler (mapping row `camp.NoncombatCastMenu`, not **Verified**). M2's
headless deterministic boundary is complete.
Remaining work is outer composition: production item-catalog injection, opaque
world-state semantics and the deliberately deferred graphics/audio UI.
Original-runtime acceptance is tracked in `User Acceptance.md`.
Party coordination is available through modern `.COK` and original-layout load
paths.
