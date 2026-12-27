# `gametime.pas`: Champions of Krynn and Death Knights of Krynn by routine

Sources compared:

- CoK: `origin source/champions-of-krynn/src/gametime.pas` (560 lines)
- DKK: `origin source/death-knights-of-krynn/src/gametime.pas` (536 lines)

Findings come from reading both units, plus the zone records, the menu routines and the callers involved.
Nothing was run.

## Summary

The game clock and the rest loop are the same design in both games. The differences that change behavior
are a new way to suspend spell preparation, the size of the stored script variables, and menu key handling.

| Routine | CoK lines | DKK lines | Result | C# today (Krynn projects) |
| --- | --- | --- | --- | --- |
| `AdvanceTime` | 195-210 | 176-191 | Same rules; byte storage | `CampSession`, `CombatSession`, `GameClock` (Partial) |
| `ValidateClock` | 164-182 | 144-163 | Differs: flags aging | `RestTime`, `GameClock` (Partial) |
| `ValidateRestTime` | 185-193 | 166-174 | Same | `RestTime` |
| `DecrementRestTime` | 216-239 | 197-220 | Same | `RestTime` |
| `TimeOutEffects` | 85-159 | 64-139 | Same | `Character`, `CampSession`, `CombatSession` (Partial) |
| `ClockDisplay` | 46-76 | 28-57 | Same rules; other symbols | `KrynnWorldState`, `CampSession` (Partial) |
| `AdvanceTopJunction` | 54-70 | 36-52 | Same rules; other symbols | `KrynnWorldState` (Partial) |
| `TwoDigitStr` | 244-251 | 225-232 | Same | `RestTime` |
| `DisplayRestTime` | 255-273 | 236-254 | Same | `CampScreenSession` (Partial) |
| `CampRestMenu` | 279-332 | 259-302 | Same choices; key handling differs | `CampScreenSession` (Partial) |
| `CampRest` | 484-557 | 460-534 | Same loop | `CampRestProcess`, `CampSession` (Partial) |
| `CheckRestingHeal` | 337-357 | 307-327 | Same | `CampSession`, `CampRestProcess` |
| `AdvanceSpellPrep` | 431-451 | 407-427 | Same | `CampRestProcess` |
| `AdvanceSpellPrepBase` | 456-482 | 432-458 | Same | `CampRestProcess` |
| `CheckMemorizeDone` | 364-384 | 334-359 | Differs | `CampRestProcess` |
| `CheckScribeDone` | 392-426 | 366-402 | Differs | `CampRestProcess`, `ItemUseService` |
| `PrimeGameTime` | 34-41 | none | CoK only; loads overlays | none (not needed) |

No routine exists only in DKK. Signatures match apart from type names.

## Shared routines with differences

### `CheckMemorizeDone` and `CheckScribeDone`

DKK adds `campRestActive`. Despite its name, `camp.pas` sets it only around the two silent rests of the Fix
command (`camp.pas:1265-1280`). While it is set, no spell is memorized or scribed. CoK's Fix also rests
silently but does not suspend preparation.

`AdvanceSpellPrepBase` does not check the flag, so a character's preparation wait still counts down during
a DKK Fix.

| Behavior | CoK | DKK |
| --- | --- | --- |
| Memorized spell slots | 58 | 74 |
| Character without a spell block | Not checked | Skipped in both routines |
| Character that is not enabled | Not checked | Memorizing skipped; scribing not checked |
| During Fix | Proceeds | Suspended |

Decided 2026-12-27 (user): the port follows DKK for both games, in a Fix rest and for a character that is not
enabled.

**Source defect in DKK:** `CheckScribeDone` leaves its result unset when `campRestActive` is set.
`AdvanceSpellPrep` uses that value to restart the member's timer. `CampRest` clears the timers when the next
rest starts.

### `ValidateClock` and `AdvanceTime`

The seven units and their limits (10, 10, 6, 24, 30, 12, 256) match, as do the carry rules.

- DKK clears `agePassFlag` after the year carry ages the party. The haste effect sets the flag, and combat
  checks it to look for deaths from old age.
- CoK keeps the clock in words; DKK keeps it in **bytes**. A year of 256 is never reduced by
  `ValidateClock`. CoK stores it, so every later advance ages the party again. DKK truncates it to 0 when
  `AdvanceTime` stores the clock.

### `ClockDisplay` and `AdvanceTopJunction`

The three counters, their limits (8, 1 and 6), the phase cycle 0 to 3 and the columns 8, 19 and 30 match.
They step once a day. DKK names them moons. The symbols drawn differ:

| Column | CoK symbol | DKK symbol |
| ---: | --- | --- |
| 8 | phase + 286 | phase + 277 |
| 19 | phase + 282 | phase + 269 |
| 30 | phase + 290 | phase + 273 |

The CoK source comments say the counters step each hour. The code calls them on the carry out of hours,
which is once a day.

### `CampRestMenu`

Both offer Rest, Days, Hours, Mins, Add, Subtract and Exit; up and down mean Add and Subtract; Enter picks
the highlighted choice; Escape leaves.

- Left and right move the menu highlight in both. CoK's code to cycle the selected time field
  (CoK 297-306) is never reached, because its menu routine does not return those keys.
- Another extended key leaves the menu in DKK. CoK ignores it.
- DKK's menu returns a choice number; CoK's returns the choice's letter.

### `CampRest`

The loop is the same: five-minute steps, a redraw every fifth step, a hit point each day (288 steps),
spell preparation, and an interruption roll once per rest period.

The rest period and interruption chance are **words** in CoK and **bytes** in DKK, at the same script
addresses (`$7ED2` and `$7ED3`). Messages come from `GDConsts` in DKK.

### `TimeOutEffects`

The same, including the CoK comment's note that aging can restart at the first effect. DKK adds one line,
`nxt := prev^.next`, which reads through `nil` when a character has no effects. The value is never used, so
the C# port should leave it out.

## Implications for sharing

- The rest time arithmetic (`ValidateRestTime`, `DecrementRestTime`, `TwoDigitStr`) can be shared as it is.
  `RestTime` already holds it.
- The clock, healing, the rest loop and effect aging can be shared, with the storage width of the script
  variables supplied per game.
- Spell preparation needs the slot count, the eligibility rules and DKK's Fix suspension per game.
- The moon symbols are per-game data.

## Not compared

`FxEngine.RemoveEffect`, `FxEngine.RestoreHitPoints`, `Magic.ItemReadable`, `Magic.RemoveSpellFromScroll`
and `Magic.PrintCastSpellMsg` are called from this unit and live elsewhere. So does the Fix command that
calls `CampRest`; only its use of `campRestActive` was checked.

## Decisions

Fill in **Decision** with CoK, DKK or Both. A blank cell is undecided.

| ID | Difference | CoK | DKK | Decision |
| --- | --- | --- | --- | --- |
| GT-1 | Fix command and spell preparation | Proceeds | Suspended | Decided 2026-12-27 (user): DKK's, for both games |
| GT-2 | Memorized spell slots | 58 | 74 || Each game's own (data; follows the spell list) |
| GT-3 | Character without a spell block | Not checked | Skipped || No player difference: every CoK character has a spell block |
| GT-4 | Character that is not enabled | Not checked | Memorizing skipped | Decided 2026-12-27 (user): DKK's, for both games |
| GT-5 | Aging flag after the year carry | Not cleared | Cleared || Decided 2026-12-27 (user): DKK's, for both games. Applies only when the year counter overflows at 256 |
| GT-6 | Clock storage | Words | Bytes || Each game's own (script memory layout; the year is GT-D1 and GT-D2) |
| GT-7 | Rest period and interruption chance storage | Words | Bytes || Each game's own (script memory layout) |
| GT-8 | Moon symbols | 286, 282, 290 bases | 277, 269, 273 bases || Each game's own (data) |
| GT-9 | Extended key other than the arrows in the rest menu | Ignored | Leaves the menu || Ignored, in both games (CA-18, user, 2026-12-24) |

GT-2 follows the game's spell list. GT-6 and GT-7 are tied to each game's script variable layout.

### Source defects

Fill in **Decision** with Keep or Fix.

| ID | Defect | Game | Decision |
| --- | --- | --- | --- |
| GT-D1 | A clock year of 256 is never reduced, so each advance ages the party again | CoK | Fix (user, 2026-12-20, `GameClock`; shared with DKK 2026-12-26) |
| GT-D2 | The year is truncated to 0 when the clock is stored | DKK | Fix, as CoK (user, 2026-12-26; replaces Keep of 2026-12-23): both games use `GameClock`, which wraps the year to 0 and ages the party once |
| GT-D3 | `CheckScribeDone` leaves its result unset during Fix | DKK | Keep (user, 2026-12-23) |
| GT-D4 | `TimeOutEffects` reads through `nil` (value unused) | DKK | Keep: the C# port must give the unset or out-of-range value a defined result (user, 2026-12-23) |
