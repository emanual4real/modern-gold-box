# Death Knights of Krynn: what still needs completion

Compiled 2026-12-27 from the earlier remaining-work list (2026-12-22), the
unattended loop queue, the acceptance lists, the former project plan and the
`Unimplemented:` comments in the code. This is the only list of open DKK work
and the place to record DKK acceptance; the documents it came from are archived
in `docs/archived/dkk/`. The comparisons in [compare/](./compare/) stay as the
record of rule decisions.

The missing items below were checked against the code on 2026-12-27; nothing
was checked in the running game. Some `Unimplemented:` comments are older than
the shared screens that now do the work. Per-routine status is in the
[tracker](./pascal-function-implementation-tracker.md): of 826 applicable
routines, 532 are Implemented, 289 Partial and 5 Not started. Nothing is
Verified.

## 1. Accept by system in a window

Most DKK screens have only unit tests. Play with
`dotnet run --project src/ModernGoldBox.Desktop -- --game dkk`. When every box
of a system is ticked, its Implemented routines become Verified. Do combat last.

Exploration:

- [ ] 3D view walls, doors, sky and ground on the first map; turning, stepping,
      the step sound; searching costs ten minutes.
- [ ] Overland map: party marker, terrain tiles, step time.
- [ ] Big picture, monster picture, automap, 3D monster sprites.
- [ ] Title screen, intro pictures, credits.
- [ ] Effects time out as the party walks and when a script advances the clock.

Scripts:

- [ ] A new game starts the first script with all moons at phase 2.
- [ ] Doors, text boxes, menus and shops open from scripts and return.
- [ ] Rob, Find Item, Find Special, Destroy Items, Check Party, Clock, Award
      Experience; Load Character restores the saved member.

Camp:

- [ ] Memorize, scribe and cast (moon bonus, anti-magic, casting from an item).
- [ ] Rest, Fix, view, items, trade, drop, modify, icon editor.
- [ ] Slots A to J, the vault follows the slot, quick save and load.
- [ ] The rule-book question every tenth save.

Town and loot:

- [ ] Shop (buy, sell, identify, appraise), temple services, vault, loot after a
      fight, coin weight and carrying limit.

Combat (deferred until you ask for tuning):

- [ ] A scripted fight: arena, turns, computer casters, messages, death
      messages, missiles and bursts, cursor icon, monster icons.
- [ ] Demo combat: message timing, the "and is dying" line and the fall
      animation are built but not checked by eye (see
      [combat-flow](./compare/combat-flow.md)).

Milestone 2 is done when both of these hold:

- [ ] DKK is playable in the same application and accepted by your playthrough.
- [ ] Adding another game is easy: its rules, formats, data and screens go in
      its own projects, and shared code changes only for features that no
      earlier game has.

## 2. Missing behavior

Exploration and scripts:

- [ ] Wall and ceiling colours set by scripts.
- [ ] Choosing a party member by arrow key in the wilderness; portrait and
      picture animation (menus, prompts, camp, shop, temple and vault show the
      first frame).
- [ ] A click on the party panel does not choose a member on the map and script
      menus, and a click does not move the field on the Modify sheet.
- [ ] Disk the party is on; the 50 ms pause after a step.
- [ ] The search and camp loop before the before-move script entry
      (`eclvm.pas` 1796-1815), and the camp-interrupted entry for a camp a
      script opens.
- [ ] A full message window is cleared without waiting for a key.

Combat:

- [ ] The "A battle begins..." line (CoK has it).
- [ ] Energy drain messages ("drained", "drained to death", "collapses") and
      their pause.
- [ ] The moving icon between aim targets; the attack-of-opportunity animation;
      view scrolls during a manual fight.
- [ ] Some attack messages treat every icon as in view.
- [ ] An attack that interrupts a casting removes the spell without printing
      "lost a spell".
- [ ] "Already been targeted" and "Cannot target yourself" when a spell target
      is picked twice.
- [ ] The computer's turn undead does not centre the map on each target.
- [ ] Ctrl-P and Ctrl-^; the readied weapon's description line on the info
      panel.
- [ ] Yell target (effect 91) and the `attackedAllies` zone flag.

Camp, town and characters:

- [ ] Identification of loot when it is listed.
- [ ] The disk-full question when saving a character.

Data and import:

- [ ] Imported CoK items keep their effect bytes; translate them.
- [ ] One ITEMS reader for both games (undecided; bytes 6-8 need comparing).

## 3. Decisions waiting for the user

- [ ] The `SOURCE DEFECT` comments exist only in code (72 in the DKK projects,
      more in shared code); they are to be kept and listed in one document.
- [ ] Rows with a blank decision in the compare documents:
      [blit](./compare/blit.md) B-1 (a 255-frame picture),
      [gametime](./compare/gametime.md) GT-2, GT-3 and GT-5 to GT-9,
      [money](./compare/money.md) M-1, M-2, M-5 and M-6, and
      [shop](./compare/shop.md) SH-4 and SH-9. Some may have been settled when
      the screens were shared.
- [ ] A common effect id type and whether CoK's item model becomes the flat part
      (deferred, probably before Pool of Radiance).
- [ ] Modern music synthesis and Roland MT-32 title music (future).

## 4. Records

- Keyboard input is not shared (user, 2026-12-27). CoK and PoR read menu keys
  through `ModernGoldBox.MonoGame.MenuKeys`; DKK does not match and reads its own
  (`DkkInput`): the number pad with Num Lock off is the arrows, Home, End, Page Up
  and Page Down; letters, digits and Space arrive as typed characters; and it has
  Backspace and the Ctrl and Alt commands.

- [ ] Name the 19 effects still called `EffectN` in
      `ModernGoldBox.Core.Magic.EffectKind` as their handlers are read, and check
      by hand the effect numbers that have no handler.
- [ ] Remove the outdated `Unimplemented: what these do to the game` comment in
      `ScriptMachine.cs`: every command in the DKK dispatch table has a case.

- [ ] Refresh the routine mapping CSV: it lags the code, and many Partial rows
      were never re-audited for Implemented.
