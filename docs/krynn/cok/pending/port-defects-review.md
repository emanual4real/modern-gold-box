# Port defects: review list for decision A7

Related: [Milestone 1 completion checklist](./cok-completion.md) (decision A7),
`CLAUDE.md` (the `// PORT DEFECT:` rule).

Every `// PORT DEFECT:` comment in the code marks a place where the port behaves
differently from the Pascal source as the player experiences it. This list has
all of them, 180 comment blocks in 63 files, generated from the code on
2026-12-20. Each has a number, a location, the comment's own text (shortened
where long), and a proposed disposition.

**Draft status.** Claude proposed every disposition from the comment text
alone, without re-reading the Pascal source. The proposals are a starting
point. Change any row you disagree with.

## Reconciled with the shared combat code (2026-12-26)

72 rows cited files that no longer exist and were taken out of the tables
below. Row numbers are unchanged, and the counts in the headings and above are
those of the original list. The removed text is in git history.

Status of the removed rows that were proposed as fixes:

| # | Now |
|---:|---|
| 13 | Fixed: runs the whole SpellDispelMagic |
| 14 | Fixed: measures to the combat target |
| 15 | Still open outside a fight: `ScriptAttackRoll.cs` |
| 16 | Fixed: compares 60 - armor class |
| 17 | Not rechecked |
| 18 | Fixed: shared CalcDistance |
| 21 | Fixed: reads FindDamagingWeapon |
| 22 | Fixed: reads FindDamagingWeapon |
| 23 | Fixed: shared CalcDistance |
| 31 | Fixed: the cast picks its own target |
| 32 | Fixed: items cast at once |
| 34 | Fixed 2026-12-21 |
| 37 | Fixed: the explosion queue runs after each turn |
| 38 | Fixed: charges the destination cell |
| 39 | Fixed: the icon leaves the grid |
| 42 | Fixed: condition 6 runs on the shared engine |
| 53 | Fixed: items cast at once |
| 54 | Still open: see combat-spells.md |
| 55 | Fixed: no separate Minor Globe check |
| 58 | Fixed: both effect 15 nodes go |
| 60 | Fixed: the icon leaves the grid |
| 61 | Fixed: runs the whole SpellDispelMagic |
| 65 | Gone with the weapon catalog |
| 66 | Fixed: the yell target is picked first |
| 69 | Fixed: uses BuildTargetList |
| 75 | Still open: `ChampionsEffectEngine.cs` |
| 141 | Gone with the old aim screen |
| 142 | Gone: a fight needs its map |
| 143 | Fixed: turn-start conditions run first |
| 146 | Fixed: 'Abort Spell?' is asked |
| 147 | Fixed: the icon leaves the grid |

The other removed rows described the old code and were not rechecked: 36, 41, 101, 148, 11, 30, 57, 145, 6, 8, 9, 10, 20, 33, 35, 43, 44, 45, 47, 50, 52, 59, 62, 70, 71, 73, 7, 29, 46, 48, 49, 51, 83, 122, 123, 144, 12, 19, 40, 56, 72.

## How to answer

Reply with the dispositions you want, by group or by number. Examples: "accept
all Display and Stale global", "fix 16 first", "move 124 to Fix". Each answer is
then recorded here, and in the affected pending document.

| Disposition | Meaning |
|---|---|
| Fix | Change the port to match the source. Becomes work in group B of the completion checklist |
| Fix (minor) | Same, but low priority |
| Verify wiring | Not a decision: check that the production path never takes the fallback, then close it |
| Accept | Keep the port's behavior; the comment stays and records your decision |
| Display | Keep for now; the presentation work may remove it |
| Internal | No player-visible effect; stays as a code note |
| Decide | Needs your answer |
| Decided | You already decided; the comment cites it |

Counts: Fix 21, Fix (minor) 20, Verify wiring 18, Decide 2, Decided 2, Accept 8, Stale global 25, Display 34, Internal 49.

Items worth looking at first: **37** (a creature queued to
explode may explode a round late or never), **53** (items and scrolls get a
cast delay the source does not give them), **146** (no "Abort Spell?" prompt),
**58** (Neutralize Poison removes too few effects) and **55** (Minor Globe
wrongly stops Enlarge and Reduce).


## Gameplay differences that I propose to fix (21)

| # | Location | What differs | Proposed |
|---:|---|---|---|

## Small differences I propose to fix when the system is next touched (20)

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 24 | `CombatEffectLifecycleService.cs:29` | Port defect (effhndlr.pas:892-895, 1027-1031): the source runs the handlers in effect order, so a cough after Shield replaces Shield's acCur[0]; the port applies Shield's cap after the cough whatever the order. | Fixed 2026-12-25 (C5c) |
| 63 | `CombatTerrainState.cs:91` | Port defect: the source overwrites whatever the cell holds, including a live acid pool (29) or stinking cloud (30). The port keeps those as separate overlays, which still take precedence over the written terrain until they drain or clear. | Fix (minor) |
| 67 | `CombatantState.cs:24` | Port defect: the source has no movement calculation when a combat record is built; BeginRound (cbtacts.pas:238-255) sets it. The port seeds Movement here without condition 18's Haste aging, so the first real trigger still ages and prints 'ages'. | Fix (minor) |
| 68 | `CombatantState.cs:91` | Port defect (effhndlr.pas:1331-1336, fxengine.pas:420, cbtacts.pas:816-817): EffCombatBonus (57) raises acCur only from the creature's own condition 10, and the RecalcStats before a defender's condition 11 (57 is not in it) clears that; the port applies 57's -2 whenever the armor class is read, so it also protects a defender. Blind's +4 … | Fixed 2026-12-25 (C5c) |
| 82 | `CampSpellHandlerDispatcher.cs:1042` | Port defect: fxengine.pas:637-655 AddEffect runs no handler. The camp runs the effect's add handler, as it always has, so what the handler sets (Shield's armor class 57, Friends' Charisma) shows at once instead of at the next recalculation. | Fix (minor) |
| 95 | `SavingThrowService.cs:42` | Port defect: fxengine.pas:589-616 reads the element from a single DamageElement argument instead of GDVars.elementMask, so combined masks are not represented. | Fix (minor) |
| 116 | `EclSavedCharacter.cs:70` | Port defect: the same check keeps the current character when savedChar was nil (an empty party at the save) and members were added since; the source makes curChar nil. | Fix (minor) |
| 139 | `CampScreenSession.cs:3604` | Port defect: the port moves the highlight to the next spell after each scribe; the source keeps it on the spell scribed (camp.pas:547-583, menuIndex is not changed). | Fix (minor) |
| 152 | `PostCombatScreenSession.cs:970` | Port defect: Item does not keep the record's inUse byte (types.pas:22). MenuVertical (menucore.pas:500, 568-591) draws a treasure item whose inUse is set as a label and skips it; here every treasure item is a selectable member. | Fix (minor) |
| 160 | `ExplorationSession.cs:1412` | Port defect: a defeat in the pre-camp script ends camp entry (campEntryPending is cleared in SubmitCombat and SubmitInteraction), so the port goes straight to the defeat handling without the camp menu. | Fix (minor) |

## Skipped without an item catalog, or a similar test-only fallback: confirm the production path always supplies it (18)

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 0 | `CampSession.cs:454` | Port defect: skipped without an item catalog, which leaves the removal incomplete. | Verify wiring |
| 3 | `LoadedCharacterRecalculation.cs:27` | Port defect: skipped without an item catalog; the source always runs RecalcStats. | Verify wiring |
| 25 | `CombatEffectLifecycleService.cs:33` | Port defect (cbtacts.pas:816, magic.pas:858): without an item catalog nothing is recalculated, and the cough is not run again so it does not drop the armor class twice; its 'is coughing' message (effhndlr.pas:1023-1024) is skipped with it. | Fixed 2026-12-25 (C5c) |
| 26 | `CombatEffectLifecycleService.cs:188` | Port defect (effhndlr.pas:1026): RecalcStats runs only when the session has an item catalog; without one the rule starts from the rear armor class the combatant holds, so a second cough drops it again. | Verify wiring |
| 27 | `CombatEffectLifecycleService.cs:223` | Port defect: skipped when the session has no item catalog. | Verify wiring |
| 76 | `SpiritualHammerService.cs:80` | Port defect: skipped when the caller has no item catalog. | Verify wiring |
| 93 | `NoncombatRemovalLayer.cs:24` | (effhndlr.pas:982); Port defect: skipped without an item catalog. - 30 EffCoughing (effhndlr.pas:1026-1031): RecalcStats, then acCur[1] drops by 2 when above 52, else becomes 50, and acCur[0] takes it, as CombatEffectLifecycleService does in combat. | Verify wiring |
| 94 | `NoncombatRemovalLayer.cs:32` | Port defect (effhndlr.pas:1026): without an item catalog the armor class is adjusted from the stored value, not a recalculated one. | Verify wiring |
| 97 | `SavedCharacterAdditionService.cs:62` | Port defect (line 511): RecalcStats is skipped without an item catalog. | Verify wiring |
| 100 | `ExplorationMoveCommandService.cs:47` | Port defect: without a game-time owner (gametime.pas:195-210) only the clock advances: no year aging, ornament steps or effect aging. Production callers pass the camp session. | Verify wiring |
| 106 | `EclPartyEventHandler.cs:21` | Port defect: without it, ADD NPC skips the recalculation. | Verify wiring |
| 113 | `EclPartyEventHandler.cs:387` | Port defect: eclvm.pas:1880. Without an item catalog the item is unreadied without ToggleReadyItem, so a special item's effect is not removed (viewchar.pas:625-628). | Verify wiring |
| 114 | `EclPartyEventHandler.cs:422` | Port defect: eclvm.pas:1663 and 1885 call CharHlp.RecalcStats unconditionally; the port skips it without an item catalog. | Verify wiring |
| 118 | `EclScriptCoordinator.cs:131` | Port defect: without a game-time owner (gametime.pas:195-210) only the clock advances: no year aging, ornament steps or effect aging. Production callers pass the camp session. | Verify wiring |
| 149 | `PostCombatScreenSession.cs:151` | Port defect: postcbt.pas:659 runs RecalcStats unconditionally; the port skips it without an item catalog. | Verify wiring |

## Needs your decision (2)

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 124 | `KrynnGame.cs:Update` | Port defect: in the source the demo reads no keys (gameio.pas:149-150) and ends only with its script; the port lets Escape or Q leave it. | Decided: keep, works from every demo screen (2026-12-20) |

## Already decided by you (2)

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 134 | `CampScreenSession.cs:1644` | Port defect: camp.pas:164 reads the reply with TextRend.readString, where Escape ends the input and submits what was typed as a try (textrend.pas:438). Deliberate (user decision, 2026-12-18): Escape must not submit. It abandons the check and the save, and CampSession.RegisterSave has already reset the save count that camp.pas:1166 resets … | Decided |
| 135 | `CampScreenSession.cs:2130` | Port defect: Pics opens the Pics/Animation toggle menu (camp.pas, lines 941-957). On the user's instruction pictures and animation always display, so the entry is shown but does nothing. GDVars.picturesEnabled and animationsEnabled keep their loaded values so saves round-trip; nothing reads them to skip drawing. | Decided |

## Differences I propose to accept as they are (8)

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 74 | `PostCombatExperienceCalculator.cs:69` | 200). Port defect: the port awards nothing instead of stopping the game. | Accept |
| 96 | `SavedCharacterAdditionService.cs:54` | Port defect: chargen.pas, line 1218 bounds an NPC by the party-size word only, and a player character by the six player characters; the port's party holds at most eight. | Accept |
| 107 | `EclPartyEventHandler.cs:264` | Port defect: saveload.pas, line 585 tests only the party-size word; when it has fallen below the member count the source adds a ninth member. The port's party holds at most eight and adds no one, leaving the NPC byte unchanged. | Accept |
| 115 | `EclPortraitSlots.cs:94` | Port defect: daxio.pas:LoadDax on a missing archive is not modeled; the port treats an unconfigured archive (the game ships no HEAD1 or BODY1) like a missing entry. | Accept |

## Reads a stale or uninitialized Pascal global that the port does not keep; I propose to accept (25)

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 84 | `EffectHandlerDispatcher.cs:147` | Port defect (effhndlr.pas:1887-1895): an effect 89 removal in combat whose node had bit $10 cleared leaves gAttackRoll at -1 until the next attack roll; the port keeps no gAttackRoll global. Nothing can observe the stale value: the only reader that is not preceded by an assignment is EffDisplaced's 'gAttackRoll = 0' test (effhndlr.pas: … | Stale global |
| 85 | `EffectHandlerDispatcher.cs:187` | node's removal leaves nothing to run. Port defect: the -4 that would show between the handler and that recalculation is not kept. - 37 EffBlinking (effhndlr.pas:1116-1122) sets movementFlags[1] and gAttackRoll to -1 when combatAddr^.initiative is 0. CanTarget clears movementFlags[1] before its target-veto trigger reads it … | Stale global |
| 86 | `EffectHandlerDispatcher.cs:193` | 89's (see the Port defect above). - 42 EffSlow (effhndlr.pas:1240-1243) halves moveAttackMultiplier. Every reader sets it first and then triggers MOVE_ATTACK_RATE (cbtacts.pas:223-226, 252-255, 565-578), so a stale value is never read. - 73 EffImmuneBreath (effhndlr.pas:1624-1630) tests GDVars.elementMask for bit $20 and, when set, … | Stale global |
| 87 | `EffectHandlerDispatcher.cs:203` | Port defect: the port keeps no such global; it reads mask 0, the value those resets leave (as CombatAdjacencyEffectService does), so the message that a removal straight after a breath would print is not shown. - 57 EffCombatBonus (effhndlr.pas:1331-1336) adds 2 to gAttackRoll (unobservable, as for 89) and to acCur[0] and acCur[1], which … | Stale global |
| 88 | `EffectHandlerDispatcher.cs:211` | (EffectModifierService.cs:73-74). Port defect: the +2 that would show between the handler and that recalculation is not kept. | Stale global |
| 91 | `NoncombatItemRemoval.cs:61` | the node being freed. Port defect (effhndlr.pas:1006): the source also tests the stale currentSpell and multiTarget; the port treats no spell as in progress. - 71 EffReflectSpell (effhndlr.pas:1579-1597): RollDice(1, 10), and | Stale global |
| 92 | `NoncombatItemRemoval.cs:65` | a 1 prints 'reflects the spell'. Port defect (effhndlr.pas: 1581-1582): the source tests spellTbl[currentSpell].area, stale outside a spell (an area above 14 reflects on any roll); the port | Stale global |

## Presentation differences (message windows, animations, highlights, layout); accept for now, revisit with the presentation work (34)

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 1 | `CampSession.cs:597` | Port defect: for a creature already dead, stoned or gone, fxengine.pas:248-249 skips the pause and the window clear of fxengine.pas:258-259; here every message is shown for the same pause. CreatureDowned outside combat (fxengine.pas:256-257, cbtmap.pas:529-531) plays soundIds[1] and pauses, for a creature still out of play and not … | Display |
| 81 | `CampSpellHandlerDispatcher.cs:835` | Port defect: each RemoveEffectWithMessage (fxengine.pas:706-716) that finds its effect prints 'is Cured', so a target with both effect 34 and effect 43 prints it twice; the camp port prints it once. CombatSpellEffectDispatcher.DispatchCureDisease prints each. | Display |
| 120 | `KrynnGame.cs:523` | Port defect: an interrupted camp ends inside a sub-menu (rest, fix, magic) whose shared horizontalChoice the port does not track, so the map keeps its highlight (camp.pas:1137-1197). | Display |
| 121 | `MonoGameCamp.cs:782` | Port defect: a cast's or scribe's outcome is a status line here, where the source prints creature messages and bottom lines (camp.pas:304, 553-583, magic.pas). The spell list fills rows 5-22 (18 rows, magic.pas:523), so the line goes below it, not over it. | Display |
| 127 | `MonoGamePresentationHelpers.cs:170` | Port defect: charhlp.pas:552-557 puts an AC of -100 or below (acCur 160 and up) at column 32, ending in column 35; the port ends every AC in column 34. | Display |
| 131 | `CampPictureLoadSounds.cs:20` | Port defect: portrait.pas:122 skips the load, and its sounds, when PIC 59 is already the loaded animation (GDVars.picArcName/picArcId, for example a second camp straight after one whose earlier picture was not a PIC). The port does not track the loaded animation, so the pair is always sent. | Display |
| 132 | `CampPictureLoadSounds.cs:34` | Port defect: camp.pas:1143-1144 saves GDVars.picArcName, the last animation loaded, which stays set after the picture leaves the screen; the caller can only report whether exploration still shows a PICTURE (eclvm.pas:361, eclmenu.pas:416, charhlp.pas:1556), so a PIC loaded and then cleared before camp sends nothing here. | Display |
| 133 | `CampScreenSession.cs:284` | Port defect: LoadAnimation keeps the frame of a picture already loaded (portrait.pas:122); the port does not track the loaded picture (see CampPictureLoadSounds), so every camp starts on the first frame. | Display |
| 136 | `CampScreenSession.cs:2264` | Port defect: in camp, camp.pas:277 prints the reason with PrintCreatureMessage (name, text, PauseOnly); the camp menu shows it as a status line instead. The map's cast hands it to the map as a creature message. | Display |
| 137 | `CampScreenSession.cs:2287` | Port defect: in camp, camp.pas:304 prints 'has no spells memorized' with PrintCreatureMessage; the camp menu shows a status line instead. | Display |
| 138 | `CampScreenSession.cs:2437` | Port defect: the source's messages are 'Can''t save. No room on this disk.' and 'Unexpected error during save: ' with the DOS error code (saveload.pas:774, 785); the port shows the .NET error, which has no DOS code. | Display |
| 140 | `CharacterViewSession.cs:839` | Port defect: the source prints each handler message in the creature message window with a pause (effhndlr.pas:775-779, 868, 1008-1010, 1588; charhlp.pas:973-994); the view shows them as one status line. | Display |
| 151 | `PostCombatScreenSession.cs:210` | Port defect (postcbt.pas:649): the source prints these before the results are worked out and over the combat screen; the port shows them over the first post-combat screen, taking no input until they have passed. | Display |
| 153 | `EclEncounterMessageWindow.cs:86` | Port defect: the screens type SceneText from its start whenever it changes, so the characters left from the earlier text are retyped with the message; the source types only the message (textrend.pas:PrintCharInWindow, lines 344-352). A row the message starts with a space (the source skips leading spaces only after a wrap, lines 354-358, … | Display |
| 154 | `ExplorationEclEventHandler.cs:204` | Port defect: eclvm.pas:367-368 redraws only when eclGraphics or spriteShown is set; the port clears the picture here whenever the event arrives. | Display |
| 155 | `ExplorationSession.cs:115` | Port defect: the source prints each message while the move, Look or ECL CLOCK (eclvm.pas:1590-1599) is running. Here they are queued and shown once that command returns, before any ECL input it stopped on. A Sound entry keeps the window of the creature message before it (CreatureDowned plays and pauses with the kill message still shown, … | Display |
| 161 | `ExplorationSession.cs:1476` | Port defect: the camp menus' highlight (camp.pas) is not shared with exploration, so the interrupted-camp script starts with the first option where the source keeps what camp left. | Display |
| 162 | `ExplorationSession.cs:1503` | Port defect: the source draws the cursor once (mapcurs.pas:27-37) and a later redraw that draws no cursor hides it; the port keeps it shown (OverlandCursorVisible) until a big picture covers it. | Display |
| 163 | `ExplorationSession.cs:1530` | Port defect: line 74 skips the overland redraw when GDVars.picArcId, the loaded animation, is 9; the port does not track it (see CampPictureLoadSounds), so the redraw always runs. | Display |
| 164 | `ExplorationSession.cs:1533` | Port defect: the source redraws bigPicBuf, the last big picture loaded; the port has one picture slot, so a small picture shown on the overland stays where the source draws the big picture over it. | Display |
| 165 | `ExplorationSession.cs:2036` | Port defect: the combat screen's menus also leave GDVars.horizontalChoice (combat.pas, lines 246 and 258; cbtacts.pas, lines 1843 and 1856); its highlight is not shared, so a menu after combat starts from the first option. | Display |
| 169 | `ExplorationSession.cs:3015` | Port defect: portrait.pas:LoadPortraitBufs, lines 207 and 214 show the message in yellow and wait for a key (textrend.pas:displayAndPause); the port reports it in the status line and goes on. | Display |
| 171 | `ExplorationSession.cs:3078` | Port defect: the clear also drops only the earlier steps' lines; this run's damage lines before it stay in the text. | Display |
| 179 | `TextWindowLayout.cs:83` | Port defect: textrend.pas:385 counts a word's trailing space in the width test and its "= lrCol" fallback (lines 386-389) never runs, so a word ending on the right column before a space wraps there; here it stays on the line. TextWindowFlow follows the source. | Display |

## Internal structure with no player-visible effect; no action (49)

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 2 | `CampSession.cs:625` | Port defect (fxengine.pas:692-693): the port runs those recalculations after the whole list is removed, in list order, where the source runs each inside its own RemoveEffect. The later removals (31-119 in gdconsts.pas:311) change no value RecalcStats reads, so the result is the same. | Internal |
| 4 | `Party.cs:63` | Port defect: AddCharToParty makes the added character current (line 606); Add keeps the current character, and the callers that need the source's choice select it (ADD NPC, the add- character menu; LoadGame selects the head, line 699). | Internal |
| 5 | `Party.cs:67` | Port defect: the order slot (lines 607-619) is not kept: the port has no order-numbered icon slots, and combat builds each icon from the character's appearance. | Internal |
| 28 | `CombatEffectLifecycleService.cs:255` | Port defect: the source's removal does not clear the combat target (only the start does, effhndlr.pas:849), and neither does the port. | Internal |
| 64 | `CombatTerrainState.cs:168` | Port defect (shared, CombatSession.ClearBodiesAndRestoreCell): the source keeps zeroed entries at cell (0,0) with terrain 0 (cbtmap.pas:603); the port removes them, so a corpse at (0,0) never reads a zeroed entry's terrain 0. | Internal |
| 77 | `OverlandMovementState.cs:92` | Port defect: eclmenu.pas:689, 693 store any ShortInt in mapState; the port keeps the overland position on the map, as Move does. | Internal |
| 78 | `CampSpellHandlerDispatcher.cs:193` | Port defect: magic.pas:1984-1987 SpellDustOfDisappearance (63) resolves every target in the list; the camp keeps only the caster's side. Party members share one hostile byte in camp, so the two agree there. | Internal |
| 79 | `CampSpellHandlerDispatcher.cs:288` | Port defect: SpellPrayer resolves every target in the list; the camp keeps only the caster's side. Party members share one hostile byte in camp, so the two agree there. | Internal |
| 80 | `CampSpellHandlerDispatcher.cs:316` | Port defect: SpellInvisibility resolves every target in the list; the camp keeps only the caster's side. Party members share one hostile byte in camp, so the two agree there. | Internal |
| 89 | `EffectHandlerDispatcher.cs:285` | Port defect: the source writes the global GDVars.effectScratch.morale (effhndlr.pas:854), the scratch CheckMorale (combatai.pas:677-689) and the movement test (combatai.pas:390) read; the port keeps it per character in Runtime.Morale. CombatEffectConditionService sets its own morale for condition 17. | Internal |
| 90 | `EffectModifierService.cs:146` | Port defect (fxengine.pas:394-397, 464-466): this summary walks every node in effect-list order, so a duplicate resistance halves twice and the order is the list's, not condition 6's or 20's. No combat or ECL path calls it: condition 6 is CombatIncomingDamageEffectService (source order, first node per ID) and condition 20 is … | Internal |
| 98 | `ExplorationGbvmMapWindow.cs:12` | Port defect: eclmenu.pas:ReadGbvm/WriteGbvm (lines 687-695, 767-768) always read and write mapState.x and mapState.y, which on the overland is the 3D map's position; the overland cursor is zone0^.partyX/partyY ($4BC3/$4BC4, explore.pas:294-302). While the overland is the current view the port answers $C04B/$C04C from the overland cursor … | Internal |
| 99 | `ExplorationMapState.cs:45` | Port defect: eclmenu.pas:689, 693 keep any ShortInt in mapState, and only GetMapEvent (view3d.pas:262-273) and GetWallType bring it back onto the map, 16 becoming 0 and -1 becoming 15. The port brings the coordinate onto the map the same way when it is written, so a later read of $C04B/$C04C returns the corrected value. | Internal |
| 102 | `EclEncounterEventHandler.cs:194` | Port defect: monsterDist is a Word; this state keeps a Byte. | Internal |
| 103 | `EclEncounterState.cs:87` | Port defect: distReq is a zone-1 Word (line 1262); this state keeps a Byte. The register written by EclEncounterEventHandler keeps the word, and the distance itself is at most 2. | Internal |
| 104 | `EclMonsterDisplay.cs:73` | Port defect: the source tests the zone-0 VIEW_3D word and the interface state separately (eclmenu.pas, lines 395, 404 and 411); the port has one 3D flag for the exploration session. | Internal |
| 105 | `EclMonsterDisplay.cs:95` | Port defect: LoadAnimation skips a reload of the same archive and id (portrait.pas, line 120); the port's presentation caches by id instead. | Internal |
| 108 | `EclPartyEventHandler.cs:300` | Port defect: CharHlp.DisplayParty (eclvm.pas:1664) is the live roster the screens draw each frame. | Internal |
| 109 | `EclPartyEventHandler.cs:343` | Port defect: chargen.pas, lines 1252 and 1259, free the icon slot, which the port does not have (see DumpCharacter). | Internal |
| 110 | `EclPartyEventHandler.cs:346` | Port defect: line 203, CharHlp.DisplayParty(curChar), is the live roster the screens draw each frame (see DumpCharacter). | Internal |
| 111 | `EclPartyEventHandler.cs:362` | Port defect: chargen.pas, lines 1252 and 1259, MapTiles.FreeIconAnim(orderNumber) frees the member's icon slot (maptiles.pas, lines 90-99). The port has no order-numbered icon slots: combat builds each member's icon from its appearance (MonoGameCombat), so the removed member simply is not drawn, and its decoded pictures stay in the … | Internal |
| 112 | `EclPartyEventHandler.cs:368` | Port defect: eclvm.pas, line 1842, CharHlp.DisplayParty(curChar) draws the roster once; the screens that show the roster draw it from the live party every frame, with Party.Current highlighted (see the charhlp DisplayParty mapping row for the screens that do not draw it yet). | Internal |
| 117 | `EclScriptCodec.cs:234` | Port defect: eclmenu.pas:LoadEclVars, lines 215-238, reads only the type and low byte of any other type and goes on; the codec rejects it. No production script uses one. | Internal |
| 119 | `EclSession.cs:125` | Port defect: eclmenu.pas:215-237 also leaves the skipped arguments in varTypes/varLo/varHi; the port keeps no such shared operand state. Their strings do take gbStrings entries (StringSlots). | Internal |
| 125 | `MonoGameExploration.cs:506` | Port defect: a developer shortcut. explore.pas:MapMainMenu has no quit; the player quits through camp. | Internal |
| 126 | `MonoGameExploration.cs:1634` | Port defect: without 8x8 file 202 (the synthetic map) the symbols are drawn as text: an arrow letter, '#' for a cell with any wall, '.' for an open one. | Internal |
| 128 | `MonoGameTitleMusic.cs:54` | Port defect: each Play creates a new device as well as reloading the driver; real hardware keeps its state between introductions. The drivers' play routines reprogram what they use, so nothing audible differs. | Internal |
| 129 | `CampPictureAnimation.cs:58` | Port defect: menucore.pas:230 subtracts TextRend.GetTicks, the time since midnight, so in the source a menu left open across midnight stops animating until it is called again (SOURCE DEFECT, menucore.pas:215 and 230). The host passes a clock that does not wrap. | Internal |
| 130 | `CampPictureAnimation.cs:63` | Port defect: a frame of duration 0 advances on every pass of the source loop (menucore.pas:227-237), as fast as the machine runs it; here a pass is one host update. | Internal |
| 150 | `PostCombatScreenSession.cs:200` | allocated in the global list. Port defect: the port drops it with this session. | Internal |
| 156 | `ExplorationSession.cs:499` | Port defect: eclvm.pas:GameLoop, line 2101 starts the map menu with extendedMode 0 (the command menu). The session starts in movement mode so that callers driving Execute and ExecuteOverland directly (the tests) can step; a host that shows the map menu calls MapMenu.ResetMovementMode at GameLoop entry, as MonoGameExploration.Start does. | Internal |
| 157 | `ExplorationSession.cs:653` | Port defect: eclmenu.pas:657 stores whatever interfaceState holds; the session knows only OVERLAND and VIEW_3D, so a switch while another interface is up (MAIN_MENU before the first GameLoop pass, gameinit.pas:191, or a shop) records the map's state instead. | Internal |
| 158 | `ExplorationSession.cs:665` | Port defect: eclmenu.pas:655-662 leaves a diagonal overland facing (NE, SE, SW, NW) in mapState.facing for the 3D view; the 3D map holds only the four cardinal facings, so it keeps its own facing then. | Internal |
| 159 | `ExplorationSession.cs:1150` | Port defect: explore.pas:340 compares ParamStr(2) with cmpStr (modeinit.pas:10, an item-name part). The port has no second command-line parameter; DeveloperUnlocked (the host's --developer switch) stands in for a match. | Internal |
| 166 | `ExplorationSession.cs:2041` | Port defect: combatst.pas:CombatStart, lines 823-828 frees the portrait slots as combat begins; the port frees them as the script takes the outcome. Nothing reads them in between. | Internal |
| 167 | `ExplorationSession.cs:2154` | Port defect: the port also frees them as every map command starts (turns, Area, Search, Look, Encamp), where the source keeps them. | Internal |
| 168 | `ExplorationSession.cs:2972` | Port defect: the source draws as each command runs; the port applies one run's requests in this order: view redraw, the ECL picture, then a DisplayMonster close-up. The handler drops a close-up a later PICTURE replaces, so the visible result is the same. | Internal |
| 170 | `ExplorationSession.cs:3045` | Port defect: the exploration picture loader reads ids from 112 up from BIGPIC; the source always loads PIC here. | Internal |
| 172 | `SoundDriverPlayer.cs:125` | Port defect: sounddrv.pas:52-56 silences with ProgramTandyVoices(0) and ProgramSpeakerVoices(0), which load sound 0's idle scripts and set soundId to 0 (sounddrv.asm:905-939); the voices then stop stepping. Here every voice is cleared instead, which sounds the same. | Internal |
| 173 | `SoundDriverPlayer.cs:134` | Port defect: sounddrv.asm:539-543, 577-581, 587-589 and 640-649 clear the speaker gate and attenuate the Tandy channels on the next timer tick after soundId becomes 0; here it happens at once. | Internal |
| 174 | `ResidentSoundDriver.cs:23` | The largest sound a slot holds; see the Port defect in LoadSound. | Internal |
| 175 | `ResidentSoundDriver.cs:58` | Port defect: sndload.pas:63-71 leaves whatever the heap held after the driver's last byte; here the driver's segment is otherwise zero. | Internal |
| 176 | `ResidentSoundDriver.cs:76` | Port defect: sndload.pas:94-95 allocates exactly payloadSize + 16 bytes on the heap, so any chunk up to 65,519 bytes loads; here each slot has a fixed 48 KiB segment and a larger chunk is refused. | Internal |
| 177 | `ResidentSoundDriver.cs:111` | Port defect: InstallTimer and UninstallTimer (sndload.asm:28-77) hook INT 8 and reprogram the PIT; here the caller invokes Tick at TicksPerSecond and the BIOS clock chaining (sndload.asm:118-130) does not exist. Because calls are never concurrent, the re-entry guard inDriverTick (sndload.asm:108-117) is not needed. | Internal |
