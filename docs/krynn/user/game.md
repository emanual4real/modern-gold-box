# Player Guide

For *Champions of Krynn* (CoK) and *Death Knights of Krynn* (DKK). The two play alike; differences are marked. DKK is still being
built in this application, so parts of it cannot be played yet.

Other guides: [classes and races](classes.md), [deities](dieties.md), [skills](skills.md), [spells](spells.md),
[items](items.md), and [how this version improves on the originals](../../user/improvements.md).

- [Your party](#your-party)
- [Exploring](#exploring)
- [Encounters](#encounters)
- [Combat](#combat)
- [Health and death](#health-and-death)
- [Camp](#camp)
- [Towns](#towns)
- [Difficulty](#difficulty)
- [Saving](#saving)
- [The moons](#the-moons)
- [Yell](#yell-the-kender-taunt)
- [Sound and music keys](#sound-and-music-keys-death-knights-of-krynn)

## Your party

- A party holds up to six of your own characters and eight members in all, counting companions you meet (NPCs). At most three can
  be Rangers.
- The party menu can create, modify, add, remove and drop characters, view them, train them, move a Knight to the next order, load
  and save, and begin adventuring.
- **Remove** keeps the character for later. **Drop** deletes it for good.
- You can change a new character's icon (head, weapon, colors and size), at creation or later from camp.
- DKK can import your CoK characters. NPCs are left behind.

## Exploring

The move menu offers **Move** (walk with the arrow keys), **Area** (map), **Cast**, **View** (character sheet), **Encamp**,
**Search** and **Look**; see [Search and Look](skills.md#search-and-look) and [Locked doors](skills.md#locked-doors).

- Each step takes a minute, or ten while searching.
- In open country you have **Move** and **Encamp**; each overland step takes 12 hours.
- Some areas do not allow camping safely: a rest there may be interrupted by a fight.

## Encounters

When you meet someone, you may be offered **Combat**, **Wait**, **Flee**, **Advance** or **Parlay**.

- **Flee** works only if your slowest member moves at least as fast as they do.
- **Parlay** lets you pick an attitude: Haughty, Sly, Nice, Meek or Abusive. The story decides what each does.
- A side that is surprised acts later in the first round.

## Combat

Fights happen on a grid. On your turn you can **Move**, **Aim** (attack), **Use** an item, **Cast**, **Turn** undead, **Guard**
(attack the first enemy that comes next to you), **Quick** (let the computer play this character), **Delay**, **Bandage**,
**Yell**, **View**, change the **Speed** of messages, or end your turn.

- Moving away from an adjacent enemy gives it a free attack.
- Attacks from behind are stronger for [thieves](skills.md#backstab). A helpless enemy is slain outright.
- Large creatures take two or four squares and take different weapon damage.
- **Alt-Q** or **Alt-A** puts the whole party on quick fight. **Space** takes control back. **Alt-M** turns spell casting by
  quick-fight characters on and off.
- Win to collect experience and treasure. If the party flees, you get neither.
- Experience is shared among the survivors. NPCs take their own share of the money.

## Health and death

| State | Meaning |
| --- | --- |
| Unconscious | Down, but not getting worse |
| Dying | Taken below 0 hit points; [bandage](skills.md#bandage) within about 10 rounds |
| Dead | Taken 10 or more points below 0; a temple or a Raise Dead spell may bring them back |
| Stoned | Turned to stone; needs a temple or a suitable spell |
| Gone | Destroyed for good |

Silvanesti and Qualinesti elves cannot be raised from the dead. Haste and great age take years off your life; very old characters
lose ability scores.

## Camp

**Encamp** offers **Save**, **View**, **Magic**, **Rest**, **Alter**, **Fix** and **Exit**.

- **Magic**: **Cast**, **Memorize** (choose spells to prepare), **Scribe** (a Mage copies a spell from a scroll), **Display**
  (effects on the party) and **Rest**.
- **Rest**: spells are memorized and scrolls scribed while you rest. Preparation takes 15 minutes per spell level, plus 4 hours
  (6 if any spell is level 3 or higher). Each full day of rest also heals 1 hit point.
- **Fix**: the party's Clerics heal everyone with their cure spells, resting as needed. In this version Fix also cures conditions
  the Clerics can cure, and does not memorize or scribe anything.
- **Alter**: marching **Order**, **Drop** a member, message **Speed**, **Icon** and difficulty **Level**.

## Towns

- **Shops**: **Buy**, **Take** and **Pool** money, **Share**, **Appraise** gems and jewelry, and view characters to **Sell** (for
  half value) or **Id** an item (100 steel).
- **Training halls**: gain a level or change Knight order. See [Training](classes.md#training).
- **Vault**: store money and items (DKK).
- **Knights** tithe when entering an outpost.
- **Temples** heal and cure for steel:

| Service | Price | Service | Price |
| --- | ---: | --- | ---: |
| Cure Light Wounds | 50 | Neutralize Poison | 500 |
| Cure Serious Wounds | 175 | Stone to Flesh | 1,000 |
| Cure Critical Wounds | 300 | Remove Curse | 1,750 |
| Cure Blindness | 500 | Heal | 2,500 |
| Cure Disease | 500 | Raise Dead | 2,750 |

The price comes from the character's own steel if they have enough, otherwise from the pooled money. A temple charges even when
the cure changes nothing.

## Difficulty

Camp, Alter, Level. It changes the hit points of the enemies you meet. New games start at Veteran.

| Level | Enemy hit points |
| --- | --- |
| Novice | half |
| Squire | three quarters |
| Veteran | normal |
| Adept | a quarter more |
| Champion | half more |

## Saving

- Save from camp or the party menu, into one of the slots **A** to **J**.
- Every so often the game asks a question from the rule book or journal (the original copy protection). Developer settings can
  turn it off; see [developer guide](../../user/developer.md).
- DKK also has a quick save (**F5**) and quick load (**F7**).
- Saves and characters from the original DOS games cannot be loaded.

**F11** toggles full screen and **F12** saves a screenshot.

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
