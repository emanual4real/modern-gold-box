# Camp: pending work

Related: [completed](../completed/camp.md), [notes and defects](../reference/camp-notes.md).

Each `- [ ]` box is one open item. `- [x]` marks a finished item kept until it
moves to the completed doc. Plain bullets need no work: items tracked in
another document, and context. The tables describe what exists; their open
parts are the boxes under them.

## Partially implemented

| Pascal routine/concept | C# owner | Status | Tests |
|---|---|---|---|
| `RestForSpellPrep` | `CampRestProcess.BeginSpellPreparation` / `CampScreenSession` / `MonoGameCamp` | Partial | Longest member preparation fills the rest time, the interactive `CampRest` runs, and the rest time is cleared afterwards; each rest restarts the base wait. The position/time line is printed after every rest, interrupted or not (`camp.pas:430`), and keeps the pre-rest time while resting, as `CampRest` never prints it. DOS acceptance is pending |
| `CampRest` loop and spell timers | `CampRestProcess` / `RestTime` / `CampSession` | Partial | Source-ordered five-minute steps: rest-time decrement, redraw every fifth step, clock and effect aging, daily heal, per-member timers at three steps per spell level (scribing before memorizing, one spell per timer), base-hour ticks every twelfth step, and the rest-period interruption roll. Fix now uses the same silent stepped process; DOS acceptance is pending |
| `CampScribeMenu` rule portion | `CampScribeCommand` | Partial | **PORT DEFECT:** marking searches only scroll data, not all items (`camp.pas:575-586`). Known/pending checks, slot access and first matching scroll are implemented |
| `CampFixMenu` / `ComputeFixTime` rule portion | `CampFixCommand` / `CampScreenSession` / `CampRestProcess` | Partial | **PORT DEFECT:** the previous member's cure minutes are not repeated for a member who cannot cast (`camp.pas:1046-1077`). Cure rolls, party-order healing and the Fix rest loop are implemented |
| `CampRestMenu` and Stop Resting prompt | `CampScreenSession` / `MonoGameCamp` | Partial | Rest/Days/Hours/Mins/Add/Subtract/Exit with the highlight kept between menus, up/down as Add/Subtract, source borrow and clear rules, and the No-first Stop Resting prompt fed by the pending key. Mouse and joystick input are not ported |
| Batch rest | `CampRestCommand` / `CampSpellPreparation.Advance` | Partial | NOOP for now (marked in code): headless stand-in, no longer used by any shell since the console adapter was removed: completes every pending spell at once after a reported elapsed time and keeps modern elapsed-minute progress, neither of which the source does |
| MonoGame camp adapter | `CampScreenSession` / `MonoGameCamp` | Partial | Original PIC 59 camp scene; source-ordered Camp/Magic/Alter menus; shared View; source Memorize and Scribe pending/final confirmation flows, split spell frames, level headers, robe bonus slot display, duplicate Cast grouping, remembered Cast targets, exact Display effect visibility/fallback, a dedicated 19-row Display window with Next/Prev/Exit paging, and the source Rest loop with messages shown for the game-speed pause. Fix runs through the same silent stepped rest process, and Icon opens the shared parts/color/size editor with old/new sprite previews. Exact audio and DOS acceptance remain; Pics/Animation will not be implemented (see [completed](../completed/camp.md)) |
| Camp ECL lifecycle | `ExplorationSession` / `MonoGameExploration` / `KrynnGame` | Partial | `PreCampCheck` runs before camp and can pause/resume through existing ECL prompts; `CampInterrupted` runs after interrupted Rest. Original redraw/recently-saved/cursor details remain |
| Timed-effect duration aging | `Character.TimeOutEffects` / `CampSession.AdvanceTime` | Partial | Permanent effects preserved; timed effects decremented/removed; poison, disease, regeneration, and invisibility-renewal handlers implemented. Every timed removal the source creates (11, 12, 14, 15, 22, 23, 27, 34, 38, 40, 43, 44, 58, 60, 62, 77, 80, 111, 113) completes on the camp clock when the host supplies the item catalog and `EffectRandom`; deaths during aging run condition 13. Remaining: DOS acceptance |
| Natural rest healing | `CampSession.CheckRestingHeal` / `CampSession.AdvanceRestTime` | Partial | The Rest loop heals on the 288th step, resets the count and announces it as the source does. The batch `AdvanceRestTime` path (headless tests only) still aggregates healing with modern partial ticks |
| Base-item definitions | `BaseItemRecordCodec` / `BaseItemCatalogBuilder` | Partial | 16-byte rows; 128-row observed and 129-row source-sized tables accepted without synthesizing missing definitions; see `character-item-record-layout.md` |
| Ready/unready item rules | `EquipmentCommand` / `CharacterViewSession` | Partial | Core follows viewchar.pas:596-609 for every special kind: kinds 0/2 grant and remove the item's effect, 3/5 recalculate Strength, 9 removes effect 23 on unready, and the rest do nothing; no item is refused. Effect 24's detect-invisibility targeting is tested. Removal handlers not ported for effects no shipped item grants leave HandlerIncomplete set; see [character-items](character-items.md). |
| Item capacity/trade/splitting/merging | `ItemInventoryService` | Partial | Pascal capacity check, character transfer, same-character reordering, linked-list-equivalent stack insertion, and 255-boundary stack joining are implemented; selection/UI remain deferred |
| Item removal availability | `ItemInventoryService` / `CharacterViewSession` | Partial | Unequipped and readable-scroll pending-scribe checks and their source message and layout are implemented (`viewchar.CheckItemAvail`); a repeated 'Must be unreadied' is not shown again; DOS acceptance remains |
| Successful item use consumption | `ItemUseService` | Partial | Last scroll-match removal and quantity/charge consumption are implemented; selection, class checks, casting, random reliability, and UI remain deferred |
| Item sale | `ItemSaleService` | Partial | Pascal half-value stack quote, 16-bit overflow, item removal, and overflow-aware steel payout are implemented; shop UI remains deferred |
| Item identification | `ItemIdentificationService` | Partial | 100-steel character/pool payment, coin consolidation, and low-three-bit reveal are implemented; shop UI remains deferred |
| Character navigation | `Party.SelectPrevious` / `Party.SelectNext` | Partial | Pascal previous/next wrap selection is implemented without presentation input handling |
| `CampMemorizeMenu` rule portion | `CampMemorizeCommand` | Partial | Slots, bonus path, unknown spell, empty slot and sorting are implemented. Persistent bonus-world validation and DOS acceptance remain |
| `RuleBookCheck` | `RuleBookCheck` / `RuleBookPromptSession` / `RuleBookTable` / `CampScreenSession` / `MonoGameCamp` | Partial | Source heading/word tables decoded at run time, one `Random(25) + 1` question for all three tries, `ReadString` upper-casing and key range, window frame with the question on rows 2-8 and the `Enter ` prompt on row 24. **PORT DEFECT:** Escape cancels instead of submitting (`textrend.pas:438`), deliberately. A failed check ends the game without saving (`camp.pas:1163-1164`, `CampScreenSession.QuitRequested`). Not checked in the running game |
| `CampMainMenu` rule portion | `CampSession` / `CampCommandService` | Partial | Lifecycle, request dispatch and exit cleanup are implemented. Timing, graphics effects, the save-then-quit prompt and DOS acceptance remain |
| First-level ability spells | `AbilityEffectSpellService` / `CampSpellHandlerDispatcher` | Partial | Enlarge, Reduce and Friends work in camp; `SpellEnlarge` and `SpellReduce` stay Partial for a combat PORT DEFECT (Minor Globe pre-check), see [combat-spells.md](./combat-spells.md) |
| Character save files | `CharacterSaveWriter` / `CharacterSaveReader` | Partial | Round trip and overwrite guards are implemented. `saveload.SaveChar` gaps are listed in [save-world.md](./save-world.md) |

Open parts of the table (DOS acceptance of Rest, Fix, aging and the rule book
is under "Remaining camp work"):

- [ ] PORT DEFECT: Scribe marking searches only scroll data, not all items
      (`camp.pas:575-586`; `CampScribeCommand`).
- [ ] PORT DEFECT: Fix does not repeat the previous member's cure minutes for
      a member who cannot cast (`camp.pas:1046-1077`; `CampFixCommand`).
- [ ] Mouse and joystick input for the rest menu and the Stop Resting prompt.
- [ ] Remove the batch rest stand-in (`CampRestCommand`,
      `CampSpellPreparation.Advance`, the batch `AdvanceRestTime` healing
      path), or make it follow the source. No shell uses it; it completes
      every pending spell at once and keeps modern elapsed-minute progress
      and partial healing ticks, none of which the source does.
- [ ] Exact camp audio in the MonoGame adapter.
- [ ] Camp ECL lifecycle: original redraw, recently-saved and cursor details.
- [ ] `CampMemorizeMenu`: persistent bonus-world validation.
- [ ] `CampMainMenu`: timing, graphics effects and the save-then-quit prompt.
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
| Equipment and item semantics from `viewchar.pas`, `charhlp.pas`, and `money.pas` | Synthetic or loaded `Item` records; readiness, Remove Curse, and camp callback paths share the implemented item-effect grant/removal dispatcher; Scribe examines `ScrollData`; save/load preserves supported record bytes | Unimplemented item-effect handlers and full ability recalculation, scroll-item edge cases, encumbrance, appraisal/value, shops, trading, and item use outside the implemented handlers |
| Complete character generation/progression from `chargen.pas` and `classcal.pas` | `Character`, `CharacterProgression`, ability scores, and selected class/spell calculations are constructed directly or mapped from save records | Level-up, training, generation, icon editing, complete derived-stat recalculation, and all former/current class combinations in camp commands |
| Effect aging dispatch from `effhndlr.pas` | No stand-in since 2026-12-18: `CampSession.AdvanceTime` handles poison, disease, regeneration and invisibility renewal, and every timed removal completes outside combat | DOS acceptance of aging results; message timing (see the effect-handler message item below) |
| Legacy game state from `saveload.pas` | Original-layout `SAVGAMx.DAT` plus `SAV/STF/SFX` load and save (`LegacyGameSaveReader`/`LegacyGameSaveWriter`); `.COK` owns modern sidecar state | Full opaque zone/map/ECL interpretation and operator reference acceptance |
| Production presentation/device flow | `CampScreenSession` / `MonoGameCamp` drive the source-ordered menus, View, Memorize, Scribe, Cast, Display, Rest, Fix and Icon on the DesktopGL shell; headless tests still use `CampRequest` values | Screen timing, sound, portrait/audio reload, mouse/joystick and DOS input, and DOS acceptance of menu transitions |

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
- [ ] Rule-book check (`camp.pas:98-170`): confirm the fixed screen in the
      running game (the 2026-12-16 report was fixed from static reading
      only). A failed check now ends the game without saving, as
      `camp.pas:1163-1164` does (2026-12-19). Escape cancelling instead of
      submitting (`textrend.pas:438`) is deliberate and stays.

- [ ] Accept the rewritten Rest against the DOS runtime. The earlier
      per-tick attempt shared one five-minute step between all party members,
      so only the first caster progressed; `CampRestProcess` now steps every
      member as `gametime.pas:431-482` does. **Requires user acceptance**
      (2026-12-18): the DOS game cannot be driven from the development
      container (no keyboard injection or screen capture), so the steps and
      expected rest-time readings are in the Rest section of the root
      `User Acceptance.md`. `CampRestProcessTests.TwoCastersWithTwoSpellsEachFinishInStepTogether`
      asserts the same scenario against the port.
- [ ] Capture DOS acceptance for Rest with a single spell, multiple spells,
      multiple spellcasters, Stop Resting, a full-day heal, an interruption,
      and moon-phase progression. Compare message timing and exact HP/state,
      and the timed-effect aging results.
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
- [ ] Add reproducible DOS acceptance captures for Cast target cancellation,
      duplicate cast counts, robe bonus spell accounting, Scribe failure
      messages, and Display paging/visible-effect selection.
- [x] Implement the remaining `OnRemove` handlers that require combat-map,
      item, map, animation, or broader character-state adapters before
      claiming full effect aging (2026-12-18). Camp-clock expiry now
      completes every timed removal the source creates: the combat-only
      layers (11, 21, 27, 31, 51-53, 106, 107, 111) have nothing to act on
      outside combat, 30 runs its `RecalcStats` and armor-class change, and
      a death during aging (22, 60) runs condition 13 (68, 67, 13, 32, 70)
      through `NoncombatHitPointZeroEffects`. See "Removal outside combat"
      in [effects.md](../effects.md).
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
- [ ] Check the noncombat `CreatureDowned` sound and the acid-drain message
      in the running game.

## State of the slice

The headless camp flow and the MonoGame camp adapter are executable and
deterministic; the console adapter has been removed. Camp-time effect expiry
covers poison, disease, regeneration and invisibility renewal, and every
camp-clock removal callback completes outside combat, including explicit
noncombat removal reporting (2026-12-18). Every camp-capable spell definition
has a handler (mapping row `camp.NoncombatCastMenu`, not **Verified**). M2's
headless deterministic boundary is complete.
Remaining work is outer composition: production item-catalog injection, opaque
world-state semantics, original-runtime acceptance, and the deliberately
deferred graphics/audio UI.
Party coordination is available through modern `.COK` and original-layout load
paths.
