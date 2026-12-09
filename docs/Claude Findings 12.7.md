Claude Findings 12.7.26


**Task completed:**

Camp → Rest is rewritten as a direct port of the Pascal rest loop, replacing the earlier approximation. It still needs your DOS acceptance, so it stays **Partial** in the docs. Nothing is committed.

## What was wrong
The old per-tick code shared one five-minute step across the whole party, so only the first caster made progress. I reproduced this on the last commit: with two casters the first finishes on the last tick and the second never finishes. The source also has no "elapsed progress" between rests, which the old code invented.

## What Rest does now
- **Rest menu:** opens with the longest member's preparation time and the minutes field highlighted.
  - Left/Right move the menu highlight; Up/Down are Add/Subtract.
  - `R D H M A S E` are hotkeys; Escape exits.
  - From the Magic menu it opens with "Add" highlighted, because the source keeps the previous menu's highlight position.
- **Countdown:** runs in five-minute steps, and the rest time on screen is redrawn only every fifth step, as in the source.
- **Spell messages:** after the 4- or 6-hour base wait, each spell finishes on its own timer of 15 minutes per spell level, scribing before memorizing. Each "has memorized" / "has scribed" message appears mid-countdown with the remaining time shown, then the countdown continues.
- **Message pause:** messages stay up for game speed × 100 ms with no key press. New games now start at speed 4 (0.4 s) as in the source; previously the port defaulted to 0.
- **Stop Resting?:** any key during the countdown brings up the prompt with No highlighted. The key you pressed is fed to the prompt, so `Y` stops at once and Enter picks No.
- **Daily heal and interruption:** "The Whole Party Is Healed" appears after each full day of rest. The area's rest-period interruption roll can end the rest and leave camp.
- **After the rest:** you return to the menu you came from with the source highlight (Save, or Cast in Magic), and the message window is blank.

For Slot A with two level-1 spells pending you should see: countdown → `00:00:15` with the first message → `00:00:00` with the second → back to the menu.

## Verification
- Core 2,061, Presentation 263 and Engine 34 tests pass; the MonoGame project builds with 0 warnings.
- New tests derive their expected step numbers and times from cited Pascal lines, in `RestTimeTests.cs`, `CampRestProcessTests.cs` and `CampScreenSessionTests.cs`.
- I drove the real MonoGame update and text-input path headlessly with two casters and got the sequence above, plus the stop prompt. The drawing itself has not been run on screen.
- Three console save-menu tests in the Formats suite fail; they fail identically on the last commit and I left them alone per your instruction.

## Things you may notice
- **Cast messages** now also use the game-speed pause (0.4 s by default) instead of a fixed 1.2 s, since the source uses the same routine.
- **Pacing:** the source loop has no delay; I run one step per frame, so a 4h15m rest counts down in under a second before the messages. Say if DOS looks noticeably different.
- **Moon phases:** the three top-border counters advance only when the
  24-hour component carries into the day component, not on every hour.
  Their phase limits are 9, 2, and 7 day carries, so after one whole day
  the counters change but no ornament necessarily changes. The middle
  ornament first changes after two days. MonoGame now redraws Camp frames
  with the current zone phases instead of the old constant zero.
- The right-hand dark moon/blue ornament additionally uses border tiles 14-17.
  The MonoGame atlas previously stopped at tile 14, so only its first phase
  could render. The atlas now contains all 18 border tiles (0-17).
- **Speed after loading a save:** game speed is always 4 after a load; the saved value is not read yet.

## Not done
- **Fix** still rests in one batch and does not run the new loop, so spells, the heal message and interruptions are not stepped during Fix. I downgraded it from Implemented to Partial in the docs.
- The position/time line is not redrawn after a rest.

The core is in `CampRestProcess.cs` and `RestTime.cs`. Status, preserved defects and follow-ups are in `camp-port-status.md`; the routine mapping and both trackers are regenerated.

## 2026-12-08 user acceptance finding

- Rest did not heal a wounded Slot A character in the modern port.
- User made `TEST` 10/11 HP specifically for this acceptance case.
- The wound remained unhealed after Rest.
- This remains **failed user acceptance**, despite the passing synthetic
  natural-healing tests.
- Next step: reproduce the same one-point wound and Rest sequence in the DOS
  original, recording the selected rest duration, timer count, exact HP
  transition, and any "The Whole Party Is Healed" message.

### Update

- Resting for a whole day did heal the wounded character.
- This matches the Pascal source: `CampRest` advances in five-minute steps, and
  `CheckRestingHeal` increments `healTicks`; when it reaches 288, each party
  member may restore one hit point and the source displays
  "The Whole Party Is Healed."
- `288 * 5 = 1440` minutes, exactly one 24-hour day. A shorter Rest is therefore
  not expected to provide this healing in the original implementation.