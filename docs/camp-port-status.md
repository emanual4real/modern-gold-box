# Camp Port Status

## Scope

This document tracks the headless port of
`origin source/champions-of-krynn/src/camp.pas` and closely required
`gametime.pas` behavior.

UI, rendering, direct save-file writes, copy-protection text, and original
device timing remain outside Core. Core emits requests/results for those
adapters.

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
| `RestForSpellPrep` rule portion | `CampRestCommand` | Implemented | Longest party duration and interruption |
| `OrderMoveUp` / `OrderMoveDown` | `Party` | Implemented | Wraparound and selected-member movement |
| `CampDropMenu` rule portion | `CampCommandService.DropCurrent` | Implemented | Last-member quit request |
| `CampDifficultyMenu` rule portion | `CampOptions` | Implemented | Valid difficulty values |
| `CampSpeedMenu` rule portion | `CampOptions` | Implemented | Clamp 0–9 |
| Pictures/animation toggles | `CampOptions` | Implemented | Independent toggles |
| Save cadence | `CampSession.RegisterSave` | Implemented | Tenth-save challenge |
| `CampFixMenu` rule portion | `CampFixCommand` | Implemented | Cure rolls, slot healing, rest, interruption, party order |
| `CampMainMenu` rule portion | `CampSession` / `CampCommandService` | Implemented | Active lifecycle, request dispatch, exit cleanup |

## Requests emitted to outer layers

The Core command dispatcher does not perform:

- screen drawing or menus;
- file writes;
- process exit;
- copy-protection prompting;
- timer/input polling;
- portrait/audio reload;
- actual save serialization.

It emits `CampRequest` values for View, Cast, Memorize, Scribe, Rest, Fix,
Alter, Save, and Exit. The caller must also honor the explicit
`RequiresCopyProtectionChallenge` and `RequiresQuitConfirmation` flags.

## Known original defects and compatibility decisions

| Pascal observation | Current decision | Status |
|---|---|---|
| Rule-book question uses `Random(25) + 1`, leaving journal questions unreachable. | Preserve only when copy-protection compatibility is implemented; keep it behind an optional policy. | Deferred |
| Special spell allowance can remain unset without cleric levels. | Do not reproduce uninitialized state. Return explicit failure. | Intentional safety correction |
| Scribing checks readable items for pending detection but later searches all item records when marking the selected spell. | Current command searches only `ScrollData`, avoiding accidental normal-item matches. Record as an intentional correction unless compatibility testing requires the defect. | Intentional correction |
| Scribing indexes spell class/level into slots without a range guard. | Reject invalid/out-of-range spell definitions instead of reading out of bounds. | Intentional safety correction |
| Fix's `healingMinutes` is not reset per loop/member, and unconscious members repeat prior light/serious/critical minute values. | The current implementation recomputes per conscious character with independent local values. This differs from the source's documented defect and requires acceptance review. | Not reproduced |
| Fix reduces rest by `healingMinutes div missingHitPoints`, which can divide by zero only in a path already guarded by missing HP > 0. | Guarded. Re-evaluate if normalized compatibility tests expose a difference. | Safe equivalent |
| Sort puts empty slots first by treating masked ID 0 as sortable. | Reproduced. | Preserved |
| Level-0 memorized pending spells count as level 1, while level-0 scribed pending spells do not receive that adjustment. | Reproduced. | Preserved |
| Every tenth camp save requests copy-protection validation. | Cadence reproduced; challenge content/prompt deferred. | Partially implemented |

## Remaining camp work

- [ ] Add an optional copy-protection challenge policy and its exact question
      generation.
- [ ] Add a game-clock/effect-aging implementation for the full `CampRest`
      five-minute loop.
- [ ] Port spell/effect completion during rest, including scroll scribing and
      known-spell updates.
- [ ] Port noncombat Cast target/effect dispatch.
- [ ] Decide and test whether the documented Fix-loop defects must be
      preserved for compatibility.
- [ ] Map active-effects display labels and spell names.
- [ ] Implement the save adapter and `SAVGAMx.DAT` coordination.
- [ ] Add a console or presentation adapter over `CampRequest`.
- [ ] Add user acceptance scenarios for observable camp messages and timing.

## Verification

- Headless Core camp tests: 62 passing.
- Item/character/save-format tests: 20 passing.
- Binary primitive tests: 3 passing.
- Full solution build: 0 warnings, 0 errors.

The headless rules are executable and deterministic. M2 is not yet complete
because Cast, full rest-time/effect processing, save coordination, and the
presentation adapter remain pending.

