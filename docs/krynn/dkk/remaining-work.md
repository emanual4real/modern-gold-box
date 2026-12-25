# Death Knights of Krynn: what is left to do

Written 2026-12-22, after the queue of ported rules (`docs/archived/dkk/port-queue.md`, all batches ticked) and before the user chooses what comes next.
Companion documents: [../../PLAN.md](../../PLAN.md) (phases, milestone), `docs/archived/dkk/port-queue.md` (what was ported),
[combat-flow.md](compare/combat-flow.md) (slice notes), `pascal-routine-mapping.csv` (per-routine status).

## 1. Where things stand

**Routines** (the DKK Pascal has 901 routines in the tracker): 418 Implemented, 231 Partial,
213 Not started, 39 Not applicable. Implemented means the rule is ported and unit-tested. It does not
mean a screen calls it.

**What a player can do today** (`--game dkk`): start the game, watch the opening scripts (16, then 36) run, see map 36 in the 3D view,
use the bottom menu (`Move Area Cast View Encamp Search Look`; Move switches to the arrow keys, Escape goes back; the other words do nothing yet), load an imported party (`--party`), save with F5 and continue with F7. There are no messages,
portraits, party panel, camp, shop, temple, combat screens, sound or music. The fight in a script is played by the computer for both sides
(`FightServices`), with no screen.

**What exists but is not connected.** About 420 rules are ported and tested, in `DeathKnightsOfKrynn.Core` and `.Formats`: character
rules, money, camp rest and Fix, shop and temple, the effect engine and its handlers, spell code (about 110 routines), combat rounds, AI, targeting,
post-combat, save and roster files, the horizontal menu's keys, mouse and joystick rules, music-driver switching and the config reader.
Almost none of it is called by the running game.

**Verification so far** is unit tests only (1516 Formats, 12 Core DKK tests; all CoK tests pass). Nothing has been played.

## 2. Decisions needed from the user

| # | Decision | Notes |
| --- | --- | --- |
| D1 | Copy protection (`copyprot`, camp RuleBookCheck, DecodeAnswer) | Partly decided (2026-12-22): the camp rule-book check every tenth save is implemented, as in the source, and `developer.unlocked` with `developer.skipSaveRuleBookCheck` (or `--developer --skip-save-check`) turns it off, as in CoK. **Decided and built 2026-12-23:** `copyprot` (the startup journal question, copyprot.pas:33-89) is asked once before the opening script, after the party menu (fixmain.pas:73-78), up to three times; three misses leave the game. It is also asked when `--party` starts a game with no menu (the source always asks after MainMenu). `developer.skipCopyProtection: true` in appsettings.json (or `--skip-copy-protection`) turns it off, with no developer mode needed (user override, PORT DEFECT). The development settings file sets it. Code: `CopyProtectionSession`, `CampJournal.cs`, `DkkGame.StartCopyProtection`. Not run in a window; unit-tested rules only. |
| D2 | **Decided 2026-12-23: Option A, slots A to J as in the original** (`slotA.dkk-save.json`, as CoK's `slotA.cok-save.json`; one vault per slot; Save and Load show a slot list). **Built 2026-12-23** (`DkkSaveSlots`, `CampSlots.cs`, per-slot `DkkVaultStore`). **Later, wanted by the user: a quick save and quick load option** (today's F5/F7 `dkk-quicksave.json` stays until then, as a separate file outside the slots). | Characters are `NAME.dkk-character.json`; the game save is one `dkk-quicksave.json` (F5/F7). Original had letters A to J. See `save-format.md`. |
| D3 | **Decided 2026-12-22: yes.** CoK's 2026-12-20 list (mouse support, attract demo, message pacing, window icon, year wrap) and the CoK user overrides apply to DKK and to shared code. | Replaces DKK's source behavior wherever they differ; each difference gets a `PORT DEFECT` comment. Mouse clicks and pacing are not built yet; the demo is (combat-flow.md, 2026-12-23). |
| D4 | **Decided 2026-12-23: new Krynn projects.** Code both Krynn games share but other Gold Box games would not goes in new `ModernGoldBox.Krynn.*` projects (Core, Formats and others as needed) that CoK and DKK reference; `ModernGoldBox.*` stays game-neutral. Not built yet; move code in when both games are shown to need it. | PLAN.md open question; CLAUDE.md to name the projects when the first one is created. |
| D5 | **Decided 2026-12-22: shared UI.** Text, frames, menus, the party panel and the message window are shared projects' code that both games use. | Started: `ModernGoldBox.Presentation` has `CanvasText` and `MessageWindow`. CoK's own text grid and menus still live in `ChampionsOfKrynn.*` and move over when they are touched. |
| D6 | **Decided 2026-12-22 (scope): shell and roster choices.** A plain launch shows the party menu; `--party` and `--load` skip it. | Built: `CampParty.cs` (View, Drop, Add from the Death roster or Champions imports, Remove, Load, Save, Begin Adventuring, Exit). Create New Character built 2026-12-22 (`CharacterCreation`, `CampCreate.cs`). Modify Character built 2026-12-22 (`CharacterModification`, `CampModify.cs`). Train Character built 2026-12-22 (`CharacterTraining`, `CampTrain.cs`; offered while the train mask at $7EA8 is set). Knight Change Order built 2026-12-22 (`CampKnight.cs`). Save at the menu writes members to the roster, since there is no game to resume yet. Not run in a real window; unit-tested only. |
| D7 | **Decided 2026-12-22: no joystick.** Keyboard and mouse only. | Joystick routines are Not applicable; `CalibrateJoystickInWindow` and `InitMouseJoystick` (D4) lose their joystick half. `InitMouseJoystick` is built for the mouse (2026-12-23). |
| D8 | **Decided 2026-12-23: `appsettings.json` only.** No first-start questions; sound card, content paths and the like are settings (`sound.device`, `gameContent`, ...). | Replaces the DOS first-start questions (PORT DEFECT where the question was). |
| D9 | **Decided 2026-12-23: staged by system.** As for CoK: a pending and a completed document per system (exploration, camp, town, scripts, combat), each accepted by the user after playing it in a window. Combat last. | G2 writes the documents; PLAN.md phase 8 and `User Acceptance.md`. |
| D10 | **Decided 2026-12-23: one batch now.** Write entries for all DKK spells in `docs/krynn/user/spells.md` from the ported code, then correct them as spells are played. | **Written 2026-12-23**: 117 entries in `docs/krynn/user/spells.md`, ordered by class then level, from the spell table and caster code; unverified in play. |

Source defects: each is documented in code as `SOURCE DEFECT`. The user has not been asked to decide Keep or Fix for most; the default
is Keep. The Decisions tables in `docs/krynn/dkk/*.md` list which are open.

## 3. Work, in a dependency order

Each item names what it needs first. Sizes: S under a day, M a few days, L about a week or more.

### A. The text and menu foundation (D3 and D5 decided)

Nothing visible can be built before this. It is shared by every screen. A1 to A4 are done for the exploration screen (2026-12-22); what each leaves is named below.

1. **A1. Text rendering — done (2026-12-22)**, `StringPrompt`, `NumberPrompt` and `MessagePause` take the key and timer waits a step at a time; the slow-text pacing is done for script text (2026-12-23, `MessageWindow.CharacterDelayMilliseconds`). (`textrend`, 23 routines): the 8x8 font on the indexed canvas, colors, `DisplayString`, `PrintSpaces`, `ClearRect`,
   `RightAlignString`, `ReadString`, `ReadNumber`, the message window and `DisplayAndPause`/`PrintAndPause`/`PauseOnly`. M. Much already
   exists in CoK and `ModernGoldBox.MonoGame` (text grid, font reader); decide D5 first.
2. **A2. Borders and frames — done** (`DkkFrames`: all eight routines).
3. **A3. Menus — done**: `HorizontalMenuView`, `VerticalMenuView` (`MenuVertical`, paging, lines, labels) and every click rule (`MenuClickRules`). Left: the menu timeout and the portrait animation of `MenuHorizontal` (they need portraits, A5). Original text: (`menucore`, 32 not started): drawing and key loop of `MenuHorizontal` over the ported `HorizontalMenu`; `MenuVertical`
   with paging, line moves, `SelectLine`, labels; the mouse click handlers (party, arena, area map, wilderness, menu row, modify screen);
   `YesNoMenu`. M to L.
4. **A4. Input host — done**: `DkkInput` feeds the keyboard, the mouse (left button Enter with a click, right button Escape; clicks on the menu row and on the 3D view while the arrow keys are up), and the Ctrl keys of `GameKeyRules`. The mouse cursor is the window's. Left: the party-panel, arena, overland and modify-screen clicks are ready as rules but their screens do not exist (B4, E2, D4), and `mapcurs` is the overland party cursor, which belongs to B3. Original text:: keyboard and mouse feeding `GameKeyRules`, `HorizontalMenu` and `PointerRules`; the mouse cursor (`mapcurs`,
   2) and `ShowMouse`/`HideMouse` as pointer visibility. S to M.
5. **A5. Graphics primitives** (`blit`, 18 not started; `portrait`, 6; `sym8x8`): tile blits per adapter become canvas operations; `MirrorPic`,
   `RemapPic`, `GrabPic`, `ShowPic`, `FlushView`, `AllocPic`/`FreePic`; pictures, big pictures, animations and the portrait animation
   (`LoadAnimation`, `DisplayImageBuf`). Which adapters to support (CGA, EGA, Tandy) is open under D3. M to L.
6. **A6. Map tiles** (`maptiles`, 4): `Load24x24Set`, icon animation loading and drawing. S.

### B. Exploration (needs A)

1. **B1. The rest of the 3D view** (`view3d`, 11): `Load3DMap`, `DrawAutoMap`, `SetViewColors` wiring, the remaining wall-set slots (symbol
   sets 1-3), the backdrop and evening sky. M.
2. **B2. `DisplayMapView`, sky and wall colors** and the CGA color selectors already ported in `ViewColorRules`. S.
3. **B3. Movement — done except what other screens own** (2026-12-22): `PartyMovement` does the 3D step, the overland step (twelve hours, clamped), Search and Look (`ScriptMachine.Look` runs the after-move script once, as `GameLoop` does); `ExplorationMenus` has Move, Search, Look, Encamp and the overland arrows. Left: Area (automap, B1), Cast and View (D1, D2), the camp Encamp starts (D1), the overland map itself (B1/B2) and the step sound (F3).
4. **B4. The party panel and status line — done** (2026-12-22, `PartyPanel`, `NoncombatInterface.DrawView3D`): the party list, the position line and the message window clear. Left: the other interface states of `DisplayNoncombatInterface` (they need portraits, A5), `PrintCreatureMessage` and `CombatPrintCreatureInfo` (messages, E2).

### C. Scripts (needs A, B4)

1. **C1. Script host services** (text and prompts DONE 2026-12-22: `ScriptPlayer` shows text, pages, continue, yes/no, menus, input and journal; what is left is below) (`eclvm` 57 and `eclmenu` 24 not complete): the story text and pictures; `DisplayMonster`; `EclInputNumber`;
   `MenuHorizontalCharacterSelect`; `EclVerticalMenu`; message-window paging; item templates (`itemTemplates`, type-templated items); icon pictures
   for monsters; `$7F12` disk swap; restoring the saved character when a script exits; redrawing and freeing the party. L.
2. **C2. Save and load of the whole game** (`saveload` 10 Partial): monsters of a fight in progress, spell preparation by the clock, the vault file,
   the other `GDVars` outside the zones (the current member and text delay are saved, 2026-12-22), the other options; wiring the roster to the main menu (D2, D6). M.
3. **C3. World memory, map and time** (clock unified 2026-12-22: `PartyMovement` advances `GameTime` over the zone bytes, so ageing at year 256 works; effect time-outs on a step still wait for an effect engine) (PLAN phase 4): `PartyMovement` has its own byte-memory clock separate from `GameTime`; unify. M.

### D. Camp, town and characters (needs A, B4)

1. **D1. Camp** (`camp`, 19; started 2026-12-22: Encamp runs the before-camp script and opens the camp menu with Save, the quit question, Exit, View (the sheet with its Spells, Trade and Drop money, and the Items menu with Ready, Use, Trade, Drop, Halve and Join; Use is done outside a fight only, Heal and Cure) and the Alter menu's Order, Drop, Speed, Icon (editor not unit-tested) and Level, the Magic menu's Cast, Memorize, Scribe and Display, Rest (the Magic menu's and the main menu's) and Fix; the sub-menus below remain, and they need an effect engine for Rest and Fix): the camp menu, magic and alter menus, `NoncombatCastMenu`, spell memorizing and scribing screens, the rest screen,
   Fix, order, speed and difficulty menus, and the drop-character flow (`CharGen.RemoveCreature`). M to L.
2. **D2. Character sheet and items** (`viewchar`, 17): `DisplayChar`, `PrintCombatStats`, `PrintStat`, `PrintMoney`, `ViewCharMenu`, `UseItemMenu`,
   `UseItem`, `SpellMenu`, `PickCharacter`, `DropMoneyMenu`, `TradeTreasureMenu`, `ItemTradeMenu`, `SellItem`, `IdentifyItem`,
   `SelectAdjacentCharacter`; `ToggleItemEffect` host; the "must be unreadied" and similar messages. L.
   Done 2026-12-22: the camp half and the town half of the Items menu (Sell, Id, Deposit, and the vault's money Deposit) in `CampTownItems.cs`; no shop, temple or vault screen hosts them yet (D3), and the vault file is not written (`VaultItems` is session memory). Left: `PickCharacter` (chargen only, D4), `SelectAdjacentCharacter`.
3. **D3. Shop, temple, vault screens** (`shop`, `temple`, `vault`): menus and prompts around the ported rules; the vault file. M.
   Slice 1 done 2026-12-22: the shop, temple and vault menus (`CampTownMenu.cs`, hosted by `CampMenu.BeginTown`; `DkkGame` opens them on the script's Shop, Temple and Vault events and holds the script until they close) with View, Take, Pool, Share, the vault's Money and Items, and the leave question. Heal done (`CampTempleHeal.cs`). Appraise done (`CampAppraise.cs`). Buy done (`CampShopBuy.cs`), with item templates (`ITEM0.DAX`), the stock lists and `$3C`; the vault is loaded and written in memory. Vault Take done (`CampLootTake.cs`). The loot screen after a fight is done (`CampLoot.cs`; the machine settles the fight in `ScriptMachine.SettleFight`: experience, loot, flight). The vault file is done (`DkkVaultStore`, `dkk-vault.json` with `dkk-vault.pending.json` until the next save; one slot until D2 decides). The picture behind the screens is done (`PicAnimationCodec`, `NoncombatInterface.DrawTown`): the shop, temple and vault show the last PICTURE (PIC below 112), the vault adds "bank of gargath", the loot screen shows PIC 60, all at cell (3,3) with the frame and party panel; frame 1 only, nothing seen in a window yet. The camping picture (PIC 59) is drawn the same way, at the start of the camp and after each submenu. Big pictures are done (`DkkGraphics.LoadBigPicture`, `PartyPanel.BigPictureShown`): PICTURE 112 and up draws the row-divider frame and the picture at cell (1,1) from BIGPIC; 113 and up hide the party panel until a clear box or a fight or shop. A PIC is drawn the moment the script shows it, and the clear box draws the frame, party, position line and that picture (not the 3D view). The overland party marker is drawn (`DrawCursor`, 8X8D1 entry 204, colour 13 transparent) over picture 112 and on every overland redraw; the overland step has no animation in the source (`MovePartyWilderness`, explore.pas:66-81, moves and redraws the marker and advances twelve hours, all done).
4. **D4. Character generation and training** (`chargen`, 14): 
   (`ModifyCharacterMenu` and `DisplayModifyField` are done), (`TrainingMenu`, `MainMenu`, `DropCharacterMenu` and `AddCharacterMenu` are done, D6), `CustomizeIcon`, `SetIconMenu`, `ShowIconFrames`, `CopyIconPics`,
   `CalibrateJoystickInWindow`, `InitMouseJoystick`; the knight order flow; the training menu's level gain. L.
5. **D5. Money screens**: overload messages, take menu, Sell or Keep, Appraise (`money`, 6 Partial). S to M.

### E. Combat (needs A, B4)

The combat core is ported in `DeathKnightsOfKrynn.Core.Combat` but the game uses stand-ins.

1. **E1. Real combat services — done 2026-12-22 (`FightServices`)**: scripted fights run `CombatLoop` with the effects engine, the zone clock, the clouds, terrain effects, bandaging, `RecalcMovement`, `RecalcStats` per turn, and the MOVE_ATTACK_RATE effects; the party plays through `CombatAi` until E2. Left: `CastSpellCombat`, `CheckKeystroke`, the anti-magic and magic flags, and `UseLeadership` (`AgingDeaths` done 2026-12-25). Original text: so scripted fights run `CombatLoop`, `CombatAi`, `CreatureAction`,
   `EndOfRound` and `PostCombat`: wire `ICombatAiServices.CastSpellCombat`, `PutOutOfPlayWithStatus`, `RecalcStats` of each creature at combat start
   (`combatst.pas:490`), combat-start effects, `RecalcMovement`, `CheckKeystroke`, magic and anti-magic flags. M to L.
2. **E2. Combat screens — first slice done 2026-12-22** (`CombatView`, `FightSession`, `DkkGame.StartFight`): a fight is a steppable `FightSession` (`CombatLoop.Steps` pauses after each creature's turn); the host draws the combat frame and the 7 by 7 arena (DUNGCOM or WILDCOM tiles, party icons from CHEAD/CBODY, monster icons from CPIC1 by creature id) and plays one turn every quarter second; any key plays the rest. Nothing seen in a window yet; the monster icon id and the tile code mapping are unverified against a real fight. Manual turns done the same day (`CombatControl`, `ManualActions`, `IManualControl`): a party member who is not quick-fighting gets the combat menu (Move, Aim, Guard, Quick, Delay, Bandage, End), the move menu with its attack, flee and undo, the aim menu (Next, Prev, Target, Center, Exit), and the creature's panel on the right; the computer plays monsters, NPCs (Npc 128 and up) and quick-fighters. Cast done the same day (`ManualActions.Cast`, `CombatControl.CastMenu`): the spell is picked in the side panel (Next, Prev, Cast, Exit; "Camp Only Spell" for a camp spell), the aim menu asks for each target (Next, Prev, Target when the spell reaches, Center, Exit), giving up asks "abort the spell?", a spell with casting time 3 or more is begun ("Begins Casting", the caster moves later in the round) and cast first on its next turn; the spell stack (`SpellCaster`, `CombatSpellActions`, `SpellShapes`) now lives in `FightAiServices`. A cast runs again from its start for each answer, since it cannot wait inside the menus. The spell's own messages, the missile and burst animations and the full-screen spell list are not shown. The computer still casts nothing (`PickCastableSpell`, `CastSpellCombat` stubs). Also fixed: `CombatControl.Attach` never stored the canvas. Use done the same day (`ManualActions.UseItem`, `CombatControl.ItemMenu`): the item is picked in the side panel (a scroll then asks which of its spells), a scroll's reader may get "oops!", the item's spell is cast with the same aims as Cast, a combat spell ends the turn and the used charge or scroll spell is spent (nothing is spent while the aim is only being asked). Only the Use choice of the Items menu is there; Ready, Drop, Halve and Join in combat are not. Keys only, nothing seen in a window. Turn done the same day (`ManualActions.TurnUndead`, `CombatControl.TurnMenu`; `FightAiServices.Special` wires the ported `CombatSpecialActions`, so computer clerics turn undead too, with the zone's column offset read from memory 0x4CFF): the turn is tried, each creature it turned or destroyed is named afterwards, and "nothing happens" when none were. Yell done the same day (`ManualActions.Yell`, a kender's command, once a fight): each able enemy of Intelligence above 3 that fails its save wants to kill the yeller; `TargetFinder` now lists the yeller first for such a creature and the computer's first pick is the yeller, as the source does. View done the same day (`CombatControl.ViewSheet`, `DkkGame.ViewSheet`, `CampMenu.BeginView`): the character sheet of the creature whose turn it is opens over the party's own list (`FightSession.PushParty` and `PullParty` hand the members over and take them back), with its Spells, Drop money, Heal and Cure and Ready; Exit goes back to the arena and attacks left are recalculated. Use in the sheet's Items menu is not offered in combat yet (it needs the fight's spells), and Trade is left out as in the source. Speed done the same day (`CombatControl.SpeedMenu`: Faster, Slower and Exit over the text delay with "game speed: (n)", kept in the camp's setting; not unit-tested, since `CombatControl` has no test rig). With it every command of the combat menu is in, except what is noted above. The aim menu's Manual cursor done the same day (`ManualActions.CursorAt`, `CombatControl.ManualCursor`; used by the attack aim and by a spell's aim, where open ground is allowed for area spells): the arrow keys move the cursor over the arena with the creature's panel and the range, Target takes a valid cell, Exit or Escape gives it up; the cursor is the white outline, as in the aim menu. The mouse in combat done the same day (`CombatControl.PressClick`, fed by `DkkGame`): a click on a word of the menu chooses it, a click in the arena while moving or with the aim cursor on goes one step toward that cell (from the creature or the cursor), a click in the arena on the aim menu is Manual, and a click on a waiting message is its key; the rules are `MenuClickRules` (menucore.pas:262-291), not unit-tested through the combat screen. Cloud and body overlays done the same day (`CombatView`, `DkkGraphics.LoadCombatOverlay`): a cell under a stinking cloud, a cloudkill or a fallen body draws the terrain beneath it, then COMSPR entry (the terrain's tile code) over it, as cbtmap.pas:193-216 does; COMSPR entries 13, 14, 20 and 21 were decoded from the real game files (24 by 24), but nothing was seen in a window. Cursor icon checked 2026-12-22, not changed: the source draws iconAnimations[28] (cbtmap.pas:236-250), COMSPR entry 15 (gameinit.pas:225-226), and in the real file that entry is a solid 24 by 24 bevelled grey square with no transparent pixel (white top and left edge, black bottom and right, grey fill); drawn as the source does it would cover the terrain of the aimed cell (creatures are redrawn over it), so the white outline stays until the user decides. `UseLeadership` done 2026-12-22 (`FightServices.PrepareFight` runs the ported `CombatSpecialActions.UseLeadership` when the machine makes the fight; `FightSession.Leadership`, `CombatControl.Announce`): an NPC of the party goes on quick-fight, a knight may lead it back to the player, and the first knight's "leads" line is shown until a key (without the window frame). An NPC is no longer always the computer's. The second icon pose done 2026-12-22 (`FightAiServices.Posed`, `FightSession.TakePoses`, `CombatView.Posed`): an attacker or a caster is drawn in the second pose of its icon (CPIC1 entry + 128; for a party member the second frame) for 100 ms after the step in which it attacked or cast, as SetCreatureFacing(creature, direction, 1, 0) and its Delay(100) do (cbtacts.pas:911-912, magic.pas:1036), then in the first again; the pose is shown after the attack resolves, not as it starts. Left: the cursor icon (see above), the other animations of E3 (the missile and burst, the moving icon, the downed creature's flicker, the walking animation). Original text: (`combat` 11, `cbtacts` 25, `cbtmap` 13, `charhlp` combat routines): `CombatMenu`, `MoveMenu`, `SpeedMenu`,
   `ManualControl`, aim menus (`CombatAimMenu`, `AimTargetMenu`, `ManualAimCursor`, `ConfirmAttackTarget`), `DisplayCombatInterface`,
   `CombatPrintCreatureInfo`, `RedrawArenaCell`, `DrawTerrainCell`, `DrawCursorCell`, `ScrollView`, `UpdateCombatMapTile`, `DisplayMapViewCentered`,
   `SetCombatPalette` and `SetNoncombatPalette` (empty in the source). L.
   The combat half of `UseItem` (the combat interface, the "Item:" line, `EndActions` after a combat spell) belongs here; its rules are in `ItemUseRules`
   (2026-12-22) and the camp half is done.
3. **E3. Animation** (`BuildIconFacings`, `CopyIconFacing`, `CombatAnimateMovingIcon`, `ScatterCombatIcon`, `AnimateMissile`, `PrintNameStringAnim`)
   and the combat sounds. M.
4. **E4. Post-combat screens** (`postcbt`, 9): `PostCombatSummary`, `LootMenu`, `LootTakeMenu`, `LootTakeItemMenu`, the treasure menus
   (View, Take, Pool, Share, Detect, Exit), "monsters rejoice", `PrintItemString` identification. M.
5. **E5. Messages for every effect and spell** (about 40 `Unimplemented` comments in `Core/Combat`): the strings, pauses and redraws that the effect
   handlers and spell code print. Mechanical but wide. M.
6. **E6. Remaining logic gaps**: the effect-91 yell target in `TargetFinder`, the `FxEngine.TriggerEffectsWithCondition` vetoes, `RemoveInvisibility`
   and `hitsMade`, `ProbeDirection` and `RoundStart` stand-ins, `CountTargets`, `CreatureEquipment` services, the saving-throw
   handlers in `CombatRolls`, `zone1^.attackedAllies`. S to M.

### F. Start-up, sound and music (needs A and decisions D3, D7, D8)

1. **F1. Intro and credits** (`intro`, 4). S.
2. **F2. Game initialization** (`gameinit`, 3): `InitializeGame`, `ResetGameState`, `LoadItems`; `gameboot` flow replacement (D8). S to M.
3. **F3. Sound and music** (`sounddrv` 8, `musdrv` 4, `music` 2): run the original drivers in the 8086 host or replace with modern synthesis, behind
   `ISoundDrivers`; `LoadDriverCode`, `LoadMusicBank` from `MUSIC.DAX`; the sound effect scripts. L. Decide: reuse `ModernGoldBox.Emulation` as CoK does.
4. **F4. Copy protection** (`copyprot`, 2) only if D1 says so for the startup check; the camp rule-book check is done. S.

### G. Verification and finish

1. **G1. Run the game** for each stage as it appears; screenshot checks as CoK did (`screenshots/`, `User Acceptance.md`). Continuous.
2. **G2. A DKK acceptance script** (D9) and a status document like CoK's `pending/` and `completed/` per system. M.
3. **G3. Player spell guide** entries for DKK spells (D10). M.
4. **G4. Re-run the tracker** (`tools/pascal_source_inventory.py`) and bring `pascal-routine-mapping.csv` in line after each slice (rule in CLAUDE.md).
5. **G5. Source-defect decisions**: ask the user Keep or Fix for each documented `SOURCE DEFECT`, and record it. S per batch.
6. **G6. Review the `Verified` status**: no row is Verified yet. Decided 2026-12-23 (user): Verified is given by system on the user's acceptance (see `PLAN.md` "Status values" and `pending/README.md`). M.

## 4. A sensible order

1. Decide D2 (slot saves), then finish A1 to A4 (see section A for what is left): text, frames, menus, input, shown on a simple screen.
2. **B4** and **B3** next, so the exploring game shows its party and the status line.
3. **C1** (script text and prompts), which makes the opening readable and plays further.
4. **E1 and E2** with **A5** for combat and portraits; then **E4**.
5. **D1, D2, D3** (camp, character screens, town).
6. **D4** (chargen and training) and the main menu.
7. **F** (intro, init, sound, music), **E3/E5** (animation and messages), then acceptance.

## 5. Notes on the current code

- `DeathKnightsOfKrynn.Presentation` and `.MonoGame` are about 700 lines: a view renderer, graphics loading, the session and key handling. Everything
  listed above in A to F lands in or beside them, and in shared projects.
- Two clocks exist: `GameTime` (ported camp and rest rules) and `PartyMovement`'s byte memory clock. They must become one.
- `FightServices` over `FightAiServices` is the scripted fight today; the party's turns are the computer's until E2.
- `ChampionsCharacterImporter` converts CoK JSON characters and runs RecalcStats, RecalcAbility (Strength) and RecalcClassStats when given an item table;
  `PartyFileLoader` applies the party limits.
- Roster and game files are the port's own JSON (`save-format.md`); CoK files carry `.cok-` suffixes, DKK files `.dkk-`.

## Appendix A: routines still Not started or Partial, by unit

Generated from `pascal-routine-mapping.csv` on 2026-12-22. Regenerate by reading the CSV; do not edit by hand.

| Unit | Done | Partial | Not started | Not started routines | Partial routines |
| --- | --- | --- | --- | --- | --- |
| blit | 5 | 3 | 18 | BlitTileCell, BlitTileClipped, MirrorPic, GrabPic, ShowPic, FlushView, RemapPic, AllocPic, FreePic, BlitCellCga, BlitCellCgaMasked, BlitClippedCga, BlitCellEga, BlitCellEgaMasked, BlitClippedEga, BlitCellTandy, BlitCellTandyMasked, BlitClippedTandy | LoadPic, ExpandPicFrames, FillPicRect |
| border | 0 | 2 | 6 | DrawRowDivider, DrawMemorizeFrame, DrawCombatFrame, DrawCharSheetFrame, DrawTitleInset, ClearBox | DrawWindowFrame, DrawViewFrame |
| camp | 17 | 14 | 5 | NoncombatCastMenu, RuleBookCheck, DecodeAnswer, CampMagicMenu, CampAlterMenu | CampMainMenu, CanDoSpellActivity, DisplaySpellSlots, RestForSpellPrep, CampMemorizeMenu, CampScribeMenu, CampDisplayMenu, AddToList, PartyOrderMenu, CampDropMenu, CampDifficultyMenu, CampSpeedMenu, CampFixMenu, CureStatusEffects |
| cbtacts | 14 | 20 | 5 | CombatAimMenu, ManualAimCursor, AimTargetMenu, ConfirmAttackTarget, AnimateMissile | BeginRound, CombatMoveCreature, AttacksOfOpportunity, RecalcAttacksLeft, SweepAttack, CanTarget, CombatTurnUndead, MakeAttack, SelectCombatTargets, CastSpellCombat, CheckAttackAlly, AcquireTarget, VictoryCheat, UseLeadership, SelectSpellTarget, RollAttacks, CalcWeaponDamage, ProcessAttackResult, AdvanceAimTarget, BuildAimTargets |
| cbtmap | 13 | 5 | 8 | SetCombatPalette, SetNoncombatPalette, RedrawArenaCell, UpdateCombatMapTile, ScrollView, DisplayMapViewCentered, DrawTerrainCell, DrawCursorCell | BuildArenaArrays, SetCreatureFacing, CreatureDowned, IsValidCreatureLoc, BuildViewBuffer |
| chargen | 3 | 3 | 11 | MainMenu, CustomizeIcon, CreateCharacterMenu, DropCharacterMenu, ModifyCharacterMenu, TrainingMenu, AddCharacterMenu, DisplayModifyField, SetIconMenu, ShowIconFrames, CopyIconPics | RemoveCreature, KnightPromotionMenu, CreateStartingItems |
| charhlp | 31 | 8 | 17 | PrintItemString, DisplayParty, DisplayRoster, PrintHitPoints, PrintArmorClass, CombatPrintCreatureInfo, PrintBottomLine, ClearMessageWindow, DisplayCreatureName, CopyIconFacing, BuildIconFacings, CombatAnimateMovingIcon, SelectChar, DisplayNoncombatInterface, PrintMiscInfo, DisplayCombatInterface, ScatterCombatIcon | RecalcStats, RemoveItem, PrintCreatureMessage, PrintNameStringAnim, AnnounceHealStatus, CountTargets, Guard, RecalcMovement |
| combat | 2 | 7 | 4 | ManualControl, CombatMenu, MoveMenu, SpeedMenu | CombatDoneCleanup, CombatMain, AgingDeaths, CreatureAction, EndOfRound, MeleeAttack, UndoMove |
| combatai | 2 | 9 | 4 | PickCastableSpell, CheckKeystroke, SortCastableSpells, NextDistinctSpell | CombatAiControl, TurnUndeadAi, SelectSpellToCast, AiMoveAttack, AiMoveStep, AiCanStep, FinishRound, CheckMorale, EquipWeaponAndArmor |
| combatst | 21 | 2 | 1 | LoadCombatTileSet | CombatStart, InitCreatureCombatData |
| copyprot | 0 | 0 | 2 | CopyProtection, Decode |  |
| daxio | 2 | 4 | 0 |  | DecompressDax, OpenDax, CloseDax, LoadDax |
| eclmenu | 6 | 21 | 3 | DisplayMonster, MenuHorizontalCharacterSelect, EclVerticalMenu | GetEclVar, LoadEclVars, EclInit, LoadEclScript, InitCreature, CombineBytesToWord, WriteGbvm, ReadGbvm, WriteGbvmString, EclCompareStr, EclCompareInt, EclGosub, EclMoveForward, SkipEclCmd, EclInflictDamage, UpdateEclDisplay, ConvGbString, DerefGbString, DecodeGameCharacter, GbvmZone, SpecialWriteZ1 |
| eclvm | 2 | 41 | 16 | EclInputNumber, EclCheckParty, EclRob, EclFindItem, EclDelay, EclClock, EclClearBox, EclWho, EclAddNpc, EclFindSpecial, EclDestroyItems, EclShop, Write4Gbvm, EnterCamp, EclProgram, EclAwardExperience | EclExit, EclGoto, EclGosubCmd, EclCompare, EclArithmetic, EclRandom, EclSave, EclSetupMonster, EclLoadMonster, EclApproach, EclInputString, EclPrint, EclReturn, EclCompareAnd, EclIf, EclNewEcl, EclLoadFiles, EclAndOr, EclGetTable, EclSaveTable, EclClearMonsters, EclCombat, EclOnGoto, EclTreasure, EclYesNo, EclPrintReturn, EclCall, EclDump, EclRedrawExit, EclPlaySound, EclNoOperation, DispatchEclCommand, CallEclScript, NewEclDone, GameLoop, EclPicture, EclVMenu, EclHMenu, EclContinuePrompt, EclDamage, EclJournalEntry |
| effhndlr | 95 | 10 | 0 |  | InitEffectHandlers, EffSetAttackDamage, EffResistCold, EffShield, EffResistFire, EffCoughing, EffBarkskin, EffFireShieldHot, EffFireShieldCold, EffBlindedBySmoke |
| explore | 0 | 4 | 1 | MovePartyWilderness | ResolveMovement, MapMainMenu, MoveForward, MovePartyForward3D |
| fxengine | 20 | 10 | 0 |  | KillCreature, CallEffectHandler, RemoveEffect, ConsiderTerrainEffects, AttackRollNoAttacker, AttackRoll, RollSavingThrow, PutOutOfPlayWithStatus, AddEffectWithMessage, CheckSpellResistance |
| gameinit | 0 | 0 | 3 | InitializeGame, ResetGameState, LoadItems |  |
| gameio | 3 | 2 | 0 |  | ExitGame, ReadGameKey |
| gametime | 8 | 8 | 0 |  | CampRest, ClockDisplay, AdvanceTopJunction, DisplayRestTime, CampRestMenu, CheckRestingHeal, CheckMemorizeDone, CheckScribeDone |
| intro | 0 | 0 | 4 | Introduction, DelayOrKey, FinishIntroduction, Credits |  |
| joystick | 1 | 1 | 2 | JoyButton, CalibrateJoystick | GetJoystick |
| magic | 109 | 8 | 2 | SpellSelection, NoncombatCastTargetMenu | CastSpell, PrintCastSpellMsg, InitSpellFns, SpellDispelMagic, EffStoredFireball, EffGazeCharm, EffBreatheLightning, EffDragonBreath |
| mapcurs | 0 | 0 | 2 | DrawCursor, RestoreCursorBackground |  |
| maptiles | 0 | 0 | 4 | Load24x24Set, FreeIconAnim, LoadIconAnim, DrawIconAnimSprite |  |
| mapview | 3 | 1 | 0 |  | DisplayMapView |
| menucore | 9 | 1 | 32 | MenuRowAt, ClearBottomLine, MenuVertical, YesNoMenu, AllocStringList, FreeMenuRows, MenuRowCount, DisplayOption, PartyClick, HandlePartyClick, ArenaClick, HandleArenaClick, ViewAreaClick, HandleAreaMapClick, WildernessClick, HandleWildernessClick, MenuRowClicked, HandleMenuRowClick, ModifyScreenClicked, HandleModifyClick, VerticalMenuClicked, HandleHotspotClick, LastLabelBefore, DrawPage, FirstNonBlank, LastNonBlank, HighlightLine, UnhighlightLine, SkipLabels, MovePage, MoveLine, SelectLine | MenuHorizontal |
| money | 10 | 6 | 0 |  | TakeMoneyMenu, InputNumberMax, TradeMoney, AppraiseMenu, GiveSteel, TakeMoney |
| mouse | 1 | 0 | 1 | GetMouse |  |
| musdrv | 0 | 0 | 4 | DriverCall, StartDriver, StartPlayback, StopHook |  |
| music | 4 | 2 | 0 |  | LoadDriverCode, LoadMusicBank |
| portrait | 0 | 0 | 6 | DisplayImageBuf, LoadAnimation, FreeAnimation, Show3DSprite, LoadBigPic, DisplayBigPic |  |
| postcbt | 1 | 5 | 4 | LootTakeMenu, PostCombatSummary, LootTakeItemMenu, LootMenu | PostCombat, DetermineLootExp, DetermineCombatResults, LootTakeItemSelection, PostCombatCreatureCleanup |
| saveload | 5 | 10 | 0 |  | LoadCharlist, LoadCharIconAnim, SaveChar, LoadChar, AddCreatureToParty, LoadGame, SaveGame, LoadVault, WriteVaultFile, ScanSaveFiles |
| shop | 1 | 4 | 0 |  | ShopMainMenu, DisplayShopMoney, ShopBuyItemSelection, ShopBuyMenu |
| sounddrv | 0 | 0 | 8 | SoundCommand, StartSound, InstallSoundTimer, UninstallSoundTimer, VoiceWriteA, VoiceWriteB, SetVoiceByte, DriverData |  |
| sym8x8 | 0 | 2 | 0 |  | Load8x8Set, Put8x8Sym |
| temple | 5 | 6 | 0 |  | TempleMainMenu, ConfirmCureAnyway, RaiseDead, RemoveCurse, Restoration, HealMenu |
| textrend | 0 | 0 | 23 | ResetEgaGc, SetupEgaCurrentPage, SetupEgaOtherPage, FillRectEga, LoadGameFont, RenderChar, PrintSpaces, DisplayString, DisplayMessageWindow, ReadString, ReadNumber, DisplayAndPause, GetTicks, ClearScreen, PrintAndPause, PauseOnly, ClearRect, RightAlignString, RenderCharCga, RenderCharEga, RenderCharTandy, PrintCharInWindow, FindNewIndex |  |
| vault | 0 | 1 | 0 |  | PoolVault |
| view3d | 1 | 9 | 2 | Load3DMap, DrawAutoMap | SetViewColors, GetWallType, GetBarrierType, GetMapEvent, Display3DMapView, LoadWallSet, DrawBackdrop, DrawWallSlice, LoadBackdrop |
| viewchar | 11 | 2 | 15 | DisplayChar, PrintCombatStats, PrintStat, PrintMoney, ViewCharMenu, UseItemMenu, UseItem, SelectAdjacentCharacter, SpellMenu, PickCharacter, DropMoneyMenu, TradeTreasureMenu, ItemTradeMenu, SellItem, IdentifyItem | ToggleReadyItem, CheckItemAvail |

## Appendix B: `Unimplemented` comments in DKK code

The code carries `// Unimplemented:` comments (about 120, in `src/DeathKnightsOfKrynn.*`). Find them with
`grep -rn "Unimplemented" src/DeathKnightsOfKrynn.*`. They are the authoritative list of what each ported file leaves to the host and the screens;
the largest groups are the messages of effects and spells (`Core/Combat`), the stand-in services (`Formats/Scripting`) and the camp, town and
money prompts (`Core/Camp`, `Core/Characters`).
