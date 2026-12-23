# DKK loop queue (written 2026-12-23)

Work list for an unattended loop. It sorts `remaining-work.md` (read it for detail) into what can be done without the user
and what must wait. Sources: `remaining-work.md`, `pascal-routine-mapping.csv` (256 Partial, 92 Not started), and
`grep -rn Unimplemented src/DeathKnightsOfKrynn.*` (146 comments).

## Loop rules

1. Take the first unticked item in section A. One item per iteration.
2. Read `CLAUDE.md` rules: Pascal line numbers, `PORT DEFECT`, `SOURCE DEFECT`, `Unimplemented` comments; tests from the Pascal.
3. Check `docs/krynn/dkk/*.md` and `tools/pascal_routine_compare.py` before reading Pascal.
4. Build, run the focused tests, then the DKK Core, Formats and Presentation tests. Do not change an expectation to pass without re-reading the Pascal.
5. Run `python3 tools/pascal_source_inventory.py` once per item, update `pascal-routine-mapping.csv` with evidence, tick the box here, add a line to the relevant doc, commit on `dkk-port`.
6. If an item needs a user decision, a window, or a source defect Keep/Fix choice, do not guess: append it to section C and go on.
7. Stop when section A is empty or two items in a row fail.
8. No combat polishing beyond section A (user deferred combat tuning, see `combat-flow.md`).

Known: the CSV lags the code (it lists the combat menus as Not started, but `CombatControl` has them). First step of every item: check the code before writing any.

## A. Safe to do unattended (rules, formats, tests, wiring; no window needed)

- [x] A0 (done 2026-12-23: 30 Not started rows that had code are now Partial with owners; 17 Partial rows got notes so the tracker runs again; the 62 Not started rows left have no C# owner. The Partial rows were not re-audited for Implemented; do that when a system is accepted.) Re-sync the CSV: for each Not started or Partial routine, grep the C# for it; mark Implemented or Partial with owner and test where true. Then re-run the tracker. (Makes every later pick accurate.)
- [x] A1 (done 2026-12-23: new game and demo now start every moon at phase 2, gameinit.pas:134-136, 246-248; the rest of gameinit is DOS allocation or already in DkkGraphics) `gameinit`: `InitializeGame`, `ResetGameState`, `LoadItems` (item table load into the new game; settings replace the first-start questions, D8).
- [ ] A2 (progress 2026-12-23: $28 Rob, $32 FindItem, $3F FindSpecial, $40 DestroyItems, $1E CheckParty, $34 Clock, $41 AwardExperience done with tests. Left: $39 Who (needs a character-select host event), $38 Program, $3A Delay and $3D ClearBox (host handles them; check); today $1E, $38 and others fall through to the host or throw.) `eclvm` Not started commands, each with tests from the Pascal: `EclCheckParty`, `EclRob`, `EclFindItem`, `EclClock`, `EclClearBox`, `EclWho`, `EclFindSpecial`, `EclDestroyItems`, `EclShop`, `Write4Gbvm`, `EnterCamp`, `EclProgram`, `EclAwardExperience`. Check which already run in `ScriptMachine` first.
- [ ] A3 (progress 2026-12-23: fights read zone0^.antiMagic; a script's LoadCharacter is undone at exit, eclvm.pas:230. Left: the host-dependent stand-ins (redraws, icons, pauses), AttacksOfOpportunity display, IconVisible, CheckKeystroke, and the monster-file KeyNotFound port defects.) `ScriptMachine.cs` and `FightAiServices.cs` stand-ins (26 `Unimplemented`): replace each with the real service where the rule is already ported.
- [x] A4 (done 2026-12-23: `SpellPicker` ports PickCastableSpell; `FightAiServices` casts through `CombatSpellActions.CastSpellCombat`, so computer casters now cast in scripted fights. CheckKeystroke stays false: no keyboard in a computer fight. Not seen in play; spell messages are still A5.) `combatai`: `PickCastableSpell`, `SortCastableSpells`, `NextDistinctSpell`, `CheckKeystroke`; wire the computer's spell casting (`CastSpellCombat`).
- [x] A5 (done 2026-12-23 except Barkskin's "is <effect name>" text, which needs the effectNames table, and the row argument of PrintCreatureMessage; details: progress 2026-12-23: status handlers print silenced, lost a spell, ages, confused, enraged, runs away, berserk, terrified, blinded by smoke, stunned; tests in StatusEffectTests. Also done: unaffected, healed, avoids it, coughing, lost an image, reflects the spell, gains an item. Every effhndlr.pas message is now printed (paralyzed, zapped, snakes, resists dispel evil, poisoned, drained, evil stench, golem and shock heals). SpellCasterHealing and the Enlarge, Reduce, Giant Strength, Youth and Dispel Magic messages done 2026-12-23. Left: EffectEngine (cured, wants to kill, killed text of KillCreature) and the other SpellCaster*.cs files (Disabling charm/fear/mass charm unaffected, Area snakes/dimension door/stone to flesh, Damage slay living, Monster gaze/breath, Protection, Remove Curse (smashes flat, teleports, fear and mass charm unaffected, gazes and breathes, and KillCreature texts of slay living, disintegrate, death spell, flesh to stone, drain, slow poison, dispel evil and undead disruption done; terrain cloud kills still say the default "is killed"; "is cured." and "wants to kill" done; ResolveSpell now passes the spell message to AddEffectWithMessage: protection, shield, resists, globes, blink, mirror image, friends, slow poison, detection, invisibility, enfeeblement, curse, silence, blindness, paralyzation, sleep, potion of speed, fire touch done. Also done: Bless, Charm, Mass Charm, Fear, Confusion, Entangle, Power Word Stun and Blind, Irresistible Dance, Fumble, Dispel Evil. Left: Barkskin (needs the effectNames table), Hold, Faerie Fire, Charm Person (1309), Fireball and the ApplyEffectToTargets message; then PrintCreatureMessage row, then A5 is done); also the message argument that magic.pas passes to ResolveSpell/AddEffectWithMessage for each spell: magic.pas messages; list with `awk` over PrintCreatureMessage/PrintNameStringAnim in magic.pas); the row parameter of PrintCreatureMessage (10 or 12) is not modelled.) Effect and spell messages (E5): the `Unimplemented` strings in `Core/Combat/Effects/*`, `SpellCaster*`, `CombatMessages`, `PostCombat`. Group by file.
- [x] A6 (done 2026-12-23: most of it was already ported and only the comments were stale; wired ToggleItemEffect and RemoveInvisibility into FightAiServices and fixed the comments. Left: the decrement of hitsMade in AvoidMissile, which nothing reads, and the item-effect bottom line/redraw.) Remaining logic gaps (E6): `TargetFinder`, `FxEngine.TriggerEffectsWithCondition` vetoes, `RemoveInvisibility` and `hitsMade`, `ProbeDirection`, `RoundStart`, `CountTargets`, `CreatureEquipment`, saving-throw handlers in `CombatRolls`, `attackedAllies`.
- [x] A7 (done 2026-12-23: the screens already existed in Presentation (CampMoneyMenu, CampLootTake, CampShopBuy, CampAppraise, CampTempleHeal, CampTownMenu); only the comments were stale. Left: the vault file on disk, RecalcStats after Appraise.) Money screens (D5): overload messages, take menu, Sell or Keep (5 `Unimplemented` in `MoneyRules.cs`, 3 in `TownRules.cs`).
- [x] A8 (done 2026-12-23; progress 2026-12-23: walking and the Clock opcode now run GameTime over the camp's effect engine, so timed effects run out; the other Unimplemented lines in CampRules are screens or the copy-protection check (C). Left: NoncombatCastMenu, NoncombatCastTargetMenu, SpellSelection, SelectAdjacentCharacter to check against the Presentation screens.) Camp leftovers: 4 in `CampRules.cs`, 2 in `GameTime.cs`; `NoncombatCastMenu`, `NoncombatCastTargetMenu`, `SpellSelection`; `SelectAdjacentCharacter`.
- [x] A9 (done 2026-12-23: saveload.pas:SaveGame is reached only from the camp, so there is no fight to save; the clock that drives spell preparation is in the saved zones; the vault file is DkkVaultStore. Comments fixed. Left: the two interface states, loading CoK saves.) Save and load (C2): fight in progress, spell preparation by the clock, remaining `GDVars`; `SaveRules.cs` (2 `Unimplemented`).
- [x] A10 (done 2026-12-23: IconEditorTests added (7 tests from chargen.pas:1473-1530: step, wrap, keep, exit, size, color nibbles); CopyIconPics has no port because the editor draws the icon directly; the mouse and name-field arrows in CampModify stay Unimplemented comments.) Character generation leftovers: `DisplayModifyField`, `SetIconMenu`, `ShowIconFrames`, `CopyIconPics`; `IconEditor.cs`, `CampModify.cs` comments.
- [x] A11 (done 2026-12-23 for what is testable: DkkGraphicsTests (5 tests) cover the combat tiles, monster icons with their second pose and colour remap, the combat poses and the big picture by disk; FreeIconAnim needs no port; Load3DMap and DrawAutoMap stay Not started (the automap needs a window).) Graphics loading that has a unit-testable decode: `Load24x24Set`, `LoadIconAnim`/`FreeIconAnim`, `LoadBigPic`/`DisplayBigPic` (check `DkkGraphics` first), `Load3DMap`, `DrawAutoMap` (Area command), `LoadCombatTileSet`, `DisplayMonster`.
- [x] A12 (checked 2026-12-23: Introduction, DelayOrKey, FinishIntroduction and Credits are in the mapping as Implemented or Partial with IntroSequenceTests; nothing left that is not a window item.) Intro and credits (`intro`, 4 routines) and `DelayOrKey`.
- [x] A13 (done 2026-12-23: the driver, switch and step sounds were already built; added the ECL call $3204 step sound in DkkGame (callSoundMode is never written, so it is the step). Left, window or audio device: music playback check, the sound on/off key (fixmain.pas:89, 100), the 50 ms pause.) Sound and music (F3): `sounddrv` 8 and `musdrv` 4 routines through the shared `SoundEffectsDriver`/`SoundEffectsOutput` (see PLAN.md, 2026-12-23); `LoadMusicBank`, `LoadDriverCode`; step sound from `PartyMovement`.
- [x] A14 (checked 2026-12-23: the four routines were covered by MissileFlight, ScatterBurst and CombatView but listed Not started; CSV rows now Partial with owners. Left for the user's eyes: the look and timing, the view following a long shot.) Combat animation (E3) from `charhlp`/`cbtacts`: `BuildIconFacings`, `CopyIconFacing`, `CombatAnimateMovingIcon`, `ScatterCombatIcon`, `AnimateMissile`, the downed-creature flicker, walking animation. Logic and timing only; looks are checked by the user.
- [x] A15 (checked 2026-12-23: all eight are covered by CombatView/CombatControl; the four listed Not started are now Partial with owners (ScrollTo, full redraw). Nothing more to port without a window.) Combat display routines still marked Not started in the CSV (`DisplayCombatInterface`, `CombatPrintCreatureInfo`, `RedrawArenaCell`, `DrawTerrainCell`, `DrawCursorCell`, `ScrollView`, `DisplayMapViewCentered`, `UpdateCombatMapTile`): confirm which `CombatView` already covers, port the rest. Known gaps are in `combat-flow.md` (2026-12-23).
- [ ] A16 Move shared code down: code both games need into `Krynn.Core` per CLAUDE.md (D4; the `ModernGoldBox.Krynn.*` naming in the decision conflicts with the `Krynn.Core` projects that exist, so use the existing projects). Compare both Pascal sources first.
- [ ] A17 Acceptance documents (D9): `docs/krynn/dkk/pending/` and `completed/` per system (exploration, camp, town, scripts, combat), seeded from the open boxes here.
- [ ] A18 `docs/krynn/user/spells.md`: fix entries that code changes in A4 to A6 make wrong.
- [ ] A19 Review `Unimplemented`/`PORT DEFECT` comments for line numbers; add missing Pascal citations.

## B. Needs a window or the user's eyes (do not loop)

- Run `--game dkk` and look at: exploration, camp, shop, temple, vault, loot, combat, copy protection prompt, slot menu. Nothing has been seen in a window.
- Real-window checks: monster icon ids and tile code mapping in combat, the COMSPR cursor icon (grey square, kept as white outline), 3D monster sprites (SPRIT), cloud and body overlays.
- Acceptance per system (D9), combat last.
- Demo combat gaps (message timing, dying suffix, map centring on turn undead, fall animation).

## C. Needs a decision (ask in the morning)

- G5: Keep or Fix for each documented `SOURCE DEFECT` (default Keep).
- Which video adapters to support (CGA, EGA, Tandy; `blit` 18 routines, `textrend` CGA/EGA/Tandy renderers). Suggested: none, VGA-style indexed canvas only, mark them Not applicable.
- Quick save and quick load (user wants it; design: separate file or a slot).
- Common effect id type so `Effect` can be shared (`character-parts.md`), and whether CoK's item model becomes the flat part.
- Sound: reuse the original drivers in the 8086 host or modern synthesis for music.
- Cursor icon: draw COMSPR 15 as the source does or keep the outline.
- G6: what counts as Verified without the real game running.

## D. Not applicable or already covered (skip)

Joystick routines (D7), `copyprot` `Decode` (done as `CopyProtectionSession`; mark in CSV in A0), per-adapter blit and render routines if C is answered as suggested.

## E. Found by the loop

- [ ] E1 `CampMenuTests.AppraisingAGemSellsItForSteel` failed once in four runs (2026-12-23) with no related change; it likely uses an unseeded random. Make it deterministic.
