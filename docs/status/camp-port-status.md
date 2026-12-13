# Camp Port Status

## Scope

This document tracks the headless port of
`origin source/champions-of-krynn/src/camp.pas` and closely required
`gametime.pas` behavior.

UI and original device timing remain adapter concerns. A console presentation
and bounded `.who/.stf/.sfx` persistence now exercise the headless rules.

## Completed behavior

| Pascal routine/concept | C# owner | Status | Tests |
|---|---|---|---|
| `CampSpellPrepTime` | `CampSpellPreparation` | Implemented | Pending memorized/scribed levels, level-0 behavior, 4/6-hour base, missing definitions |
| `ResetMemorize` | `CampSpellActivities.ResetMemorize` | Implemented | Pending-only clearing and prep reset |
| `ResetScribe` | `CampSpellActivities.ResetScribe` | Implemented | Scroll pending flags and normal-item exclusion |
| `ResetPartySpellActivities` | `CampSpellActivities.ResetParty` | Implemented | Multiple party members and camp lifecycle |
| `SpellSlotsRemaining` normal classes | `SpellSlotCalculator` | Implemented | Used/remaining counts and overfill |
| `SpellSlotsRemaining` special list | `SpellSlotCalculator` | Implemented | Deity allowances and spell IDs 101–107 |
| `CanDoSpellActivity` | `SpellActivityPolicy` | Implemented | Anti-magic, animated, and out-of-play states |
| `SortMemorizedSpells` | `SpellbookState.SortMemorized` | Implemented | Preserves pending state and source-style empty-first ordering |
| `CampMemorizeMenu` rule portion | `CampMemorizeCommand` | Implemented | Slots, bonus path, unknown spell, empty slot, sorting |
| `CampScribeMenu` rule portion | `CampScribeCommand` | Implemented | Known/pending checks, slot access, first matching scroll |
| `RestForSpellPrep` | `CampRestProcess.BeginSpellPreparation` / `CampScreenSession` / `MonoGameCamp` | Partial | Longest member preparation fills the rest time, the interactive `CampRest` runs, and the rest time is cleared afterwards; each rest restarts the base wait. The position/time redraw is not drawn, the console adapter still uses the batch `CampRestCommand`, and DOS acceptance is pending |
| `CampRest` loop and spell timers | `CampRestProcess` / `RestTime` / `CampSession` | Partial | Source-ordered five-minute steps: rest-time decrement, redraw every fifth step, clock and effect aging, daily heal, per-member timers at three steps per spell level (scribing before memorizing, one spell per timer), base-hour ticks every twelfth step, and the rest-period interruption roll. Fix now uses the same silent stepped process; DOS acceptance is pending |
| `CampRestMenu` and Stop Resting prompt | `CampScreenSession` / `MonoGameCamp` | Partial | Rest/Days/Hours/Mins/Add/Subtract/Exit with the highlight kept between menus, up/down as Add/Subtract, source borrow and clear rules, and the No-first Stop Resting prompt fed by the pending key. Mouse and joystick input are not ported |
| Console batch rest | `CampRestCommand` / `CampSpellPreparation.Advance` | Partial | Console-only stand-in: completes every pending spell at once after a reported elapsed time and keeps modern elapsed-minute progress, neither of which the source does |
| `OrderMoveUp` / `OrderMoveDown` | `Party` | Implemented | Wraparound and selected-member movement |
| `CampDropMenu` rule portion | `CampCommandService.DropCurrent` / `CampScreenSession` | Implemented | Default-No confirmation, cancel relief, removal, active/out-of-play farewell text, and last-member quit flow |
| `CampDifficultyMenu` rule portion | `CampOptions` / `CampSession` / `KrynnWorldState` | Implemented | Valid 1–5 values load from and persist to source zone-0 word `$4CF4`, including legacy save round trips |
| `CampSpeedMenu` rule portion | `CampOptions` / `CampSession` / `CampScreenSession` | Implemented | Clamp 0–9, source status text, Up slows/Down speeds, current-member stability, Exit clear, and saved-world synchronization |
| Pictures/animation toggles | `CampOptions` | Intentionally deferred / Not applicable | DOS-era hardware/performance switches are not needed on current hardware. Compatibility flags remain in state, but no Pics/Animation-dependent rendering behavior will be implemented |
| Save cadence | `CampSession.RegisterSave` | Implemented | Tenth-save challenge |
| `CampFixMenu` rule portion | `CampFixCommand` / `CampScreenSession` / `CampRestProcess` | Implemented | Memorized and slot cure rolls, source-derived duration, party-order healing, the silent stepped rest, interruption behavior, and successful saved-rest-time restoration are ported. The console adapter retains its injected batch-rest convention |
| `NoncombatCastMenu` | `CampCastCommand` / `CampSpellHandlerDispatcher` / `CampScreenSession` | Implemented | Every source definition with camp targeting 1/2/4 and CombatOk 0/2 has a handler: healing/cures, detection/protection, Strength/Mirror/Prayer/Haste, item/potion spells, Dispel Magic, Fire Shield, and exact reconstructed no-ops. MonoGame selects exact memorized/scroll sources, resolves self/party/all-party targets, and presents combat-only and Hot/Cold decisions |
| Noncombat Cast target messages | `CampSpellHandlerDispatcher` / `CampScreenSession` / `MonoGameCamp` | Implemented | The caster message and each source-derived affected-target message are queued and displayed separately in the lower message window with source colors; healing, protection/detection, cure, dispel, blessing, invisibility, haste, and unaffected outcomes identify the target |
| First-level ability spells | `AbilityEffectSpellService` / `CampSpellHandlerDispatcher` | Implemented | Enlarge's 11-level Strength table and effect 12, Reduce's save/remove path, Friends' 2d4 Charisma effect, messages, replacement, item level, and Minor Globe behavior |
| `CampMainMenu` rule portion | `CampSession` / `CampCommandService` | Implemented | Active lifecycle, request dispatch, exit cleanup |
| Character save files | `CharacterSaveWriter` / `CharacterSaveReader` | Implemented | Round trip, malformed lengths, bounded reads, no overwrite, protected paths |
| Modern save sidecar | `.cok` | Implemented | Versioned JSON for clock, healing carry, save cadence, and spell-preparation progress without changing legacy bytes |
| Party save coordination | `PartySaveWriter` / `PartySaveReader` | Implemented, modern | A-J manifests, ordered CHRDAT character bundles, selected member, round trip, overwrite and malformed-input guards |
| Console camp adapter | `ConsoleCampPresentation` / `ModernGoldBox.App` | Implemented | Command selection, party order, drop, options, save/load, cast, rest |
| MonoGame camp adapter | `CampScreenSession` / `MonoGameCamp` | Partial | Original PIC 59 camp scene; source-ordered Camp/Magic/Alter menus; shared View; source Memorize and Scribe pending/final confirmation flows, split spell frames, level headers, robe bonus slot display, duplicate Cast grouping, remembered Cast targets, exact Display effect visibility/fallback, a dedicated 19-row Display window with Next/Prev/Exit paging, and the source Rest loop with messages shown for the game-speed pause. Fix runs through the same silent stepped rest process, and Icon opens the shared parts/color/size editor with old/new sprite previews. Pics/Animation-dependent rendering is intentionally deferred for modern hardware; exact audio and DOS acceptance remain |
| Camp ECL lifecycle | `ExplorationSession` / `MonoGameExploration` / `KrynnGame` | Partial | `PreCampCheck` runs before camp and can pause/resume through existing ECL prompts; `CampInterrupted` runs after interrupted Rest. Original redraw/recently-saved/cursor details remain |
| Camp acceptance scenario | `CampAcceptanceScenarioTests` | Implemented | Rest timing/messages, spell completion/cast, and distinct A/B save-slot reload |
| Seven-component game clock | `GameClock` / `CampSession` | Implemented | Source scales, carry reporting, Rest/Fix time advancement |
| Camp effect display labels | `KnownEffectNames` / `ConsoleCampPresentation` | Implemented | Source-visible labels and hidden-effect filtering |
| Timed-effect duration aging | `Character.AdvanceEffects` / `CampSession.AdvanceTime` | Partially implemented | Permanent effects preserved; timed effects decremented/removed; poison, disease, regeneration, and invisibility-renewal handlers implemented |
| Natural rest healing | `CampSession.CheckRestingHeal` / `CampSession.AdvanceRestTime` | Partial | The Rest loop heals on the 288th step, resets the count and announces it as the source does. The console adapter's batch `AdvanceRestTime` path still aggregates healing with modern partial ticks |
| Top-level phase state | `GameLoopSession` | Implemented | Camp, Exploration, Combat, PostCombat, Ended transitions with invalid-edge rejection |
| Character-derived cleric slots and saves | `CharacterDerivedStatCalculator` | Implemented, prerequisite slice | Source THAC0/save tables, current/earlier class participation, cleric slots, Wisdom bonuses, and equipped save item |
| Base-item definitions | `BaseItemRecordCodec` / `BaseItemCatalogBuilder` | Partial | 16-byte rows; 128-row observed and 129-row source-sized tables accepted without synthesizing missing definitions; see `character-item-record-layout.md` |
| Ready/unready item rules | `EquipmentCommand` / `ConsoleCharacterItems` | Partial | Core supports item-effect kinds 0/2 for effects with empty removal handlers (5, 19, 24, 92, 102, 109), Strength recalculation for kinds 3/5, and no-op kinds 1/8; effect 24's detect-invisibility targeting is tested. Other special effects are rejected; the console still blocks all special-effect items. |
| Inventory-derived state | `CharacterInventoryCalculator` | Implemented, pure slice | Item count, quantity-aware item weight, equipped weight, hands, and coin encumbrance from an injected base-item catalog |
| Item capacity/trade/splitting/merging | `ItemInventoryService` | Partial | Pascal capacity check, character transfer, same-character reordering, linked-list-equivalent stack insertion, and 255-boundary stack joining are implemented; selection/UI remain deferred |
| Item removal availability | `ItemInventoryService` | Partial | Unequipped and readable-scroll pending-scribe checks are implemented; confirmation/message UI remain deferred |
| Successful item use consumption | `ItemUseService` | Partial | Last scroll-match removal and quantity/charge consumption are implemented; selection, class checks, casting, random reliability, and UI remain deferred |
| Item sale | `ItemSaleService` | Partial | Pascal half-value stack quote, 16-bit overflow, item removal, and overflow-aware steel payout are implemented; shop UI remains deferred |
| Item identification | `ItemIdentificationService` | Partial | 100-steel character/pool payment, coin consolidation, and low-three-bit reveal are implemented; shop UI remains deferred |
| Character navigation | `Party.SelectPrevious` / `Party.SelectNext` | Partial | Pascal previous/next wrap selection is implemented without presentation input handling |

`StrengthRecalculationService` ports only the Strength branch of
`fxengine.pas:765-932`: it scans equipped kinds 3/5/8/13 in item order and
then the first active effects 38, 113, and 12 in source order. The original
clamp can reduce Strength 19 to 18/100, and decoding effect strength zero
wraps exceptional Strength to 255 with the source build's range checks off.
These quirks are preserved rather than normalized; downstream combat
adjustments may reject values outside their supported range. Temple Cure
Disease now invokes it after disease-effect removal; other abilities, effect
handlers, and other callers remain unported or unconnected. Tests are
source-derived, not Pascal runtime comparisons.

`DiseaseEffectHandler` shares the effects 34/43/44 renewal and Strength/HP
subset between camp aging and temple Heal. Temple and camp Cure Disease
suppress these callbacks as the Pascal effect lock does; camp Cure Disease
recalculates Strength only when effect 43 was removed. Recurring disease and
poison damage share the partial noncombat damage path: effect 59 cancels both,
and the basic `InflictDamage` status/in-play transition is represented. Other
damage conditions and their ordering, combat interruption, and other removal
callbacks remain unported. The reported damage is the nominal one point, not
necessarily the change in HP when an inconsistent inactive status is in play.
Slow Poison expiry preserves the source's dead/stoned/gone death guard and
removes the first poison nodes with poison-damage renewal suppressed.
When expiry kills a character, it removes the first of each source HP-zero
effect and applies the berserk side reset. Charm and Confused Berserk removal
restore character side/NPC state during this cleanup and ordinary camp expiry.
Combat HP-zero cleanup can also apply Silence and Fear and end actions for
effects 27/31/51/52/53/106, but camp death has no combatant adapter. Other
cleanup removal callbacks, HP-zero condition dispatch, and downed-creature side
effects remain unported; the expired effect is marked incomplete and the
console warns.
Camp aging processes the original nodes in list
order, runs each callback before unlinking, and preserves the source's
second-node head revisit. `AdvanceRestTime` uses five-minute ticks and resets
per-member effect flags for each rest, including the source quirk where a sole
renewed effect can stop aging until the next rest. The generic `AdvanceTime`
path retains ten-minute steps and rechecks every member. A final partial
five-minute tick is a modern accommodation for arbitrary elapsed times supplied
by the rest adapter. When a callback removes the saved next node, the port
safely skips it instead of dereferencing the source's potentially freed
pointer. Combat uses a separate simplified aging path. These are source-derived
rules, not a Pascal runtime comparison.

The console still applies returned elapsed rest time through its batch rest
adapter after spell preparation or Fix has completed; the MonoGame camp flow
advances the same five-minute loop used by the source. The console's batch
interactions between effect expiry, spell preparation, and Fix healing remain
unverified.

Natural rest healing occurs after effect aging at each 288th five-minute tick,
including the source's noncombat revival and byte-addition wrap at 255 HP.
`CampRestProcess` uses `CampSession.CheckRestingHeal`, which resets the count
to zero and reports the day boundary even when nobody gains a hit point, so
MonoGame shows "The Whole Party Is Healed" for the game-speed pause. The batch
`AdvanceRestTime` result still reports positive HP gains only and accumulates
partial ticks as an adapter convention; the generic `AdvanceTime` retains its
earlier end-of-call healing and shares that carry, unlike the source's
rest-only healing counter.
Entering camp resets the counter (`camp.pas:1141`), including carry restored
before entry. Modern save data can still restore carry within a camp session.

`CharacterDerivedStatCalculator` also owns the implemented THAC0, highest-level,
attack, class-mask, active-former-class, save, cleric-slot, and thief-skill
portion of `classcal.pas:RecalcClassStats`, plus cleric/knight/ranger/mage
spell-slot progression, known-spell acquisition, and uncursed item class-mask
unreadying through an injected base-item catalog. `RecalcClassStats` is
Implemented; production item catalog loading remains an external-data
prerequisite. `RecalcSpellSlots` remains Partial pending broader production
known-spell and item semantics.

## Requests emitted to outer layers

The Core command dispatcher does not perform:

- screen drawing or menus;
- process exit;
- copy-protection question text;
- rendering-device timing;
- portrait/audio reload;
- spell effects outside the implemented camp cure slice.

It emits `CampRequest` values for View, Cast, Memorize, Scribe, Rest, Fix,
Alter, Save, and Exit. The caller must also honor the explicit
`RequiresCopyProtectionChallenge` and `RequiresQuitConfirmation` flags.

## Stubbed prerequisites and unverified behavior

Camp was ported before the Step 9 items for complete character generation,
inventory/economy, and effects/spells were complete. The current slice is
therefore valid only within these explicit boundaries:

| Missing prerequisite | Current stand-in | Behavior still unverified |
|---|---|---|
| Complete spell dispatch from `magic.pas` | `CampCastCommand` implements the listed cures, Slow/Neutralize Poison, Remove Curse, Enlarge, Reduce, and Friends | Other noncombat spell handlers, remaining item-backed callback kinds, caster state, animation, target selection, and stat recalculation after effects |
| Equipment and item semantics from `viewchar.pas`, `charhlp.pas`, and `money.pas` | Synthetic or loaded `Item` records; readiness, Remove Curse, and camp callback paths share the implemented item-effect grant/removal dispatcher; Scribe examines `ScrollData`; save/load preserves supported record bytes | Unimplemented item-effect handlers and full ability recalculation, scroll-item edge cases, encumbrance, appraisal/value, shops, trading, and item use outside the implemented handlers |
| Complete character generation/progression from `chargen.pas` and `classcal.pas` | `Character`, `CharacterProgression`, ability scores, and selected class/spell calculations are constructed directly or mapped from save records | Level-up, training, generation, icon editing, complete derived-stat recalculation, and all former/current class combinations in camp commands |
| Full effect aging dispatch from `effhndlr.pas` | `CampSession.AdvanceTime` handles poison, disease, regeneration, invisibility renewal, and generic expiry cleanup | Combat action effects now report their missing action-state adapter explicitly; maps, animation, transformations, and broader character state remain |
| Legacy game state from `saveload.pas` | Original-layout `SAVGAMx.DAT` plus `SAV/STF/SFX` load read-only; `.COK` owns modern sidecar state | Full opaque zone/map/ECL interpretation, original save writing, and operator reference acceptance |
| Rule-book copy-protection content | `ICampCopyProtectionChallenge` fail-closed invocation | Exact questions, answers, cadence observations, and the documented source defect in the 25-question selection |
| Production presentation/device flow | Console input/output and `CampRequest` values | Screen timing, sound, portrait/audio reload, graphics, DOS input, and original menu transitions |

These stand-ins make headless camp scenarios deterministic, but they do not
justify claiming complete `camp.pas` or M2 behavior. Adding a new camp command
that depends on an item above requires either porting the prerequisite or
recording a new stand-in here.

## Known original defects and compatibility decisions

| Pascal observation | Current decision | Status |
|---|---|---|
| `ValidateRestTime` normalizes the rest time with the game clock's routine, so a 24-hour rest-time component carry steps the top-border ornament counters without game time passing. | Reproduced: `RestTime.Validate` reports the carry and `CampSession` steps the zone words. | Preserved |
| `CheckScribeDone` keeps reading a scroll after `RemoveSpellFromScroll` has freed it. | The port stops scanning that scroll and continues with the next item. | Intentional safety correction |
| `CampSpellPrepTime` keeps its level totals in bytes, so more than 255 pending levels wrap. | Reproduced; the rest is then shorter than the timers need and the remaining spells stay pending. | Preserved |
| A rest step always advances five minutes of game time, even when fewer than five minutes of rest time remain. | Reproduced. | Preserved |
| The rest menu's left/right field cycling cannot be reached, because the horizontal menu keeps those keys to move its own highlight. | Reproduced: left and right move the menu highlight. | Preserved |
| Rule-book question uses `Random(25) + 1`, leaving journal questions unreachable. | Preserve only when copy-protection compatibility is implemented; keep it behind an optional policy. | Deferred |
| Special spell allowance can remain unset without cleric levels. | Do not reproduce uninitialized state. Return explicit failure. | Intentional safety correction |
| Scribing checks readable items for pending detection but later searches all item records when marking the selected spell. | Current command searches only `ScrollData`, avoiding accidental normal-item matches. Record as an intentional correction unless compatibility testing requires the defect. | Intentional correction |
| Scribing indexes spell class/level into slots without a range guard. | Reject invalid/out-of-range spell definitions instead of reading out of bounds. | Intentional safety correction |
| Effect aging can revisit the head after the second node expires, and a removal callback can free the saved next node. | Preserve the head revisit; skip a removed next node rather than dereferencing freed memory. | Partial compatibility / intentional safety correction |
| Rest can clear a member's effect flag when the last timed effect renews itself during removal. | Preserve this in `AdvanceRestTime`; a new rest resets the flags. | Preserved |
| Rest healing adds one to the byte-sized current HP before capping, so 255 HP wraps to zero. | Preserve the byte wrap on the source-compatible rest path. | Preserved |
| Fix's `healingMinutes` starts uninitialized, and unconscious members repeat prior light/serious/critical minute values. | Do not reproduce the nondeterministic accumulator. Compute independent zeroed values and ignore unconscious members' cure timing. | Intentional safety correction |
| Fix reduces rest by `healingMinutes div missingHitPoints`, which can divide by zero only in a path already guarded by missing HP > 0. | Guarded. Re-evaluate if normalized compatibility tests expose a difference. | Safe equivalent |
| Cure Critical Wounds has an empty spell handler in this release. | Consume the memorized spell and report success without changing the target. | Preserved |
| Sort puts empty slots first by treating masked ID 0 as sortable. | Reproduced. | Preserved |
| Level-0 memorized pending spells count as level 1, while level-0 scribed pending spells do not receive that adjustment. | Reproduced. | Preserved |
| Every tenth camp save requests copy-protection validation. | Cadence reproduced; without an optional verifier, the save now fails closed and is canceled. | Safely implemented |

## Remaining camp work

- [ ] Accept the rewritten Rest against the DOS runtime. The earlier
      per-tick attempt shared one five-minute step between all party members,
      so only the first caster progressed; `CampRestProcess` now steps every
      member as `gametime.pas:431-482` does.
- [ ] Capture DOS acceptance for Rest with a single spell, multiple spells,
      multiple spellcasters, Stop Resting, a full-day heal, an interruption,
      and moon-phase progression. Compare message timing and exact HP/state.
- [ ] Replace the console adapter's batch Rest stand-in with the stepped
      `CampRestProcess`; the current batch adapter still completes pending
      spells from elapsed minutes rather than source five-minute timers.
- [x] Persist current zone junction phases through the main menu, exploration
      and town/ECL frames, combat frames, and character sheets. New games
      display the source initialization value 2 before and after entering the
      Hall; loaded saves retain their saved phase and counter words.
- [x] Keep one copy of the world zones. Exploration used to give the scripts
      a private copy of zones 0-2 and write it back over `KrynnWorldState`
      after every script or move, which undid whatever Camp had changed since
      the session started: the ornament phases and counters, game speed and
      difficulty. Entering the Hall was only the first script to run after a
      rest. `GbvmMemory` is now a view over the `KrynnWorldState` storage, as
      the source's single `zone0`/`zone1`/`zone2` are (`types.pas:441-512`).
      `M7WorldSaveAcceptanceTests.EnteringTheHallAfterRestingKeepsTheMoonPhases`
      reproduces the original failure.
- [ ] Step the ornaments and age the party when time passes outside Camp.
      Exploration moves, searching, ECL delays and combat rounds advance the
      clock but discard the carry, so the moons only move while resting. The
      source runs `AdvanceTime` for all of them (`explore.pas:278-306`,
      `eclvm.pas:1598`, `combat.pas:373`).
- [ ] Add a focused MonoGame rest-time drawing test for source columns,
      colors, and highlighted field.
- [x] User confirmed that a whole day of Rest healed the wounded Slot A
      character (`TEST`, 10/11 HP). This matches the source's 288
      five-minute steps before one hit point is restored.
- [x] Run Fix's silent rest (`camp.pas:1120`) through `CampRestProcess` and
      restore the saved rest time after uninterrupted completion.
- [x] Draw the position, direction, time, and `camping` line in the Camp
      frame. The same live state now refreshes after a stepped rest.
- [x] Draw the Camp top-border ornaments from the zone words. One day only
      advances their counters; the phases first change after 9, 2, and 7
      day carries respectively. Other screen adapters still need wiring.
- [x] Load the saved game speed (`saveload.pas:675`) into `CampOptions` and
      write camp speed changes back to the restored world state.
- [ ] Add reproducible DOS acceptance captures for Cast target cancellation,
      duplicate cast counts, robe bonus spell accounting, Scribe failure
      messages, and Display paging/visible-effect selection.

- [x] Add an exact rule-book question provider to the injectable copy-protection
      policy. The 50-entry source table and journal-only `Random(1)` defect are implemented, all 25 reachable journal questions have source-derived tests, and `RuleBookCheck` is injected into both production camp shells; exact runtime acceptance remains pending.
- [ ] Implement the remaining `OnRemove` handlers that require combat-map,
      item, map, animation, or broader character-state adapters before
      claiming full effect aging. Portable and combat action-state callbacks
      are now routed through the shared registries and the exact remaining ID
      set is recorded in [effect-on-remove-status.md](./effect-on-remove-status.md).
- [x] Port every camp-capable `magic.pas` spell definition into the headless
      dispatcher. Combat-map-only semantics stay in combat; item casting is
      injected when inventory recalculation requires a production catalog.
- [x] Review the documented Fix-loop defects: preserve deterministic timing
      guards, but intentionally reject stale/uninitialized state.
- [x] Map active-effects display labels and spell names.
- [x] Implement the bounded original `SAVGAMx.DAT` load slice. The fixed
      payload, named `SAV/STF/SFX` party records, and source clock words load
      read-only; remaining opaque world semantics stay intentionally preserved.
- [x] Add a deterministic acceptance scenario for observable camp messages,
      timing, casting, and multi-slot persistence.

## Verification

- Headless Core camp tests: 159 passing.
- Item/character/save-format tests: 38 passing.
- Engine/binary primitive tests: 8 passing.
- Full solution build: 0 warnings, 0 errors.

The headless camp flow and console adapter are executable and deterministic.
Camp-time effect expiry now covers the portable poison, disease, regeneration,
and invisibility-renewal behaviors. Every source spell definition that can be
cast in camp now has a native handler, including exact no-op routines and
injected ordinary-item consumption. M2's headless deterministic boundary is
complete. Remaining work is outer composition: combat/map-dependent removal
callbacks, production item-catalog injection, opaque world-state semantics,
original-runtime acceptance, and the deliberately deferred graphics/audio UI.
Party coordination is available through modern `.COK` and original-layout load
paths.

