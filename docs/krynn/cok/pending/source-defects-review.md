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
| 31 | `CombatEffectConditionService.cs:398` | Source defect (cbtacts.pas:817, magic.pas:859, fxengine.pas:568): protection from evil/good therefore never penalises an attack roll, and Blind only through the armor class it lowers. Kept. | Suggest fix |
| 33 | `CombatIncomingDamageEffectService.cs:36` | Source defect: fxengine.pas:355 CheckSpellResistance resists only while GDVars.currentEffectId <> 0. ResolveSpell deals damage before AddEffectWithMessage sets it (magic.pas:867-871, fxengine.pas:1042), so for a damage-only spell such as Magic Missile the test reads the id the last AddEffectWithMessage left anywhere in the … | Decided 2026-12-25 (EH-10): DKK rule |
| 36 | `CombatSession.cs:860` | Source defect (inferred): EffTransformOnDeath adds effect 60 with onRemove False (effhndlr.pas:1045), so an animated corpse's three minutes run out without the explosion its removal handler causes. | Keep |
| 52 | `CombatSpellCommand.cs:663` | Source defect: cbtacts.pas:1190 masks the low nibble before the shift, so the radius is always 0; Silence's area 31 holds radius 1 in its high nibble ("15' Radius") and never uses it. Fixed by user override (2026-12-21): DKK's radius of 1 (DKK cbtacts.pas:1137). | Fixed |
| 55 | `CombatSpellEffectApplicationService.cs:283` | Source defect: magic.pas:2160-2166 sets the fear state after AddEffectWithMessage without checking whether condition 9 (fxengine.pas:1042-1045: magic resistance, reflection, immunity, Minor Globe) kept effect 111 off, so a creature that "is Unaffected" still runs in terror, with no effect 111 whose removal (onRemove 1) would … | Done (MG-3, 2026-12-25) |
| 56 | `CombatSpellEffectDispatcher.cs:833` | Source defect (magic.pas:1460-1463): the loop tests node^.next before counting node, so the list's last node is never counted. A caster's second cloud while its first is the last node gets number 0 again; effhndlr.pas:1150-1157 then clears the first matching node, so each expiry still clears one of them. | Keep |
| 58 | `CombatSpellEffectDispatcher.cs:962` | Source defect (magic.pas:1635-1637): every pass reads spellTargets[1], so the first target is dispelled once per target in the list and the others keep their effects. | Fixed (user, 2026-12-25): every target is rolled for |
| 63 | `CombatSpellEffectDispatcher.cs:2323` | Source defect (magic.pas:2035, effhndlr.pas:1582-1589): when effect 71 reflects the spell, it rewrites spellTargets, not p or the caster's combat target, so the combat target is still the one poisoned. Kept as in the source: the reflected target that CombatEffectApplicationConditionService returns is not used. Effect 71's … | Suggest fix |
| 65 | `CombatSpellEffectDispatcher.cs:2521` | Source defect (magic.pas:2220): the closing ResolveSpell rolls a second save (spellTbl[86] saveEffect 1, type 4) and, if it fails, adds effect 27 again at caster-level strength with onRemove 1 and "is clumsy", replacing the first node (fxengine.pas:1047-1049). So a target that saved the first roll and was slowed can still … | Keep |
| 79 | `SourceCombatSpellCatalog.cs:549` | Source defect: ApplyEffectToTargets adds effect 11 at plain caster level strength (magic.pas:1165), not hostile * 128 + level as SpellCharmPerson does (magic.pas:1245). EffCharm adds $20 and the old side times 64, then takes the new side from bit 7 (effhndlr.pas:845-847), which a caster level below 32 never sets, so every … | Done (MG-6, 2026-12-25) |
| 80 | `SourceCombatSpellCatalog.cs:557` | Source defect: ApplyEffectToTargets passes onRemove 0 (magic.pas:1166), so EffCharm's removal branch never runs and the creature's side and NPC value are not restored when the charm is removed. | Suggest fix |
| 81 | `SourceCombatSpellCatalog.cs:561` | Source defect: the forced save of the last listed target (magic.pas:1155-1157) drops the pick that took the total over the 2d4 budget (cbtacts.pas:1170-1171), but it drops the last pick however the picks ended: a single pick, or picks ended by leaving the aim menu or by running out of creatures, lose their last target too, so a … | Fixed 2026-12-25 (user), Faerie Fire too |
| 82 | `SourceCombatSpellCatalog.cs:708` | Source defect: spellTbl[100] (gdconsts.pas:903-905) has effect 0, so ResolveSpell (magic.pas:868) adds nothing and prints nothing: the second Bestow Curse is cast and spent to no effect. | Fixed (user, 2026-12-26): DQK's row |
| 83 | `SourceCombatSpellCatalog.cs:724` | Source defect: spellTbl[63] (gdconsts.pas:792-794) gives effect 71, whose handler is EffReflectSpell (effhndlr.pas:2192, 1579-1597), not invisibility (effect 25, which the target veto reads, fxengine.pas:375-377). The targets print "is invisible" but are not invisible; they reflect spells aimed at them instead. Kept as in the … | Suggest fix |
| 107 | `CampSpellHandlerDispatcher.cs:720` | Source defect: the original routine has no effect. | Decide |

## Spells whose source routine is empty (15)

Each spell is cast and spent with no effect in the source. Fixing means designing the spell, which is a new feature, so I list them as a decision. I did not check which of them a Champions of Krynn character can reach.

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 84 | `SourceCombatSpellCatalog.cs:749` | Source defect: magic.pas:1556-1558 SpellAnimateDead has an empty body (spellDispatch 36 and 90, magic.pas:2664, 2718). | Decide |
| 85 | `SourceCombatSpellCatalog.cs:753` | Source defect: magic.pas:1929-1931 SpellRestoration has an empty body. | Decided 2026-12-24 (MG-13): DKK rule |
| 86 | `SourceCombatSpellCatalog.cs:756` | Source defect: magic.pas:2052-2057 SpellCureCriticalWounds has an empty body. | Decided 2026-12-25 (MG-1): DKK code |
| 87 | `SourceCombatSpellCatalog.cs:759` | Source defect: magic.pas:2059 SpellCauseCriticalWounds has an empty body. | Decide |
| 88 | `SourceCombatSpellCatalog.cs:762` | Source defect: magic.pas:2061 SpellDispelEvil has an empty body. | Decide |
| 89 | `SourceCombatSpellCatalog.cs:764` | Source defect: magic.pas:2063 SpellFlameStrike has an empty body. | Decided 2026-12-25 (MG-1): DKK code |
| 90 | `SourceCombatSpellCatalog.cs:766` | Source defect: magic.pas:2072-2077 SpellSlayLiving has an empty body. | Decided 2026-12-25 (MG-1): DKK code |
| 91 | `SourceCombatSpellCatalog.cs:769` | Source defect: magic.pas:2079-2088 SpellEntangle has an empty body. | Decided 2026-12-25 (MG-1): DKK code |
| 92 | `SourceCombatSpellCatalog.cs:772` | Source defect: magic.pas:2090 SpellFaerieFire has an empty body. | Decided 2026-12-25 (MG-1): DKK code, DQK effect |
| 93 | `SourceCombatSpellCatalog.cs:774` | Source defect: magic.pas:2092 SpellInvisibilityToAnimals has an empty body. | Decided 2026-12-25 (MG-1): DKK code |
| 94 | `SourceCombatSpellCatalog.cs:777` | Source defect: magic.pas:2233-2254 SpellCloudkill has an empty body, so no cloud is placed. | Decided 2026-12-25 (MG-1, MG-5): DKK code |
| 95 | `SourceCombatSpellCatalog.cs:780` | Source defect: magic.pas:2256-2265 SpellConeOfCold has an empty body. | Decided 2026-12-25 (MG-1): DKK code |
| 96 | `SourceCombatSpellCatalog.cs:783` | Source defect: magic.pas:2267-2276 SpellFeeblemind has an empty body. | Decided 2026-12-25: DQK rule |
| 97 | `SourceCombatSpellCatalog.cs:786` | Source defect: magic.pas:2293-2304 SpellConeBlast (item spell 98) has an empty body. | Decide |
| 98 | `SourceCombatSpellCatalog.cs:838` | Source defect: magic.pas:2065-2070 SpellRaiseDead has an empty body (spellDispatch 75, magic.pas:2703), so the spell is cast and spent to no effect, in camp too. | Decided 2026-12-25 (MG-1): DKK code |

## Number overflow (a Pascal Byte wraps) (16)

The source stores a value in one byte, so large values wrap. Most need large numbers to show: hit points over 250, damage over 255, round 241 or later.

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 18 | `CombatAttackHost.cs:44` | Source defect: currentDamage is a Pascal Byte. A negative expression wraps before the source's ineffective < 0 test. | Fixed 2026-12-25 (user): 0 in both games |
| 19 | `AttackRules.cs:184` | Source defect: hpCur + 5 is passed as a Byte, so a defender with 251 or more hit points takes the wrapped 0-4 damage. | Keep |
| 21 | `CombatAttackHost.cs:44` | Source defect: currentDamage is a Byte, so the product wraps. | Keep |
| 22 | `CombatAttackHost.cs:266` | Source defect: shownDamage is a Byte parameter; larger damage prints wrapped. | Keep |
| 29 | `Krynn.Core/Combat/Effects/DamageEffects.cs` | Source defect: currentDamage is a Byte, so twice the damage wraps. | Keep |
| 34 | `CombatPoisonTarget.cs:49` | Source defect (effhndlr.pas:1423): a strength that takes saveMod past 127 wraps negative, and fxengine.pas:607 adds it to the Byte saveRoll, so a strong enough Poison Resistance lowers the save (4 + 250 is -2) instead of raising it. Kept. | Keep |
| 35 | `CombatSession.cs:164` | Source defect: the Byte sum wraps once roundNumber passes 240, so an attack in round 242 or later sets a limit below the round number and the battle ends at that round's end. | Suggest fix |
| 37 | `CombatSession.cs:952` | Source defect: the decrement is a Byte Dec with no floor, so a stack smaller than the attacks made wraps. RecalcAttacksLeft caps the attacks by the stack first (cbtacts.pas:579-588), so only a stack of 1 with more than one attack made can reach this; the port wraps too. A single item of quantity 0 is used up by any throw. | Keep |
| 57 | `CombatSpellEffectDispatcher.cs:847` | magic.pas:1468. Source defect: the Byte strength lvl + ownCnt * 16 gives back ownCnt as strength div 16 only while the caster level is below 16, and wraps past 255. | Keep |
| 67 | `CombatSpellEffectDispatcher.cs:2667` | Source defect: RollSavingThrow keeps the total in the Byte saveRoll (gdvars.pas:392, fxengine.pas:607), so with smod -3 and no save bonus a d20 of 2 wraps to 255 and saves. SavingThrowConditionService keeps the wrap. | Keep |
| 69 | `CombatSpellEffectDispatcher.cs:3002` | Source defect: fxengine.pas:1067 keeps hpCur + hp in a Byte, so a sum above 255 wraps before the maximum caps it. | Keep |
| 75 | `LightningPathService.cs:163` | Source defect: magic.pas:1902-1907 never resets spent when a bounce starts a new pass (line 1865 makes a fresh req with distance 0), so the Byte subtraction at line 1902 wraps on the new pass's first stop and the bolt ends there unless that pass has already walked as far as the last one. After a bounce the bolt therefore … | Done (MG-12, 2026-12-25) |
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
| 13 | `CombatAiKey.cs:14` | Alt-M (scan code 50). Source defect: the case also matches an unprefixed '2' (character 50), because the key is tested whether or not the extended-key prefix came first (lines 615-622). | Suggest fix |
| 14 | `CombatAiKey.cs:24` | Alt-X (scan code 45), the victory cheat. Source defect: an unprefixed '-' (character 45) matches too. | Suggest fix |
| 146 | `MonoGameCombat.cs:1848` | Alt-X (45). Source defect: the case ignores the extended-key prefix, so an unprefixed '2' (character 50) toggles magic and '-' (45) tries the cheat. A modifier pressed on its own puts nothing in the keyboard buffer. | Suggest fix |
| 158 | `CombatScreenSession.cs:2873` | Source defect: line 258 sets horizontalChoice to 2 (Use), but MenuVertical resets it to 1 (menucore.pas:649), so the item menu opens with Ready highlighted, not Use. | Keep |
| 161 | `EclHorizontalMenu.cs:197` | upper-cased as a hotkey. Source defect: adding 32 to a digit makes it a capital letter ('0'..'9' become 'P'..'Y'), which MenuHorizontal then treats as the start of another option. | Keep |
| 165 | `LockedDoorMenuSession.cs:110` | Source defect: explore.pas, lines 495-499 and 516-520 test the choice without extendedKey, and MenuHorizontal returns an extended key's scan code as the choice (menucore.pas, line 265). Down (80) is 'P' and F8 (66) is 'B', so they run Pick and Bash even when those are not on the menu. Left (75, 'K') only moves the highlight, … | Fixed (user override: extended keys run no door action) |
| 167 | `MapMainMenuSession.cs:324` | Source defect: explore.pas, line 468 returns the scan code, and eclvm.pas:GameLoop, line 2107 tests UpCase(cmd) = 'E', so an extended key whose scan code is 69 or 101 ('E', 'e'; Ctrl-F8 is 101) here is taken for Encamp. Choice keeps the scan code so the host can repeat that test. | Keep |
| 168 | `LabeledVerticalMenu.cs:63` | Source defect: with idx 0 and a level heading as member 0, the step back lands on the heading and SkipLabels wraps upward to the page's last line, so the highlight starts on the last visible spell, not the first. | Keep |
| 169 | `MenuHorizontalInput.cs:131` | Source defect: menucore.pas, line 418 turns '\' into the character '7' (55) and returns it as an extended key, where the digit '7' is reinterpreted as Home (71). No caller tests scan code 55, so '\' acts as an unknown extended key. | Keep |

## Combat targeting and attack flow (23)

Player-visible in combat, usually in unusual situations.

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 12 | `CombatAiItemSelectionService.cs:59` | Source defect: the priority check and the cast use different spell ids for effects above 56. | Keep |
| 15 | `ChampionsComputerSpells.FindCureTarget` | Source defect (cbtacts.pas:1030, cbtmap.pas:558-559, magic.pas:1500-1502): a body under a stinking cloud lies on cloud terrain, so FindCureTarget skips it until the cloud clears (see CombatTerrainState.MarkCorpse). Kept as in the source. | Keep |
| 16 | `CombatAttackCommand.cs:194` | Source defect: RollAttacks starts at attackPhase, so the first swept target also takes any remaining phase-2 swings; later targets start at phase 1 (line 833). | Keep |
| 27 | `CombatConditionFifteenTargetService.cs:202` | Source defect: walk is not checked for REMOVED again. After a failed revive the next creature in the list is tried at the next cell even when it is not removed, so a living or dead creature can be moved there and set to Okay at full hit points. | Keep |
| 32 | `CombatEncounterCoordinator.cs:634` | reads spell 44 or 52 (effect less 23; the Source defect noted in CombatAiItemSelectionService); every camp-only spell below 57 has aiPriority 0, which its priority bands never accept. | Keep |
| 38 | `CombatSession.cs:1016` | Source defect (cbtacts.pas:1648, cbtmap.pas:558-559, magic.pas:1500-1502): a body under a stinking cloud lies on cloud terrain, so the cursor does not find it until the cloud clears (see MarkCorpse). Kept as in the source. | Keep |
| 40 | `CombatSession.cs:1481` | Source defect: an entry recorded under a stinking cloud or an acid pool holds 30 or 29 (line 556); written back after that cloud or pool has gone, it leaves an ownerless cloud or pool cell. | Keep |
| 41 | `CombatSession.cs:2025` | Source defect: OrderCreatures searches insertion slots 1..64 only, even though the following shift runs across all 72 slots. | Keep |
| 53 | `CombatSpellConeTargetCollector.cs:105` | Source defect: the three-cell area list overwrites the line list but does not clear entries beyond its length. | Keep |
| 54 | `CombatSpellConeTargetCollector.cs:169` | Source defect: found remains true, so every later main-line creature is skipped after the first repeated footprint. | Keep |
| 60 | `CombatSpellEffectDispatcher.cs:1081` | Source defect (magic.pas:1620-1622): the earlier-class mage levels count when EarlierClassActive(curChar) is true, the caster's dual-class state rather than the cloud owner's. spellTemp2 is a Byte. | Keep |
| 68 | `CombatSpellEffectDispatcher.cs:2844` | Source defect: line 2142's locOk is never checked, so a rejected cell still prints 'teleports'. The caster's position stays at that cell (cbtmap.pas:590-591). | Keep |
| 70 | `CombatSpellTargetSelection.cs:64` | Source defect: with no separate pick, line 1246 reads the cell of spellTargets[0], the entry before the first target; the cast is refused then, so the port keeps the caster's cell. | Keep |
| 71 | `CombatSpellTargetSelection.cs:251` | Lines 1231-1234. Source defect: the message is chosen by whether the pick is the caster, not by why it was refused, so the caster picked a second time for any spell gets 'Cannot target yourself'. | Keep |
| 74 | `CombatTerrainState.cs:64` | Source defect (cbtmap.pas:558-559, magic.pas:1500-1502): a body under a cloud, downed inside one or covered by one cast later, lies on cloud terrain (30), not the corpse (31). ManualAimCursor (cbtacts.pas:1648-1653) and FindCureTarget (cbtacts.pas:1030-1037) find bodies only on corpse terrain, so the body cannot be aimed at or … | Keep |
| 78 | `PostCombatLoot.cs:45` | Source defect: the walk stops only at the last thrown copy, so when more than one weapon was thrown away the earlier copies earn experience for their pluses and the last one does not. | Keep |
| 151 | `CombatMovingIconAnimation.cs:118` | Source defect: the walk back (lines 1193-1226) stops on step k without counting it, leaving the icon at path point k + 1, but the next pass applies step k again. The one-step slip can carry the icon out of view once more; the walk back then rebuilds the same state and the original loops forever (e.g. (16,4) to (0,0) from view … | Keep |
| 152 | `CombatScreenSession.cs:346` | duplicate-check Source defect on CombatSession.CreatureDowned), so the latest body over other terrain is preferred. | Keep |
| 153 | `CombatScreenSession.cs:1031` | Source defect: 'valid' belongs to the cell the cursor was left on (Escape on a valid cell, or Exit, shown only on an invalid one), but Target then confirms the cell the cursor started from (lines 1713-1714, 1858-1860). | Keep |
| 155 | `CombatScreenSession.cs:1912` | Source defect: AimTargetMenu never reads its attackGate, so Dimension Door (83, creatureOk 0, line 1070) is offered Target on a creature's cell from the list, which ManualAimCursor refuses (lines 1662-1664). | Keep |
| 156 | `CombatScreenSession.cs:1994` | Source defect: the walk ends at the target's upper-left cell, so an aimer beside the far side of a large icon is two or more cells away and is not offered Target with a melee weapon. | Keep |
| 157 | `CombatScreenSession.cs:2287` | the adjacent enemies, so it is not swept (see the Source defect in CombatSweepRules). ConfirmAttackTarget tries it whatever is readied, a launcher that cannot be thrown included, and with no weapon at all; SweepAttack itself exits unless the target is at distance 1 (cbtacts.pas:621-622). | Keep |
| 159 | `CombatScreenSession.cs:3155` | Source defect: the weighted spell (Faerie Fire 79, Charm Monsters 81) is then spent on no target; the separate picks refuse such a cast (line 1244). | Keep |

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
| 25 | `CombatConditionFifteenTargetService.cs:173` | Source defect: Inc(dir) (line 1710) is inside the on-arena test (line 1695), so a direction off the arena is tried again forever and the game hangs. The port goes on to the next direction. | Avoided |
| 77 | `PostCombatExperienceCalculator.cs:67` | Source defect (postcbt.pas:107): a battle won with every standing member animated divides by zero (runtime error | Avoided |
| 140 | `EclVirtualMachine.cs:192` | Source defect: eclvm.pas:EclProtection, lines 1828-1831 is empty: it reads no operands and does not advance GDVars.eclIp, so the interpreter dispatches the same $3C again forever and the game hangs. The port does not advance either, but C# requires stopping rather than spinning without end, so it ends the script with an error. … | Avoided |

## No effect in Champions of Krynn (8)

Dead code, or a value that nothing reads.

| # | Location | What differs | Proposed |
|---:|---|---|---|
| 28 | `Krynn.Core/Combat/Effects/ResistanceEffects.cs` | Source defect: hitsMade[1] is decremented even for a phase-2 hit; hitsMade is never read after RollAttacks resets it, so nothing observable follows. | Keep |
| 62 | `CombatSpellEffectDispatcher.cs:2320` | Source defect (magic.pas:2029, 2037): the local source is never set before it is passed as the handler's data. EffPoisonAttack does not read it, so nothing depends on it. | Keep |
| 73 | `CombatTerrainEffectService.cs:138` | Source defect (fxengine.pas:528-530): the cough handler is passed eff, left by the failed effect-99 search (nil), not eff2. EffCoughing does not read its handler data, so nothing depends on it. | Keep |
| 131 | `EclEncounterState.cs:20` | Source defect: Champions of Krynn never sets GDVars.duelFlag nonzero. gameinit.pas:166,276 and eclvm.pas:994 only clear it; combatst.pas:777, postcbt.pas:57,177,181,290-319 and eclvm.pas:920 only read it. Every duel branch is unreachable in the original, so duels are not a game feature. The flag and its branches are kept, … | Keep |
| 133 | `EclPartyEventHandler.cs:77` | Source defect: nothing in the Champions of Krynn source sets removeCharPending to True. EclInit (eclmenu.pas, line 271) and the removal itself (eclvm.pas, line 204) only clear it, so the removal at eclvm.pas, lines 199-206 never runs. The port keeps the flag and the removal; nothing in the port sets it either. | Keep |
| 135 | `EclPortraitSlots.cs:15` | (lines 207 and 214). Source defect: portrait.pas:LoadPortraitBufs, line 214 shows it for a missing body too. | Keep |
| 149 | `CombatAttackMessageBuilder.cs:518` | Source defect: line 783 passes LightGreen (10) as the panel row; it lands on row 10, where the messages start anyway. | Keep |
| 154 | `CombatScreenSession.cs:1271` | Source defect: duelFlag is never set nonzero in the source (see EclEncounterState.Duel), so combat here is never a duel. | Keep |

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
| 0 | `CampFixCommand.cs:84` | Source defect: camp.pas:1034-1077 never initializes healingMinutes; C# requires a defined start, so 0 is used. | Forced |
| 1 | `CampRestProcess.cs:264` | Source defect: the source keeps scanning the scroll it has just freed; the port moves on to the next item instead of reading freed memory. | Forced |
| 3 | `CampSession.cs:424` | Source defect (effhndlr.pas:1788-1797, 1806-1832): the corpse check and the arena writes read and write the freed combat arena; C# cannot, so nothing else is done. | Forced |
| 4 | `CampSession.cs:506` | Source defect: effhndlr.pas:1362-1364 builds the target list from the combat arena, which CombatDoneCleanup (combat.pas:64-96) has freed; the neighbour damage and 'is stunned' of lines 1366-1377 read that freed memory. C# cannot read it, so outside combat no neighbour is hit. effhndlr.pas:1365 KillCreature(..., GONE, … | Forced |
| 10 | `CombatAddEffectWithMessageService.cs:36` | Source defect (effhndlr.pas:1582-1583, charhlp.pas:1468-1516): with currentSpell 0, EffReflectSpell reads spellTbl[0].area and CheckSpellResistance's GetCasterLevel reads spellTbl[0].castClass, both outside spellTbl[1..107] (gdconsts.pas:605). C# requires a defined value, so the port reads a zeroed record: area 0 (a d10 roll of … | Forced |
| 11 | `CombatAiEquipmentService.cs:165` | Source defect (combatai.pas:879): with no pick the source dereferences nil; C# cannot, so nothing is toggled. | Forced |
| 17 | `CombatAttackCommand.cs:392` | Source defect: the source reads equipped[0]^.itemType without a nil check, so an attacker with no primary weapon reads through a nil pointer; the port treats that (an unarmed profile, no item type) as no second missile. | Forced |
| 20 | `CombatAttackHost.cs:359` | Source defect (effhndlr.pas:787-792): with no readied weapon the local itemPlus is never set and holds whatever the stack held. C# has no uninitialized locals, so the port reads 0. | Forced |
| 23 | `CombatConditionFifteenTargetService.cs:125` | Source defect: line 1678 reads target^.hostile through nil when the last creature of the list was a target. What follows depends on the bytes at 0000:0000: done with the creature as the target, or one search round around the cell CombatCellX/Y(nil) reads before that. The port takes the first. | Forced |
| 24 | `CombatConditionFifteenTargetService.cs:156` | Source defect: with no creature of the other side, lines 1689-1690 search around CombatCellX/Y(nil), a cell read from whatever slot the nil record gives. The port skips that round; the next one searches around the creature. | Forced |
| 26 | `CombatConditionFifteenTargetService.cs:194` | Source defect: after a failed revive of the last creature in the list, walk is nil but the search goes on (line 1711), and the next empty terrain-23 cell writes arenaLoc[CombatSlot(nil)] (lines 1698-1701). The port stops here. | Forced |
| 30 | `CombatEffectConditionService.cs:352` | Source defect (effhndlr.pas:999-1000): no nil check on that target. C# cannot read through null, so the attack's defender stands in. | Forced |
| 39 | `CombatSession.cs:1418` | Source defect: gdconsts.pas:555 declares iconDelta[1..4], and GetIconTileDelta (cbtmap.pas:156-160) indexes it with this size unchecked, so a size of 5-127 reads past the table. The shipped MON*CHA.DAX records hold only 0x01 and 0x82-0x84, where both masks agree. The port rejects the size before it changes any state. | Forced |
| 42 | `CombatSession.cs:2250` | Source defect (effhndlr.pas:2090): target is read with no nil check; a wielder that never had a target reads a stale pointer. C# has none, so no target means nothing happens. | Forced |
| 43 | `CombatSession.cs:2329` | Source defect (effhndlr.pas:692): target is read with no nil check; a wielder that never had a target reads a stale pointer. C# has none, so no target means nothing happens. | Forced |
| 44 | `CombatSession.cs:2348` | Source defect (effhndlr.pas:1418): target is read with no nil check; a wielder that never had a target reads a stale pointer. C# has none, so no target means nothing happens. | Forced |
| 45 | `CombatSession.cs:2369` | Source defect (effhndlr.pas:1418): target is read with no nil check; a wielder that never had a target reads a stale pointer. C# has none, so no target means nothing happens. | Forced |
| 46 | `CombatSession.cs:2390` | Source defect (effhndlr.pas:1881): target is read with no nil check; a wielder that never had a target reads a stale pointer. C# has none, so no target means nothing happens. | Forced |
| 47 | `CombatSession.cs:2456` | Source defect (effhndlr.pas:1721, fxengine.pas:274-302): the handler ends with RemoveEffect(76, nil). While the item's node is being removed it is still linked with onRemove True (viewchar.pas:598-602), so that call runs the handler again with the same hit points, which ends in the same call: endless recursion until the stack … | Forced |
| 48 | `CombatSession.cs:2538` | Source defect (effhndlr.pas:872, fxengine.pas:274-296): the handler's RemoveEffect(13, handlerData) frees the node being removed, which the outer RemoveEffect then unlinks, walking off the list. C# has no freed node; the node is already gone and no other effect 13 is removed. | Forced |
| 49 | `CombatSession.cs:2558` | Source defect (effhndlr.pas:777, fxengine.pas:274-296): the item's node is appended last, so when it is also the first effect 3 the inner RemoveEffect frees it and the outer one then unlinks a freed node, walking off the list. C# has no freed node: the port removes nothing more. When another effect 3 comes first, that one is … | Forced |
| 50 | `CombatSession.cs:2662` | Source defect: lines 533-536 mean to leave at once when the creature already has a body, but test downedCreatures[animationFrame] eight times with animationFrame not yet set, so the check finds the body only when that uninitialized index happens to hold it. The port takes the check as never finding it (an inference: the stack … | Forced |
| 51 | `CombatSession.cs:2705` | Source defect: downedCreatures holds eight entries (gdvars.pas:370) and downedCount is incremented without a bound, so a ninth entry (possible through the duplicate-check defect above) writes past the array. The port keeps every entry. | Forced |
| 59 | `CombatSpellEffectDispatcher.cs:1020` | record. Source defect: C# cannot read freed memory, so the walk goes on with the node that followed it when the cell's walk began; nodes already cleared are skipped. | Forced |
| 61 | `CombatSpellEffectDispatcher.cs:2018` | Source defect: magic.pas:1526-1537 leaves the die unassigned for a target with no mage, cleric, thief or fighter level, and the effect takes whatever the uninitialized local held. C# requires a defined value: the port adds nothing (the spell is still spent). | Forced |
| 64 | `CombatSpellEffectDispatcher.cs:2367` | Source defect (magic.pas:2033-2035, effhndlr.pas:1418): a nil combat target is read through in condition 9 and PoisonTarget. C# cannot read through null, so the port stops here. SelectCombatTargets cancels a cast with no pick (cbtacts.pas:1244-1245), so this is not normally reached. | Forced |
| 66 | `CombatSpellEffectDispatcher.cs:2662` | Source defect: magic.pas:1356-1360 has no else branch, so for any other count smod is an uninitialized local. SelectCombatTargets gives SpellHold 1 to 4 targets ((area and 3) + 1 picks, and no cast with none, cbtacts.pas:1216-1244), so it is not reached in combat; C# requires a value, and the port uses 0. | Forced |
| 72 | `CombatSweepRules.cs:32` | Source defect: cbtacts.pas:623-633 sets defenderPos only when the defender is among the adjacent enemies; for an ally the later swap (lines 637-640) reads an uninitialized index. The port does not sweep then, an inference. | Forced |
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
| 150 | `CombatCreatureInfoLayout.cs:132` | Source defect: the table holds 0-8 only (String[12], 13 bytes each), so Removed (9) and Exploded (10) read past it. Inferred from the declaration order, not observed: the next typed constant is nameParts (String[20], 21 bytes each), so 9 lands on nameParts[1] "Battle Axe" and 10 on that entry's padding, an empty string. | Forced |
| 162 | `ExplorationBackdropLayout.cs:40` | Source defect: mapview.pas:77-80 does not range-check the word, so above 15 it reads past the 16-entry array. C# cannot; the port keeps the low four bits. | Forced |
| 166 | `MapMainMenuSession.cs:134` | Source defect: explore.pas, lines 312, 420 and 468: with wildOn = 0 the overland branch is skipped and MapMainMenu returns its local choice, which nothing assigned. C# needs a defined value; the port returns NONE (#0), which is not 'E', so GameLoop goes on to vmRun and the overland step. Garbage equal to 'E' or 'e' would have … | Forced |
| 171 | `ShopScreenSession.cs:723` | Source defect: shop.pas:ShopBuyMenu leaves the price unset for a level outside the eight named ones; the port refuses the sale instead of charging an undefined price. | Forced |
| 172 | `TempleHealSession.cs:76` | The highlighted service. Source defect: temple.pas:HealMenu passes its local selectionIndex to MenuVertical uninitialized (lines 362 and 386-387), so the first highlight depends on stack contents; the port starts on the first service. | Forced |
| 173 | `TempleHealSession.cs:224` | 684-685). Source defect: with ten members in a twelve-row window, 'N' moves the page top to -2 (lines 604-606) and the highlight onto a member FindListMember cannot find (nil). The port ignores both keys here. | Forced |
