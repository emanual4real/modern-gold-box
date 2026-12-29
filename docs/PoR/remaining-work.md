# Pool of Radiance: remaining work

The order of the work and the sharing strategy are in [PLAN.md](./PLAN.md).

## Phase 0: foundations

- [x] Settle the data release (see below).
- [x] Read every archive with the existing codecs; list the gaps.
- [x] Disassemble every script with a PoR operand layout.
- [x] Core and Formats projects, `PoolOfRadianceModule`, `--game por` and the
      startup-screen entry (listed as not yet playable).
- [x] `tools/por_routine_tracker.py` accepts **Implemented** and **Verified**,
      with a Test column.
- [x] `tools/pascal_routine_compare.py` compares PoR too (`--games dkk por`).
- [x] PoR added to `CLAUDE.md`.

## Data release (2026-12-27)

`GAME.OVR` in `original content/POOLRAD/GAME/POOLRAD/` is the release that
`re/inputs.toml` pins, with two bytes patched. At file offset `0xCD8`, in
`CheckCodeWheel` (`src/OVL02.PAS`), the conditional jump `75 02` is replaced by
`90 90`, so the code wheel accepts any answer. Restoring the two bytes in memory
gives the pinned SHA-256
`14e2b132470cbae275d8d925ddeeb9e370fdc5a7cfd4564ea3212dd4956ca722`. The
decompilation therefore describes this copy, apart from that check.

`START.EXE` matches. Of the other manifest entries, saved-game files differ or
are absent, as expected of a played copy, and two files that the decompilation
itself produces are not in the game folder.

## Archives

`dotnet run --project tools/PoolOfRadiance.DataProbe` reads the game folder
without changing it. All 113 DAX files (1,245 blocks) open. "Reads" means a codec
accepted the block; no pixels or values were compared with the original.

| Data | Existing code that reads it | Where it is | Gap |
|---|---|---|---|
| `GEO` (29 maps) | `DaxGeoMapCodec` | ModernGoldBox | None |
| `ECL` (29 scripts) | `DaxEclScriptCodec` with code base `$9900` | ModernGoldBox | None |
| Font (`8X8D1` block 201) | `GameFontCodec` | ModernGoldBox | None |
| `TITLE`, `HEAD`, `BODY`, `CHEAD`, `CBODY`, `CPIC`, `COMSPR`, `ICON`, `BACPAC`, `DUNGCOM`, `RANDCOM`, `WILDCOM`, `SQRPACI`, `8X8D` pictures | `DaxPictureCodec` | ModernGoldBox | None |
| `8X8D` symbol sets | `SymbolSetCodec` | ModernGoldBox | None |
| `PIC` (92 blocks) | `PicAnimationCodec` | ModernGoldBox | None |
| `SPRIT` (88 blocks) | `SpriteAnimationCodec` | ModernGoldBox | None |
| `FINAL5` (8 blocks) | 5 by `DaxPictureCodec`, the other 3 by `PicAnimationCodec` | ModernGoldBox | None |
| `WALLDEF` (38 blocks) | `WallDefCodec` | ModernGoldBox | None |
| `ITEMS` | `BaseItemFileReader` | ModernGoldBox | None |
| `ITEM1` to `ITEM8` (46 blocks) | `PoolItemBlock`, on the shared `ItemRecord` | ModernGoldBox | None |
| `MON*CHA`, `MON*ITM`, `MON*SPC` | The DAX container only | | PoR record codecs (phases 2 and 4) |

The table shows the state after the phase 1 codec move. No result changes the order
of E4 and E6: phase 1 still needs E6 first.

## Scripts

The probe follows every path from the five entry points of each script: 16,024
commands, 98.1% of the code bytes. The length of each command agrees with
`tools/maps/ecldis.py` of the decompilation.

Six scripts (`ECL2` blocks 9 and 15, `ECL4` 21, `ECL5` 7, `ECL6` 28, `ECL8` 16)
have a path that does not decode. Each starts at the command after a computed
jump (command 37), which the original runs when the selector is larger than the
list (`OVL03.PAS:1256`). Those bytes are data or an invalid address. Whether a
selector can be that large is not checked.

- [ ] Phase 3: check the selector ranges of those jumps.
- [x] `SkipCommand`'s wrong operand counts (`OVL07.PAS:1037-1038`) are reproduced
      (`PoolOfRadianceEcl.SkipLayout`, a `SOURCE DEFECT`). No production script puts a
      condition before an affected command on a path from its entry points (checked 2026-12-28).

The probe's codec and script results come from the local game files, so no test
covers them. The tests cover the operand layout and the `$9900` base with
synthetic scripts.

## Phase 1: walk around Phlan

- [x] E6, codecs: `PicAnimationCodec`, `SpriteAnimationCodec`, `SymbolSetCodec` and
      `WallDefCodec` are in ModernGoldBox. CoK's codecs keep their own limits on top.
- [x] E6 and E4, view: the wall slices and the area map are drawn by
      `DungeonViewRenderer` in ModernGoldBox. Each game draws its own backdrop. CoK
      still draws its own view.
- [x] PoR wall set and symbol bank loading (`PoolOfRadianceGraphics`).
- [x] Title pictures and credits.
- [x] New Phlan: 3D view, area map, turning and walking, clock, search and look,
      with a made-up party. `--game por` runs it (`--skip-intro` starts in the game).
- [x] `PoolOfRadiance.Presentation` and `PoolOfRadiance.MonoGame`.
- [x] PoR masks wall symbols with color 13, as DKK does (`OVL34.PAS:18`).
- [x] Locked doors: Bash, Pick and Knock, by CoK's rules (`LockedDoorRules`; user, 2026-12-29).
- [x] Title keys follow DKK's rule (user, 2026-12-27): a key skips to the credits,
      which wait for a key.
- [x] Mouse, as in the Krynn games (user, 2026-12-29, D1).
- [x] Message pacing, as in the Krynn games (D1): the Speed setting paces story text,
      script pauses and messages.
- [x] The area map shows the explored squares, as in the Krynn games (D1).
- [x] Frame drawers compared (E6): DKK and CoK draw 40-column border tile tables and PoR
      three-symbol windows (`PoolOfRadianceFrame`), so they stay separate.
- [ ] Play it and compare with the original: nothing has been compared on screen. This
      needs the user at the original game.

Walking off the map is blocked until the scripts run. New Phlan's sky colors are
taken from what its script stores (`ECL3` block 0).

Changing areas is not part of phase 1 (user, 2026-12-27); it comes with the script
machine in phase 3.

## Phase 2: characters and party

- [x] Character record, class and race tables, creation rules and class statistics
      (`PoolOfRadiance.Core/Characters`). The source never applies the racial roll
      adjustments (`OVL16.PAS:716`), and the port keeps that.
- [x] Hit points roll and Constitution bonus follow the Krynn games (user, 2026-12-27;
      [decisions](../decisions.md)). Tell players in `docs/user/improvements.md` when
      creation reaches the screen.
- [x] Creation flow and sheet on the shared screens, with DKK's layout and words (user,
      2026-12-27): `PoolOfRadianceCreationHost`, `PoolOfRadianceSheet`. Reached from the party menu.
- [x] Head and body portraits (`ChooseHeadAndBody`), an optional step of the shared screen
      (`IPortraitChooser`), on the sheet through `CharacterSheetLayout.PortraitRight`.
- [ ] Portraits outside tile set 3: the original hides them there (OVL19.PAS:172); the port has no other area yet.
- [x] Combat icon art (`CHEAD`, `CBODY`) for the icon editor, at creation and in camp's Alter, through
      `HeadAndBodyIconArt`, which DKK uses too.
- [x] Sheet: weapon, armor, encumbrance and the values items change (`RecalcCombatValues`).
- [ ] Sheet: the NPC tag, statuses, and Haste and Slow on the movement shown.
- [x] Party menu after the titles (`PoolOfRadianceFrontEnd`): create, drop, view, add,
      remove, begin and exit.
- [x] Character files in the port's own format (`PoolCharacterFiles`), on the shared
      `CharacterFiles`, which DKK uses too. CoK still has its own file services.
- [x] Paladin and Ranger classes (user, 2026-12-27; [decisions](../decisions.md)).
- [ ] Paladin and Ranger later: Cure Disease, protection from evil and the ranger's damage bonus (combat), spells.
- [x] Modify characters (`PoolModification` on the shared `CharacterModifyScreen`). Strength steps are
      `ModernGoldBox.Core.Characters.AbilityStepRules`, shared with CoK and DKK. Clicking a field does nothing yet,
      as in the other games.
- [x] Items, reading: the `ITEMS` reader, the item class and the 63-byte item record moved to
      ModernGoldBox (they match DKK's); `PoolItemBlock` reads `ITEM1` to `ITEM8`.
- [x] Items on characters: inventory, saving, and Items under View (Ready, Trade, Drop, Halve, Join) on the
      shared screen. Shops and found treasure give characters items (phase 3).
- [x] Values readied items change: armor class, to hit, damage, movement (`RecalcCombatValues`), and the sheet's
      weapon, armor and encumbrance lines.
- [ ] The second attack and the sweep attacks (combat).
- [ ] Using an item, and the effects of readied items (phase 5).
- [x] Money rules (E3): the Krynn games' rules moved to ModernGoldBox and PoR's characters use them (user,
      2026-12-27). Trade and Drop under View are on them.
- [x] Coin values in gold and payment (training).
- [x] Pool, share, take and appraisal, in shops and temples.
- [x] Found treasure (command 36 with no shop, temple or monsters): the companions' shares (`HirelingShareRules`,
      shared with CoK), the experience and the treasure menu on the shared `TreasureScreen`. Not tried in a window.
- [ ] The treasure menu after a fight (phase 4), and its Detect (phase 5).
- [x] Training (`PoolTraining`, on the shared `LevelTrainingRules` and `TrainingScreen`): fees, race limits, hit
      points and a magic-user's new spell. Paladins and rangers stop at level 8 (user, 2026-12-27).
- [x] Training halls (command 56, screen 0): a script opens the party menu with Train Character, and Begin
      Adventuring goes back. New Phlan's thieves' hall (block 11) was opened from its script; not tried in a window.
- [ ] Training's conscious check, drained levels and the STING cheat (with states, combat and cheats).
- [x] Camp (`PoolOfRadianceCamp`, on the shared `CampScreens`): view, rest, the day's healing, Alter (order, drop, speed,
      level) and save. Timed effects run out with rest and walking (`PoolRest`).
- [x] Camp: Memorize and Scribe with PoR's spell memory, on the shared `SpellPreparationScreen`; rest takes the study time
      and finishes the spells (`PoolSpells`, `PoolRestingParty`). Not yet seen in a window.
- [x] Camp: the Magic menu's Display (`PoolEffectList`, on the shared list). Effects are named by the rule all
      three games share (`EffectListRows.NameOf`). No character can have a listed effect until Cast is ported.
- [ ] Camp: the Magic menu's Cast (spell effects, phase 5). A cast spell stays memorized (user, 2026-12-29, D1).
- [x] Camp: Fix (user, 2026-12-27), on the shared `CampFixRules` (`PoolFixMember`). Not yet seen in a window.
- [ ] Fix's cures of states (death, petrifying, poison, blindness, curses), which characters cannot be in yet.
- [ ] Camp: the camp picture, and the random interruption of rest (scripts, phase 3).
- [ ] Difficulty's effect on fights (phase 4).
- [x] Saved games in the port's own format (`PoolGameSaves`), slots A to J from the party menu, on the shared
      `SaveSlots`. A save holds the party, its place, the clock and the script's variables and bytes.
- [x] Saved games: the script's variables and bytes (user, 2026-12-28).
- [ ] Saved games: the tile set, view mode, wall sets and picture settings, once the screen uses them.
- [x] Saving from camp, with the game speed and difficulty.

## Phase 3: scripts and town

- [x] E1, first step: `ModernGoldBox.Scripting.ScriptInterpreter` holds the control flow and data commands, and DKK's
      `ScriptMachine` derives from it (user, 2026-12-28: D2). DKK behaves as before.
- [x] PoR's script machine on it (`PoolScriptMachine`, `PoolScriptMemory`): loading a script, its five entries, the
      address blocks and the party's place. It keeps the original's differences: RETURN with no caller goes on, a
      division keeps no remainder, CompareBothPairs compares numbers only.
- [x] The selected character behind $6B00 to $6EFF, with select character (10), choose party member (57) and lose
      money and items (40) (user, 2026-12-28). Synthetic tests only.
- [ ] Of those fields: memorized spells, status, side, quick fight, the monster experience, and tile and wall sets.
- [x] Text, menus, typed answers, pictures, pauses, and the map and wall set commands (user, 2026-12-28). The
      events and the script player moved to `ModernGoldBox.Scripting` and `ModernGoldBox.Presentation`, which DKK uses too.
- [x] New Phlan's step and search entries run around each command in the window (`ExplorationScreen`), and the setup
      entry once. Checked on rendered screens with the game data; not tried in a window.
- [x] The encounter display (commands 12, 13 and 28), with the head and body close-up. The setup entry now plays for a
      new party: Rolf's tour runs to its end. The sprite drawing is shared with DKK (`DungeonViewRenderer.DrawSprite`).
- [x] Saved games keep the script's variables and bytes, and the setup entry runs for a loaded game too. New Phlan's
      only loads its map and wall sets then (checked with the game data).
- [x] Changing script (32), with the map and wall sets loaded on the screen and kept in saved games (user, 2026-12-28).
      The boat to Sokal Keep checked on rendered screens with the game data.
- [ ] The maps of the land (script blocks 25 to 27), which command 32 refuses, and the area doors.
- [x] The party commands: strength (29), scan (30), ranger (34), surprise (35), find item (50), pass time (52) and find
      memorized spell (59, which has no effect in the original) (user, 2026-12-28). Synthetic tests only.
- [x] Shops and temples (command 36) on the shared `ShopTempleScreen`, with their stock from command 39: buy, sell,
      identify, appraise, pool, share, take and the nine cures (`PoolShopRules`, `PoolTempleRules`). Payment and bought
      stacks follow the Krynn games ([decisions](../decisions.md)). New Phlan's temple and weapon shop were opened from
      its scripts and checked on rendered screens; not tried in a window.
- [x] Command 39's random treasure (`PoolRandomTreasure`; used outside New Phlan only). Synthetic tests; the item
      names checked with the game's item table.
- [x] The encounter menu (41) and parlay attitude (44), and MovementRange. The menu's rules are CoK's, now
      `ModernGoldBox.Scripting.EncounterMenu`. Synthetic tests only; not tried with the game data.
- [x] Add monsters (11) records each group, and clear (28) drops them.
- [x] Command 11 loads its monsters (`PoolMonsterRecord`), with the fight fields. All 172 records of the game data read
      (`DataProbe`). Bare-handed damage and Strength bonuses follow the record, for companions too.
- [x] Battle setup in a dungeon (`PoolBattleSetup`): the arena on the shared `DungeonArenaBuilder`, PoR's terrain table
      and `ICombatPolicy`, and both sides placed by the shared `CombatPlacement`. Synthetic tests; not yet run by a script.
- [x] The battle screen (`PoolBattleScreen`) on the shared `CombatView`: a script's fight is set up and drawn with the
      `DUNGCOM`, `RANDCOM`, CPIC and head-and-body pictures; a key leaves it and the script stops. Rendered from the game
      data outside the game; not tried in a window.
- [x] The shared `CombatMap` reads each game's cloud terrain (`ICombatPolicy.SpecialTerrains`).
- [ ] Battle screen: the status pane, the opening "A battle begins..." line, the COMSPR pictures, and the other pictures
      of an area with no fight on the dungeon map (the script just stops).
- [ ] See the combat screen in the original game: by its code the whole background is dark gray there (colors 0 and 8
      exchanged), which the port follows.
- [ ] The wilderness arena (`BuildWildernessMap`), with the maps of the land.
- [ ] Raise Dead and Stone to Flesh, which wait for character states. No vault (Deposit) yet.
- [x] Special screens (56): the party menu and the camp (the inn's).
- [x] Computer members (54): the monster record, items and effects (`PoolMonsterRecord`), its portrait and colors
      (`PoolCompanions`), the "(NPC)" tag, and no trading, selling or pooled money for it. All six the scripts add were
      loaded from the game data, saved and read back; not tried in a window.
- [ ] A computer member in a fight: morale and the monsters' side (kind $18) (phase 4).
- [ ] New Phlan's fights are shown and stop at command 36 (phase 4).
- [ ] The ending narrative (command 56, screen 8).
- [x] Typed answers from the keyboard, with Backspace and punctuation (`ScriptPlayer.TakesText`). Not tried in a window.
- [ ] The script commands still missing. Each one stops the script with "Not ported yet". Use counts are commands
      reached by `DataProbe`'s walk of the game's scripts (temporary counter, 2026-12-29).
  - [ ] 46, damage the party: traps and the like (`OVL03.PAS:1768`). 48 uses in 7 blocks.
  - [ ] 61, clear the picture window (`OVL03.PAS:1923`). 27 uses in 4 blocks.
  - [ ] 60, draw a line of glyphs at the text cursor (`OVL03.PAS:2127`). 12 uses in 3 blocks.
  - [ ] 45, engine actions. Redraw ($2C90), sound ($BA03, silent) and the words that name no action are
        handled. Missing: step the party forward
        ($C01E, 18 uses), wall probe ($C018, 18) and duels ($8000 and $8001, 3).
  - [ ] 33's third operand: the combat tile set outside the wall view.
  - Command 31 has no handler in the original either.
- [ ] Journal references.
- [ ] CoK's `EclVirtualMachine` moves after PoR runs (user, 2026-12-29, D3).

## Later phases

See [PLAN.md](./PLAN.md), section 5. Decision D5 is open, and D4 waits for the end of the port.
