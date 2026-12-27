# Champions of Krynn User Acceptance Testing

## Startup
- [ ] change window icon
- [ ] implement demo
- [ ] sound testing
- [ ] prevent accidentally closing window
- [ ] Implement Mouse functionality

## Main Menu
- [x] Create New Character
- [x] Drop Character
- [x] Modify Character
- View Character
    - [x] Items
    - [x] Trade (money)
        - [x] **(defect)** duplicate money value listed
    - [x] Drop (money)
- [x] Add Character to Party
- [x] Remove Character from Party
- [x] Save Current Game
- [x] Begin Adventure
- [x] Exit to Dos


## Game Start
- [x] Game Intro
- Outpost
    - [x] **(defect)** menu color/highlighting is wrong (fixed by reverting b6f95794ecf457ac76cc88144897d1c1ade0e1fc)
    - [x] menu hotkey coloring missing
    - [x] **(defect)** missing borders
    - [x] **(defect)** missing party list (name, ac, hp)
    - [x] **(defect)** missing time, position, direction (see 604bb0571bdd503eec79cd8d5e28ec5f7ccc32c1)
    - [x] Inn
    - Hall
        - [ ] Train Character
        - [ ] Knight Change Classes
    - [x] - Commandant
    - Armoury
        - Buy
            - [x] **(defect)** No menu selection highlight
            - [x] **(defect)** Toast message does not go away
        - [ ] View 
            - [ ] **(defect)** Crashed, not sure if I can recreate
            - [x] **(defect)** No toast messages like equipping when you can't
            - [x] **(defect)** Missing Sell
            - [x] **(defect)** Missing Id
        - [x] Pool
            - [x] Take **(defect)** No menu selection highlight
            - [x] Extra character when typing amount
            - [x] Pool
            - [x] Share
        - [x] Appraise
        - [x] Exit
    - [x] Next
    - Vault
        - [x] Deposit
        - [x] Withdraw
            - [x] Treasure Screen
        - [x] View Balance
        - [x] Exit
    - Temple
        - [x] not implemented
    - Bar
        - Have a drink
            - [x] Beer
            - [x] Ale
            - [x] Wine
            - [x] Mead
            - [x] Whiskey
        - [x] Relax
        - [x] Leave
    - [x] Prev
    - [x] Leave

## Other scripted events
- [] Caravan draconian attack
    - [x] can't get to it anymore, map is messed up
    - [x] position icon is still showing up over the encounter image

## Overland Map
- [x] Move/Encamp no hotkey

## Camp
- View
    - [x] Exit only selects it, doesn't go to previous page
    - [x] Use toast messages do not match original
    - Items
        - Use
            - [x] Accepting a combat-only item in camp should use it up
            - [] scroll-reading check and "oops!" come before you pick a target (user can't read a scroll).
            - [x] combat only use item prompt (not single line)

    - Magic
        - Cast
            - [x] detect magic doesn't work
            - [x] extra message about removing effects after casting
    - Exit
        - [x] exits too far out back to map
- Magic
    - [x] Cast - missing header at top with border
    - Memorize
        - [ ] Used console to level up Mage, then when he memorized spells they disappear
    - Display
        - [ ] Extra character
- Spells
    - [ ] After each cast, says number of effects removed
    - [x] Bless (1)
    - [ ] Cure Light Wounds (3)
    - [x] Detect Magic (5)
    - [x] Protection From Evil (6)
    - [x] Protection from Good (7)
    - [x] Resist Cold (8)
    - [x] Detect Magic (11)
    - [x] Enlarge (12)
    - [x] Reduce (13)
    - [x] Friends (14)
    - [x] Protection From Evil (16)
    - [x] Protection From Good (17)
    - [x] Read Magic (18)
    - [x] Shield (19)
    - [x] Find Traps (22)
    - [x] Resist Fire (24)
    - [ ] Slow Poison (26)
    - [ ] Spiritual Hammer (28)
        - [ ] Can't equip, not implemented
        - [ ] Didn't remove from memorized list
    - [ ] Detect Invisibility (29)
        - [ ] Didn't remove from memorized list
    - [x] Invisibility (30)
    - [x] Mirror Image (32)
    - [x] Strength (35)
    - [ ] Animate Dead (36)
        - [ ] can't memorize
    - [x] Cure Blindness (37)
    - [x] Cure Disease (39)
    - [x] Dispel Magic (41)
    - [x] Prayer (42)
    - [x] Remove Curse (43)
    - [x] Dispel Magic (46)
    - [ ] Haste (48)
        - [ ] Game crashes if cleric or mage casts multiple hastes and then runs out of memorized spells
        - [ ] Only affected first 3 characters.  cast by player 4.
    - [x] Invisibility, 10' Radius (50)
    - [x] Protection From Evil, 10' Radius (52)
    - [x] Protection From Good, 10' Radius (53)
    - [x] Protection From Normal Missiles (54)
    - [ ] Restoration (56)
        - [ ] Player can't memorize it
    - [x] Cure Serious Wounds (58)
    - [ ] Neutralize Poison (67)
        - [ ] Says target restored.  Don't know if that is accurate.
    - [ ] Protection Evil, 10' Radius (69)
        - [ ] Only shows on whom it was cast on
    - [ ] Cure Critical Wounds (71)
        - [ ] Does nothing
    - [ ] Raise Dead (75)
        - [ ] Made them dead, but name color didn't change
        - [ ] Made them dead, but hp didn't go to 0
        - [ ] Did not remove dead status
    - [ ] Detect Magic (77)
        - [ ] Player can't memorize it
    - [ ] Invisibility to Animals (80)
        - [ ] Player can't memorize it
    - [ ] Fire Shield (85)
        - [ ] Incorrect menu
    - [x] Minor Globe Of Invulnerability (88)
        - [ ] Blocks beneficial spells?
    - [ ] Remove Curse (89)
        - [ ] Player can't memorize it
    - [ ] Animate Dead (90)
        - [ ] Player can't memorize it
    - [ ] Protection From Evil 10' Radius (101)
        - [ ] Player can't memorize it
    - [ ] Detect Magic (103)
        - [ ] Player can't memorize it
    - [ ] Remove Curse (104)
    - [ ] Bless (105)
    - [ ] Burning Hands (107)
- Rest (DOS runtime acceptance, requires user acceptance)
    - Run the original with `python3 tools/run_original_game.py` (it plays a
      copy outside the repository). Run the port with the same party.
    - Setup: a party whose first two members can each memorize two
      first-level spells, with nothing pending and no scrolls being
      scribed. The area must not interrupt rest; an empty wilderness spot
      or a town works.
    - [ ] Two casters, two spells each. Encamp, Magic, Memorize two
      first-level spells for member 1 and say Yes; switch to member 2 and
      do the same. Choose Rest from the Magic menu.
        - [ ] The rest menu shows `Rest Time: 00:04:30` (4 hours plus 15
          minutes for each first-level spell, `camp.pas:47-91`).
        - [ ] Choose Rest. When the display reaches `00:00:15`, member 1
          "has memorized" one spell, then member 2 does
          (`gametime.pas:431-482`).
        - [ ] At `00:00:00`, member 1 memorizes the second spell, then
          member 2. Rest ends and nothing is still pending in either
          spell list.
        - [ ] Record any difference, and whether member 2 progresses
          at all; the earlier port finished only member 1.
    - [ ] One caster, one first-level spell. The rest time is `00:04:15`,
      and the spell is memorized at `00:00:00`.

## Combat
- [x] Missing hotkeys on menu items
- [ ] Can't see death animation
- [ ] Highlight selection is incorrectly displayed
- [ ] End of battle before treasure map doesn't look right
- [ ] Attack a large creature from all cells
- [ ] Walk into cell of large creature
- [ ] Test Flee
- [ ] Kill helpless enemy
- [ ] Melee an enemy with a multi-attack fighter. Check one hit sound per hit, the row layout, and that the panel clears between swings.
- [ ] Kill an enemy. Check that "goes down" and "is killed" appear in red under the result, then the skull flashes with its sound.
- [ ] Knock a party member to dying. Check "and is Dying" appears, then "Your Teammate is Dying" at the end of the round.
- [ ] Hit an enemy that is casting. Check "lost a spell" appears on row 12 under the attack lines.
- [ ] With a bow readied, use Move to bump into an enemy. Check you get "Not with that weapon" and no attack. A throwable weapon should still attack.
- [] A melee attack holds the attack pose briefly, then the hit or miss line appears with the pose still showing.
- [] A bow shot pauses briefly, then the arrow flies in small steps to the target, and the view follows when the target is off-screen.
- [] A spell bolt flies before the spell's messages.
- [] The combat speed setting changes only the message pauses, not the attack pose or the flight speed.
- [] Choosing Auto, or the party quick-fight key (Alt-Q or Alt-A), gives a short pause before the computer starts acting.
- [x] Press Alt-M twice. Check "Magic On" and then "Magic Off" show in turn.
- [ ] Crashed System.InvalidOperationException: The defender is not a valid free-attack target.
- Move
    - [x] Show movement left message in purple
    - [x] Movement is infinite
    - [x] Can't move through dead enemies
    - [ ] Movement keys are ASWD, should we get rid of that?  
- View
    - [x] Doesn't show
    - [x] Hotkeys don't work
    - [x] Spells - doesn't show correctly
    - Items
        - [x] Use missing
        - [x] Use doesn't do anything when you click it
        - [x] Can't use potion in combat
        - [x] No potion effects listed
        - [ ] Potion causes user to make "attack" animation  (fix? don't care atm)
        - [x] Use wand of magic missles did not show combat effect
        - [x] Use for wand menu isn't right in Encamp
        - [x] Use cleric scroll selection isn't right in Encamp
        - [x] Use cleric scroll selected bless in combat, no options
        - [x] Use cleric scroll cure light wounds (character selection wrong)
        - [x] Can't use position or wand in Combat
        - [x] Hotkeys not working
- Aim
    - [x] Doesn't show range
    - [x] Doesn't show purple Aim:
    - [x] Doesn't start on character
    - [x] Selected character is not highlighted
    - [x] Does not update tab information on all selected characters
    - [x] Baaz has 60 AC which is wrong
    - [x] Can't aim while next to an enemy
    - [x] Next does not go through all characters
    - [x] Prev does not go through all characters
    - Manual
        - [x] Aim in purple text
        - [x] Use cursor keys message
    - [x] Target
    - [ ] Center
    - [x] Exit
- Use
    - [ ] Check wizard scrolls work
    - [ ] Dust of Disappearance should let you pick up to 4 targets; the port allows one. This needs the multi-target picking from group C.
- Yell
    - [x] Didn't do anything
- Cast
    - [ ] Thief shouldn't have cast
    - [x] Targeting unconscious or dying characters unverified
    - [ ] Incorrect spell selection presentation
    - [ ] Sleep - can't cast at all
    - [ ] Bless - no effects showing
    - [ ] Verify not implemented spells: Cause Critical Wounds, Dispel Evil, Flame Strike, Slay Living, Entangle, Faerie Fire, Invisibility to Animals, Cloudkill, Cone of Cold, Feeblemind, Animate Dead, Restoration, Cone blast (item)
    - [ ] Silence: the no-creature fallback isn't ported. In the original it uses radius (area and $F) shr 4, which is always 0.
- Done
- Guard
- Delay
- Quit
- Auto
    - [ ] Enemy sprites disappeared after making everyone on auto
- Speed
    - [x] Doesn't show current speed setting
- Exit
- Spells
    - [ ] Bless (1)
    - [ ] Curse (2)
    - [ ] Cure Light Wounds (3)
    - [ ] Cause Light Wounds (4)
    - [ ] Detect Magic (5)
    - [ ] Protection From Evil (6)
    - [ ] Protection from Good (7)
    - [ ] Resist Cold (8)
    - [ ] Burning Hands (9)
    - [ ] Charm Person (10)
    - [ ] Detect Magic (11)
    - [ ] Enlarge (12)
    - [ ] Reduce (13)
    - [ ] Magic Missile (15)
    - [ ] Protection From Evil (16)
    - [ ] Protection From Good (17)
    - [ ] Shield (19)
    - [ ] Shocking Grasp (20)
    - [ ] Sleep (21)
    - [ ] Hold Person (23)
    - [ ] Resist Fire (24)
    - [ ] Silence, 15' Radius (25)
    - [ ] Snake Charm (27)
    - [ ] Spiritual Hammer (28)
    - [ ] Detect Invisibility (29)
    - [ ] Invisibility (30)
    - [ ] Mirror Image (32)
    - [ ] Ray of Enfeeblement (33)
    - [ ] Stinking Cloud (34)
    - [ ] Animate Dead (36)
    - [ ] Cure Blindness (37)
    - [ ] Cause Blindness (38)
    - [ ] Cause Disease (40)
    - [ ] Dispel Magic (41)
    - [ ] Prayer (42)
    - [ ] Remove Curse (43)
    - [ ] Bestow Curse (44)
    - [ ] Blink (45)
    - [ ] Dispel Magic (46)
    - [ ] Fireball (47)
    - [ ] Haste (48)
    - [ ] Hold Person (49)
    - [ ] Invisibility, 10' Radius (50)
    - [ ] Lightning Bolt (51)
    - [ ] Protection From Evil, 10' Radius (52)
    - [ ] Protection From Good, 10' Radius (53)
    - [ ] Protection From Normal Missiles (54)
    - [ ] Slow (55)
    - [ ] Restoration (56)
    - [ ] Cure Serious Wounds (58)
    - [ ] Cause Serious Wounds (66)
    - [ ] Poison (68)
    - [ ] Protection Evil, 10' Radius (69)
    - [ ] Sticks to Snakes (70)
    - [ ] Cure Critical Wounds (71)
    - [ ] Cause Critical Wounds (72)
    - [ ] Dispel Evil (73)
    - [ ] Flame Strike (74)
    - [ ] Slay Living (76)
    - [ ] Detect Magic (77)
    - [ ] Entangle (78)
    - [ ] Faerie Fire (79)
    - [ ] Invisibility to Animals (80)
    - [ ] Charm Monsters (81)
    - [ ] Confusion (82)
    - [ ] Dimension Door (83)
    - [ ] Fear (84)
    - [ ] Fire Shield (85)
    - [ ] Fumble (86)
    - [ ] Ice Storm (87)
    - [ ] Minor Globe Of Invulnerability (88)
    - [ ] Remove Curse (89)
    - [ ] Animate Dead (90)
    - [ ] Cloud Kill (91)
    - [ ] Cone of Cold (92)
    - [ ] Feeblemind (93)
    - [ ] Hold Monsters (94)
    - [ ] Bestow Curse (100)
    - [ ] Protection From Evil 10' Radius (101)
    - [ ] Silence 15' radius (102)
    - [ ] Detect Magic (103)
    - [ ] Remove Curse (104)
    - [ ] Bless (105)
    - [ ] Charm Person (106)
    - [ ] Burning Hands (107)
- Victory
    - [x] Continue Battle yes/no
    - [ ] List of turns shows up 
    - [ ] Treasure
## Developer Mode
- Turning it on
    - [ ] Start with `--developer`. Check that backtick opens the console.
    - [ ] Set `"unlocked": true` in `appsettings.json`. Check that backtick opens the console.
    - [ ] Start without either. Check that backtick does nothing.
- [x] Alt-X - kills all enemies if developer mode is on
- Console
    - [ ] Backtick opens and closes it, and the game pauses while it is open
    - [ ] Up/Down recall earlier commands; Page Up/Page Down scroll the output
    - [ ] Esc clears the line, then closes the console on an empty line
    - [ ] `clear` empties the output; `close` closes the console
    - [ ] Opens in combat, but commands reply that they are not available
- Commands (in the main menu, exploring and camp)
    - [ ] `party` and `show 1` list the party and a character
    - [ ] `give 1 item 18 plus 2` adds a Long Sword +2 to the Items screen
    - [ ] `take 1 item <n>` removes it
    - [ ] `learn 1 3` and `memorize 1 3` show up in the character's spells
    - [ ] `set 1 hp 1`, then `heal all` restores full hit points
    - [ ] `set 1 str 18 100` shows 18/100 strength
    - [ ] A bad command (unknown member, item type or spell) changes nothing
    - [ ] Changes survive Save Current Game and reloading
- Save editor (command line)
    - [ ] `--dev ... --dry-run -- "give 1 item 18"` reports the change but leaves the save alone
    - [ ] The same command without `--dry-run` writes the slot and makes a `.dev-backup` copy
## Pending DOS acceptance
Moved from `docs/archived/cok/pending/`. The DOS game cannot be driven from the development
container, so these need the original run through `python3 tools/run_original_game.py`
(DOSBox-X on a writable copy). Work only on copies.

### Camp
- [ ] Rule-book check (`camp.pas:98-170`): confirm the fixed screen in the running game. A failed check ends the game without saving (`camp.pas:1163-1164`). Escape cancels instead of submitting (`textrend.pas:438`), which is deliberate.
- [ ] Accept the rewritten Rest against the DOS runtime: `CampRestProcess` steps every member as `gametime.pas:431-482` does (see the Rest section under Camp).
- [ ] DOS captures for Rest: single spell, multiple spells, multiple spellcasters, Stop Resting, a full-day heal, an interruption, and moon-phase progression. Compare message timing, exact HP/state, and timed-effect aging results.
- [ ] DOS captures for Cast target cancellation, duplicate cast counts, robe bonus spell accounting, Scribe failure messages, and Display paging/visible-effect selection.
- [ ] Fix (`camp.pas:969-1130`): cure minutes per member, including a member who cannot cast, party-order healing and the silent rest loop.
- [ ] Memorize (`camp.pas:316-409`, `454-519`): slots, the robe bonus from the zone-0 phase word, spending the bonus on a full level, and sorting.
- [ ] Item removal availability (`viewchar.CheckItemAvail`): 'Must be unreadied' and the pending-scribe check for readable scrolls, message text and layout.
- [ ] Camp menu transitions: Save, View, Magic, Rest, Alter, Fix and Exit and the menus they open, in order, with the highlight each menu returns to.
- [ ] Camp picture (`menucore.pas:215`, `222-237`): PIC 59 animation speed (each frame `duration * 10` hundredths of a second); it animates on the camp, Magic, Alter, Party Order, Level, Game Speed and save-slot menus and holds its frame on Yes/No questions, the rest menu, View and spell lists.
- [ ] Quit TO DOS (`camp.pas:1169`): asked after every save, also after Escape in the save-slot menu and after a failed write (message in yellow on row 24 until a key); No highlighted first; Escape does not leave it; No returns to the camp menu with View highlighted; Yes exits.
- [ ] Entering and leaving camp cuts off a sound still playing (`daxio.pas:340-363`).
- [ ] The noncombat `CreatureDowned` sound (`cbtmap.pas:529-531`) and the acid-drain message after a noncombat acid pool.

### Combat
- [ ] MonoGame key capture and pacing.
- [ ] The cast line, attacks of opportunity showing between the turn and the move step, MonoGame icon holding, terrain hold and round-event ordering (no unit tests).
- [ ] DOSBox reference captures in `evidence/` of panel text and ordering: single-swing kill, multi-attack, backstab, ranged miss, party member downed, spell area kill. Then promote the mapping rows to **Verified**.
- [ ] Message delay calibration of PauseOnly/`Delay` against the running original, and reference-audio comparison of the PC-speaker/Tandy output (`--audio-capture`).

### Post-combat
Save a game in a free slot just before a winnable fight that drops coins (ideally with an NPC, `npc > $7F`, with a nonzero share weight). Copy the slot's save files to a separate directory, play each scenario in the original, then load the copy in the port (`--load-slot`, see `docs/running-and-building.md`) and repeat. Take an F12 screenshot in the port and a DOSBox-X screenshot in the original of each screen. Record the slot, keys, and every difference in text, row/column, color, prompt or flow.
- [ ] Win with an NPC and coins: window frame; from column 5, row 5, one "<name> takes and hides his/her share." per okay NPC, 2 rows apart, wrapped at column 34; white "press <enter>/<return> to continue" (`postcbt.pas:596-612`)
- [ ] Summary after a win: row 3 "The party has won."; row 5 "Each character receives N"; row 7 "experience points." Record N and each XP gain: +10% single-class with high prime abilities, half for two classes, a third for three (lines 115-139, 309-325)
- [ ] Party flees (a member Running, nobody okay): "The party has fled.", experience 0, treasure discarded (lines 291-300)
- [ ] Loot menu: View frame and PIC 60; "View Take Pool Share Exit" with money, "View Take Pool Exit" with items only, " Detect" before Exit when the current character has spell 5/11/77/103 memorized and items remain (lines 467-486); Up/Down change the current character
- [ ] Exit with treasure left: rows 17-19 green "There is still treasure left.  " then white from column 32 "Do you" / "want to go back and claim your" / "treasure?"; Enter takes the highlight, Escape does nothing, Yes goes back, No leaves (lines 495-510)
- [ ] Every player character dies: no share, summary or loot; frame with "The monsters rejoice for the party" / "has been destroyed" from column 2, row 5; light magenta "Press any key to continue" on row 24 (lines 684-692)

### Save and reload
- [x] Save a game in the port and load it back (JSON slot file; confirmed by the user 2026-12-20).
Saves are now JSON (`slotA.save.json`, `NAME.character.json`); the port no longer loads original DOS saves, so the comparison below needs a save made in the port, or the original-runtime half only.
- [ ] Original-runtime movement, ECL, combat, camp, save and reload sequence.
- [ ] A surviving post-combat, save and reload sequence (the first original encounter killed the party).
- [ ] Compare with the modern path:
    1. Duplicate one user-owned DOS v1.2 save and all companion files into a disposable directory; hash the originals before and after.
    2. In the copy, load the save in the original, perform one move, one ECL interaction, one combat, camp once, save, and reload. Without an audio device, add `--audio-capture /tmp/m7-reference.raw`.
    3. Load the untouched copy in the modern path, repeat the same input sequence, and save to a separate output directory.
    4. Compare normalized zone bytes, map position/facing, wall IDs/slots, clock, party/status/equipment/money, ECL combat result/count, bank flag, and selected-character state.
    5. Record commands, tool versions, hashes, differences, confidence, and the smallest follow-up experiment.
