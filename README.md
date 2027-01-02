# Modern Gold Box
I love the Goldbox games from my childhood but I feel they needed some quality of life improvements.  I've tried the Goldbox companion but it felt clunky.  This project is a port of the Goldbox games to C#.

## Goal
- Port all the Goldbox games over to C#
- Share code/engine to expedite work
- Fix original bugs
- Add quality of life features to every game

## Milestones

### Milestone 1 - Port Original Champions of Krynn
- Played and tested up through Gargath
### Milestone 2 - Port Death Knights of Krynn 
- Played and tested up through the Dream Merchant
### Milestone 3 - Port Pool of Radiance
- Played and tested up through clearing the slums
### Milestone 4 - Pools of Darkness
- Not started

## BLOCKER
I currently have the byte-for-byte decompile of **Champions of Krynn**, **Death Knights of Krynn**, and **Dark Queen of Krynn** thanks to github user **Talonius**.  Unfortunately, his repos are gone.  I don't know if he had the other GoldBox games decompiled or not.  If I can't find decompiled copies of the other games, this will slow down my work.

-------------
### Milestone 5 - Curse of the Azure Bonds
- Not started
### Milestone 6 - Secret of the Silver Blades
- Not started
### Milestone 7 - Gateway to the Savage Frontier
- Not started
### Milestone 8 - Treasures of the Silver Blades
- Not started
### Milestone 9 - Port Dark Queen of Krynn
- Not started
- I should have started with this.  It's one of the newest game and my favorite.  I should have just made everything else fit into it.  Oh well.



## App Settings
- `saves` - path to save your game files
- `gameContent: directory` - path to the original game files
- `sound: device` - choose sound device
    - AdLib
    - PcSpeaker
    - Off
    - Tandy
    - Cms
    - Roland (not implemented)