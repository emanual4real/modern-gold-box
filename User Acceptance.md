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

## Developer Mode
- [x] Alt-X - kills all enemies if developer mode is on