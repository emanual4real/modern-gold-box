# User Testing Notes

Record manual play-test results here. Use one entry per issue or acceptance
check so fixes can be compared with the tested build and reproducible steps.

## Test Environment

- Date/time:
- Tester:
- Build or branch:
- Launch method:
- Save slot:
- Assets used:
- Original version/reference:

## Triage and coverage

The 2026-12-07 routine baseline is 241 Implemented, 405 Partial, 242 Not
started, and 0 Verified out of 908 Pascal routines. **Implemented** means
owned and test-covered at the documented source boundary; it does not mean
the user-visible result matches the original.

Prioritize a shared View Character slice before visual cleanup:

1. inventory the View Character behavior needed in the main menu, camp, combat,
   and post-combat;
2. complete one reusable sheet and item-action session, including equipment
   recalculation and explicit unsupported-action errors;
3. test the same loaded character through menu View and combat View, including
   ready/unready, use, trade, spells, and money where supported by the source;
4. capture the original and modern load/save dialogs and loaded character
   list;
5. continue through the first wilderness encounter and compare exact
   party/enemy coordinates and facing;
6. verify the Demo flow after that shared interaction path is stable;
7. retest sound outside the development container on a host with audio.

Do not close an issue from a synthetic unit test alone. Each accepted issue
must identify the tested build, save/slot, exact input sequence, original
reference, and normalized observation.

## Entry

### Test

Describe the screen, action, encounter, or behavior tested.

### Reproduction

1. 

### Expected

Describe the intended result, including original-game behavior when known.

### Observed

Describe the actual result.

### Evidence

- Screenshot or video:
- Console/task output:
- Save file or slot:
- Relevant logs:

### Status

- [ ] New
- [ ] Reproduced
- [ ] In progress
- [ ] Fixed
- [ ] Verified
- [ ] Deferred

### Notes

Add source references, coordinates, input sequence, confidence, and any
remaining questions.

## View Character acceptance handoff

Build and launch MonoGame with an original `ITEMS` file and a known party/save.
The `ITEMS` catalog is required for readiness, transfer, split, join, drop
recalculation, and the original derived-equipment statistics.

### Main sheet

- [ ] Select View Character from the loaded-party main menu.
- [ ] Compare name/status, gender/age, alignment, race, decorated class name,
      class levels, and experience with the DOS original.
- [ ] Compare all six current ability values, exceptional-strength formatting,
      and `*` markers.
- [ ] Compare current/max HP, AC, encumbrance, THAC0, haste/slow movement, and
      damage text.
- [ ] Confirm that money types 1-6 are shown and source slot 0 remains hidden.
- [ ] Compare the readied weapon and armor rows.

### Items

- [ ] Enter Items and verify the source single-screen layout: Up/Down selects
      an item row while Ready/Trade/Drop/Halve/Join/Exit remain together at
      the bottom. Compare item order, names, quantities, and ready state.
- [ ] Ready/unready ordinary items and compare all failure messages: cursed,
      wrong class, occupied slot, hands full, wrong magical order, and Kender
      only.
- [ ] Verify pending-scribing scrolls ask before trade/drop.
- [ ] Trade an item to another party member and compare overload behavior.
- [ ] Drop an item and compare the two confirmations when scribing is pending.
- [ ] Halve and Join compatible stacks.
- [ ] Verify unsupported special-item callbacks are rejected without changing
      equipment state.

### Spells and money

- [ ] Open Spells and compare the memorized-spell list.
- [ ] Trade a coin type 1-6 to another party member with a bounded amount.
- [ ] Drop a coin amount and confirm it is not retained in a pool.
- [ ] Attempt invalid and overloaded amounts and compare the result.

### Scope excluded from this main-menu slice

- Item Use is not offered because the source main-menu interface does not enable
  it.
- Sell and Identify are shop/temple actions, not main-menu actions.
- Raw debug item details require the source debug mode and are not included.
- Additional special-item effects must remain explicit unsupported errors until
  their callbacks are ported.

## Open Issues

### View Character is incomplete and duplicated across contexts

- Status: In progress / acceptance pending
- Expected: The same source-compatible character sheet and action flow is
  available from the main menu, camp, combat, and post-combat.
- Observed: The main-menu MonoGame flow now has a reusable sheet and item/spell/
  money session, but combat View still has a separate minimal workflow.
- Next check: Complete the acceptance checklist above in the original DOS
  runtime and record differences individually. Combat/camp reuse follows after
  main-menu acceptance.

### Demo does not work

- Status: New
- Expected: The Play Demo flow starts and completes without requiring additional
  setup.
- Observed: Demo does not work.
- Next check: Record the exact failure, screen state, and console output.

### Sound does not work

- Status: New / environment-dependent
- Expected: Original sound effects play during menu, exploration, and combat.
- Observed: No sound output. Native audio may be unavailable in the
  development container.
- Next check: Run the same build outside the dev container and capture the
  result. Distinguish host audio configuration from an application defect.

### Main menu displays startup text that should not be present

- Status: In progress / acceptance pending
- Expected: The main menu matches the original screen without startup/debug
  text.
- Observed: The added `CHAMPIONS OF KRYNN`, `STARTUP`, party summary, and
  instruction/status text have been removed from the MonoGame main menu.
- Next check: Compare the source frame, roster, function list, and row-24
  prompt directly with the DOS runtime.

### Loaded character list is misplaced and lacks AC and HP

- Status: In progress / acceptance pending
- Expected: After loading a save, party members appear in the original
  positions with armor class and hit points shown.
- Observed: The main-menu roster now uses `Name` at column 1, `AC  HP` at
  column 33, rows 4 onward, and right-aligned AC/HP values.
- Next check: Capture Slot D immediately after Begin Adventure and compare it
  with the corresponding original-runtime frame.

### Load and Save selections are vertical instead of horizontal

- Status: In progress / acceptance pending
- Expected: Load and Save choices use the original horizontal selection menu.
- Observed: Load and Save now use the row-24 source horizontal prompts and
  A-J letter hotkeys.
- Next check: Record the exact dialog mode and input behavior for both
  loading and saving.

### Much of the main menu does not match the original game

- Status: New
- Expected: Main-menu layout, labels, colors, selection behavior, borders, and
  dialogs follow the original game.
- Observed: Multiple main-menu details differ from the original.
- Next check: Add screenshots and enumerate each mismatch as a separate
  comparison note.

### First encounter enemies are still placed incorrectly

- Status: New / previously fixed, not accepted
- Expected: Caravan enemies use the original wilderness formation relative to
  the six-member party and northward movement.
- Observed: Enemies are still in the wrong position.
- Reference note: The original Slot C encounter was reported as approximately
  12 diagonal cells northwest of the party.
- Next check: Capture synchronized original and modern screenshots at the
  first battle frame and compare exact arena coordinates.

### Potion use shows the attack sprite for too long

- Status: Open / review pending; no code change made
- Question raised: Should a character switch to the attack sprite when
  drinking a potion in combat?
- Source finding: Only for an instant. Using an item goes through
  `ViewChar.UseItem` into `Magic.CastSpell`. In combat, `CastSpell`
  (`magic.pas:946-962`):
  1. draws the user's attack frame facing the target:
     `SetCreatureFacing(p, k, 1, 0)`;
  2. plays the spell sound;
  3. runs `CombatAnimateMovingIcon` from the user's cell to the target's cell;
  4. erases the sprite and redraws the normal frame:
     `SetCreatureFacing(p, facing, 1, 1)` then `(..., 0, 0)`.
  A potion targets its drinker (area 0, `cbtacts.pas:1128-1132`), so the
  start and end cells are the same. `CombatAnimateMovingIcon` finds fewer than
  two path steps and exits at once (`charhlp.pas`,
  `if (count < 2) or (stepIndex < 2) then Exit`). Steps 1 and 4 run
  back-to-back, so the attack frame is on screen only while it is drawn. The
  heal or Speed message and the effect flash follow on the normal sprite.
- Port behavior: `CombatPresentationCueService` gives every UseItem action an
  animation actor. `MonoGameCombat` holds the attack sprite for
  0.35 s x (1 + gameDelay x 0.12), about half a second at delay 4.
- Proposed fix: In `CombatPresentationCueService`, give no animation actor
  when a spell or item action targets its own user. The sequence becomes
  "uses an item", then "is Healed" or "is Speedy" with the slot-22 flash.
  Actions aimed at another creature keep the attack frame during the
  projectile.
- Related source detail (not planned to change): `CastSpell` keeps the facing
  `k` it found with `Pathing.IsDirToward` toward the target. For the drinker's
  own cell that direction is incidental, so the drinker may face a new
  direction afterwards.
- Evidence level: Static source reading only; not compared against the
  original runtime.
- Next check: In the original game, drink a potion in combat at a high game
  delay and confirm whether any attack frame is visible, and whether the
  drinker's facing changes.
