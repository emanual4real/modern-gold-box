# Known bugs and differences

Things in this version that a player might notice and that are not
improvements. They come from the `SOURCE DEFECT` and `PORT DEFECT` comments in
the code and from play testing, as of 2027-01-02. Improvements are in
[improvements.md](./improvements.md). Purely internal cases, such as the
original reading memory it should not, are left out.

**CoK** is Champions of Krynn and **DKK** is Death Knights of Krynn.

## Reported in play, needs retesting (CoK)

These were reported before camp, casting and shop screens were rewritten. The
code no longer shows a cause, so they may be fixed.

- The game crashed after casting Haste until none was left memorized, and on
  View in a shop.
- A Spiritual Hammer can't be readied.
- Spells memorized after a console level-up vanish.
- The spell Display shows an extra character.
- Combat display problems: death animation, highlight, large creatures, and
  enemy sprites disappearing with everyone on auto.

## Kept from the original games

These are mistakes in the original that the port repeats on purpose until
someone decides to fix them.

### Characters and training

- No race changes the ability rolls when you create a character, so dwarf, elf,
  half-elf and kender adjustments never apply.
- Each ability die roll is 3d6+1, best of six.
- CoK starting money ignores the class average and multiplier.
- Visiting a trainer who does not train your class still costs the extra
  experience. In the Krynn games the experience you keep is based on your last
  class only.
- In DKK, if energy drain takes a level and the low-Constitution penalty is
  larger than the hit points rolled, the character is left with no hit points.
- A player character can join a full party of eight as a sixth player
  character.
- In DKK, items that raise Intelligence or Wisdom have no effect, and a Strength
  item can take its value from another item.
- Strength above 25 gives no bonus.
- A multi-class character who reaches a class's fixed hit-point gain can lose the
  hit points rolled for the other classes at that level.
- Some magic items change an ability only after it is next worked out again, not
  at the moment you ready or remove them.

### Spells

- A healing spell that heals "all but 1d4" does nothing for a target within
  1d4 of full health.
- Magic resistance does not stop non-damage effects after a hit has done damage.
- A damage spell on a very weak target can wrap around and kill it.
- Slaying a helpless creature with more than 250 hit points can deal a
  wrapped-around amount of damage.
- A new Spiritual Hammer is not readied for you.
- In DKK, some camp effect names are wrong (effects 61, 68, 69, 71, 72).
- A spell held in the first memorized slot can be overlooked when the game
  checks whether you have it.
- A saving-throw penalty larger than the roll wraps around, so the save passes.
- A cold Fire Shield, or a creature vulnerable to cold, takes double cold damage
  according to whether the game was recently saved, not the saving throw.
- When one timed effect wears off, others on that character can lose extra time.

### Combat

- The computer never casts the spell in the first memorized slot, and may cast
  a different spell from the one it weighed when using an item.
- A creature that drops during an attack still makes its next attack form.
- A creature paralyzed by a free attack as it moves away still takes that one step
  before its turn ends.
- A body lying under a cloud can't be picked as a healing target in a fight.
- A stench's penalty goes to the creature giving off the stench, not the one
  it affects.
- A line spell stops adding targets after it crosses the same creature twice.
- In CoK, winning a fight with every standing member animated gives no
  experience (the original crashes).
- When several thrown weapons are lost, the earlier ones earn experience and the
  last does not.
- In CoK, the delayed explosion (effect 60) never goes off by itself.
- In CoK, a monster that calls back its dead can restore the wrong creature,
  even a living one, to full hit points.
- In DKK, a creature that electricity heals gains only as many hit points as
  there were damage dice.
- In DKK, whether a naturally invisible creature can be targeted depends on its
  own See Invisible, not the attacker's.
- At the Champion difficulty, an enemy with more than 170 hit points wraps around
  to far fewer.
- While the computer takes a turn, a plain 2 does the same as Alt-M.

### Camp, towns and scripts

- The original's extra journal questions for the rule book and tavern tales are
  never asked.
- Stacks of items that differ in charges or effects can still be merged.
- A script robbery gets easier for the thief after each heavy item.
- In CoK, a party killed in a fight on the way into camp still sees the camp
  menu first.
- In CoK, the step sound can play overland when the party has not moved.
- In CoK, a kept gem or jewel is lost if the character carries nothing.
- In DKK, a kept gem or jewel is not counted in the character's items or weight.
- In DKK, the line "damage from fire" prints as "damagefrom fire".
- In DKK, the "party gains experience" message is cut off.
- In DKK, the terrain of wilderness fights uses one fixed class and one band is
  always one square wide.
- Ctrl-S off does not silence the sound effects the way it reads, and Ctrl-U
  stops only the current music (DKK).
- Typing 65536 at a number prompt gives 0. Escape at a text prompt submits what
  you typed.

Pool of Radiance also repeats these:

- No race changes the ability rolls.
- Thief skills are not worked out again after Modify Character changes Dexterity,
  until the character joins a party or trains.
- A spell along a line loses range at every stop.
- Hiring a companion when the party is full adds no one, but turns the chosen
  character into a computer-run one.

## Differences the port introduces

These are not in the originals and do not improve the game.

### Missing

- No window icon, no confirmation when closing the window, and no joystick.
- CoK has no quick save.
- No Roland MT-32 music, no CGA, EGA or Tandy graphics (one VGA-style display).
- Original DOS saves can't be loaded. DKK imports Champions characters and
  saves only from this version, not from the DOS game.
- In CoK, an encounter message longer than six rows is cut off.
- In CoK, the full-screen "The entire party is killed!" after script damage is
  not shown.
- In CoK, Detect Magic does not mark magic item names in combat menus.
- In CoK, a reflected spell is not shown over the creature that reflects it, and
  the view does not scroll to revived creatures or at the end of a round.

### Timing and display

- Messages from a move, spell or effect are often shown together after it
  finishes instead of one at a time (for example turn undead results).
- In CoK the camp picture starts from its first frame every time.
- A new character's abilities appear all at once, not one at a time.
- In a fight, you pick a spell with Next and Prev in the side panel, not from a
  full-screen list.
- Some messages the original printed in yellow use the normal colours.
- "OverLoaded" notices appear on the first post-combat screen instead of before
  the results.
- Combat steps and ring effects are held briefly so they can be seen.
- Very large armor-class values are placed one column differently in CoK.

### Rules and screens

- In CoK, a spell reflected from an area spell always flies back to its caster.
- In CoK, saving throws a script forces outside a fight get no bonus from resistance to
  cold or fire.
- Saving a character does not ask about a full disk.
- In DKK, the party list or frame is not always redrawn straight away: when a
  member regains hit points over time outside a fight, and possibly when a
  script takes you off the wilderness map.
- In CoK, treasure items that should be shown as labels can be picked.
- In CoK, Ctrl-S does not switch the sound off.
- In CoK, a party whose combined strength is extremely high can stop the game
  with an error where a script checks it.
- In CoK, a shop charges for a stack according to how many it holds, as it pays
  when you sell, and nothing is free. The original charged one item's value for
  the whole stack, so some purchases now cost more.
- CoK characters past their race's age limit die of old age after a fight, as in
  DKK. The original CoK had no death from age.

## Pool of Radiance (early)

Pool of Radiance is at an early stage. You can create characters, form a party and
walk around New Phlan, where the town's descriptions and questions now appear.
Little of it has been compared with the original on screen.

- In a fight your characters can Move, View their sheet and ready items, Aim,
  Cast, hand themselves to the computer (Quick; the space bar takes them back),
  turn undead (Turn, for clerics), guard, delay, bandage and end their turn
  (End). Use casts the spell of a readied item or scroll, in a fight and out of
  one. A readied item's own effect (rings, gauntlets and the like) now works.
- Cast works from the camp's Magic menu and the area screen. A spell that wears
  off does so silently, without the message the original prints.
- What each spell does is listed in [the Pool of Radiance spells](por/spells.md).
- Casting is new and has not been tried in the game or compared with the
  original.
- The fight's menus and turning messages are worded as in the Krynn games, equal
  initiatives are settled by coin flips, and the space bar takes a Quick
  character back from their next turn, not partway through one.
- After a fight the game waits for a key before it shows the result. Experience,
  treasure and what happens next have not been compared with the original.
- Monsters' special attacks and defenses (poison, paralysis, level drain, gazes,
  regeneration, rakes and the like) are new and have not been compared with the
  original.
- Shooting, throwing and the weapons the computer readies are new and have not
  been compared with the original.
- The maps of the land and the fights on them are new and have not been played or
  compared with the original.
- Shops and temples are new and have not been tried against the original.
- New Phlan's events and duels run, but have not been tried in the game or
  compared with the original.
- The camp fire does not move.
- New characters have no items until they buy or find some.
- Training halls and inns are new and have not been tried against the original.
  So are the companions who join you.
- Once a paladin has laid on hands, they cannot do so again until enough time has
  passed by walking or resting.
- Paladins and rangers have no spells: they stop at level 8, before either class
  gets a spell this game has.
- A paladin or ranger made with an earlier version lacks the protection from evil
  or the damage bonus; create the character again to get it.
- As in the original, one in five random magic javelins is a garbled item, much
  too heavy and nearly worthless.
- Places outside New Phlan and travel across the land are new and have not been
  played or compared with the original. An event that fails there says "Not
  ported yet".
- Sound effects are new and have not been compared with the original by ear. The
  game does not pause while a short sound plays, as the original does; a spell
  cast too short a way to show a bolt is silent, and so is a character who dies
  outside a fight.
- There is no code wheel check.
- Monsters waiting for a fight are not counted by script commands that go
  through the party.
- A few things scripts change do not happen: the floor and line colors of the 3D
  view (the horizon line is also black instead of white), and one way of taking a
  character out of play.
- The area map can be opened where the original forbids it.
- The animated close-up picture stays on its first frame.
- Portraits appear on the character sheet in every area, the icon editor's window
  is black where the original's is dark gray, and combat icon colors are not
  recolored.
- Smaller differences: the item list has no "Loot" title, the defeat screen has
  no "The END!" title, the character panel says "hitpoints" and cuts a long
  weapon name, using an item spell outside a fight prints no "uses an item" line,
  a combat-only spell says "Can't be cast here...", and the title credits have no
  frames or title shimmer.
