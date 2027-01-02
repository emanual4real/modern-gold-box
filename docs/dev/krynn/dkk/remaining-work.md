# Death Knights of Krynn: what still needs completion

Compiled 2026-12-27 from the earlier remaining-work list (2026-12-22), the
unattended loop queue, the acceptance lists, the former project plan and the
`Unimplemented:` comments in the code. This is the only list of open DKK work
and the place to record DKK acceptance; the documents it came from are archived
in `docs/archived/dkk/`. The comparisons in [compare/](./compare/) stay as the
record of rule decisions.

Every routine that was Partial or Not started was compared with the Pascal on
2026-12-31; nothing was checked in the running game. Per-routine status is in the
[tracker](./pascal-function-implementation-tracker.md): as of 2027-01-01, of 815
applicable routines, 808 are Implemented and 7 Partial. Of the Partial ones, 4
are complete but not fully covered by tests (`GameLoop`,
`PostCombatCreatureCleanup`, `LoadCharlist`, `ScanSaveFiles`) and 3 have a
difference or a gap (`CheckKeystroke`, `MovePartyForward3D`, `LoadGame`), named
in the mapping's notes. Nothing is Verified.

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

Wrong behaviour (fix first):

- [x] `CHECK PARTY` takes a word-address first operand as the code (2026-12-31).
- [x] A new game or run no longer reads an unsaved vault; a reset also puts back
      the game speed and the automap (2026-12-31).
- [x] Casters, breathing monsters and gazing creatures turn toward their target
      (2026-12-31).
- [x] A defender's attack-roll effects apply to a script's attacks
      (`fxengine.pas` 594-595, 2026-12-31).

Exploration and scripts:

- [x] Portrait and picture animation in the camp, treasure and script menus
      and the continue prompt, and the script's animation step (2026-12-31; not
      checked by eye). As in the source, the shop, temple and vault menus show a
      still picture; their Take menu animates it.
- [x] A click on the party list chooses that member on the map and in script
      menus (2026-12-31; not tried in a window).
- [x] A click on the Modify sheet moves to that field, in both Krynn games
      (2026-12-31; not tried in a window).
- [x] Choosing a party member by arrow key in the wilderness: nothing to port
      (checked 2026-12-31). The overland map has no party list and its map menu
      ignores Up and Down (`explore.pas`); camp and script menus take them.
- [x] The party panel is redrawn after each hit of script damage and after a
      script removes a member (2026-12-31; not tried in a window).
- [x] The frame when a script leaves the overland map: the border is right
      (user, 2026-12-31).
- [x] The party panel after a member's message during a rest, and the message
      window and monster sprite on a script's redraw-and-exit (2026-12-31; not
      tried in a window).
- [x] A monster set up after a fight or a new script in the same run is drawn
      (2026-12-31; not tried in a window).
- [x] The character a script started with is restored before the party menu or
      camp it opens, and after a new script's entries (2026-12-31).
- [x] A camp a script opens runs the camp-interrupted entry (2026-12-31; the
      window wiring not tried by hand).
- [x] `CLEAR MONSTERS` keeps the creatures already loaded (2026-12-31).
- [x] With a full party, `ADD NPC` offers to dismiss an NPC (user, 2026-12-31;
      not tried in a window).
- [x] A string written to the current character's name renames them
      (2026-12-31).
- [x] Script damage waits for a key when the message window is full
      (2026-12-31; not tried in a window).
- [x] After a script ends the message cursor goes back to the window's corner and the monster art flags are cleared
      (2026-12-31; not tried in a window).
- [x] The saved flag is kept with the game and cleared as the camp is left
      (2026-12-31).
- [x] A dungeon step sends the step sound twice (2026-12-31; not heard in a
      window).
- [ ] The disk the party is on; the 50 ms pause before the party moves.
- [x] The moon symbol is redrawn as its phase changes (2026-12-31; not tried in
      a window).

Combat:

- [x] The "A battle begins..." line (2026-12-31; not tried in a window).
- [x] Energy drain messages (checked 2026-12-31: they are printed).
- [x] "Already been targeted" and "Cannot target yourself" (2026-12-31).
- [x] The cursor flies between aim targets (CoK and DKK, 2026-12-31; not tried in
      a window).
- [x] A free attack or a guard's attack shows the turn and the attacker's panel,
      then the mover's (CoK and DKK, 2026-12-31; not tried in a window).
- [x] The view moves to terrain effects, dispelled clouds, a turning creature,
      a monster's target, turned undead and a creature put out of play
      (2026-12-31; not tried in a window).
- [x] The panel on the right shows the creature whose turn the computer is
      playing, and each undead it turns (CoK and DKK, 2026-12-31; not tried in a
      window). A breath comes on the breather's own turn, so its panel is up.
- [x] An attack turns a defender outside the view as the source does (2026-12-31).
- [x] A surrender or escape takes off the effects that end at 0 hit points
      (2026-12-31).
- [x] Alt-Q and Alt-A (already ported; checked 2026-12-31). "Ctrl-P" and
      "Ctrl-^" were the same two key codes, 16 and 30.
- [x] The readied weapon's name on the info panel wraps (2026-12-31).
- [x] A member who goes down outside a fight sounds (2026-12-31; not heard in
      a window).
- [x] The `attackedAllies` script variable is set after a fight (2026-12-31).
- [ ] The debug-password victory key (developer mode covers it).

Camp, town and characters:

- [x] The "Spells" word goes once no memorized spell is ready (decided
      2026-12-27; no change).
- [x] The vault's drop-money list is in the lower window (2026-12-31; not tried in a window).
- [x] A character that cannot be saved is reported and kept, and creation offers the save again, in place of the
      disk-full question (2026-12-31; not tried in a window).
- [ ] Loading a Champions saved game is not offered (old saves need not load).

Data and import:

- [x] Imported CoK items' powers (the effect byte) are translated; one DKK lacks
      is dropped and reported (2026-12-31).
- [ ] One ITEMS reader for both games (undecided; bytes 6-8 need comparing).

- [ ] Window icon, and a confirmation before closing the window (the window is
      shared with *Champions of Krynn*).
- [ ] Save transfer tool for saves from the original DOS game (planned, user
      2027-01-02).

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
- [ ] Finish the tests for `GameLoop` (the restart after a defeated party, a
      loaded game), `PostCombatCreatureCleanup`, `LoadCharlist` and
      `ScanSaveFiles`.
