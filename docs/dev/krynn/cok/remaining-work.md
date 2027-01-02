# Champions of Krynn: what still needs completion

Compiled 2026-12-27 from the completion audit of 2026-12-26, the pending,
subsystem and review documents, and `User Acceptance.md`. This is the only list
of open CoK work; the documents it came from are archived
in `docs/archived/cok/`. The items were gathered from those
documents, then checked against the code (and the Pascal where the two could
differ) on 2026-12-27. Nothing was checked in the running game.

State: milestone 1 (CoK accepted by playthrough) is paused and not complete. All
unit test projects passed on 2026-12-26. Per-routine status is in the
[tracker](./pascal-function-implementation-tracker.md). Differences from the
original that are still in the code are listed in
[docs/user/bugs.md](../../../user/bugs.md).

Audit of 2026-12-31: every Partial and "Not started" mapping row was compared
with the Pascal again. Of 774 applicable routines, 641 are Implemented, 64 are
complete but lack a test and 69 have a gap (named in the row's notes).

- [ ] Add tests to the 64 routines marked "complete, untested".

Audit of 2027-01-02: Implemented rows were compared with the Pascal (the rows
tagged "AUDIT 2027-01-02" in the mapping). Not every untagged Implemented row
was read again.

## 1. Reported defects to retest

Reported in [User Acceptance.md](../../../User%20Acceptance.md), mostly before
the camp, casting, combat and shop code was rewritten. The code no longer shows
a cause for these, so retest each in play.

- [ ] Crashes: repeated Haste until none is memorized; shop View.
- [ ] Spiritual Hammer cannot be readied.
- [ ] Memorized spells vanish after a console level-up; extra character in the
      spell Display.
- [ ] Combat: death animation, highlight, large creatures, Sleep, Bless,
      sprites disappearing on auto.

Checked in the code and not defects:

- Haste targets are limited by caster level, and Protection from Evil 10'
  Radius is an aura on the caster, as in the original.
- A spent spell stays in the list as pending, to be memorized again on rest.
- Raise Dead and Cure Critical Wounds are now implemented.
- The spells that cannot be memorized are monster spells, deity gifts, levels a
  CoK character cannot reach, or are learned at level-up.

## 2. Missing features

- [ ] The mouse does not move the field on the Modify Character sheet, and does
      not choose a party member on the exploration and script menus.
- [ ] Check the screens moved to the shared code on 2026-12-24 to 12-27 by eye
      (menus, party menu, character sheet and items, camp, shop, temple, loot,
      exploration and script menus, title sequence). Most have not been seen
      yet.
- [ ] Window icon, and a confirmation before closing the window.
- [ ] Save transfer tool for saves from the original DOS game (planned, user
      2027-01-02).
- [ ] Camp quick save and load (F5 / F7, `quick.cok-save.json`, "Quick" in Load
      Saved Game). Undecided: quick save outside camp, which needs a full
      exploration, script and combat snapshot.
- [ ] Encounter message window: "press any key" pause when more than six rows
      fill it (the shared message window pages; this one cuts the text).
- [ ] Character creation: icon animation, and recheck the spell-choice
      screens, modified-field highlight and Knight order menu against the
      original now that they are shared.
- [ ] Portrait and menu animation (`pictureDrawn`), and the shop/temple
      portrait redraw in 3D areas.

Undecided whether these belong to a finished CoK:

- Paladin in CoK (its Lay on Hands and Cure work; no paladin can be made yet).
- Roland MT-32 music (decided: not at this time).

- [ ] Finish moving onto the shared screens: the camp still runs through
      `CampScreenSession` and `MonoGameCamp`, and the camp, exploration, shop and
      post-combat party rosters are still drawn by CoK's own
      `DrawPartyRoster`.
- [ ] Compare spells and effects by name where CoK code still uses CoK's number
      (`ChampionsNumber`: ranges, table indexes and literal tests).

## 3. Scripts, maps and exploration

- [x] CHECK PARTY's effect search is a raw attribute of 0 (2026-12-31).
- [x] Undead turn attempts count one per undead LOAD MONSTER, as the source
      does (2026-12-31).
- [x] Script damage lines past the sixth are read on a new page (2026-12-31).
- [x] The experience award prints "Congratulations" and waits (2026-12-31).
- [x] PROGRAM 9 ends the script after camp unless the area map is up (2026-12-31).
- [x] CALL $401F marks the party as moved; an unlisted CALL address does
      nothing (2026-12-31).
- [x] A string operand is read as a number; a string written at $7C00
      renames the current character (2026-12-31).
- [x] CLEAR MONSTERS keeps the loaded creatures listed (2026-12-31).
- [ ] `EclInit` state resets, GBVM starting values, `prevEcl` and redraw flags.
- [ ] Wall-set words `$322`, `$324` and `$326` are not handled.
- [ ] Finish TREASURE, ROB, PROGRAM (0 is adapted), DAMAGE (the full-screen
      "entire party is killed" window), monster load (undead count, icon
      slots), input prompt editing.
- [ ] ADD NPC: combat icon load. Dropping an item from a script does not print
      "It's Cursed".
- [x] Wall lookups off the map find no wall in scripts 0 and 80
      (2026-12-31).
- [ ] Scripts reach requests for PIC 9, SPRIT 9 and WALLDEF 18 and 22, which
      are in none of the game's archives. Find out whether a player can get to
      those paths; the source reports a missing picture, and quits on a missing
      wall set.
- [x] ADD NPC with a full party (8) says so and offers to dismiss an NPC, in CoK
      and DKK (user, 2026-12-31; not tried in a window).

## 4. Combat

- [x] An attack turns a defender outside the view as the source does (2026-12-31).
- [x] A new combatant has no movement until its first round, as in the source
      (2026-12-31).
- [x] A computer creature's item cast that fails spends the charge or scroll
      spell, as the source does (all three games, 2026-12-31).
- [x] "casts a spell" prints before the targets are picked, and not for an item
      (all three games, 2026-12-31).
- [ ] The combat Fire Shield menu starts on a fixed word.
- [x] Casters turn toward the cell aimed at (2026-12-31); breathers already did.
- [x] The view moves to a surrendering creature, to one in a cloud and before a
      monster attacks (2026-12-31; not tried in a window).
- [x] A computer creature prints "uses an item" and "Begins Casting" (2026-12-31).
- [x] Camp Fire Shield asks "Abort spell?" when the flame menu is left
      (checked 2026-12-31: the shared cast screen does).
- [ ] Ctrl-S does not switch the sound; the debug-password cheat key is not
      handled. (Alt-Q and Alt-A are; checked 2026-12-31.)
- [ ] A reflected spell's flight is not shown, and one reflected from an area
      spell always returns to its caster.
- [ ] Detect Magic's mark on item names is missing.
- [x] An attack that interrupts a casting prints "lost a spell" (2026-12-31).
- [x] A refused spell pick prints "Already been targeted" or "Cannot target
      yourself" (all three games, 2026-12-31).
- [ ] No view scroll at round end or centring on revived creatures.
- [x] Turning undead centres the view on each target and shows its panel, and a
      computer turn shows the acting creature's panel (2026-12-31; not tried in
      a window).
- [x] Yell's "wants to kill" message shows once, as each creature takes it (2026-12-31).
- [ ] Keys other than Space and Alt-M are ignored on the computer's turn.
- [ ] Info redraw for a coughing creature. (The confusion messages clear after their animation, as the original does,
      2026-12-31.)
      (The aim cursor flies between targets, 2026-12-31.)
- [ ] Compare the dungeon and wilderness generators with the original,
      including wall-corner combinations.

Effects:

- [ ] Damage with no element is worded with mask 0 (effects 60 and others).
- [ ] Saving throws a script forces outside a fight get no cold or fire
      resistance.

## 5. After the fight, shop and temple

- [ ] "OverLoaded" lines show over the first post-combat screen, not before.
- [ ] No treasure item is drawn as a label; mouse row picks.
- [ ] Removing a special item outside a fight runs its handler without an item
      catalog, and without dice unless the character sheet has been opened, so
      part of the handler can be skipped (`CampEffects.Remove`).
- [ ] Compare the summary, NPC share, loot menu and item list layouts with the
      original; loot persistence.
- [ ] Shop and temple rows still Partial: word-sized price levels, the other
      effect handlers run by disease and wound cures.

## 6. Character, party and item screens

- [ ] The character sheet prints effect messages on the bottom line, where the
      source uses the creature message window.
- [x] The developer's "Free training" switch (J) on the party menu, in developer mode (decided 2026-12-29).
- [ ] Dropping a non-player character does not ask "Pick Character" again.
- [ ] Character menus still Partial in the mapping, mostly awaiting a check by
      eye: create, modify, add, drop, remove, icon editor, view sheet and combat
      stats, item menu (ready, use, trade, sell, identify), coin take, trade,
      drop and appraise, spell lists, party roster.

## 7. Save and load

A load already restores the 3D map, wall sets and overland picture, and opens
the party menu as the source does.

- [ ] A failed save shows the .NET error, without the source's disk prompts and
      retries (`saveload.pas`, `CheckSaveDir`).
- [ ] `ResetGameState` (`gameinit.pas`): the port makes a new party, camp and
      training mask; its graphics, sound and map resets are not reproduced.
- [ ] Optional: name the remaining Zone 0, 1 and 2 words.

## 8. Graphics, sound and records

- [ ] Sound effect scripts cannot reach the frequency table and code after the
      sound bank; no shipped script does, so this may be Not applicable.
- [ ] Refresh the routine mapping for `effhndlr`, `cbtmap`, `combatst` and
      `DisplayCombatInterface`; about 30 rows name C# identifiers that no longer
      exist.
- [ ] Correct the partly outdated `Unimplemented` comments in `SpellCaster.cs`
      and `CombatSpellActions.cs`: many of the messages they list are printed
      now.

## 9. Decisions waiting for the user

- [ ] The remaining proposals in the archived port-defect and source-defect
      review lists, and whether DKK keeps, fixes or removes each source defect.

## 10. Acceptance testing

The playthrough checks, per-spell checks, DOS acceptance items and developer
console checks are kept in [User Acceptance.md](../../../User%20Acceptance.md).
Also check in play: the computer's use of each area spell, effects 27, 35, 51
and 111 each round, the cleric encounter (ECL1 #33), WHO, DUMP and the
saved-character restore, a portrait on screen, and disk changes between areas.
