# Project plan

Current direction, milestones and the order of work for Modern Gold Box. Goals,
override rules, repository boundaries, comment conventions and testing rules are
in [CLAUDE.md](../CLAUDE.md), which takes precedence.

*Champions of Krynn* (CoK) has its own guide,
[krynn/cok/PORTING_README.md](./krynn/cok/PORTING_README.md): the porting
workflow, its baseline, Milestone 1 and its checkpoints. The workflow steps
there for reading Pascal, building format readers and porting rules still apply
to any game; its order of work was for CoK and does not apply to *Death Knights
of Krynn* (DKK).

**Status of this plan (2026-12-21):** the milestones, recorded decisions,
approach and phase order are the user's or approved by the user. The open
questions below are not decided.

## Where the project stands

| Milestone | State |
|---|---|
| 1. CoK accepted by playthrough | Paused on 2026-12-21. Not complete; user acceptance is very far along. Open items are in [krynn/cok/pending/](./krynn/cok/pending/) |
| 2. DKK, and a path for further games | In progress; character import only |

The code is mostly CoK's. The `ChampionsOfKrynn.*` projects hold about 97,000
lines of C#; the shared `ModernGoldBox.*` libraries hold about 6,000, much of it
sound emulation. The application is `ModernGoldBox.Desktop`, which runs CoK's
screens from `ChampionsOfKrynn.MonoGame`. Adding
DKK is therefore as much about separating what is shared as about porting what
is new.

## Milestone 2: done when

- [ ] DKK is playable in the same application and accepted by the user's
      playthrough.
- [x] DKK imports CoK characters from the port's JSON files (library; party limits applied; no screen yet).
- [x] CoK still works as it did when paused (all CoK and shared unit tests pass, 2026-12-22; not played; the save-file suffix changed on purpose).
- [ ] Adding another game is easy: its rules, formats, data and screens go in
      its own projects, and shared code changes only for features that no
      earlier game has.

## Decisions

| Date | Decision |
|---|---|
| 2026-12-20 | DKK can import CoK characters |
| 2026-12-21 | The import reads the port's JSON files only, not original DOS files |
| 2026-12-21 | Milestone 1 is paused and Milestone 2 started |
| 2026-12-21 | Importing a CoK party leaves its NPCs behind |
| 2026-12-21 | Ideally one list of spell and effect ids for both games; [researched](./krynn/dkk/unified-ids.md), to be done before phase 4 |
| 2026-12-21 | The approach and phase order below are approved, including an early playable slice |
| 2026-12-22 | The DKK import translates CoK spells and effects through the shared list instead of copying the numbers; CoK-only ones are dropped and reported (a deliberate override of DKK's `LoadChar`) |
| 2026-12-22 | The shared spell and effect list keeps DKK's numbers as its base. *The Dark Queen of Krynn* is ignored for now; its spells (Meteor Swarm, Power Word Kill and others) can be added later, see [unified-ids.md](./krynn/dkk/unified-ids.md) |
| 2026-12-23 | Direction change: `ModernGoldBox.Core` (renamed from Engine) is the complete base for any game; `Krynn.Core` is the layer shared by CoK, DKK and DQK; each game core overrides the layers below it through interfaces and the `GameServices` registry. Migration is incremental and changes no CoK behavior. Plan: Core and Krynn.Core skeletons done; shared code moves slice by slice |
| 2026-12-23 | The Krynn moons, the White/Red/Black Robe orders and their scrolls belong to `Krynn.Core` only. Done 2026-12-23: `RobeOrder`, `KrynnMoon`, `MoonCalendar` (stepping, bonus spells) and `RobeRules` (scroll bits $20 White and $10 Red, mage progression row, moon caster-level adjustment), used by CoK and DKK; the Pascal of both was identical for each. Fixed 2026-12-23 at the user's instruction: CoK now applies the moon's caster-level adjustment (charhlp.pas:1501-1508), which earlier builds ignored (`CasterLevelRules.MoonWorld`, set by `CampSession`; PORT DEFECT comment in `CasterLevelRules`). Spell and scroll data tables remain per game |
| 2026-12-23 | Cleric deities (Paladine to Shinare) are `Krynn.Core` only. Done: `Deity`, `DeityRules` (names, choices, progression row, alignment mask, THAC0 bonus, Mishakal's bonus die, special-list allowance, Majere's turning), used by CoK and DKK after comparing both Pascal sources. The gift spells each god grants stay per game, because spell ids are per game |
| 2026-12-23 | The Knight class and the Knight orders (Crown, Sword, Rose) are `Krynn.Core` only. Done: `KnightOrder` and `KnightRules` (titles, progression row, cleric-spell row, petition level and experience row, promotion ability minimums, leadership base), used by CoK and DKK after comparing both Pascal sources. Per game: experience tables, the hit points lost on a promotion that drops a level (DKK folds levels above 9 and uses ClassConAdj) and DKK's level-up flag, which differ in the two `AdvanceKnightOrder` routines |
| 2026-12-23 | The spell and effect lists are the Gold Box lists and stay in `ModernGoldBox.Core`; only the seven deity gift spells (numbers 101-107) are Krynn-only, now `Krynn.Core.Spells.KrynnSpells` (generated by `tools/generate_unified_ids.py`) |
| 2026-12-23 | DKK no longer references CoK: the CoK character import moved to the bridge `ModernGoldBox.Import`, which the host hands DKK as an `IForeignPartyImporter`. `ProjectReferenceRulesTests` guards the layer rules. DKK's unit tests still build characters through the bridge (a test-only exception) |
| 2026-12-23 | The name tables both games shared (classes, races, alignments, genders, the alignment choices, the item class-mask bits) are one copy in `Krynn.Core.Characters.KrynnNames`; the 18th class name stays per game ("0 Level" in DKK). The class alignment table is DKK's for both games (user override): CoK's Thief, Cleric/Thief, Fighter/Thief, Fighter/Mage/Thief and Mage/Thief may now also be Chaotic Neutral |
| 2026-12-23 | `CarryingRules` and `PlacementSearch` stay in `ModernGoldBox.Core`: the user expects the same rules in all Gold Box games |
| 2026-12-26 | One word wrap for both games (`TextWindowFlow`, textrend.pas:DisplayMessageWindow): CoK's second routine, which kept a word ending on the right column before a space, is gone, so CoK wraps as its source does |
| 2026-12-26 | Death Knights of Krynn uses the shared `GameClock`, with CoK's fix: the year wraps at 256 and the party is aged once (replaces DKK's source behavior) |
| 2026-12-26 | Strength and Dexterity past the source tables give no bonus in both games (`StrengthRules`, `DexterityRules`): CoK no longer stops with an error on Strength above 25 or gives +6 armor for Dexterity above 25 |
| 2026-12-24 | Shared screens, tested once: the menus, the main (party) menu, camp and combat become shared code that each game configures, so a feature is written, unit-tested and accepted once. Built from DKK's screens (the newer game); CoK moves onto them as well, system by system. Order: menu widgets, main menu, camp, combat. Acceptance: see "Shared screens" and "Status values". Plan below |

Where DKK differs from CoK, DKK's behavior is the proposed default and the user
decides. Record each answer in the Decisions list of the matching
[comparison](./krynn/dkk/README.md).

## Approach

1. **Compare, then share.** Before writing DKK code for a system, compare the
   two Pascal sources. A matching name or constant proves nothing.
   - Same behavior: move the CoK code into a `ModernGoldBox.*` project, and have
     both games use it.
   - Same shape, different data or rules: share the mechanism and give each game
     its own tables or policy.
   - Different: write it in `DeathKnightsOfKrynn.*`.
2. **Move only what DKK needs now.** Do not reorganize CoK ahead of a slice.
3. **Keep CoK working.** A move into a shared project changes no CoK behavior,
   and the CoK tests pass afterwards.
4. **Work in vertical slices.** Get DKK running thinly from start to map as soon
   as possible, then deepen it, so that the user can play-test early.

## Phases

### 0. Baseline

Done 2026-12-21; see [krynn/dkk/baseline.md](./krynn/dkk/baseline.md).

- [x] Record the DKK release, source revision and build (DOS v1.1).
- [x] Try to rebuild the original with the reference toolchain: byte-identical.
- [x] Add a DKK routine mapping and tracker.
- [x] Check that the shared DAX reader reads DKK's archives.

### 1. Characters and import

See [krynn/dkk/import.md](./krynn/dkk/import.md), which has one open decision.

- [x] Compare the character records and DKK's `LoadChar` conversion line by
      line.
- [x] Create `DeathKnightsOfKrynn.Core`, `.Formats` and their tests.
- [x] Define DKK's character and its JSON form.
- [x] Import CoK characters from character files and party save slots, listing
      what the conversion changes or drops (library only; no screen yet).
- [x] Recalculate the imported character's derived values with DKK's rules:
      RecalcStats, RecalcAbility (Strength) and RecalcClassStats run when the
      importer has an item table (2026-12-22).

`Race`, `CharacterClass` and `CreatureStatus` have the same values in both
games but are defined twice. Where Krynn-only shared code goes is an open
question below.

### 2. One application, two games

- [x] A startup screen lists the configured games, and `--game` skips it
      (decided 2026-12-21). The application is `ModernGoldBox.Desktop`. The
      screen runs in a child process, because MonoGame crashes when one process
      opens a second window.
- [x] Separate the window, display keys, screenshots, text grid, EGA palette
      and font reader from CoK (`ModernGoldBox.MonoGame` and
      `ModernGoldBox.Formats`). Tests pass; the window itself has not been
      checked by eye since.
- [ ] Move further parts of `ChampionsOfKrynn.MonoGame` and `.Presentation` to
      shared projects as phase 3 shows DKK needs them.
- [ ] Shared screens (decided 2026-12-24); see "Shared screens" below.

### Shared screens (decided 2026-12-24)

More Gold Box games are coming, so each screen is written and tested once and each game supplies only its data, rules and
overrides.

Where the code goes, following the layer rules in CLAUDE.md:

| Project | Holds |
|---|---|
| `ModernGoldBox.Presentation` | Menu widgets, message window, party list, the generic main menu, camp and combat screens |
| `Krynn.Presentation` (new when first needed) | Krynn-only rows and screens: Knight Change Order, the moon and robe displays, the deities |
| `<Game>.Presentation` | That game's captions, word tables, policies and overrides only |
| `ModernGoldBox.Presentation.Testing` (new when first needed) | A synthetic test game (party, roster) for the shared screens' tests |

A shared screen never names a game's character type. It reaches the party through small interfaces (`IPartyMember`, `IPartyState`),
as the shared rules do (`ISavingThrower`, `IMoneyHolder`), and the per-game choices through a policy (`IMainMenuPolicy`,
`ICampPolicy`, `ICombatPolicy`) registered in `GameServices`. The default is DKK's; a game registers an override. Each CoK
difference is described and decided by the user before CoK changes (CLAUDE.md).

Tests:

- Shared behavior is tested once, in `ModernGoldBox.Presentation.Tests` (or `Krynn.Presentation.Tests`), against the synthetic game,
  with expectations from the Pascal. A test moves with its code and is not copied into each game.
- Each game tests only what it supplies: one test per policy difference, and one composition test per screen showing that the game
  module builds the shared screen with its policy.
- Acceptance: see "Status values".

Slices, each one compared, moved, CoK moved onto it, tests green and the tracker run:

1. Menu widgets. Comparison: [krynn/dkk/compare/menucore.md](./krynn/dkk/compare/menucore.md).
   - [x] DKK's menus moved to `ModernGoldBox.Presentation.Menus` with their tests, behavior unchanged (2026-12-24).
   - [x] `NoKrynnConceptsTests` covers `ModernGoldBox.Presentation` too (2026-12-24).
   - [x] The user decided MC-1 to MC-8 (CoK's menu differences): DKK's behavior for all, and the Prev fix for both games (2026-12-24).
   - [x] CoK hosts an `IndexedCanvas` for its menu rows: `ModernGoldBox.MonoGame.CanvasLayer`, shown over the text grid by `KrynnGame` (2026-12-24).
   - [x] CoK's Play / Demo prompt is the shared menu (`PlayDemoMenu`; `PlayDemoPromptSession` removed) (2026-12-24).
         Accepted by the user by eye on 2026-12-24.
   - [x] CoK's party menu list ("Choose a FUNCTION") is the shared vertical menu (`StartupMenuList`, since replaced by `PartyMenuScreen`) (2026-12-24); checked by eye by the user on 2026-12-24 after two fixes (the window frame's bottom edge; the `#` placeholders in the 3D window on the opening script's first screen, which were old scaffolding in `MonoGameExploration.DrawViewport`). 
   - [x] CoK's "Add a character" list is the shared vertical menu too (`StartupMenuList.AddCharacter`; it gains Next and Prev for
         long lists, which the source has and the port lacked) (2026-12-24); a character already in the party is listed with `*` and cannot be added
         again, as DKK does (user, 2026-12-24; the sources leave such a character out of the list); not yet checked by eye. The other `StartupMenuSession` modes
         (confirmations, save slots, character creation, view and modify) still draw through the text grid.
   - [x] CoK's "Pick Character Select Exit" bottom line (Drop, Modify, View, Remove, Train and Knight Change Classes; `PartyPickMenu`, since replaced by `PartyMenuScreen`) is the
         shared horizontal menu (2026-12-24): Up and Down move the roster highlight, a click on a member selects it, a click on a word
         answers with it; an extended key other than Up, Down and Escape changes nothing, as in DKK (CoK's source sends it to the first
         member). Not yet checked by eye.
   - [x] CoK's Yes/No confirmations on the bottom line (Remove Character's "Overwrite <name>?", Drop's two questions, Quit to DOS, "Do you
         wish to train?"; `YesNoPrompt`) are the shared Yes/No menu (2026-12-24), so a click on Yes or No now works, as in DKK. Not yet
         checked by eye.
   - [x] CoK's party save slot line ("Save Which Game: A B C ..." / "Load Which Game:") and the Knight promotion words (`WordsPrompt`) are the
         shared horizontal menu (2026-12-24): letters, Left/Right, clicks on a word; Escape cancels. Not yet checked by eye.
   - [x] Shared party list (2026-12-24): `IPartyMember` (`ModernGoldBox.Core.Characters`) is what a party list reads of a character;
         `PartyRosterPanel` (`ModernGoldBox.Presentation`: DisplayParty, DisplayRoster, name color, AC, hit points, bottom line, message window)
         is DKK's `PartyPanel` without its DKK-only miscellaneous-info line. DKK's character implements the interface; CoK uses
         `PartyMemberView`. CoK's party menu roster is drawn by it in the canvas. Differences from CoK's old roster: DKK's column shifts (an
         armor class of -100 or below ends one column left, as the source does). Not yet checked by eye. CoK's camp, exploration, shop,
         post-combat and trade-target rosters still use the text grid (camp slice).
   - [x] Character creation, modification and the spell picked after training are shared since 2026-12-27
         (`CharacterCreationScreen`, `CharacterModifyScreen`, `TrainingScreen`, [comparison](krynn/dkk/compare/chargen.md)).
   - [x] Shared character sheet layout (2026-12-24): `CharacterSheetPanel` and `CharacterSheetContents` (`ModernGoldBox.Presentation`) draw
         `DisplayChar`, `PrintMoney`, `PrintCombatStats` and `PrintStat`; the game works out the texts (class line, levels, damage). DKK's
         View and Modify screens use it (DKK tests green). CoK's View Character from the party menu (the sheet and the money menus) draws it in
         the canvas (`CharacterSheetContentsBuilder`; the canvas pixels of color 0 are transparent so the frame shows); not yet checked by eye. Differences
         from CoK's old sheet: DKK's layout (the armor class column bands, the hit points and class colors, the money box lists a coin once
         above zero). CoK's Modify and character creation screens, and the sheet in camp and combat, are still on the text grid (camp and
         combat slices). The View Character menus, items, spells and money screens are still per game
         (`compare/viewchar.md`: decisions VC-1, 2, 3, 5, 7, 10, 13 made, not yet built).
   - [x] The sheet's bottom line (`ViewCharacterMenu` in `ModernGoldBox.Presentation`: Items Spells Trade Deposit Drop Heal Cure Exit) is shared
         (2026-12-24): opens on the word last used (VC-3), offers Deposit in a vault (VC-2; CoK has no vault), clicks work. CoK's party menu
         View Character uses it; not yet checked by eye. Heal (a Paladin's Lay on Hands, VC-1) is built for CoK 2026-12-24: "Heal whom?" over the party,
         twice the Paladin's level, then one day's rest (effect 109); not yet checked by eye. Cure is not offered in CoK: it needs a cure
         ability that CoK's record lacks; build it when the Paladin is ported to CoK (user, 2026-12-24). The item menu, spell menu and money menus are still CoK's own.
   - [x] The Items screen's list and action words (`ItemListMenu` on the shared vertical menu; CoK's party menu View Character -> Items)
         (2026-12-24): clicks work, the cursor remembers the last word (VC-3), "Trade with Whom?" opens on the last target or the viewer
         (VC-10). Not yet checked by eye. CoK's debug-only "View Ready" and V item-detail key (CoK viewchar.pas:414-452, 481-484) are dropped, as DKK
         dropped them (user, 2026-12-24, VC-7). VC-5 (stacks past 15 items) is the shop's purchase only (DKK `mayStack`),
         so it waits for the shop slice. The item confirmations, the spell menu and the money menus are still CoK's own.
   - [x] The item questions of CoK's party menu View Character ("Drop It?", "Is It a Deal?", "is it Okay to lose it?") are the shared Yes/No
         (`YesNoPrompt`) once the message has been shown (2026-12-24): clicks work; not yet checked by eye. Camp and combat keep the text-grid prompt.
   - [x] The money screens of CoK's party menu View Character (Drop and Trade: `CoinListMenu` on the shared vertical menu, and the amount line
         "How much steel will you drop?" in light green with the typed digits in white, as money.pas:InputNumberMax (CoK 216-262)) (2026-12-24).
         This fixes the wrong-color defect the user noted (the whole line was one color); not yet checked by eye. The sheet in camp and combat
         still draws the old text-grid money screens, so the color defect is still there until those slices.
   - [x] View Character in every CoK host (party menu, camp, combat, shop, loot) is the shared `CharacterViewScreen` and `ItemsScreen`, the
         same ones DKK uses (2026-12-27); `CharacterViewSession` hosts them with CoK's rules, and `ItemListMenu` and `CoinListMenu` are
         gone. The items below about CoK's own view menus and prompts are history. Camp checked through the real host with synthetic keys;
         not yet checked by eye.
  - [x] CoK's and DKK's shop and temple screens are the shared `ModernGoldBox.Presentation.ShopTempleScreen` (2026-12-27);
         `ShopScreenSession` hosts it with CoK's rules, and `ShopCanvasMenus` and `TempleHealSession` are gone. Not yet checked
         by eye.
   - [x] CoK's post-combat and loot menus are the shared widgets (`PostCombatCanvasMenus`, 2026-12-26): the "continue" line, the
         loot and Take menus, the coin and item lists, the leave question (Up and Down still change the character there) and View
         Character. The shop and loot screens share `ModernGoldBox.Presentation.Menus.ScreenMenus`. Rosters, message windows, the
         summary text and the amount line stay on the text grid. Not yet checked by eye.
   - [x] CoK's menus (`HorizontalMenuSession`, `MenuHorizontalInput`) are replaced
         by the shared ones, one caller at a time. Done: the exploration map menu (2026-12-27, `Krynn.Presentation.ExplorationMenus`,
         with mouse clicks; MM-1 to MM-4 in `docs/krynn/dkk/compare/menucore.md`; not yet checked by eye). The locked-door menu
         and the script menus too (2026-12-27; SM-1 to SM-4; both games share `ScriptMenuSelect`). The vertical script menu (with Next and Prev, and clicks) and INPUT STRING/NUMBER too (2026-12-27): CoK's scrolling
         list and its own input rules are gone. The old classes, which nothing but their own tests used, are deleted.
   - [x] The treasure menu, its Take menus and the leave question are the shared `ModernGoldBox.Presentation.TreasureScreen`
         (2026-12-27), built from DKK's screen: DKK's loot, vault Take and shop/temple Take, and CoK's post-combat loot, each through an
         `ITreasureHost`. The question starts on Yes in both games (PC-6); CoK keeps Up and Down changing the character there. CoK's lists,
         amount line and notice are now drawn in the canvas. Tests in `TreasureScreenTests`. Not yet checked by eye.
   - [x] The title sequence (2026-12-27): both games run `ModernGoldBox.Presentation.TitleSequence` and supply their screens,
         credits and music (`ChampionsIntro`, `DkkIntro`); the Play / Demo menu is `TitleChoiceMenu`. Decided (user,
         2026-12-27): DKK's keys for both, a key or click skips to the credits, which wait for a key (CoK `intro.pas` ended the
         introduction and closed the credits after 10 seconds). Escape does nothing on the Play / Demo menu in both (CoK played).
         Not yet checked by eye.
2. Main (party) menu: built 2026-12-27. Both games use `ModernGoldBox.Presentation.PartyMenuScreen` over `IPartyMenuHost`;
   CoK's `StartupMenuSession` is now its host, and its own lists and prompts are gone. Decisions PM-1 to PM-6 in
   [compare/chargen.md](./krynn/dkk/compare/chargen.md). Not yet checked by eye. CoK's mouse on/off built 2026-12-27.
3. Camp: DKK's camp menus with an `ICampPolicy` for the differences in [compare/camp.md](./krynn/dkk/compare/camp.md). Replaces
   CoK's `CampScreenSession` and `MonoGameCamp`. Comparison finished and decided 2026-12-24 (user): the shared camp follows DKK in
   every difference (CA-1 to CA-4, CA-6, CA-7, CA-10, CA-11), and CoK's Pics and animation toggle is dropped (CA-8); CA-9 copy
   protection is on in both games, with the appsettings developer overrides for both. Built 2026-12-24: the Alter menu tree (Order, Speed, Level; Drop and Icon stay with the host) is the shared `ModernGoldBox.Presentation.CampAlterMenu` over `ICampPartyState`, used by DKK's `CampMenu`; tests in `CampAlterMenuTests`. CoK's camp now shows the same Alter menu on the shared canvas (`MonoGameCampAlter`, `CampAlterState`; no Pics toggle; mouse works), not yet checked by eye; CoK's text-grid Alter, Order, Speed and Level modes in `CampScreenSession` stay only for a game started without its font. Also built 2026-12-24: the camp menu (`CampCommandMenu`) and Magic menu (`CampMagicMenu`) are shared (DKK and CoK), and CoK's camp shows the camp, Magic, Alter and the Drop / Quit to DOS Yes/No prompts on the canvas (`MonoGameCampMenus`). CoK's camp Display, Memorize (the spell list and the pending "spells OK? Keep" list) and Scribe (its list, the view-only pending list and "scribe these spells?") are on the shared vertical menu too. CoK's camp View Character (sheet, bottom line, items, coins, amount, item questions) is also on the canvas, through `CharacterViewCanvas`, which the party menu uses too. Built 2026-12-24: CoK's camp Cast (spell list, target picker, Lose it?, Fire Shield flame question, row-24 failure toasts, creature messages), Rest (`CampRestMenu`, shared with DKK) and Fix are on the shared canvas; Fix's rules are the shared `CampFixRules` in `Krynn.Core` (DKK and CoK; CoK now cures conditions, decisions CA-1 to CA-4) and its cure messages use the canvas message window; decisions CA-12 to CA-19 in [compare/camp.md](./krynn/dkk/compare/camp.md); not yet checked by eye. Also built 2026-12-24: the rule-book question's layout is the shared `CampRuleBookScreen` (the questions stay per game, CA-9), drawn on CoK's canvas and by DKK; the Save slot question is the shared `CampSlotMenu` (CA-20; the "Quit to DOS" question already was). The View sheet's "Trade with Whom? ", "Trade to? " and "Heal whom? " are on the shared `PartyTargetPrompt` (Select, Up and Down move, Escape cancels; the roster stays on the grid). View > Items > Use on a scroll or item now uses the same shared spell list, target picker, flame question and Lose it? as the camp's Cast (an effect item's "uses an item" sheet and prompt stay on the grid). Built 2026-12-26: the camp's party roster is drawn by the shared `PartyRosterPanel` and takes clicks in the camp menu, the Magic menu and the cast target picker (not in the Alter menus); an effect item's "Use it?" is the shared Yes/No; a click also dismisses the save message and interrupts a rest. Not yet checked by eye. Built 2026-12-27: camp's message lines, save-failure message, Saving notice and position line are drawn on the canvas too; CoK's text grid keeps only camp's frames and picture. Not yet checked by eye.
4. Combat: plan in [krynn/shared-combat-plan.md](./krynn/shared-combat-plan.md), first comparison [krynn/dkk/compare/cbtacts.md](./krynn/dkk/compare/cbtacts.md) (CB-1 to CB-7, CB-9, CB-10 decided 2026-12-24; CB-8a to CB-8f decided 2026-12-24; CB-11 to CB-14 decided 2026-12-24 (DKK); CB-11 item-table check done) (2026-12-24); effects engine comparison [krynn/dkk/compare/effhndlr.md](./krynn/dkk/compare/effhndlr.md) written, EH-1 to EH-9 decided or deferred 2026-12-24 (EH-9 deferred to the `magic.pas` comparison); decisions 1-3 and 5-7 answered 2026-12-24; spell comparison [krynn/dkk/compare/magic.md](./krynn/dkk/compare/magic.md) written, MG-1 to MG-9 all decided 2026-12-24; `charhlp.md` CH-1 to CH-12 decided 2026-12-24, CH-D4 (Paladin caster level) fixed; `combatst.md` CS-1 to CS-3, CS-6 decided 2026-12-24 (CS-6 adds the Alt-M requirement in the shared-combat plan); `pathing.md` P-1 decided 2026-12-24 (per-game terrain data); all combat comparisons answered; slice order in the shared-combat plan updated with every decision (C0 done 2026-12-25: shared `CombatCreature`, `CombatTerrain` and `ICombatPolicy` in `ModernGoldBox.Core.Combat`, DKK and CoK on them; C1 done 2026-12-25: shared terrain probe, pathing and arena grid, CM-3, CM-4 and CM-6 in CoK; CM-5 with the clouds, CM-1, CM-2, CM-7 with C10; C2 done 2026-12-25: shared placement and quick-fight magic kept between fights, DKK's Alt-M left to C7; C3 done 2026-12-25: shared round start, turn order, attack rates and movement; C4 done 2026-12-25: shared turn undead, leadership, helpless rules, and attack and damage rules; C5a done 2026-12-25: shared effect engine and saving throws, DKK on them; EH-10 decided 2026-12-25 (DKK); C5b done 2026-12-25: shared effect handlers in `Krynn.Core`, DKK on them; EH-11 and EH-12 decided 2026-12-25; C5c first part done 2026-12-25: CoK's start-of-turn, end-of-round, zero-hit-point and removal effects on the shared engine; next the rest of C5c) (MG-2 keeps both games' rules for now; MG-5 resolves EH-9); MG-10 to MG-14 decided 2026-12-24; `magic.pas` fully compared; `cbtmap.md` CM-1 to CM-8 and `postcbt.md` PC-1 to PC-8 all decided 2026-12-24; next: `AddScrollSpells` done, remaining comparisons per the plan.

Later games: *The Dark Queen of Krynn* and *Pool of Radiance* are C sources, not Pascal; the comparison step applies in the same way.
A game with no Krynn layer uses the `ModernGoldBox.Presentation` screens only.

### 3. First playable slice

Goal: start DKK, load a party, show the first map, move, run one script, save
and load. A new DKK game starts script 16 of disk 1 at (7, 13) facing east
(`gameinit.pas:252-259`, `eclvm.pas:1748-1756`), and that script chooses the
map and wall sets, so the script comes before the view.

- [x] Share the map format (`ModernGoldBox.Formats.GeoMap` and its codecs).
      Both games read and query maps the same way, and every block of DKK's
      `GEO1`-`GEO3` reads.
- [x] Decode DKK scripts and run the new game's opening: script 16, then
      script 36, which loads map 36. Combat and other effects are stubs; see
      [krynn/dkk/scripts.md](./krynn/dkk/scripts.md).
- [x] Show the first map with DKK's view, which differs substantially from
      CoK's (`view3d.pas`). `--game dkk` plays the opening and draws map 36;
      see [krynn/dkk/view.md](./krynn/dkk/view.md). No input, text or party yet.
- [x] Turn and move, after comparing DKK's `explore.pas`: arrow keys turn and
      step in the 3D view; see [krynn/dkk/view.md](./krynn/dkk/view.md).
      The before-move and after-move script entries run around each step.
- [x] Load an imported party, then save and load a DKK game: `--party`,
      `--load`, F5 and F7; see [krynn/dkk/view.md](./krynn/dkk/view.md). The
      party has no screen yet, and `RecalcStats` is not ported.

### Before phase 4: one list of spell and effect ids

Decided 2026-12-21; see [krynn/dkk/unified-ids.md](./krynn/dkk/unified-ids.md).
It comes before the first DKK code that uses a spell or effect.

- [x] Compare the open effect ids and sweep for ids without a handler
      (done 2026-12-21; the numeric ids found with no handler still need a
      hand check when the list is written).
- [x] Named `SpellKind` and `EffectKind` lists shared by both games
      (`ModernGoldBox.Core.Magic`, generated by
      `tools/generate_unified_ids.py`), and CoK's numbers translated to them
      (`ChampionsMagicIds`, tested). Nothing uses them yet. Many effects are
      still named `EffectN` until their handlers are read.
- [x] CoK code uses the list, with no change in behavior (2026-12-22).
      `SpellId` and `EffectId` hold the shared kinds, and the tables and
      `KnownEffectIds` name them. 156 uses in 55 files still compare or index by
      CoK's number through `ChampionsNumber`: ranges, table indexes and the
      Pascal's literal tests. Those are bijective with the kinds, so behavior
      is unchanged; they can move to names as each system is revisited. All
      3,243 core tests pass with their expectations unchanged.
- [x] Original-format readers translate CoK's numbers (`FromChampions`); CoK
      JSON saves store names (`KrynnMagicNames`). A standard item's `effect`
      byte stays a number: the source reads it as an effect, a spell with a
      pending bit, or an alignment mask. DKK's own saves still store numbers,
      which are the shared numbers already.
- [x] Convert the existing CoK saves on load: character files and slot saves
      are version 2; `KrynnSaveUpgrades` converts version 1 (numbers) while
      reading, through the `upgrade` hook of `SaveEnvelope.Read`.

### 4. Scripts and exploration

- [ ] DKK's script commands. Some opcodes mean something else than in CoK, so
      DKK never falls back to CoK's table.
- [ ] World memory, maps, overland movement and time.

### 5. Camp, magic, items and services

- [ ] Creation, training and progression (DKK goes to higher levels).
- [ ] Spells, effects, camp, items, money, shop, temple and the vault.

### 6. Combat

- [ ] Setup, actions, AI, movement, post-combat.

### 7. Start-up, sound and music

- [ ] Title and intro, sound effects, and DKK's music driver.

### 8. Acceptance

- [ ] The user plays DKK through.

See [krynn/dkk/remaining-work.md](./krynn/dkk/remaining-work.md) for everything still to do on DKK, the decisions it waits for and a suggested order.

## Open questions

- Decided 2026-12-22: the CoK decisions of 2026-12-20 (mouse support, attract demo, message pacing, window icon, fixed year wrap) and
  the CoK user overrides apply to DKK and to shared code, and the UI (text, frames, menus, party panel, message window) is shared code.
- Answered 2026-12-23: code both Krynn games share but other Gold Box games would
  not goes in `Krynn.Core` (see CLAUDE.md, "Layers and overrides").
- Decided 2026-12-23: the races Silvanesti Elf, Qualinesti Elf, Mountain Dwarf, Hill Dwarf and Kender are
  `Krynn.Core` only. The `Race` enum (the same eight ids in CoK and DKK) is `Krynn.Core.Characters.Race`; both
  games' own copies are removed, and `NoKrynnConceptsTests` bars the three race names from `ModernGoldBox.Core`.
- Done 2026-12-23: `CharacterClass`, `Ability` and `CreatureStatus` are `Krynn.Core.Characters` types.
  c_class.pas and c_stat.pas are identical in CoK and DKK. CoK's c_status.pas adds Removed (9) and Exploded (10) to
  DKK's list; the shared enum is CoK's superset (user: Dark Queen of Krynn is expected to use Exploded).
- Done 2026-12-23: sound effects drivers are shared. `ModernGoldBox.Emulation` holds `SoundEffectsDriver` (a game's
  assembled data image plus its `SoundCommandMap`), and `ModernGoldBox.MonoGame` holds `SoundEffectsOutput`, which
  plays the commands. A game supplies only its data and command numbers (CoK and DKK number the silence and enable
  commands differently). `tools/emit_sound_driver.py` generates a game's data class from its `sounddrv.asm`.
- Done 2026-12-23: `CombatFacing` and the direction math (`CombatGeometry`: direction toward a target, opposite,
  facing angle, distance) are shared (`ModernGoldBox.Core.Combat` since 2026-12-25); charhlp.pas DirTowardTarget is the same cone test in CoK and
  DKK. CoK's `CombatPositionGeometry` and DKK's `CombatDirections` only adapt their own position types.
- Done 2026-12-23: saving throws are shared rules in `Krynn.Core.SavingThrows` (`SavingThrowRules`, over an
  `ISavingThrower` that each game's character type implements). fxengine.pas RollSavingThrow is the same in CoK and
  DKK except DKK's Dancing effect (the DKK caller passes a roll of 1). CoK now applies the robe-order moon to a
  mage's throw (fxengine.pas:601-607, which the port had left unimplemented), the same fix as the caster level. Calls
  with no combat session pass no moon. This is the first step of the
  interface approach for the shared character rules (option 3); the next candidates are the caster-level rules and
  the deity effects.
- Decided 2026-12-23 (user): the caster level takes DKK's knight and ranger levels in both games. CoK took 8 off the
  knight level for cleric spells and 8 off the ranger level for mage spells (charhlp.pas:1457-1508); DKK does not
  (1464-1509). The rule is `Krynn.Core.Magic.CasterLevelRules` over `ICasterLevelSubject`. Per game: DKK's Stored
  Fireball (level 15). CoK's earlier-class levels are no longer counted (user, 2026-12-23): no CoK code ever writes
  `classLevels2` or `dualClassThreshold`, so dual classing never occurs; the fields are only read from files.
- Deferred 2026-12-23 (user): a common effect id type, so `Effect` can be shared between games (`docs/krynn/dkk/unified-ids.md`, `character-parts.md`), and whether CoK's item model becomes the flat part. TODO (future), probably before Pools of Radiance; nothing needs it today.
- Decided 2026-12-23 (user, G5): the source defects that read unset or out-of-range memory (B-D1, CM-D1 to CM-D3, CS-D1, P-D1, SH-D1, SH-D4, SH-D8, T-D5, T-D6, GT-D4, CH-D5, CH-D6, CC-D2, CC-D3, PC-D1) are Keep: the port gives them a defined result. Each is marked decided in its comparison document. Their `SOURCE DEFECT (C# requirement)` code comments stay, since CLAUDE.md requires them.
- Decided 2026-12-23 (user, G5 group 3): Fix T-D3 (the temple greeting reads ", how can we help you?"), T-D4 (DKK temple keeps its notice on screen; CoK unchanged for now), SH-D5 (a full item pool refuses the purchase; already so) and SH-D6 (Pool does not redraw; already so).
- Decided 2026-12-23 (user, G5 group 2): Fix CS-D5 (no per-fight tile reload) and SH-D3 (DKK shop prices in 32 bits). The rest of the listed group 2 (CS-D2 to CS-D4, GT-D1 to GT-D3, SH-D2, SH-D7, T-D1, T-D2, CM-D4) are Keep, recorded from the recommendations.
- Decided 2026-12-23 (user, G5 camp): Fix CA-D1 (a memorized Cure Light Wounds rolls 1d8 in Fix, copying CoK), CA-D2 (condition cures at full hit points), CA-D6 (a half-elf is raised), CA-D3 (cure blindness cures the blind member and spends a cure) and CA-D5 (the Knight counts in the raise-dead Constitution bonus), in `CampFix`.
- Decided 2026-12-23 (user, G5): CA-D7 and CA-D10 are Keep: the C# port gives the unset value a defined result (their `SOURCE DEFECT (C# requirement)` comments stay). This closes the G5 list of reviewed source defects.
- Decided 2026-12-23 (user, G5): Fix CA-D9 in both games. Scribing marks only a readable scroll; CoK had kept the source's overlay, so a wand whose charges, effect or special equalled the spell id got its $80 bit set and the scroll stayed unmarked.
- Decided 2026-12-23 (user, G5): Fix CA-D8 in both games. Fix's rest time counts only the members who can cast; a member who cannot no longer repeats the previous caster's minutes and score (so Fix may take longer than before).
- Decided 2026-12-23 (user, G5): Fix CA-D4 and T-D1, copying CoK. Remove Curse (spell, scroll, temple and camp Fix) removes the Cursed effect (36), not the literal 43. The port also had the camp and temple detection at 43 instead of the source's 36; both now look for 36.
- Decided 2026-12-23 (user, G5): Fix CH-D2, copying CoK. DKK fighters sweep level-0 enemies: the budget is the attack level (highest Fighter, Paladin, Knight or Ranger level, else 1; the Paladin is the user's addition, as CoK is to get Paladins soon) set at the start of each turn, and the sweep is wired into the AI and the manual attack. This makes DKK fighters stronger than the original DKK.
- Fixed 2026-12-23: mouse clicks did nothing under Wayland in every game and in the game picker. MonoGame's `Mouse.GetState` took a screen-wide pointer position the window could not have and subtracted the window's position; `ModernGoldBox.MonoGame.WindowPointer` reads it from SDL relative to the window. DKK's vertical lists also ignored clicks (the list's own click area was not passed on). `GOLDBOX_MOUSE_DEBUG=1` shows the pointer in the title and prints each click to the console.
- Built 2026-12-23: DKK draws the original mouse arrow (`gdconsts.pas:2394-2399` cursorMaskEga, hot spot 0,0, set by `gameinit.pas:69-74`) through `ModernGoldBox.Presentation.MouseCursorMask`, the DOS driver's AND/XOR rule; the system pointer is hidden over the game's frame. `FrameBounds()` uses the backbuffer size, as the viewport is the 320x200 frame while it is drawn.
- Built 2026-12-23 (user): DKK's party menu offers Initialize Mouse/Joystick again (`chargen.pas:2005-2147`) while no one is current. "mouse on" / "mouse off" turns the mouse over and "disable both" turns it off; with it off, clicks are ignored (`gameio.pas:122-123`) and no pointer shows over the game. No joystick row (D7). The choice lasts for the run only: the source rewrites krynn.cfg, the port has no settings writer yet (PORT DEFECT).
- TODO (user, 2026-12-23): the same Initialize Mouse/Joystick choice (mouse on and off) in CoK's party menu; see `docs/krynn/cok/pending/port-status.md`.
- TODO (user, 2026-12-23): mouse input on every CoK menu; today only the Play / Demo prompt and the main menu take a click. See `docs/krynn/cok/pending/port-status.md`.
- Done 2026-12-25 (CH-D4, decided 2026-12-24): a Paladin of level 9 or more casts cleric spells at the Paladin level (`Krynn.Core.Magic.CasterLevelRules`); the DKK source gives 6 (`charhlp.pas:1472-1480`).
- Done 2026-12-25 (`Krynn.Core.Combat.AttackLevelRules`): Paladin added to CoK's sweep level (`charhlp.pas:750-765` names Fighter, Knight and Ranger only) so both games agree.
- Decided 2026-12-23 (user): sound and music keep the original drivers, run in the 8086 host of `ModernGoldBox.Emulation`, for CoK and DKK (both games' Audio projects reference it). TODO (future): modern synthesis as a second option, such as the Roland MT-32 title music (`MIDI.DAX`, now refused by `SoundCard.Parse`) or General MIDI output.
- Decided 2026-12-23 (user): quick save is a separate file outside the slots A to J; the Load menu offers "Quick" when it exists (a port addition, no Pascal counterpart).
- Decided 2026-12-23 (user: "video adapters, we'll do VGA-style indexed canvas only"): no CGA, EGA or Tandy rendering; one VGA-style indexed canvas. The per-adapter routines of `blit` (BlitCell/BlitClipped for Cga, Ega, Tandy) and `textrend` (RenderChar for each adapter, the EGA graphics-controller setup and FillRectEga) are Not applicable in the DKK routine mapping; CoK follows the same rule.
- Decided 2026-12-23 (user): CoK's dual-class machinery is removed. No CoK code ever writes `classLevels2` (the earlier
  class levels) or `dualClassThreshold` (grep of `origin source/champions-of-krynn/src`), so dual classing never occurs;
  the source only reads them. `CharacterProgression` no longer has `EarlierClassLevels`, `DualClassThreshold`,
  `EarlierClassActive`, `CurrentDualClassLevel` or `EffectiveLevel`; each read site counts the plain class level. The
  port's own save drops both fields, and original-format character files are written with zeros at offsets 215 and
  257-264 (original DOS saves are not supported as a round trip). Differences from the source are `PORT DEFECT`
  comments at the sites that changed: caster level, dispel cloud owner level (magic.pas:1620-1622), the ECL mage level
  (eclmenu.pas:511-513), party strength, the Knight level bucket and the saving throws.
- Decided and done 2026-12-23 (user: "build the shared money rules without the defects"): pool, share, take, give-steel, trade and
  drop live in `Krynn.Core.Treasure.PartyMoneyRules` over `IMoneyHolder`; both games adapt their characters. Fixed in both: 16-bit
  pool/share/take values, Take testing overload before cutting to the pool, Share dividing by members that are not paid, and (DKK)
  a kept stone lost for a character with no items. Details: `docs/krynn/dkk/compare/money.md` M-D1 to M-D5.
- Decided 2026-12-23 (user: "make mutable the standard for all games"): character state is mutable in every game, as in the Pascal
  and C sources, which change characters in place through pointers. Shared rules reach a character through small interfaces
  (`ISavingThrower`, `ICasterLevelSubject`, `IMoneyHolder`), so they do not depend on a game's character type. Snapshots (save, undo,
  before/after) are copies made on request, not a reason for immutable types. CoK already follows this; DKK's immutable
  `DeathKnightsCharacter` records (changed with `with` and `ref`) are to be moved to mutable types. Migration in progress (user, 2026-12-23: full in-place
  rewrite, nested parts as separate mutable classes). Slices 1 and 2 done 2026-12-23: `DeathKnightsCharacter` and its parts
  (`Identity`, `AbilityScore`, `Progression`, `HitPoints`, `Money`, `AttackProfile`, `CombatStats`, `Appearance`, `MemorizedSpell`,
  `SpellBlock`, `ScrollSpell`, `Item`, `Effect`) are sealed classes with settable properties and a deep `Clone()`
  (`ICharacterPart<T>`); there is no `with` on a character and no `ref DeathKnightsCharacter`. Rules change the creature's character in
  place; `part.With(edit)` is a copy-then-edit helper for values built from another part, and tests compare parts by value with
  `AssertValue.Equal` (the classes have no value equality). Slice 3 started: `AbilityScore` (CoK and DKK `TStatPair`, two bytes, base and current, identical) is now one
  mutable class in `Krynn.Core.Characters`; CoK's immutable record is gone. Slice 4: CLAUDE.md "Characters and shared rules" describes
  the parts standard. Slice 3 compared every other part (effect, item, money, hit points, progression, spell block): see `docs/krynn/dkk/compare/character-parts.md`. None other matches in both the Pascal record and the C# model, so they stay per game.
- Done 2026-12-23: CoK's caster-level moon is passed as an `IRobeMoonSource`
  (no process-wide static). `ChampionsEncounterSetup.RobeMoon` carries it in combat (the
  script handler reads the zone 0 moon words); the camp spell command gets it
  from the camp session's world. Post-combat loot casts (cure and detect
  spells) and monster dispels pass none, so no moon applies there.
- No source is available here for most later games, so how to port them, and in
  what order after DKK, is not decided.

## Status values

Use the same values in every status document and in the routine trackers:

| Status | Requirement |
|---|---|
| Not started | No C# owner. |
| Partial | Some of the behavior is ported. The missing or stubbed part is named. |
| Implemented | The full behavior is ported and covered by tests whose expectations are derived from the cited Pascal lines. |
| Verified | Implemented, and compared with a reproducible reference observation or accepted by the user. |

Decided 2026-12-23 (user, G6): Verified is given by system. When the user accepts a system in its acceptance document
(`docs/krynn/dkk/pending/`, moved to `completed/`), that system's Implemented routines become Verified in the routine mapping. A routine
is never Verified from unit tests alone, and Partial rows stay Partial. A reproducible reference observation from the original game
also counts, for the routines it covers.
| Intentionally deferred / Not applicable | The reason is recorded. |

Decided 2026-12-24 (user): a shared screen is accepted once. When the user accepts it in one game, its routines become Verified in
every game that uses it without an override. Each other game then needs a short smoke checklist for that screen in its acceptance
document (open the screen, pick each row once, leave it), and a full check of its own overrides and data.

Scaffolding, a matching name, and tests that only restate the C# do not justify
**Implemented**.
