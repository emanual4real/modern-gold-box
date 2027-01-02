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
list (`OVL03.PAS:1256`). Those bytes are data or an invalid address.

None of the six selectors can be that large with the shipped data (checked
2026-12-29, by reading each script's setting of the selector):

| Script, jump | Selector | Largest value, list length |
|---|---|---|
| `ECL2` 9 `$9CF2` | a counter, left by a match below 8 | 7, 8 |
| `ECL2` 15 `$9B2E` | table at `$9B5B`, by the map square's event (0 to 18 on that map) | 12, 13 |
| `ECL4` 21 `$AED8` | a start plus a fight count, from each of its five entries | 7, 8 |
| `ECL5` 7 `$99C9` | table at `$99E8` | 2, 3 |
| `ECL6` 28 `$A6BD` | a two-word menu | 1, 2 |
| `ECL8` 16 `$9AEE`, `$9B7E` | tables at `$9B18` and `$9BAC` | 3, 4 and 5, 6 |

- [x] Phase 3: check the selector ranges of those jumps. Nothing to port.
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
- [x] Sheet: Haste and Slow on the movement shown. The NPC tag and statuses show.
- [x] Party menu after the titles (`PoolOfRadianceFrontEnd`): create, drop, view, add,
      remove, begin and exit.
- [x] Character files in the port's own format (`PoolCharacterFiles`), on the shared
      `CharacterFiles`, which DKK uses too. CoK still has its own file services.
- [x] Paladin and Ranger classes (user, 2026-12-27; [decisions](../decisions.md)).
- [x] Paladin's protection from evil and the ranger's damage bonus against the giant class (2026-12-29), as DKK gives
      them, on the shared handlers. Characters made earlier lack them. No spells: DKK's paladins cast from level 9 and
      its rangers get only a druid slot at 8, and these classes stop at 8 in a game with no druid spells.
- [x] Paladin's Cure Disease, in all three games (user, 2026-12-29): it removes what the temple's Cure Disease does,
      once a week and once more for each five levels.
- [x] Modify characters (`PoolModification` on the shared `CharacterModifyScreen`). Strength steps are
      `ModernGoldBox.Core.Characters.AbilityStepRules`, shared with CoK and DKK. Clicking a field does nothing yet,
      as in the other games.
- [x] Items, reading: the `ITEMS` reader, the item class and the 63-byte item record moved to
      ModernGoldBox (they match DKK's); `PoolItemBlock` reads `ITEM1` to `ITEM8`.
- [x] Items on characters: inventory, saving, and Items under View (Ready, Trade, Drop, Halve, Join) on the
      shared screen. Shops and found treasure give characters items (phase 3).
- [x] Values readied items change: armor class, to hit, damage, movement (`RecalcCombatValues`), and the sheet's
      weapon, armor and encumbrance lines.
- [x] The second attack form and the sweep attacks (`SweepAttackRules`, shared with CoK and DKK).
- [x] Using an item, and the effects of readied items (phase 5).
- [x] Money rules (E3): the Krynn games' rules moved to ModernGoldBox and PoR's characters use them (user,
      2026-12-27). Trade and Drop under View are on them.
- [x] Coin values in gold and payment (training).
- [x] Pool, share, take and appraisal, in shops and temples.
- [x] Found treasure (command 36 with no shop, temple or monsters): the companions' shares (`HirelingShareRules`,
      shared with CoK), the experience and the treasure menu on the shared `TreasureScreen`. Not tried in a window.
- [x] The treasure menu after a fight (`PoolAftermath`). Not tried in a window.
- [x] The treasure menu's Detect (phase 5).
- [x] Training (`PoolTraining`, on the shared `LevelTrainingRules` and `TrainingScreen`): fees, race limits, hit
      points and a magic-user's new spell. Paladins and rangers stop at level 8 (user, 2026-12-27).
- [x] Training halls (command 56, screen 0): a script opens the party menu with Train Character, and Begin
      Adventuring goes back. New Phlan's thieves' hall (block 11) was opened from its script; not tried in a window.
- [x] Training's drained levels (phase 5).
- [x] The training cheat (J in the party menu, `OVL16.PAS:305-310`), in developer mode (decided 2026-12-29).
- [x] View on the area screen (2026-12-29): the shared sheet and Items, as from camp, with Home and End to choose the
      member (`OVL14.PAS:412`). Synthetic test; not tried in a window.
- [x] Camp (`PoolOfRadianceCamp`, on the shared `CampScreens`): view, rest, the day's healing, Alter (order, drop, speed,
      level) and save. Timed effects run out with rest and walking (`PoolRest`).
- [x] Camp: Memorize and Scribe with PoR's spell memory, on the shared `SpellPreparationScreen`; rest takes the study time
      and finishes the spells (`PoolSpells`, `PoolRestingParty`). Not yet seen in a window.
- [x] Camp: the Magic menu's Display (`PoolEffectList`, on the shared list). Effects are named by the rule all
      three games share (`EffectListRows.NameOf`).
- [x] Camp: the Magic menu's Cast, on the shared `CastScreen` and the fights' spell caster (`PoolCampMagic`). A cast
      spell stays memorized (user, 2026-12-29, D1). Effects that run out in camp or on the road end as they do in a
      fight. Not yet done: the messages such an end makes are not shown.
- [x] Camp: Fix (user, 2026-12-27), on the shared `CampFixRules` (`PoolFixMember`). Not yet seen in a window.
- [x] Fix's cures of states: blindness and curses. Death, petrifying and poison have no cure spell of PoR's levels; a temple does them.
- [x] Camp: the camp fire picture (first frame only), the random interruption of rest, and the area's entries before
      a camp and after a broken one.
- [x] Difficulty scales enemy hit points as in DKK (user, 2026-12-29), on the rule all three games share
      (`MonsterGroupRules.HitPoints`). Not tried in a window.
- [x] Saved games in the port's own format (`PoolGameSaves`), slots A to J from the party menu, on the shared
      `SaveSlots`. A save holds the party, its place, the clock and the script's variables and bytes.
- [x] Saved games: the script's variables and bytes (user, 2026-12-28).
- [x] Saved games: the tile set and wall sets, in the script's words. Picture settings are not applicable: the chosen
      camp menu has no Pics.
- [x] Saved games: the view, from the script block and word `$49E6`.
- [x] Saving from camp, with the game speed and difficulty.

## Phase 3: scripts and town

- [x] E1, first step: `ModernGoldBox.Scripting.ScriptInterpreter` holds the control flow and data commands, and DKK's
      `ScriptMachine` derives from it (user, 2026-12-28: D2). DKK behaves as before.
- [x] PoR's script machine on it (`PoolScriptMachine`, `PoolScriptMemory`): loading a script, its five entries, the
      address blocks and the party's place. It keeps the original's differences: RETURN with no caller goes on, a
      division keeps no remainder, CompareBothPairs compares numbers only.
- [x] The selected character behind $6B00 to $6EFF, with select character (10), choose party member (57) and lose
      money and items (40) (user, 2026-12-28). Synthetic tests only.
- [x] Of those fields: memorized spells, status, side, the monster experience, and wall sets.
- [x] The quick fight flag: saved, and behind a script's word $10C (`OVL07.PAS:400-495`).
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
- [x] The maps of the land (script blocks 25 to 27) and the area doors (below).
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
      `DUNGCOM`, `RANDCOM`, CPIC and head-and-body pictures. A key leaves it once the fight is over, and the script
      stops. Rendered from the game data outside the game; not tried in a window.
- [x] The shared `CombatMap` reads each game's cloud terrain (`ICombatPolicy.SpecialTerrains`).
- [x] Fights play out with the computer on both sides (`PoolFightSession`, on the shared `CombatLoop`, `CombatAi`,
      `AttackResolver`, `CombatMoveReactions`, `CombatCuePlayer`): rounds, initiative, moves, melee, free attacks,
      morale, flight and surrender, dying and bandaging line. Synthetic tests, and every monster record of the game
      data fought once outside the game; not tried in a window or compared with the original.
- [x] Manual control (`PoolManualActions`, `PoolCombatControl` on the shared `CombatControl`): the shared menu (user,
      2026-12-29), the flee and attack-ally questions, 'Continue Battle:', and space taking back
      the computer's members. Synthetic tests, and every monster record played with random input outside the game; not
      tried in a window or compared with the original.
- [x] View in a fight (2026-12-29): the shared sheet and Items, with no Trade, and the panel's weapon. Alt-M (Magic
      on/off), Alt-Q and the space bar are the shared control's. Synthetic tests; not tried in a window.
- [x] The original's cheat in a fight (Alt-X, `OVL13.PAS:2095-2130`), in developer mode (decided 2026-12-29).
- [x] Lay on Hands (a port addition from the Krynn games) stays out of View in a fight, as in DKK
      (`viewchar.pas:1179-1185`; decided 2026-12-29).
- [x] After a fight (`PoolAftermath`): experience and loot from the monsters, the fallen getting up, a party that fled
      leaving behind whoever did not run, a destroyed party, the treasure menu, and the script going on with its outcome.
      Synthetic tests, and every monster record's fight settled outside the game; not tried in a window.
- [x] Missiles and thrown weapons (2026-12-29): a ranged weapon's rate and reach, ammunition used up, thrown
      weapons left in the treasure, parting shots, no guarding with a bow, and what flies (`PoolMissile`). The computer
      readies weapons and a shield by the shared `WeaponAndArmorRules`, moved down to `ModernGoldBox.Core`; its choice has
      not been compared with `UseBestItem` line by line. Synthetic tests and a replay of all 172 monster records; not
      tried in a window or compared with the original.
- [x] Fight code PoR shares with the Krynn games moved down (2026-12-29): `SteppedFight`, `CombatPlayback`, the
      `ManualActions` defaults, `RangedWeaponRules` and `FlightShapes`.
- [x] A script selects a monster by its place after the members (2026-12-29, `OVL03.PAS:390-401`), as New Phlan's
      brawl does for its allies. Before, the writes went to the selected member, who then counted as computer-run.
- [x] A creature of the monsters' race joins as a companion (New Phlan's acolyte), as in `OVL17.PAS:488-530`, and is saved.
- [x] Attacking an ally starts the brawl (`OVL13.PAS:1564-1592`), and each round passes a minute (`OVL08.PAS:318`).
- [x] Turning undead, for the player and the computer (`PoolTurnUndead`), by the original's rule with the table now
      shared with the Krynn games. Synthetic tests; not tried in a window or compared with the original.
- [x] Battle screen: the cursor and the effect pictures from `COMSPR`, and arena tiles under the combat palette.
- [x] Battle screen (2026-12-29): the turn's creature takes the cursor and the panel on computer turns too, and "A battle
      begins..." stays on row 24 (`CombatOpeningLine`, moved from CoK to `ModernGoldBox.Presentation`). Drawn from the
      game data outside the game.
- [ ] See the combat screen in the original game: by its code the whole background is dark gray there (colors 0 and 8
      exchanged), which the port follows.
- [x] The wilderness arena (2026-12-29, `PoolWildernessArena`, `OVL10.PAS:185-625`) on `WILDCOM`. DKK's and CoK's
      builders use other tiles and odds, so it is PoR's own. Drawn from the game data outside the game.
- [x] Raise Dead and Stone to Flesh.
- [x] Vault (Deposit): not applicable, the original has none (no vault or deposit in its source).
- [x] Special screens (56): the party menu and the camp (the inn's).
- [x] Computer members (54): the monster record, items and effects (`PoolMonsterRecord`), its portrait and colors
      (`PoolCompanions`), the "(NPC)" tag, and no trading, selling or pooled money for it. All six the scripts add were
      loaded from the game data, saved and read back; not tried in a window.
- [x] A computer member in a fight: its morale, and the monsters' side for kind $18, after which it leaves the party
      (`OVL03.PAS:1963-1966`, `OVL05.PAS:564-585`). Synthetic tests.
- [x] New Phlan's events checked again (2026-12-29): 800 random walks outside the game reach every square with no
      unimplemented command or error. Not tried in a window or compared with the original.
- [x] Duels (`OVL07.PAS:926-990`, `PoolAftermath.SettleDuel`): the selected member alone, against a copy called ROLF where
      the script asks, with the duel's experience and result. Synthetic test; not tried in a window.
- [x] The ending narrative (command 56, screen 8, `PoolEnding`). Not tried with the game data.
- [x] Typed answers from the keyboard, with Backspace and punctuation (`ScriptPlayer.TakesText`). Not tried in a window.
- [x] Damage the party (46), on `ScriptDamageCommand`, which DKK uses too. Members go down, are killed or are
      revived by the shared rules, their status is saved, and a destroyed party ends the game.
- [x] Clear the picture window (61) and glyph runs (60). Not tried with the game data.
- [x] Engine actions (45): step the party, the wall probe and the sound.
- [x] A step off the map tells the step script (word 725) and comes in at the other side (`OVL14.PAS:235-300`).
  - Command 31 has no handler in the original either.
  - Command 33's third operand is the land map's tile set, which the map loads when first drawn.
- [x] Maps of the land (script blocks 25-27): the change to those blocks, the map (`LandMap`, with the program's
      `AreaMap` and `SpecialBlocks` tables), the marker, the five-word menu, the arrows and movement, the location line,
      the saved view (word 242) and the river's clearing. The three pages were drawn from the game data and looked at;
      they have not been played or compared with the original.
- [x] A script stops a move with 255 in word 713, in 3D areas and on the map.
- [x] Turns and Search run no area scripts, and Look runs the search entry only (`OVL14.PAS:375-410`). The port had
      run the step and search entries for all of them.
- [x] Fights on the map of the land are set up on that arena and the script goes on. No script fight on the land has
      been played.
- [x] Journal references: the original has no command for them; they are script text.
- [x] The words the engine writes for scripts, compared with what the scripts use (2026-12-29): added the previous
      square, the event byte on a redraw and clearing the ally-attack mark.
- [ ] CoK's `EclVirtualMachine` moves after PoR runs (user, 2026-12-29, D3).

## Later phases

- [x] Phase 5, the effect engine: the affect hooks and handlers (`OVL12.PAS`, `OVL24.PAS`) on the shared engine, raised
      in fights (2026-12-29).
- [x] Phase 5, the spell rules: the spell table (DS:31FA) and the `OVL22.PAS` handlers on the shared casting core
      (`PoolSpellCaster`).
- [x] Phase 5, casting in a fight: the player's Cast and the computer's choice (`PoolCombatSpells`), on the shared
      casting classes.
- [x] Phase 5, the clouds and lines: Stinking Cloud, Lightning Bolt and the monsters' beam; effects run out, with
      their end handlers, as a fight's rounds pass. `MonsterBreath` (OVL22) is never called, so it is not ported.
- [x] Phase 5, items and scrolls: Use in a fight, in camp and on the road (`PoolItemUse`), and the computer's use of
      its readied items. The Krynn games' cast-from-an-item code moved into `CastingManualActions`, which all three use.
      Not yet done: the "uses an item" line outside a fight.
- [x] Phase 5, the effects of readied items (`PoolEffectEngine.ItemReadied`), from the items list and from the
      computer's choice of weapon.
- [x] Phase 5: the rake and forced attacks (`OVL13.PAS`).
- [x] Phase 5: the bolts of casts, the lightning beam, gazes and spat acid (`PoolMissile.Ray`).
- [x] Phase 5: the effects on the saving throws scripts ask for (`IPoolScriptParty.Saves`).
- [x] Phase 5: a test from `OVL12.PAS` for every affect handler.
- [x] Phase 5: a test from `OVL22.PAS` for every spell.
- [x] Phase 5: Cast from the area screen and the world map (`OVL14.PAS`).
- [x] Phase 5: the player's [spells.md](../../user/por/spells.md).
- [x] Phase 5: View's Spells, the magic-item mark under Detect Magic, and the battle-start effects' test.
- [x] Phase 6: sound effects (`PoolOfRadiance.Audio`, `PoolSoundEffects`), on the CoK/DKK script player, with Ctrl-S
      and the `sound.device` setting (2026-12-29). The player's port writes matched the original's trace
      (`tests/sessions/golden/sound-driver` in the decompilation) tick for tick for all 20 speaker tunes and 19 of 20
      Tandy tunes; Tandy tune 18, which no call site plays, returns from no call and depends on what played before.
- [ ] Phase 6: compare the sounds with the original by ear; the sound of a death outside a fight
      (`OVL31.PAS:468-472`) and of a cast too short to show (`OVL22.PAS:567-573`).

## Decided, not yet implemented

- [ ] Keep computer magic (Alt-M) from one fight to the next, as CoK and DKK do
      (decided 2026-12-31). PoR now turns it off at the start of each fight.

## Wanted improvements (user, 2027-01-02)

- [ ] Window icon, and a confirmation before closing the window (the window is shared with the Krynn games).
- [ ] Quick save and load (F5 / F7), as Death Knights of Krynn has.
- [ ] Save transfer tool for saves from the original DOS game. Decision D6 says PoR loads no original saves, so
      confirm with the user whether this replaces it.

## Gaps from the routine audit (2026-12-31)

Each open routine was compared with its Pascal. These 34 differ or are missing
part of the behavior; the routine mapping also lists the complete routines that
still lack a test.

- [ ] `ovl01.ShowCredits`: the two framed windows round the credits are not drawn.
- [ ] `ovl01.ShowTitleScreen`: the EGA shimmer of the second title picture is not animated, and the second picture is shown without the POOL.CFG F line.
- [ ] `ovl03.AddEncounterGroupCommand`: the monsters are kept apart from the party list until the fight, so commands that walk the party do not see them.
- [ ] `ovl05.ChooseLootItem`: The item list's window has no 'Loot' title.
- [ ] `ovl05.EndBattle`: The destroyed-party screen has no 'The END!' title and its own prompt.
- [ ] `ovl07.ShowEncounterPicture`: the close-up picture animation is not played, its first frame stands.
- [ ] `ovl07.SetCharacterVar`: writing 80 hex or more other than 87 hex to field 100 does not take the member out of play.
- [ ] `ovl07.WriteVmWord`: area view codes C059 and C05F are dropped.
- [ ] `ovl14.HandleWildernessKeys`: The area map is offered where the area forbids it; no 'Not Here'.
- [ ] `ovl17.LoadGame`: game speed and picture settings are not restored.
- [ ] `ovl17.SaveGame`: game speed and picture settings are not saved.
- [ ] `ovl19.ShowCharacterSheet`: the portrait shows in every area, the source shows it only in tile set 3.
- [ ] `ovl19.UseItem`: no uses an item line before an item spell outside a fight.
- [ ] `ovl22.CastChosenSpell`: the combat-only spell message differs, already marked in PoolOfRadianceCamp.
- [ ] `ovl25.ReadPromptChoice`: The close-up picture is not animated while the prompt waits.
- [ ] `ovl26.WallDesc2FromCode`: the view codes do not set the line color under the sky.
- [ ] `ovl26.WallDesc3FromCode`: the view codes do not set the gray line colors.
- [ ] `ovl26.WallDesc4FromCode`: the view codes do not set the floor color.
- [ ] `ovl26.ShowAreaView`: the script view codes C059 and C05F do not change the view colors.
- [ ] `ovl29.SetWallDescriptors`: only the sky color is set by scripts, the other three descriptors are fixed.
- [ ] `ovl29.DrawWallDescriptors`: the horizon line is black where the source draws white, and script view codes do not change the colors.
- [ ] `ovl31.SwapPaletteColors0And8`: the icon editor does not exchange colors 0 and 8.
- [ ] `res07.RemapPictureColors`: Combat icon colors (OVL16.PAS:1740, OVL17.PAS:221) are not recolored; icon art is not ported for characters.
- [ ] `res12.DrawCharacterPanel`: The label is "hitpoints" and a long weapon line is cut to 16 characters instead of wrapping.
- [ ] `ovl02.CheckCodeWheel`: not ported (decision D4).

See [PLAN.md](./PLAN.md), section 5. Decision D5 is asked case by case, and D4 waits for the end of the port.
