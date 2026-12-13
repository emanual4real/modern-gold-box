# Supplemental Game Docs

## The Moons Above Camp

Three moon symbols appear along the top edge of the Camp screen:

| Moon | Color and position | Time between phase changes | Full cycle | First full moon |
| --- | --- | ---: | ---: | ---: |
| White moon | White, on the left | 9 days | 36 days | Day 18 |
| Red moon | Red, near the center | 2 days | 8 days | Day 4 |
| Dark moon | Blue, on the right | 7 days | 28 days | Day 14 |

The timing table begins from a save whose moon phases and counters are all at
zero, such as the Slot A acceptance save.

A completely new game begins with all three phase values set to 2, matching the
original game. Those phases remain unchanged while moving through the main
menu, the Hall, exploration, towns, combat, and Camp.

### How the Phases Work

- Resting advances the moons only at each full **24-hour** boundary.
- A moon does not change every hour; its counter must reach its own limit.
- Each moon cycles through four visible phases before returning to its
  starting phase.
- The red moon changes much more frequently than the other two.

### Example: Red Before White

It is normal for the red moon to become full twice before the white moon
becomes full once:

1. The red moon is full on Day 4.
2. The red moon is full again on Day 12.
3. The white moon does not become full until Day 18.

The moons continue from the same saved phase and counter when a game is loaded
and while moving between Camp, exploration, towns, combat, and the main menu.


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
