# Camp: scope, behavior notes and source defects

Related: [pending](../pending/camp.md), [completed](../completed/camp.md).

## Scope

This document tracks the headless port of
`origin source/champions-of-krynn/src/camp.pas` and closely required
`gametime.pas` behavior.

UI and original device timing remain adapter concerns. A console presentation
and bounded `.who/.stf/.sfx` persistence now exercise the headless rules.

## Behavior notes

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
- spell effect callbacks that have no portable handler.

It emits `CampRequest` values for View, Cast, Memorize, Scribe, Rest, Fix,
Alter, Save, and Exit. The caller must also honor the explicit
`RequiresCopyProtectionChallenge` and `RequiresQuitConfirmation` flags.

## Known original defects and compatibility decisions

Source defects are documented and are fixed only on explicit instruction,
except where moving from Pascal to C# requires a difference. A difference
outside that rule is a port defect and is marked `PORT DEFECT` here and in the
code.

| Pascal observation | Current decision | Status |
|---|---|---|
| `ValidateRestTime` normalizes the rest time with the game clock's routine, so a 24-hour rest-time component carry steps the top-border ornament counters without game time passing. | Reproduced: `RestTime.Validate` reports the carry and `CampSession` steps the zone words. | Preserved |
| `CheckScribeDone` keeps reading a scroll after `RemoveSpellFromScroll` has freed it. | The port stops scanning that scroll and continues with the next item. | Intentional safety correction |
| `CampSpellPrepTime` keeps its level totals in bytes, so more than 255 pending levels wrap. | Reproduced; the rest is then shorter than the timers need and the remaining spells stay pending. | Preserved |
| A rest step always advances five minutes of game time, even when fewer than five minutes of rest time remain. | Reproduced. | Preserved |
| The rest menu's left/right field cycling cannot be reached, because the horizontal menu keeps those keys to move its own highlight. | Reproduced: left and right move the menu highlight. | Preserved |
| Rule-book question uses `Random(25) + 1` (`camp.pas:144`), leaving the journal questions 26-39 unreachable. | Reproduced: `RuleBookPromptSession` picks 1-25; `RuleBookTable` keeps 26-39 decodable. | Preserved (SOURCE DEFECT) |
| Special spell allowance can remain unset without cleric levels. | Do not reproduce uninitialized state. Return explicit failure. | Intentional safety correction |
| Scribing checks readable items for pending detection but later searches all item records when marking the selected spell (`camp.pas:575-586`). | **PORT DEFECT:** the command searches only `ScrollData`. | Port defect |
| Scribing indexes spell class/level into slots without a range guard. | Reject invalid/out-of-range spell definitions instead of reading out of bounds. | Intentional safety correction |
| Memorizing reads `slots[spellClass, spellLevel]` (`camp.pas:243-250`) for every known spell, and `slots` is `array[0..3, 1..5]` (`types.pas:336`), so a known Restoration (spell 56, class 0, level 7) reads into the next class's row. | Reject it: `CampMemorizeCommand` refuses it and `SpellSlotCalculator.TryCalculate` gives it no slots, so the list filter after a memorize no longer throws. | Intentional safety correction |
| Effect aging can revisit the head after the second node expires, and a removal callback can free the saved next node. | Preserve the head revisit; skip a removed next node rather than dereferencing freed memory. | Partial compatibility / intentional safety correction |
| Rest can clear a member's effect flag when the last timed effect renews itself during removal. | Preserve this in `AdvanceRestTime`; a new rest resets the flags. | Preserved |
| Rest healing adds one to the byte-sized current HP before capping, so 255 HP wraps to zero. | Preserve the byte wrap on the source-compatible rest path. | Preserved |
| Fix's `healingMinutes` starts uninitialized. | Do not reproduce the nondeterministic accumulator; start from zero. | Required C# difference |
| Fix repeats the previous member's light/serious/critical minutes for a member who cannot cast (`camp.pas:1046-1077`). | **PORT DEFECT:** the port resets them for each member. | Port defect |
| Fix reduces rest by `healingMinutes div missingHitPoints`, which can divide by zero only in a path already guarded by missing HP > 0. | Guarded. Re-evaluate if normalized compatibility tests expose a difference. | Safe equivalent |
| Cure Critical Wounds has an empty spell handler in this release. | Consume the memorized spell and report success without changing the target. | Preserved |
| Sort puts empty slots first by treating masked ID 0 as sortable. | Reproduced. | Preserved |
| Level-0 memorized pending spells count as level 1, while level-0 scribed pending spells do not receive that adjustment. | Reproduced. | Preserved |
| Every tenth camp save requests copy-protection validation. | Cadence reproduced; without an optional verifier, the save now fails closed and is canceled. | Safely implemented |
| Escape at the rule-book prompt ends `ReadString` and submits the typed text as a try (`textrend.pas:438`). | **PORT DEFECT:** Escape abandons the check and the save. Deliberate: Escape must not submit (user decision, 2026-12-18). | Port defect (deliberate) |
| A failed rule-book check ends the game (`camp.pas:1163-1164`, `GameIo.ExitGame`). | The camp sets `QuitRequested` and the game closes without saving (2026-12-19). | Preserved |
