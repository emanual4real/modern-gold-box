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
| `RestForSpellPrep` rule portion | `CampRestCommand` | Implemented | Longest party duration and interruption |
| Spell preparation completion | `CampRestCommand` / `CampSpellPreparation` | Implemented | Resumable elapsed minutes, scribe-then-memorize completion |
| `OrderMoveUp` / `OrderMoveDown` | `Party` | Implemented | Wraparound and selected-member movement |
| `CampDropMenu` rule portion | `CampCommandService.DropCurrent` | Implemented | Last-member quit request |
| `CampDifficultyMenu` rule portion | `CampOptions` | Implemented | Valid difficulty values |
| `CampSpeedMenu` rule portion | `CampOptions` | Implemented | Clamp 0–9 |
| Pictures/animation toggles | `CampOptions` | Implemented | Independent toggles |
| Save cadence | `CampSession.RegisterSave` | Implemented | Tenth-save challenge |
| `CampFixMenu` rule portion | `CampFixCommand` | Implemented | Cure rolls, slot healing, rest, interruption, party order |
| `NoncombatCastMenu` portable subset | `CampCastCommand` | Implemented | Cure Light/Serious, Cure Blindness/Disease, Slow/Neutralize Poison, Remove Curse effect subset, slot consumption |
| `CampMainMenu` rule portion | `CampSession` / `CampCommandService` | Implemented | Active lifecycle, request dispatch, exit cleanup |
| Character save files | `CharacterSaveWriter` / `CharacterSaveReader` | Implemented | Round trip, malformed lengths, bounded reads, no overwrite, protected paths |
| Modern save sidecar | `.cok` | Implemented | Versioned JSON for clock, healing carry, save cadence, and spell-preparation progress without changing legacy bytes |
| Console camp adapter | `ConsoleCampPresentation` / `ModernGoldBox.App` | Implemented | Command selection, party order, drop, options, save/load, cast, rest |
| Seven-component game clock | `GameClock` / `CampSession` | Implemented | Source scales, carry reporting, Rest/Fix time advancement |
| Camp effect display labels | `KnownEffectNames` / `ConsoleCampPresentation` | Implemented | Source-visible labels and hidden-effect filtering |
| Timed-effect duration aging | `Character.AdvanceEffects` / `CampSession.AdvanceTime` | Partially implemented | Permanent effects preserved; timed effects decremented/removed; poison, disease, regeneration, and invisibility-renewal handlers implemented |
| Natural rest healing | `CampSession.AdvanceTime` | Implemented | One HP per 24 hours for eligible conscious members, with carry across interrupted rests |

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

## Known original defects and compatibility decisions

| Pascal observation | Current decision | Status |
|---|---|---|
| Rule-book question uses `Random(25) + 1`, leaving journal questions unreachable. | Preserve only when copy-protection compatibility is implemented; keep it behind an optional policy. | Deferred |
| Special spell allowance can remain unset without cleric levels. | Do not reproduce uninitialized state. Return explicit failure. | Intentional safety correction |
| Scribing checks readable items for pending detection but later searches all item records when marking the selected spell. | Current command searches only `ScrollData`, avoiding accidental normal-item matches. Record as an intentional correction unless compatibility testing requires the defect. | Intentional correction |
| Scribing indexes spell class/level into slots without a range guard. | Reject invalid/out-of-range spell definitions instead of reading out of bounds. | Intentional safety correction |
| Fix's `healingMinutes` is not reset per loop/member, and unconscious members repeat prior light/serious/critical minute values. | The current implementation recomputes per conscious character with independent local values. This differs from the source's documented defect and requires acceptance review. | Not reproduced |
| Fix reduces rest by `healingMinutes div missingHitPoints`, which can divide by zero only in a path already guarded by missing HP > 0. | Guarded. Re-evaluate if normalized compatibility tests expose a difference. | Safe equivalent |
| Cure Critical Wounds has an empty spell handler in this release. | Consume the memorized spell and report success without changing the target. | Preserved |
| Sort puts empty slots first by treating masked ID 0 as sortable. | Reproduced. | Preserved |
| Level-0 memorized pending spells count as level 1, while level-0 scribed pending spells do not receive that adjustment. | Reproduced. | Preserved |
| Every tenth camp save requests copy-protection validation. | Cadence reproduced; without an optional verifier, the save now fails closed and is canceled. | Safely implemented |

## Remaining camp work

- [ ] Add an optional copy-protection challenge policy and its exact question
      generation.
- [ ] Implement `OnRemove` handlers that require combat-map, item, animation, or
      broader character-state adapters before claiming full effect aging.
- [ ] Port noncombat Cast handlers requiring item, combat-map, animation, or
      broader spell-caster state, including Remove Curse's cursed-item branch.
- [ ] Decide and test whether the documented Fix-loop defects must be
      preserved for compatibility.
- [ ] Map active-effects display labels and spell names.
- [ ] Implement party-level `SAVGAMx.DAT` coordination.
- [ ] Add user acceptance scenarios for observable camp messages and timing.

## Verification

- Headless Core camp tests: 146 passing.
- Item/character/save-format tests: 31 passing.
- Engine/binary primitive tests: 8 passing.
- Full solution build: 0 warnings, 0 errors.

The headless camp flow and console adapter are executable and deterministic.
Camp-time effect expiry now covers the portable poison, disease, regeneration,
and invisibility-renewal behaviors. M2 remains incomplete because
combat/map/item-dependent removal handlers, complete spell-effect dispatch,
copy-protection compatibility, and party-level save coordination remain
pending.

