# Modern Gold Box

Originally, I had planned to re-create each of the Goldbox games in a newer, sustainable code base in all their original splendor.  Even with the help of AI, that would be a monumental task.

Since time and money (AI costs) are large factors, I'm changing my goals.

## Milestones

### Milestone 1 - Port Original Champions of Krynn (paused)
- To learn the process, learn how the games work, I will be porting **Champions of Krynn** from pascal decompiled code into C# using Monogame.
- This is not to be a byte for byte rebuild, just a modernized version which should closely adhere to the original.
- Source defects (original code defects) will mostly remain and will be documented.
- Port defects (created by me) will mostly be fixed to match the original code.  Any allowed to remain will be documented.
- A build and a branch will be saved in the repo
- You will still need the original game files to run the game

### Milestone 2 - Port Death Knights of Krynn (in progress)
- This is where the project will diverge from a re-creation of the original
- Due to the time and money required (to use AI), I will import **Death Knights of Krynn** into the current game system.
- When there are differences, I will decide whether to keep **Champions of Krynn** or **Death Knights of Krynn** rules and behaviors or both.
- I will prioritize changes which improve the gameplay experience unless they substantially harm the original game in anyway

-------------
# BLOCKER

I currently have the byte-for-byte decompile of **Champions of Krynn**, **Death Knights of Krynn**, and **Dark Queen of Krynn** thanks to github user **Talonius**.  Unfortunately, his repos are gone.  I don't know if he had the other GoldBox games decompiled or not.  If I can't find decompiled copies of the other games, this will slow down my work.

### Milestone 4 - Pools of Darkness
- This is one of the latest in the Forgotten Realms series and has the most domain content.  It would make sense to import this one to get a full Forgotten Realms ruleset
- Any gameplay improvements will be carried over to **Champions of Krynn** and **Death Knights of Krynn**

### Milestone 3 - Port Pool of Radiance
- I'll force it to use Pools of Darkness domain/rulset unless there is something substantial that sticks out
- No expected gameplay improvements

### Milestone 4 - Curse of the Azure Bonds
- I'll force it to use Pools of Darkness domain/rulset unless there is something substantial that sticks out
- No expected gameplay improvements

### Milestone 5 - Secret of the Silver Blades
- I'll force it to use Pools of Darkness domain/rulset unless there is something substantial that sticks out
- No expected gameplay improvements

### Milestone 6 - Gateway to the Savage Frontier
- I'll force it to use Pools of Darkness domain/rulset unless there is something substantial that sticks out
- No expected gameplay improvements

### Milestone 7 - Treasures of the Silver Blades
- I'll force it to use Pools of Darkness domain/rulset unless there is something substantial that sticks out
- No expected gameplay improvements

### Milestone 8 - Port Dark Queen of Krynn
- I should have started with this.  It's one of the newest game and my favorite.  I should have just made everything else fit into it.  Oh well.

### Milestone 9 - Customization
- **Dark Queen of Krynn** introduced the first change in the artwork assets.  I want to make this customizable so that you can use those assets on older games if you own DQK.
- Checklist or some tool to provide your own artwork that can be used instead for any game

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