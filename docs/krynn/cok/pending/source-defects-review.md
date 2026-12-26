# Source defects: review list (decision A10)

Related: [Milestone 1 completion checklist](./cok-completion.md),
[port defects review](./port-defects-review.md), `CLAUDE.md` (the
`// SOURCE DEFECT:` rule).

Every `// SOURCE DEFECT:` comment in the code marks a bug or quirk in the
original Pascal source. `CLAUDE.md` says the port keeps each one, and fixes it
only on your explicit instruction. The exception is a difference C# forces,
such as reading freed or uninitialized memory. This list has all 176 comment
blocks, in 80 files, generated from the code on 2026-12-20, so you can say which
to fix.

**Draft status.** Claude grouped and proposed from the comment text, without
re-reading the Pascal source. The comments say a few are inferred rather than
observed. Corrections welcome.

## Reconciled with the shared combat code (2026-12-26)

92 rows cited files that no longer exist and were taken out of the tables
below. Row numbers are unchanged, and the counts in the headings and above are
those of the original list. The removed text is in git history.

Removing a row does not mean the Pascal defect is handled differently now: the
quirk may live on in the shared code under a new comment, or a later combat
decision (MG, CB, EH) may have replaced it. Removed rows: 0, 10, 12, 13, 14, 16, 17, 18, 20, 21, 22, 23, 24, 25, 26, 27, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56, 57, 58, 59, 60, 61, 62, 63, 64, 65, 66, 67, 68, 69, 70, 71, 72, 73, 75, 79, 80, 81, 82, 83, 84, 85, 86, 87, 88, 89, 90, 91, 92, 93, 94, 95, 96, 97, 98, 146, 149, 150, 152, 153, 154, 155, 156, 157, 158, 159.

## How to answer

Per group or per number. Examples: "fix 9, 8 and 102", "keep everything in
Number overflow", "implement all empty spells". Anything you do not mention
stays as the source behaves. A fix is then recorded in the code comment
("fixed on the user's instruction, date"), as was done for #174, and in the
affected document.

| Proposed | Meaning |
|---|---|
| Keep | Source behavior stays, as `CLAUDE.md` requires by default |
| Suggest fix | I think a player would want it fixed; your decision |
| Decide | A fix is a new feature or has several possible shapes |
| Forced | C# cannot reproduce it; no decision |
| Avoided | The source hangs or crashes; the port does not |
| Done | Already fixed on your instruction |

Counts by group: Spells and effects that do nothing, or the wrong thing 15, Spells whose source routine is empty 15, Number overflow 16, Character creation and progression 3, Keys, menus and highlights 9, Combat targeting and attack flow 23, Other player-visible differences 18, The source hangs or crashes; the port avoids it 3, No effect in Champions of Krynn 8, Already fixed on your instruction 3, Forced by C# 63.

Another way to decide: Death Knights of Krynn may have fixed some of these.
The `CLAUDE.md` rule says the newer behavior is the default, so I can check the
DKK source for each number you care about and report. I have not done that. It is a task in group B9 of the
[completion checklist](./cok-completion.md) (added 2026-12-20).


## Spells and effects that do nothing, or the wrong thing (15)

Player-visible. Each is a spell or effect that works differently from what its name or description says.

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 107 | `CampSpellHandlerDispatcher.cs:720` | Source defect: the original routine has no effect. | Decide |

## Spells whose source routine is empty (15)

Each spell is cast and spent with no effect in the source. Fixing means designing the spell, which is a new feature, so I list them as a decision. I did not check which of them a Champions of Krynn character can reach.

| # | Location | What differs | Proposed |
|---:|---|---|---|

## Number overflow (a Pascal Byte wraps) (16)

The source stores a value in one byte, so large values wrap. Most need large numbers to show: hit points over 250, damage over 255, round 241 or later.

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 19 | `AttackRules.cs:184` | Source defect: hpCur + 5 is passed as a Byte, so a defender with 251 or more hit points takes the wrapped 0-4 damage. | Keep |
| 29 | `Krynn.Core/Combat/Effects/DamageEffects.cs` | Source defect: currentDamage is a Byte, so twice the damage wraps. | Keep |
| 76 | `NpcTreasureShareService.cs:46` | Source defect: postcbt.pas stores this LongInt quotient in a Byte. | Keep |
| 108 | `CampSpellPreparation.cs:38` | Source defect: the level totals are bytes and wrap at 256. | Keep |
| 109 | `DispelMagicRules.cs:18` | Source defect: spellTemp1 is a Byte in gdvars.pas. | Keep |
| 129 | `EclCombatEncounterFactory.cs:93` | Source defect: eclvm.pas:259-260 stores the Word product back in the Byte hpCur/hpMax, so on level 5 a record with more than 170 hit points wraps (255 becomes 382, stored as 126). Kept. | Keep |

## Character creation and progression (3)

Player-visible at character creation.

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 8 | `CharacterTrainingService.cs:156` | Source defect: Pascal reuses the terminal loop's suborder and level while scanning eligible classes, rather than each class. | Suggest fix |
| 9 | `StartingAbilityRules.cs:151` | Source defect: Pascal checks its race-menu loop variable while applying racial roll modifiers, so no racial modifier is applied here. | Suggest fix |
| 102 | `StartingMoneyService.cs:51` | Source defect: chargen.pas:774 tests the class loop's counter, which is always Knight (7) once the loop ends, so the per-class average and the multiplication by five never run. | Suggest fix |

## Keys, menus and highlights (9)

Stray hotkeys and wrong menu highlights.

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 161 | `EclHorizontalMenu.cs:197` | upper-cased as a hotkey. Source defect: adding 32 to a digit makes it a capital letter ('0'..'9' become 'P'..'Y'), which MenuHorizontal then treats as the start of another option. | Keep |
| 165 | `LockedDoorMenuSession.cs:110` | Source defect: explore.pas, lines 495-499 and 516-520 test the choice without extendedKey, and MenuHorizontal returns an extended key's scan code as the choice (menucore.pas, line 265). Down (80) is 'P' and F8 (66) is 'B', so they run Pick and Bash even when those are not on the menu. Left (75, 'K') only moves the highlight, … | Fixed (user override: extended keys run no door action) |
| 167 | `MapMainMenuSession.cs:324` | Source defect: explore.pas, line 468 returns the scan code, and eclvm.pas:GameLoop, line 2107 tests UpCase(cmd) = 'E', so an extended key whose scan code is 69 or 101 ('E', 'e'; Ctrl-F8 is 101) here is taken for Encamp. Choice keeps the scan code so the host can repeat that test. | Keep |
| 168 | `LabeledVerticalMenu.cs:63` | Source defect: with idx 0 and a level heading as member 0, the step back lands on the heading and SkipLabels wraps upward to the page's last line, so the highlight starts on the last visible spell, not the first. | Keep |
| 169 | `MenuHorizontalInput.cs:131` | Source defect: menucore.pas, line 418 turns '\' into the character '7' (55) and returns it as an extended key, where the digit '7' is reinterpreted as Home (71). No caller tests scan code 55, so '\' acts as an unknown extended key. | Keep |

## Combat targeting and attack flow (23)

Player-visible in combat, usually in unusual situations.

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 15 | `ChampionsComputerSpells.FindCureTarget` | Source defect (cbtacts.pas:1030, cbtmap.pas:558-559, magic.pas:1500-1502): a body under a stinking cloud lies on cloud terrain, so FindCureTarget skips it until the cloud clears (see CombatTerrainState.MarkCorpse). Kept as in the source. | Keep |
| 74 | `CombatTerrainState.cs:64` | Source defect (cbtmap.pas:558-559, magic.pas:1500-1502): a body under a cloud, downed inside one or covered by one cast later, lies on cloud terrain (30), not the corpse (31). ManualAimCursor (cbtacts.pas:1648-1653) and FindCureTarget (cbtacts.pas:1030-1037) find bodies only on corpse terrain, so the body cannot be aimed at or … | Keep |
| 78 | `PostCombatLoot.cs:45` | Source defect: the walk stops only at the last thrown copy, so when more than one weapon was thrown away the earlier copies earn experience for their pluses and the last one does not. | Keep |
| 151 | `CombatMovingIconAnimation.cs:118` | Source defect: the walk back (lines 1193-1226) stops on step k without counting it, leaving the icon at path point k + 1, but the next pass applies step k again. The one-step slip can carry the icon out of view once more; the walk back then rebuilds the same state and the original loops forever (e.g. (16,4) to (0,0) from view … | Keep |

## Other player-visible differences (18)

Camp, items, shops, temples, scripts and the overland.

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 2 | `CampSession.cs:213` | Source defect: gametime.pas:112 converts only units above minutes, so a span of ticks (unit 0) ages effects as that many minutes, not tenths of a minute. | Keep |
| 5 | `RestTime.cs:167` | Source defect: ValidateClock steps the top-border ornaments whenever any clock's hours carry, so normalizing the rest time advances them without game time passing. | Keep |
| 6 | `RuleBookPromptSession.cs:44` | Source defect: camp.pas:144 Random(25) + 1 never reaches the gdconsts.pas:222-235 journal questions 26-39, so the journal label of camp.pas:160-162 is never shown. | Suggest fix |
| 7 | `Character.cs:275` | Source defect: when the second effect runs out, the walk resumes at the head (lines 140-141), which loses the step again. The source's effFlags entry: whether a timed effect remains. | Keep |
| 99 | `SpiritualHammerService.cs:73` | Source defect: the Pascal search advances past the newly appended hammer, so item is nil at the ready check. | Keep |
| 100 | `EquipmentItemEffect.cs:62` | Source defect (viewchar.pas:596-609): RecalcAbility (fxengine.pas:825-885) also reads kind 2 (Dexterity), 6 (Constitution and Charisma), 8 (the ability its effect names), 10 (Dexterity), 12 (Intelligence) and 13 (Strength and Intelligence), but readying or unreadying such an item recalculates none of them, and UseItemMenu's … | Keep |
| 101 | `ItemAppraisalService.cs:95` | Source defect: a kept gem/jewel is lost when the original item-list head is nil. | Keep |
| 105 | `CampCastCommand.cs:112` | Source defect: the charge or scroll spell is lost with no effect. | Suggest fix |
| 106 | `CampScribeCommand.cs:77` | Source defect: camp.pas:575-586 does not check the item type, so a non-scroll whose charges, effect or special byte equals the spell ID gets its $80 bit set. Preserved as in the source. | Keep |
| 110 | `EffectHandlerDispatcher.cs:33` | Source defect (effhndlr.pas:2086-2097): EffDisruption ignores the removed flag, so unreadying a Mace of Disruption in combat (viewchar.pas:598-602) tests the wielder's current or last target and, when it is undead with a nonzero levelUndead, kills it with 'is disrupted'; otherwise it doubles the scratch currentDamage. … | Keep |
| 132 | `EclMonsterDisplay.cs:133` | Source defect: line 412 tests GDVars.monsterPictureCount, which nothing in the source assigns (gdvars.pas, line 218), so Turbo Pascal's zero fill makes the encounter menu never show the close-up; it comes only from SETUP MONSTER and APPROACH. Fixed on the user's instruction: pictures always display, so the encounter menu always … | Keep |
| 134 | `EclPartyEventHandler.cs:257` | Source defect: eclvm.pas, lines 1660-1663 still run, so the current member gets the NPC's morale as its NPC byte (making a player character an NPC) and is recalculated. | Suggest fix |
| 136 | `EclSavedCharacter.cs:63` | Source defect: eclvm.pas, lines 60 and 2043 assign savedChar without checking that it is still in the party. A member removed after the save (chargen.pas:RemoveCreature frees the record, lines 1242-1267; LOAD CHARACTER's removal, eclvm.pas, lines 199-201, clears only restoreChar, which line 2043 does not test) leaves curChar … | Keep |
| 160 | `PostCombatScreenSession.cs:197` | Source defect: postcbt.pas:684-692 does not free GDVars.treasureItems on this path (lines 677-683 do on the other), so ECL treasure pending before the fight stays | Keep |
| 163 | `ExplorationSession.cs:1408` | Source defect: eclvm.pas:EnterCamp (lines 1769-1785) does not test partyDefeated after preCampCheck, so a party killed in a pre-camp combat is still shown Camp.CampMainMenu before GameLoop (line 2107) sees the defeat. | Suggest fix |
| 164 | `ExplorationSession.cs:2430` | Source defect: eclvm.pas:2130-2137 with explore.pas:294-295. On the overland, MovePartyWilderness overwrites prevX/prevY with the overland position it left, so line 2136 compares the 3D map's mapState with that: the step sound plays whenever they differ, whether or not the party moved (also at the map's edge), and never with … | Keep |
| 170 | `ShopScreenSession.cs:278` | shop.pas:ShopMainMenu, lines 245-247. Source defect: the temple prints its priest's notice (temple.pas, lines 450-451) and then clears the window to print the question (lines 452-453, clearFirst True), so the notice is never left on screen; it is null here. | Keep |
| 175 | `TextWindowFlow.cs:119` | Source defect: textrend.pas:386-389 means to print a word that fits but for its trailing space without it, but the test for "= lrCol" sits under "> lrCol" (line 385) and is never true, so such a word always wraps. Kept as dead code here too. | Keep |

## The source hangs or crashes; the port avoids it (3)

The port does not reproduce a hang or a division by zero. Keep it that way unless you say otherwise.

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 77 | `PostCombatExperienceCalculator.cs:67` | Source defect (postcbt.pas:107): a battle won with every standing member animated divides by zero (runtime error | Avoided |
| 140 | `EclVirtualMachine.cs:192` | Source defect: eclvm.pas:EclProtection, lines 1828-1831 is empty: it reads no operands and does not advance GDVars.eclIp, so the interpreter dispatches the same $3C again forever and the game hangs. The port does not advance either, but C# requires stopping rather than spinning without end, so it ends the script with an error. … | Avoided |

## No effect in Champions of Krynn (8)

Dead code, or a value that nothing reads.

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 28 | `Krynn.Core/Combat/Effects/ResistanceEffects.cs` | Source defect: hitsMade[1] is decremented even for a phase-2 hit; hitsMade is never read after RollAttacks resets it, so nothing observable follows. | Keep |
| 131 | `EclEncounterState.cs:20` | Source defect: Champions of Krynn never sets GDVars.duelFlag nonzero. gameinit.pas:166,276 and eclvm.pas:994 only clear it; combatst.pas:777, postcbt.pas:57,177,181,290-319 and eclvm.pas:920 only read it. Every duel branch is unreachable in the original, so duels are not a game feature. The flag and its branches are kept, … | Keep |
| 133 | `EclPartyEventHandler.cs:77` | Source defect: nothing in the Champions of Krynn source sets removeCharPending to True. EclInit (eclmenu.pas, line 271) and the removal itself (eclvm.pas, line 204) only clear it, so the removal at eclvm.pas, lines 199-206 never runs. The port keeps the flag and the removal; nothing in the port sets it either. | Keep |
| 135 | `EclPortraitSlots.cs:15` | (lines 207 and 214). Source defect: portrait.pas:LoadPortraitBufs, line 214 shows it for a missing body too. | Keep |

## Already fixed on your instruction (3)

Recorded so nobody reopens it.

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 147 | `CampScreenSession.cs:556` | Row 0 is the blank node (see the Source defect at Display). | Done |
| 148 | `CampScreenSession.cs:2026` | Source defect: camp.pas:687-691 heads the list with a blank non-title node, and menucore.pas:586-594 starts the highlight on it, drawing a stray white block at the top of the page. Fixed at the user's request: the highlight starts on the first row after the blank node that is not a name. | Done |
| 174 | `GameClock.cs:170` | Source defect: ValidateClock (gametime.pas:169-181) never takes 256 off the year: once the year reaches 256 it stays there, and every later ValidateClock call ages the party again, so the party would age a year per clock check. Fixed on the user's explicit instruction (2026-12-20): the year wraps to 0 and the party is aged … | Done |

## Forced by C#: reads of nil, freed, uninitialized or out-of-range memory (63)

Per CLAUDE.md these are not decisions: C# cannot reproduce them. Each stays as a code note. Listed so you can see them.

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 1 | `CampRestProcess.cs:264` | Source defect: the source keeps scanning the scroll it has just freed; the port moves on to the next item instead of reading freed memory. | Forced |
| 3 | `CampSession.cs:424` | Source defect (effhndlr.pas:1788-1797, 1806-1832): the corpse check and the arena writes read and write the freed combat arena; C# cannot, so nothing else is done. | Forced |
| 4 | `CampSession.cs:506` | Source defect: effhndlr.pas:1362-1364 builds the target list from the combat arena, which CombatDoneCleanup (combat.pas:64-96) has freed; the neighbour damage and 'is stunned' of lines 1366-1377 read that freed memory. C# cannot read it, so outside combat no neighbour is hit. effhndlr.pas:1365 KillCreature(..., GONE, … | Forced |
| 11 | `CombatAiEquipmentService.cs:165` | Source defect (combatai.pas:879): with no pick the source dereferences nil; C# cannot, so nothing is toggled. | Forced |
| 103 | `AbilityEffectSpellService.cs:83` | Source defect: magic.pas:1954, 1959 and fxengine.pas:757-762: when the target's base Strength is already 21 or more, AdjustForNewStrength leaves effStrength unassigned and the effect stores whatever the uninitialized local held. C# requires a defined value, so the port stores StrengthModifier(21, 0) = 121 either way; … | Forced |
| 104 | `AbilityEffectSpellService.cs:172` | Source defect: magic.pas:1526-1537 leaves the die (hd) unassigned when the target has none of those classes, so the spell adds whatever the uninitialized local held. C# requires a defined value: the port refuses the spell for such a target (NoHitDie). | Forced |
| 111 | `EffectHandlerDispatcher.cs:52` | 2044) write through combatAddr^. Source defect: outside combat that pointer is nil or stale; C# has no such pointer, so nothing is written (see SideEffectRemovalHandler). - 40 EffClearStinkingCloud (effhndlr.pas:1138-1160) exits on the empty cloud list CombatDoneCleanup leaves (combat.pas:71-75). - 117 EffDisruption does … | Forced |
| 112 | `EffectHandlerDispatcher.cs:157` | Source defect (effhndlr.pas:2070, 2079): 114 and 115 read combatAddr^.target, which outside combat is a stale or nil pointer; C# has no such pointer, and the only write is to currentDamage, so the port skips the read. Effects no shipped item grants, whose handlers ignore the removed flag and write only per-attack scratch … | Forced |
| 113 | `EffectHandlerDispatcher.cs:213` | Source defect (those that read combatAddr^.target, curChar or spellTbl[currentSpell]): outside combat these are nil, stale or out-of-range reads; C# has none, and the only writes are scratch, so the port skips them. EffConSpellSave also leaves bonus uninitialized for a Constitution outside 4..20. Outside combat (the character … | Forced |
| 114 | `EffectHandlerDispatcher.cs:232` | combatAddr^.target, nil or stale outside combat. Source defect. - 117: see above. Not covered here: effects whose handler rolls dice, prints a message, changes armor class, movement or morale scratch, or adds, removes or damages anything. They stay HandlerIncomplete, and CombatSession.ApplyItemRemovalOuterLayer runs every one … | Forced |
| 115 | `EffectModifierService.cs:348` | Source defect: effhndlr.pas:1907-1919 EffConSpellSave leaves the local `bonus` uninitialized (case has no else) when Constitution is below 4 or above 20. C# requires a defined value, so this returns 0. | Forced |
| 116 | `NoncombatAcidPoolList.cs:13` | Source defect (effhndlr.pas:1541-1572): a noncombat node's cell comes from combatAddr^ and its terrain from the arena CombatDoneCleanup freed; EffRemoveAcidPool later writes the arena at that cell (effhndlr.pas:1789-1797). C# cannot read or write freed memory, so no cell or terrain is kept and nothing is written. | Forced |
| 117 | `NoncombatHitPointZeroEffects.cs:76` | Source defect (effhndlr.pas:1507-1512): outside combat it is also put in GDVars.explosionQueue, which only ProcessExplodingCreatures reads (fxengine.pas:1106-1140, in combat) and combat start empties (combatst.pas:869) before any read, so the entry is never used; the port keeps no queue outside combat. | Forced |
| 118 | `NoncombatHitPointZeroEffects.cs:94` | Source defect (effhndlr.pas:1477-1479): the rest of the condition reads GDVars.currentSpell, left from the last spell, and CalcDistance(curChar, creature) (charhlp.pas:1393), which builds a target list from combatAddr^ and the arena that CombatDoneCleanup (combat.pas:64-96) has freed. C# cannot read freed memory, so the port … | Forced |
| 119 | `NoncombatHitPointZeroEffects.cs:175` | Source defect (effhndlr.pas:1541-1572): the node's cell comes from combatAddr^ and its terrain from GDVars.arena, which CombatDoneCleanup (combat.pas:64-96) has freed, and line 1572 writes into that arena. C# cannot read or write freed memory, so the port keeps only the owner and instance id (NoncombatAcidPoolList). … | Forced |
| 120 | `NoncombatHitPointZeroEffects.cs:198` | Source defect (effhndlr.pas:1573-1574): ScrollView (cbtmap.pas:386-400) builds the combat view from the freed arena and creature slots; C# cannot read them, so nothing is drawn. | Forced |
| 121 | `NoncombatItemRemoval.cs:39` | printed. Source defect (effhndlr.pas:777, fxengine.pas:274-296): when the item's node is also the first effect 3, the inner RemoveEffect frees it and the outer one unlinks a freed node. C# has no freed node: only another effect 3 is removed. | Forced |
| 122 | `NoncombatItemRemoval.cs:43` | Source defect (effhndlr.pas:780, charhlp.pas:1439-1446): EndActions writes through combatAddr^, nil or stale outside combat; C# cannot write through it, so it is not run. - 13 EffReviveAsMad (effhndlr.pas:860-873): the revival the death | Forced |
| 123 | `NoncombatItemRemoval.cs:47` | path runs (NoncombatHitPointZeroEffects). Source defect (effhndlr.pas:872, fxengine.pas:274-296): RemoveEffect(13, handlerData) frees the node being removed, which the outer RemoveEffect then unlinks; the node is already gone, so no other effect 13 is removed. - 15 EffSlowPoisonHit (effhndlr.pas:879-888): a fresh effect 15 (10 … | Forced |
| 124 | `NoncombatRemovalLayer.cs:28` | Source defect (effhndlr.pas:1023-1025): 'is coughing' is printed when combatAddr^.itemUseAllowed is nonzero, and both writes go through combatAddr^, a nil or stale pointer outside combat; C# has no such pointer, so there is no message. | Forced |
| 125 | `SideEffectRemovalHandler.cs:81` | Source defect: outside combat combatAddr is nil or stale; C# has no such pointer, so nothing is written there. | Forced |
| 126 | `SideEffectRemovalHandler.cs:99` | Source defect (charhlp.pas:1440-1443): outside combat combatAddr is nil or stale, so the source writes through a bad pointer; C# has no such write, so the port runs no combatant step there. EffectHandlerDispatcher.RemovalNeedsOuterLayer flags these ids for the combat layer; NoncombatRemovalNeedsOuterLayer does not. A removal … | Forced |
| 127 | `SpellSlotCalculator.cs:27` | Source defect: camp.pas:243-250 (SpellSlotsRemaining) indexes slots[spellClass, spellLevel], and slots is array[0..3, 1..5] (types.pas:336). Restoration (spell 56) is class 0 but level 7, so the Pascal read runs into the next class's row, and class 4 spells never reach it (magic.pas:485). C# cannot read past the array; the port … | Forced |
| 128 | `SpellSlotCalculator.cs:62` | have no slot row (see the Source defect note in Calculate), which can never be memorized in camp. | Forced |
| 130 | `EclEncounterMenu.cs:163` | Source defect: eclvm.pas:EclEncounter, lines 1280-1307 have no case for a distance above 2, which would show msg uninitialized (first pass) or left from the previous pass. The distance starts at most 2 (eclmenu.pas:MaxMonsterDist, lines 343-368) and only falls, so it cannot happen; C# has no uninitialized string to show, so the … | Forced |
| 137 | `EclSession.cs:98` | Source defect: eclmenu.pas, lines 224 and 233 count past entry 20 for a command with more than 20 string arguments (a VERTICAL or HORIZONTAL MENU of more options) and write past the array, over whatever follows it in memory. C# cannot write past an array, so the port drops those strings. | Forced |
| 138 | `EclSession.cs:118` | Source defect: eclmenu.pas:1079 skips one argument for CLOCK ($34) and ADD NPC ($36), whose commands read two (eclvm.pas:1595, 1656), and the table has no entry for the variable-length VERTICAL MENU ($15), ON GOTO/ON GOSUB ($25/$26) and HORIZONTAL MENU ($2B), which line 1097 steps over as a single byte. The script then runs the … | Forced |
| 139 | `EclSession.cs:191` | Source defect: eclmenu.pas:215-234 reads zone3^ with range checks off (TPC.CFG /$R-), so a skip that runs past $9DFF reads beyond the zone. C# cannot read outside the array; the address is rejected. | Forced |
| 141 | `EclVirtualMachine.cs:445` | Source defect: eclvm.pas:1596-1598 passes any unit byte to AdvanceTime, which indexes the seven-word clock and unitScale with it (gametime.pas:113, 204); a unit above 6 reads and writes past them. C# cannot reproduce that out-of-range access, so the unit is rejected. | Forced |
| 142 | `GbvmMemory.cs:384` | Source defect: eclmenu.pas:762, $35F's branch is empty and returns ReadGbvm's uninitialized result. C# requires a defined value, so it reads 0. | Forced |
| 143 | `GbvmMemory.cs:388` | Source defect: eclmenu.pas:756-763, any other address returns the uninitialized function result. C# requires a defined result; no production script reads one, so the read is rejected. | Forced |
| 144 | `GbvmMemory.cs:407` | Source defect: eclmenu.pas:777, $C059's branch is empty and returns the uninitialized result. C# reads 0. | Forced |
| 145 | `GbvmMemory.cs:410` | Source defect: as above, other addresses return the uninitialized result; C# rejects them. | Forced |
| 162 | `ExplorationBackdropLayout.cs:40` | Source defect: mapview.pas:77-80 does not range-check the word, so above 15 it reads past the 16-entry array. C# cannot; the port keeps the low four bits. | Forced |
| 166 | `MapMainMenuSession.cs:134` | Source defect: explore.pas, lines 312, 420 and 468: with wildOn = 0 the overland branch is skipped and MapMainMenu returns its local choice, which nothing assigned. C# needs a defined value; the port returns NONE (#0), which is not 'E', so GameLoop goes on to vmRun and the overland step. Garbage equal to 'E' or 'e' would have … | Forced |
| 171 | `ShopScreenSession.cs:723` | Source defect: shop.pas:ShopBuyMenu leaves the price unset for a level outside the eight named ones; the port refuses the sale instead of charging an undefined price. | Forced |
| 172 | `TempleHealSession.cs:76` | The highlighted service. Source defect: temple.pas:HealMenu passes its local selectionIndex to MenuVertical uninitialized (lines 362 and 386-387), so the first highlight depends on stack contents; the port starts on the first service. | Forced |
| 173 | `TempleHealSession.cs:224` | 684-685). Source defect: with ten members in a twelve-row window, 'N' moves the page top to -2 (lines 604-606) and the highlight onto a member FindListMember cannot find (nil). The port ignores both keys here. | Forced |
