# Player Guide

For *Champions of Krynn* (CoK) and *Death Knights of Krynn* (DKK). The two play alike; differences are marked. DKK is still being
built in this application, so parts of it cannot be played yet.

Other guides: [classes and races](classes.md), [deities](dieties.md), [skills](skills.md), [spells](spells.md),
[items](items.md), and [how this version improves on the originals](../improvements.md).

- [Controls](#controls)
- [Encounters](#encounters)
- [Difficulty](#difficulty)
- [The moons](#the-moons)
- [Yell](#yell-the-kender-taunt)
- [Sound and music keys](#sound-and-music-keys-death-knights-of-krynn)

## Controls

Choose a menu word by typing its highlighted letter, by moving to it and pressing **Enter**, or by clicking it.

### Moving and choosing

| Key | What it does |
| --- | --- |
| **Arrow keys** | Move through menus and walk the party. |
| **Enter** | Chooses the highlighted word. |
| **Escape** | Leaves most menus. |
| **Home**, **Page Up**, **End**, **Page Down** | Move diagonally in combat. **Page Up** and **Page Down** also turn the pages of a list. |
| **Number pad** | **8**, **2**, **4** and **6** are the arrows; **7**, **9**, **1** and **3** are the four keys above. |

### Any screen

| Key | Game | What it does |
| --- | --- | --- |
| **F5** | DKK | Quick save. No message appears. |
| **F7** | DKK | Loads the quick save. |
| **F8** | CoK | Turns the sound off and on. |
| **F9** | CoK | High-contrast text, on the screens that use plain text. |
| **F10** | Both | Switches between sharp and stretched scaling. |
| **F11** | Both | Fullscreen on or off. |
| **F12** | Both | Saves a screenshot. |
| **Ctrl-S** | DKK | Sound effects off and on ([details](#ctrl-s-sound-effects)). |
| **Ctrl-U** | DKK | Stops the music ([details](#ctrl-u-music)). |
| **Ctrl-C** | DKK | Quits at once, without saving. |

### Combat

| Key | What it does |
| --- | --- |
| **Alt-Q** or **Alt-A** | Puts every character under computer control and ends the current turn. |
| **Alt-M** | Turns spellcasting by computer-controlled party members on or off. The bottom line says which. A plain **2** does the same while the computer is taking a turn. |
| **Space** | While the computer is playing, takes your characters back. |

### The demo (CoK)

**Escape** or **Q** leaves the demo.

### Developer mode

These work only when developer mode is on (see [developer commands](../../dev/developer.md)).

| Key | Game | What it does |
| --- | --- | --- |
| **Alt-X** | Both | Wins the fight. |
| **J** | CoK | In the party menu, turns free training on or off. |
| **Q** | CoK | While exploring, quits the game. |
| **`** (backtick) | Both | Opens the developer console. |

## Encounters

When you meet someone, you may be offered **Combat**, **Wait**, **Flee**, **Advance** or **Parlay**.

- **Flee** works only if your slowest member moves at least as fast as they do.
- **Parlay** lets you pick an attitude: Haughty, Sly, Nice, Meek or Abusive. The story decides what each does.
- A side that is surprised acts later in the first round.

## Difficulty

Camp, Alter, Level. It changes the hit points of the enemies you meet. New games start at Veteran.

| Level | Enemy hit points |
| --- | --- |
| Novice | half |
| Squire | three quarters |
| Veteran | normal |
| Adept | a quarter more |
| Champion | half more |

## The moons

Three moons, one for each order of wizardry, are shown along the top edge of the screen:

| Moon | Color and position | Time between phase changes | Full cycle | First full moon |
| --- | --- | ---: | ---: | ---: |
| White moon | White, on the left | 9 days | 36 days | Day 18 |
| Red moon | Red, near the center | 2 days | 8 days | Day 4 |
| Dark moon | Blue, on the right | 7 days | 28 days | Day 14 |

The timing table starts from moons whose phases and counters are all at zero.

A completely new game begins with all three phase values set to 2, matching the
original game.

### How the Phases Work

- The moons step only when game time passes a full **24-hour** boundary.
- Moving, searching, resting and fighting all pass game time.
- A moon does not change every hour; its counter must reach its own limit.
- Each moon cycles through four visible phases before returning to its
  starting phase.
- The red moon changes much more frequently than the other two.

### What the moons do for Mages

A Mage of an order (White or Red) depends on that order's moon:

| Phase | Extra spells to memorize | Caster level | Saving throws |
| ---: | ---: | --- | --- |
| 0 (new) | none | one lower | one worse |
| 1 | 1 | unchanged | unchanged |
| 2 (full) | 2 | one higher above level 5 | one better |
| 3 | none | unchanged | unchanged |

The extra spells are shown as **Bonus Spells** in the Memorize menu.

### Example: Red Before White

It is normal for the red moon to become full twice before the white moon
becomes full once:

1. The red moon is full on Day 4.
2. The red moon is full again on Day 12.
3. The white moon does not become full until Day 18.

The moons continue from the same saved phase and counter when a game is loaded.


## Yell: The Kender Taunt

Kender are famous for their insults. In combat, a kender can use **Yell** to
hurl taunts at the enemy and goad them into attacking the kender instead of
the rest of the party.

### Who Can Yell

- Only a **kender** sees the Yell option on the combat menu.
- Yell can be used **once per battle**. After any kender yells, the option
  disappears for every kender until the next battle, even if nobody fell for
  the taunt.
- Yelling uses up the kender's **whole turn**.

### Who Falls for It

Each enemy on the battlefield gets a chance to be taunted. An enemy is only
affected if all of these are true:

- It is on the **other side** of the fight. Your own party is never taunted.
- It is **awake and able to fight**. It isn't unconscious, dying or
  dead.
- It is **smart enough to understand the insult**. Its Intelligence must be at
  least 4, so mindless creatures shrug it off.
- It is **not helpless**, for example paralyzed or choking in a stinking
  cloud.
- It **fails a saving throw**, using the same saving throw it would make
  against a spell.

### What You See

- Each enemy that falls for the taunt flashes, and the message reads
  "**<enemy> wants to kill <kender>**". The view scrolls to show the enemy if
  it is off screen.
- Nothing is shown for the kender who yelled.
- If every enemy resists, or none of them qualify, **no message appears**.
  The yell still happened and still used up the kender's turn and the battle's
  one yell.

### What the Taunt Does

- A taunted enemy stays taunted for the rest of the battle.
- When a taunted enemy picks someone to attack, it **tries the kender first**
  if it can reach and target the kender.
- If the kender is out of reach, can't be targeted, or has fallen, the enemy
  goes back to choosing a target as usual.

### Tips

- Yell early, before the enemy spreads its attacks across the party, to draw
  fire away from spellcasters and wounded fighters.
- Creatures with an Intelligence of 3 or less ignore the taunt, so don't
  waste the kender's turn on a battle full of them.
- A taunted crowd can quickly overwhelm a kender. Keep your taunter's armor
  class and hit points in mind.


## Sound and Music Keys (Death Knights of Krynn)

Two keys work on every screen, whatever sound card you chose.

| Key | What it does |
| --- | --- |
| **Ctrl-S** | Turns sound effects off. Press it again to turn them back on. |
| **Ctrl-U** | Stops the music that is playing. |

### Ctrl-S: Sound Effects

- Off means no effects at all: no footsteps, hits, spell sounds or script
  sounds. Music cues in the story do not start while sound is off.
- A sound that is already playing when you press Ctrl-S finishes. Nothing new
  starts after it.
- Pressing Ctrl-S again brings sound back on every card: AdLib, CMS, Tandy and
  the PC speaker. The original game only brought it back on Tandy and the PC
  speaker, so on the other cards one press muted the game for good.
- Music that is already playing carries on when you press Ctrl-S. The next
  sound effect, such as a footstep, still stops it, even though the effect
  itself makes no sound.

### Ctrl-U: Music

- Ctrl-U stops the music at once. The next music cue in the story starts a new
  piece as usual.
- The key does not switch music off for the rest of the game, and pressing it
  again does nothing, as in the original.

### Choosing the Sound Card

The card is the `sound.device` setting in `appsettings.json`, or
`--sound-device` on the command line: `AdLib` (the default), `Cms`, `Tandy`,
`PcSpeaker`, `Roland` or `Off`. Sound effects play on the Tandy sound chip when
you choose Tandy and on the PC speaker for every other card. Music plays on the
card you choose. Roland plays music on the PC speaker, because the game has no
Roland music.
