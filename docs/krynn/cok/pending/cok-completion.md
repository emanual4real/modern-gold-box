# Champions of Krynn: completion checklist for Milestone 1

Related: [PORTING_README.md, Milestone 1](../../../PORTING_README.md#completion-milestones),
[User Acceptance.md](../../../../User%20Acceptance.md),
[port status](./port-status.md), [routine tracker](../pascal-function-implementation-tracker.md).

Milestone 1 needs every part of Champions of Krynn either implemented or
decided before the playthrough. This file is the index for that work. It
sorts the open items of the other pending documents into four groups. It does
not replace them: each item keeps its detail, evidence and `- [ ]` box in the
document it points to, and this file only says what kind of work remains.

**Draft status (2026-12-20).** Claude drafted the sorting from the open
`- [ ]` items, the `Unimplemented:` and `PORT DEFECT:` comments, and the
routine mapping. Items were sorted from their titles and first lines, not
re-read against the Pascal source. Nothing here is a user decision until it is
marked **Decided** with a date. Correct any item that is in the wrong group.

Counts when this file was written: 908 Pascal routines; 349 Implemented,
417 Partial, 34 Not started, 14 Intentionally deferred, 94 Not applicable;
none Verified. The code holds 60 `Unimplemented:` comments and 180
`PORT DEFECT:` comment blocks. The pending documents hold about 270 open boxes.

## How to use this file

1. Answer the decisions in group A. Record each answer here as **Decided**
   with the date, and in the affected status document.
2. Work through group B in order. Each finished item is checked in its own
   document, and the routine mapping CSV is updated as `CLAUDE.md` requires.
3. Group C is for the playthrough itself: items the code cannot settle.
4. Group D needs no work. It lists what was dropped or covered elsewhere, so
   nobody reopens it by accident.

## A. Decisions needed from the user

The answers given so far are in the next section; the table after it keeps the
original proposals.

## Decisions recorded (2026-12-20)

| # | Answer | Effect |
|---|---|---|
| A1 | Implement mouse support | Goes to group B1 and the menus listed there |
| A2 | Implement the attract demo | Goes to group B1 |
| A3 | Roland MT-32 music: not at this time | Stays Unimplemented; revisit only if you ask |
| A4 | The user will decide | Open. Group C and the DOS-capture items wait for it |
| A5 | Scale the computer-step pause with the game-speed setting | Goes to group B3 (`combat.md:66`) |
| A6 | Keep the checks | `DeleteCharacterFiles` keeps its safeguards; recorded in `save-world.md` and the routine mapping |
| A7 | The user will review a document | [port-defects-review.md](./port-defects-review.md) |
| A8 | Fix the source defect | The year wrap stays, now documented as a `SOURCE DEFECT:` fixed on your instruction (`GameClock.cs`) |
| A9 | Implement the window icon and the close prompt | Goes to group B8 |
| A10 | The user wants a list of source defects to review | [source-defects-review.md](./source-defects-review.md): 176 comment blocks, grouped, with proposals. Waiting for your answers |

### A6 and A8 explained (answered: keep the checks; fix the defect)

**A6, `DeleteCharacterFiles`.** The source (`saveload.pas:307-317`) deletes a
character's `.who`, `.stf` and `.sfx` files by name, with no checks. It runs
when you drop a character, and when a game is saved (a saved game keeps its
own copies of the members, so the standalone files are removed). The port
deletes the same way: a drop, and every successful party save, remove each
member's `NAME.character.json` from the roster. The port adds safeguards. It
refuses (with an error) when two roster files differ only by letter case, when
the path is a directory or a link, or when the file inside holds a different
name, creature ID or player/NPC flag than the member. Keeping them means that
if you have two different characters that end up with the same file name, the
port stops instead of deleting the wrong one. Dropping them gives the source's
behavior, where the wrong character's file would be deleted. The safeguards
only act in a rare conflict. Proposed default: keep them.

**A8, year 256.** The clock holds seconds up to years, and years are a 16-bit
word. In the source (`gametime.pas:169-181`), when the year reaches 256 the
clock never subtracts it, and every later clock check ages each party member by
a year. Time passes on nearly every step, so after year 256 the party would age
a year per move and die of old age in minutes. The port instead wraps the year
to 0 and ages the party once, which is what the source intends. A year is 360
game days and one rest is at most 99 days, so reaching year 256 takes tens of
thousands of rests. A normal playthrough does not come near it. Proposed
default: keep the port's wrap. Record it as a fixed source defect only if you
want that stated; per `CLAUDE.md` a source defect is fixed only on your
instruction, so say so if you want it.


Each decision gives the original behavior, the modern option, and the default
Claude proposes. Per `CLAUDE.md`, nothing changes until you answer.

| # | Decision | Original behavior | Modern option | Proposed default | Where it is tracked |
|---|---|---|---|---|---|
| A1 | Mouse support | Menus, rosters, the map menu, camp and the combat cursor accept the mouse (`menucore.pas:279-361`, `716-728`; `charhlp.pas:1712-1716`; `viewchar.pas:1090`) | Keep, using MonoGame mouse input | Implement. You deferred joystick only; mouse is an original feature. `User Acceptance.md` already lists "Implement Mouse functionality" | `ecl-map.md:42`, `camp.md:44`, `ecl-opcodes.md:295`, `User Acceptance.md` Startup |
| A2 | Attract demo | The intro runs a demo sequence (`intro.pas`) | Implement as is, or drop | Implement, since it is a visible feature | `User Acceptance.md` Startup ("implement demo") |
| A3 | Roland MT-32 title music | Roland driver in `MIDI.DAX` block 2 | Skip; keep CMS, AdLib, Tandy and PC speaker | Drop unless you own the hardware or an MT-32 emulator is wanted | `port-status.md`, `MonoGameTitleMusic.cs:90`, `SoundCard.cs:12` |
| A4 | How "accepted" is proven | `PORTING_README` asks for reference captures and **Verified** status | Your playthrough replaces DOSBox captures | Use your playthrough as the acceptance. Keep captures only for items you flag | `combat-update-plan.md:52,77`, `User Acceptance.md` "Pending DOS acceptance" |
| A5 | Combat message pacing | The source has no fixed delay for drawn computer steps; the port uses 100 ms (`CombatTiming.ComputerStepSeconds`) | Scale with the game-speed setting (0 fastest to 9 slowest) | Scale with the game-speed setting | `combat.md:66` |
| A6 | Safeguards in character delete | `DeleteCharacterFiles` removes files without the port's checks | Keep the port's name, creature and NPC checks | Keep the safeguards | `save-world.md:69` |
| A7 | Open `PORT DEFECT:` comments | Each marks a way the port differs from the source as the player sees it | Fix, or accept as is | Fix those that change gameplay, accept display-only ones. The list is in [port-defects-review.md](./port-defects-review.md) | 180 comment blocks across 63 files |
| A8 | Year 256 clock wrap | Source never lowers the year, so every later check ages the party again (`gametime.pas:169-181`) | Keep the port's wrap to 0 | Keep. It is a source defect that is practically unreachable | `save-world.md:25` |
| A9 | Window icon and close protection | None (a DOS program) | A new icon; a confirm-on-close prompt | Both are modern additions. Do them last | `User Acceptance.md` Startup |

## B. Implement before the playthrough

Work that changes what the player sees or plays. Order is a proposal: it puts
the systems every playthrough touches first.

### B1. Start, menus and shared screens

- [ ] Mouse support (A1, decided): menus (`menucore.pas:279-361`, `716-728`),
      rosters, the map menu, camp, the combat cursor, `MouseDirection` and
      `SetMouseCursor`. Tracked in `ecl-map.md:42`, `camp.md:44`,
      `ecl-opcodes.md:295`.
- [ ] Attract demo (A2, decided): `intro.pas`; the port's Escape/Q exit during
      the demo is a separate question in port-defects-review.md (#124).
- [ ] The overland and shop/temple portrait redraws and `pictureDrawn`
      (`ecl-opcodes.md:419-426`).
- [ ] Message window: a message of more than six rows pauses and clears
      instead of being cut (`ecl-opcodes.md:153-172`; `TextWindowFlow.cs:139`).
      The slow-text flag (`ecl-opcodes.md:231`).
- [ ] `textrend` routines marked Not started that a screen needs:
      `DisplayString`, `ReadNumber`, `ClearScreen`, `ClearRect`, `PrintSpaces`.
      Confirm which are covered by existing screens, then map or implement.
- [ ] Character creation presentation: icon animation, spell-choice screens,
      `DisplayModifyField` (`character-items.md:94-121`).
- [ ] Knight order menu, `GetCasterLevel` (`character-items.md:133-140`).

### B2. Exploration, ECL scripts and the map

- [ ] `EclVerticalMenu`: no exploration consumer yet (`ecl-map.md:89`).
- [ ] `EclInit`: the state resets beyond the entry points (`ecl-map.md:80`).
- [ ] The zone-1 current character name (`$7C00`), string operands in
      `GetEclVar`, redraw requests set by script writes (`ecl-map.md:48-86`).
- [ ] Finish `TREASURE`, `ROB`, `PROGRAM` and `DAMAGE`; party surprise
      modifier ownership (`ecl-map.md:50-52`; `save-world.md:54-56`).
- [ ] Remaining Partial ECL opcodes and the map/encounter boundary
      (`ecl-opcodes.md`, `ecl-map.md:36`). `eclvm` has 39 Partial routines and
      `eclmenu` 19, the largest block after the effect handlers.
- [ ] Encounter setup, monster load, approach, surprise and treasure
      (`encounter-setup.md:71-91`).
- [ ] `RobMoney` uses `double` where the source uses the 6-byte Real
      (`ecl-map.md:91`): check the results match.

### B3. Combat

- [x] Scale the computer-step pause with the game-speed setting 0-9 (A5;
      `CombatTiming.ComputerStepSeconds(gameDelay)`, 25 ms per speed step:
      0 at speed 0, 100 ms at the default 4, 225 ms at 9).
- [ ] Arena generation for dungeon and wilderness, tile sets, placement
      (`encounter-setup.md:96-146`; `combat.md:47-50`).
- [ ] Not started combat-map routines: `RedrawArenaCell`,
      `UpdateCombatMapTile`, `CalcGridDeltas`, `DisplayCombatInterface`
      (`encounter-setup.md:151-153`; `character-items.md:246`;
      `combat-update-plan.md:42`). Likely covered by `CombatViewportState`;
      confirm, then map.
- [ ] Zone THAC0 and `GDVars.currentEffectId` (`CombatAttackCommand.cs:82`,
      `1055`; `combat-update-plan.md:68`).
- [ ] Conditions 6 and 20 before non-weapon damage (seven `Unimplemented:`
      comments in `Combat*` and `CombatSession.cs`).
- [ ] Turn undead, ammunition selection, thrown-item cleanup
      (`combat.md:455-461`; `combat-update-plan.md:40-48`).
- [ ] Combat AI: spells without profiles, item selection, yell preference,
      ground-cell selection (`combat-spells.md:19`; `combat.md:428-477`;
      `CombatAiPolicy.cs:163`).
- [ ] Missing animations and messages: "is affected" name animation, the
      effect icon animation, cloud and pool redraws, reflect-spell message
      (`CombatSession.cs:2295-2482`; `combat-spells.md:248-283`).
- [ ] Death animation not visible; large-creature attack and move; Flee; kill a
      helpless enemy; the free-attack crash (`User Acceptance.md`, Combat).

### B4. Magic and effects

- [ ] The remaining `effhndlr` routines (67 Partial) and `fxengine` (20).
      Work from `docs/krynn/cok/pending/effects.md` and `combat-spells.md`.
- [ ] Saving throws: robe-order adjustment and `saveType` (`fxengine.pas:601-610`;
      `SavingThrowService.cs:35`), full condition-12 list (`combat.md:169`).
- [ ] Spell-specific differences in `combat-spells.md` marked `PORT DEFECT`:
      cast delay and target-pick order, area 8-14 ground choice, Minor Globe
      pre-check for Enlarge and Reduce, Charm side/target and morale,
      Neutralize Poison, effect 15 expiry.
- [ ] Camp 'Abort spell?' prompt (`combat-spells.md:99`).

### B5. Camp, items and characters

- [ ] Item selection and UI for capacity, trade, split and merge; item use with
      class checks and reliability; item sale and identify screens
      (`camp.md:117-123`; `character-items.md:145-166`).
- [ ] Noncombat item-removal handlers and their messages
      (`character-items.md:57`; `EquipmentItemEffect.cs:94`;
      `NoncombatItemRemoval.cs`).
- [ ] Coin screens: take, trade, drop, appraise (`character-items.md:171-180`).
- [ ] Character sheet, combat stats, spell lists (`character-items.md:185-191`).
- [ ] Party roster, hit-point text, creature name text, message window
      routines of `charhlp` (`character-items.md:197-246`).
- [ ] `AddCreatureToParty` ADD NPC icon load; the order slot in
      `AddCharToParty` (`save-world.md:78-83`).
- [ ] Rest: effect messages while the command runs, rest-time drawing test
      (`camp.md:163-172`); overland redraw skip (`camp.md:77`).

### B6. Post-combat

- [ ] Summary, loot menu, take and pool, NPC treasure share, `BankPoolClone`
      and "OverLoaded" lines (`encounter-setup.md:158-181`; `combat.md:366-386`;
      `EclCombatEventHandler.cs:196`).
- [ ] Post-combat effect cleanup and team-list synchronization
      (`combat.md:63-64`).

### B7. Save and load

- [ ] Restore the picture, interface and encounter resources from the saved
      IDs after a load (`save-world.md:48`; `LoadGame` Partial).
- [ ] `gameinit.ResetGameState`: reset graphics, sound, map and other runtime
      state (`save-world.md:72`).
- [ ] Disk-error and write-failure dialogs for save and load
      (`save-world.md:65-66`).
- [ ] Confirm `LoadCharlist`, `LoadCharIconAnim`, `MergeIcon`,
      `LoadCreatureData`, `CheckSaveDir` and `CStrToStr` are covered by
      existing code, then map them (`save-world.md:74-85`).
- [ ] Name the remaining Zone 0, 1 and 2 words (`save-world.md:47`). Optional;
      unnamed bytes are preserved.

### B8. Graphics and sound routines still marked Not started

- [ ] `blit` (`SrcNibble`, `BlitTileCell`, `GrabPic`, `FlushView`, `RemapPic`,
      `FillPicRect`) and `maptiles` (`Load24x24Set`, `Copy2DTile`,
      `FreeIconAnim`): decide per routine whether MonoGame texture drawing
      replaces it (then mark Not applicable with a note) or something is
      missing.
- [ ] Sound: `sndload` and `sounddrv` Partial rows; effect scripts
      reaching the frequency registers (`SoundDriverPlayer.cs:594`).
- [ ] `daxio.SanitizeString`, `SanitizeFileName`, `PushState`, `PopState`:
      confirm that `DaxArchiveCodec` and `SaveFiles` cover them.
- [ ] `gameio.ExitGame`: define quit behavior.
- [ ] Window icon and a confirm-on-close prompt (A9, decided).

### B9. Differences to be listed for decision A7

- [x] Table of the 180 `PORT DEFECT:` comments, with proposed dispositions:
      [port-defects-review.md](./port-defects-review.md). Waiting for your answers (A7).
- [x] Table of the 176 `SOURCE DEFECT:` comments, with proposed dispositions:
      [source-defects-review.md](./source-defects-review.md). Waiting for your answers (A10).
- [ ] Check the Death Knights of Krynn source (`origin source/death-knights-of-krynn/`)
      for each source defect in that list, and report whether DKK keeps,
      fixes or removes it. Under `CLAUDE.md` the newer behavior is the proposed
      default and you decide. Record each result in the list, and in the
      matching `docs/krynn/dkk/` comparison. Start with the "Suggest fix" and
      "Decide" rows. Also check the port defects in
      [port-defects-review.md](./port-defects-review.md) that cite a Pascal
      routine DKK changed. Added 2026-12-20 at your request.
- [ ] Turn each answer into work in the groups above, or into a recorded
      acceptance in the affected document.

## C. Check in the playthrough

These cannot be settled by reading the code. They go to
`User Acceptance.md` as checklist items, and each result is recorded there.

- [ ] Every "Check in play" item in `combat-spells.md`: the AI's use of Sleep,
      Hold, Charm, Fumble, Snake Charm, Fireball and others, the aim and
      priority of each, and delayed casts interrupted by a hit.
- [ ] "Re-verify effect N's per-round behavior" items (effects 27, 35, 51, 111).
- [ ] Runs of the cleric encounter (ECL1 #33), WHO, DUMP and the
      saved-character restore (`ecl-opcodes.md:233-361`).
- [ ] A portrait appears in the running game (`ecl-opcodes.md:426`).
- [ ] Camp, rest, fix, memorize, scribe and menu-transition checks under
      `User Acceptance.md` "Pending DOS acceptance" (all marked for the DOS
      runtime; A4 decides whether they stay).
- [ ] Post-combat screen text and layout (`User Acceptance.md`, post-combat).
- [ ] Full sequence: movement, ECL, combat, camp, save, reload
      (`save-world.md:92`; the old DOS-save comparison no longer applies).
- [ ] Sound testing, key capture and pacing (`User Acceptance.md` Startup).

## D. Needs no work

- Joystick support: deferred by your decision (2026-12-20).
- CGA horizon and floor colors (`mapview.pas:81-89`) and `ViewItemDetail`:
  deferred by your decision (2026-12-20).
- DOS video modes, video-memory blits, CGA/Tandy buffers, heap allocation,
  overlay priming: Not applicable, 94 routines.
- Original DOS save formats: dropped (2026-12-20). These `save-world.md` items
  are obsolete: byte-for-byte comparison with `SAVGAMA.DAT`, character `SAV`,
  `STF` and `SFX` files, version and migration behavior, `ComputePartySaveSize`
  original DAT size. Check them off or delete them next time that file is
  edited, with a note pointing to `save-format-inventory.md`.
- `PrimeSaveLoad`: Not applicable.

## Suggested order

1. Answer A1 to A9, starting with A4 and A7. They change the size of everything else.
2. B9 (list the port defects) so A7 can be answered.
3. B2 and B3, which every playthrough crosses: scripts, then combat.
4. B4, B5 and B6.
5. B7 and B8, then C during the playthrough.
