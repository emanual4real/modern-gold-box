# Krynn spells

The first sections are rules and notes, mostly about *Champions of Krynn*. The full spell list follows under
[Death Knights of Krynn spells](#death-knights-of-krynn-spells); it also describes the *Champions of Krynn* spells of the same
name (that game stops at 4th-level spells, and numbers some spells differently). Spells only *Champions of Krynn*'s monsters and
items use are [at the end](#champions-of-krynn-spells-only-monsters-and-items-cast).

Some spells and rules below mention races. The Silvanesti Elf, Qualinesti Elf,
Mountain Dwarf, Hill Dwarf and Kender races, like the moons and the deities,
belong to the world of Krynn and exist only in the Krynn games. This changed
nothing in how any spell works (2026-12-23).

The same is true of the class list (including the Knight class) and the six
ability scores: the Krynn games share one copy, and no spell's use of a class
or ability changed (2026-12-23).

## How the computer casts

This covers monsters, allies and quick-fight party members, in both Krynn games (changed in Champions of Krynn on 2026-12-25).

- It tries its memorized spells from the most important down, and takes the first that would do something: not Sleep on a sleeper
  or a high-level creature, not a bolt on one immune to it, not Bless on one already blessed, not a spell a globe would stop.
- It then casts it only some of the time: fighting classes (Knights, Paladins, Rangers and Fighters) cast less often the higher
  their level, and less important spells are cast less often.
- Friendly spells that pick creatures can be given to allies.
- For most area spells it looks for the spot that catches the most creatures it wants and avoids the ones it doesn't: a
  Fireball stays clear of its own side, and if no spot is worth it the spell is wasted. Lightning Bolt is still aimed at a
  creature.
- Alt-M turns casting by party members on quick fight on or off, on your turn or while the computer is playing. The setting
  stays until you change it or quit.

## When a fight ends

Fight-only effects wear off with the fight in both Krynn games, among them Snakes, Charm, Silence, Spiritual Hammer, Held,
Sleep, Confusion, Entangled, Dancing, Berserk, Fear and coughing from a Stinking Cloud (changed in Champions of Krynn on
2026-12-25).

If anyone was aged by Haste, in the fight or in camp since the last one, the fight also ends with a check for old age (see Haste).

## Mages and the moons

A mage who belongs to a robe order (White, Red or Black) casts mage spells at
a level that follows that order's moon, as in the original source (a fix made
2026-12-23; earlier ports ignored the moon). The level shown below as "caster
level" for such a mage is:

- moon phase 0 (new): one level lower;
- moon phase 1 or 3: unchanged;
- moon phase 2: one level higher, only for a mage above level 5.

The same moon also moves a robed mage's saving throws (a fix made 2026-12-23;
earlier ports ignored it): under a new moon (phase 0) each saving throw is one
point worse, and under a full moon (phase 2) one point better. A natural 1
still always fails and a natural 20 always succeeds.

The moons step through their phases as game days pass, and a new game starts
with all three at phase 2. Spells cast from items (always level 6) are not
changed.

## Caster level for Knights and Rangers

A Knight casting a cleric spell now casts it at the Knight's own level, and a
Ranger casting a mage spell casts it at the Ranger's own level (a change made
2026-12-23 to follow *Death Knights of Krynn*). Before, this port took 8 levels
off both, as the original *Champions of Krynn* does. Cleric and mage levels,
Ranger druid spells (level minus 7), and item spells (level 6) are unchanged.

## Who can cast which spell

A change made 2026-12-25 to follow *Death Knights of Krynn*:

- Cleric spells: clerics, Knights above level 5 and Paladins above level 8.
  Paladins could not before.
- Druid spells: Rangers above level 7 (before, above level 6).
- Mage spells: Intelligence above 8 and no armor worn by a human in combat,
  as before, and now also a Mage level. A Ranger above level 8 needs no Mage
  level and can wear armor. A character with neither can no longer cast mage
  spells from scrolls or items.

## Spells the original left empty

A change made 2026-12-25 to follow *Death Knights of Krynn*: Cure Critical
Wounds, Flame Strike, Raise Dead, Slay Living, Entangle, Cone of Cold,
Feeblemind, Faerie Fire and Invisibility to Animals now work as their entries below
describe. The original *Champions of Krynn* casts and spends each of them to
no effect. Feeblemind, Faerie Fire and Invisibility to Animals use the rules of *The
Dark Queen of Krynn*, in *Death Knights of Krynn* too.

## Haste, Slow and movement

Haste doubles a creature's movement and Slow halves it. The character sheet
now shows the changed movement, and under both at once it is the same as with
neither. A movement bonus or penalty from the area you are in is added after
Haste, so Haste no longer doubles it (a change made 2026-12-25 to follow
*Death Knights of Krynn*).

## Silence, 15' Radius

Cleric, level 2. Combat only.

- cast range: 12
- target: creature or empty square
- effect range: 1
- duration: 2 rounds per caster level
- saving throw: negates
- casting time: 1 initiative step

Silenced creatures cannot cast spells or use items, and lose any spell they
are casting. Anyone, friend or foe, who starts a turn within 1 square of a
silenced creature is silenced for that round.

An empty square silences those within 1 square of it who fail their save.

## Charm Person

Mage, level 1. Combat only.

- cast range: 12
- target: one creature
- duration: 60 rounds, plus 60 per caster level
- saving throw: negates
- casting time: 1 initiative step

A charmed creature fights for the caster's side. A charmed party member is
controlled by the computer.

### Who Can Be Charmed

- Only certain kinds of creature, and none that are large. Your characters can
  be charmed. Draconians, goblins, hobgoblins and skeletons cannot.
- The target gets a saving throw against spells.
- Elves resist charm 90% of the time and half-elves 30% of the time.

### What You See

- "**is charmed**": the spell took hold. See the exception under *Countering a
  Charm*.
- "**is unaffected**" (small u): the spell can't work on this kind or size of
  creature.
- "**is Unaffected**" (capital U): the target saved or resisted.

### Countering a Charm

Casting Charm Person on your charmed companion can win them back. They get a
saving throw and their usual resistance against your spell too.

- If it works, they return to your side. They are still charmed, so the
  computer controls them. They stay on your side when your charm ends.
- It does **not** work against a charm with no time limit, such as Charm
  Monsters or some monsters' own charm. "**is charmed**" still appears, but
  your companion does not change sides.

## Snake Charm

Cleric, level 2. Combat only.

- cast range: any, no target is picked
- target: every snake on the battlefield, up to the limit below
- duration: the rest of the battle
- saving throw: none
- casting time: 1 initiative step

The caster's **current** hit points set the limit. Snakes are checked one at a
time, and each one charmed uses up its current hit points from that limit. A
snake too big for what is left is passed over, but a smaller one checked later
can still be charmed. A wounded caster charms fewer snakes.

Charmed snakes show "**is charmed**" and can no longer act. They do not join
your side. The spell needs no line of sight, magic resistance does not stop it,
and it also affects snakes fighting for you.

## Slow Poison

Cleric, level 2. Camp only.

- target: one party member
- duration: 63 hours
- saving throw: none
- casting time: 1 initiative step

A poisoned character is back on their feet with at least 1 hit point, and
loses 1 hit point every 10 minutes, but never the last one. Cure the poison
before the time is up. If you don't, the character "**collapses from poison**":
they fall unconscious and are still poisoned, so they can still be cured (a
change made 2026-12-25 to follow *Death Knights of Krynn*; before, they died).

## Stinking Cloud

Mage, level 2. Combat only.

- cast range: 3
- target: an area of 4 squares
- duration: 1 round per caster level
- saving throw: decides which effect takes hold
- casting time: 2 initiative steps

The cloud hangs for its full time even if you, the caster, fall; this was
changed 2026-12-25 to follow *Death Knights of Krynn* (before, it was tied to
an effect on the caster). A creature in the cloud that fails its save is
helpless for 2 to 5 rounds. One
that saves coughs for 2 to 5 rounds: it cannot cast spells or use items, and
its armor class is 2 worse, front and rear. If it was casting a spell when it
started to cough, that spell is lost. The last two rules were changed
2026-12-25 to follow *Death Knights of Krynn*. Undead are not affected.

## Read Magic

Mage, level 1. Camp only: a memorized Read Magic can't be cast in combat.

- target: the caster
- duration: 2 minutes per caster level
- saving throw: none

Every mage starts with Read Magic in their spell book.

While it lasts, the caster can read unidentified magic scrolls. A scroll is
identified when the game lists its spells for that character, such as when you
choose to cast or scribe from it, and it stays identified after Read Magic ends.
It lasts only a few minutes, so look at your scrolls right after casting it.

Read Magic does not itself cast or scribe anything. Scribing still needs a
scroll that suits your mage's robe color.

Clerics don't need it to read cleric scrolls.

A Read Magic used from a scroll or item also works in combat.

## Resist Fire and Resist Cold

Cleric spells. While a creature is protected, it takes half damage from that
element and saves against it at +3.

The +3 now also applies to saves against fire and cold dragon breath (changed
2026-12-25 to match the original game). Before, only the damage was halved.

## Fear

Mage, level 4. Combat only. A cone from the caster toward the aimed square;
each creature in it, on either side, saves or runs in terror for 1 round per
caster level.

A creature that fails its save but resists or is immune to the spell is now
unaffected (changed 2026-12-25 to follow *Death Knights of Krynn*). Before, it
printed "is Unaffected" and fled anyway.

## Charm Monsters

Mage, level 4. Combat only. Up to 2d4 weighted picks of creatures, each of
which saves or is charmed for the rest of the fight. The last creature picked
always saves, so casting it on a single target does nothing.

The charmed creature now joins the caster's side (changed 2026-12-25 to follow
*Death Knights of Krynn*). An enemy caster turns your characters against the
party. Before, every charmed creature joined your party, whoever cast it.
Removing the charm does not give the creature its old control back.

## Lightning Bolt

Mage, level 3. Combat only. The bolt strikes the aimed square and travels on
in a straight line away from the caster. Each creature it strikes saves for
half of 1d6 per caster level.

In dungeons, walls turn the bolt back, and it can strike a creature again,
including the caster. How far it goes after bouncing was changed 2026-12-25 to
follow *Death Knights of Krynn*:

- the bolt now keeps going while it has range left (before, it usually stopped
  at the first creature it met on the way back);
- if the first wall is within 4 squares of the caster, the distance already
  travelled counts twice, which shortens the rest of the path.

The Javelin of Lightning's path follows the same range rule, without the
doubling.

# Death Knights of Krynn spells

Ordered by caster class, then spell level. These entries were written from the port's spell table and spell code, and have not been checked in play yet. Ranges are in squares, casting times in initiative steps, and "rounds" are combat rounds. Where the name is shared (Detect Magic, Remove Curse and others), each class has its own entry with its own spell number.

## Cleric spells

Cast by clerics, and by knights above level 5 and paladins above level 8, with Wisdom above 8. A paladin casts them at their paladin level (a change made 2026-12-25; the original game always used level 6).

### Bless

Spell 1. Cleric, level 1. Camp or combat.

- cast range: 6
- target: your own side within range
- duration: 6 rounds
- saving throw: none
- casting time: 10 initiative steps

Everyone on your side in range is Blessed: +1 on attack rolls and +5 morale for the duration. Enemies are not affected.

### Cure Light Wounds

Spell 3. Cleric, level 1. Camp or combat.

- cast range: touch (1 square)
- target: one creature
- saving throw: none
- casting time: 5 initiative steps

Heals 1d8 hit points. A follower of deity 4 heals an extra 1d8. A target that is already unhurt is still reported as fully healed.

A computer-controlled cleric casts it on the most hurt ally beside them (or themselves), and may raise a fallen ally lying
beside them unless someone standing there is below 8 hit points.

### Detect Magic

Spell 5. Cleric, level 1. Camp or combat.

- cast range: 3
- target: the caster
- duration: 10 rounds
- saving throw: none
- casting time: 1 initiative step

The caster is Detecting Magic for the duration. The spell does nothing else by itself.

### Protection From Evil

Spell 6. Cleric, level 1. Camp or combat.

- cast range: touch (1 square)
- target: one creature
- duration: 3 rounds per caster level
- saving throw: none
- casting time: 4 initiative steps

The target is Protected from Evil for the duration.

### Resist Cold

Spell 8. Cleric, level 1. Camp or combat.

- cast range: touch (1 square)
- target: one creature
- duration: 10 rounds per caster level
- saving throw: none
- casting time: 10 initiative steps

Resistant to Cold: the target takes less damage from cold attacks for the duration.

### Find Traps

Spell 22. Cleric, level 2. Camp only.

- target: the party
- duration: 30
- saving throw: none
- casting time: 5 initiative steps

Find Traps: the party is Able to Find Traps for the duration.

### Hold Person

Spell 23. Cleric, level 2. Combat only.

- cast range: 6
- target: one to four creatures
- duration: 4 rounds plus 1 round per caster level
- saving throw: negates
- casting time: 5 initiative steps

Holds the targets, who can't act: the save is penalized by their number (-2 for Hold Person by a cleric, or -3 for one target; -1 for two; none for three or four).

What you see: "**is held**" after each target that takes it; "**is unaffected**" when it saved.

### Resist Fire

Spell 24. Cleric, level 2. Camp or combat.

- cast range: touch (1 square)
- target: one creature
- duration: 10 rounds per caster level
- saving throw: none
- casting time: 5 initiative steps

Fire Resistant: the target takes less damage from fire for the duration.

### Silence, 15' Radius

Spell 25. Cleric, level 2. Combat only.

- cast range: 12
- target: a creature or an empty square
- duration: 2 rounds per caster level
- saving throw: negates
- casting time: 5 initiative steps

Silence: creatures within 1 square of the target (or the aimed square) that fail a save are silenced for the duration: they can't cast spells or use items. See the CoK entry for the radius rule.

### Slow Poison

Spell 26. Cleric, level 2. Camp only.

- cast range: touch (1 square)
- target: one creature
- duration: 3,780 time units
- saving throw: none
- casting time: 1 initiative step

Slow Poison: a poisoned target is made Okay with at least 1 hit point and gets a long-lasting slowed poison effect. An animated target is dropped from the spell.

### Snake Charm

Spell 27. Cleric, level 2. Combat only.

- cast range: 3
- target: all snakes on the battlefield
- saving throw: none
- casting time: 5 initiative steps

Charms snakes up to a limit set by the caster's current hit points. Charmed snakes cannot act. They count as helpless, so a weapon attack kills one outright (a change made 2026-12-25 to follow *Champions of Krynn*).

### Spiritual Hammer

Spell 28. Cleric, level 2. Camp or combat.

- cast range: 3
- target: the caster
- duration: 1 round per caster level
- saving throw: none
- casting time: 5 initiative steps

Spiritual Hammer: the caster is given a spiritual hammer as an item for the duration. Ready it from the item list; it does not ready itself. In Champions of Krynn its name currently shows with "#1" in front.

Attack a creature next to the caster to strike with it, or one farther away (up to range 4) to throw it. A thrown hammer comes straight back and stays readied, in both Champions and Death Knights of Krynn (changed 2026-12-26; in the originals it is gone after one throw).

### Cure Blindness

Spell 37. Cleric, level 3. Camp or combat.

- cast range: touch (1 square)
- target: one creature
- saving throw: none
- casting time: 10 initiative steps

Ends the target's blindness.

### Cause Blindness

Spell 38. Cleric, level 3. Combat only.

- cast range: touch (1 square)
- target: one creature touched
- saving throw: negates
- casting time: 10 initiative steps

The target is Blind unless it saves.

### Cure Disease

Spell 39. Cleric, level 3. Camp only.

- target: one creature
- saving throw: none
- casting time: 100 initiative steps

In Champions of Krynn, Cure Disease ends disease, including the weakening disease that drains Strength, along with the lost hit
points and helplessness it brings. Each disease ended is reported as "is Cured". In Death Knights of Krynn it does nothing: no
disease exists in that game.

### Dispel Magic

Spell 41. Cleric, level 3. Camp or combat.

- cast range: 6
- target: an area
- saving throw: none
- casting time: 4 initiative steps

Dispel Magic: each effect on the target with a strength under 255 is removed on a d100 roll against 50, plus 5 per caster level above the effect's level and minus 2 per level below. Every creature the spell catches is rolled for. Each cloud square on the aimed square or the 8 around it gets its own roll against the level the cloud was cast at, and one success removes the whole cloud. A cloud that resists can be tried again.

### Prayer

Spell 42. Cleric, level 3. Camp or combat.

- target: your own side
- duration: 1 round per caster level
- saving throw: none
- casting time: 6 initiative steps

Prayer: your side is Praying for the duration: your side gets +1 to attack rolls and saving throws, and the enemy gets -1. In combat the caster "casts a spell", then flashes with "is praying". In a fight it reaches only creatures within 6 squares of the caster, and an enemy cleric's Prayer works the same way against you.

### Remove Curse

Spell 43. Cleric, level 3. Camp or combat.

- cast range: touch (1 square)
- target: one character
- saving throw: none
- casting time: 6 initiative steps

Remove Curse: lifts Bestow Curse from the target. If there is none, the target's first cursed item is un-equipped, and any special effect it carried is removed.

### Bestow Curse

Spell 44. Cleric, level 3. Combat only.

- cast range: touch (1 square)
- target: one creature
- duration: 10 rounds per caster level
- saving throw: negates
- casting time: 6 initiative steps

Bestow Curse: the caster must first hit the target with a touch attack. A target that is hit and fails its save is Accursed: -4 to its attack rolls and -4 to its saving throws. Remove Curse lifts it, and Dispel Magic can.

### Cure Serious Wounds

Spell 58. Cleric, level 4. Camp or combat.

- cast range: touch (1 square)
- target: one creature
- saving throw: none
- casting time: 7 initiative steps

Heals 2d8+1 hit points. A follower of deity 4 heals an extra 1d8. A target that is already unhurt is still reported as fully healed.

### Neutralize Poison

Spell 67. Cleric, level 4. Camp only.

- target: one creature
- saving throw: none
- casting time: 7 initiative steps

Neutralize Poison: ends poison and slowed poison on the target, who has at least 1 hit point and is Okay and in play. An animated target is dropped from the spell, and a target that is not poisoned is unaffected. Camp only.

### Poison

Spell 68. Cleric, level 4. Combat only.

- cast range: touch (1 square)
- target: one creature
- saving throw: negates
- casting time: 7 initiative steps

Poison: the target is poisoned unless it saves. The caster's own target is also asked to take Poison Attack.

### Protection Evil, 10' Radius

Spell 69. Cleric, level 4. Camp or combat.

- cast range: 3
- target: one creature (it shares the protection with those beside it)
- duration: 10 rounds per caster level
- saving throw: none
- casting time: 7 initiative steps

You pick one creature, and the protection is placed on it. It covers that creature and, in combat, everyone in a square touching it (diagonals too), friend or foe, and moves with it. Cast it on the caster to cover the allies around the caster, or on a front-line fighter to cover the line. Outside combat, one carrier covers the whole party.

Only the creature you picked lists the effect and shows "**is protected**"; the others are covered while they stay beside it.

### Sticks to Snakes

Spell 70. Cleric, level 4. Combat only.

- cast range: 3
- target: one creature
- duration: 2 rounds per caster level
- saving throw: none
- casting time: 7 initiative steps

Sticks to Snakes: a target below level 6 is Harrassed by Snakes; a higher one smashes them flat.

What you see: a target of level 6 or more shows "**smashes them flat**" and nothing else happens.

### Cure Critical Wounds

Spell 71. Cleric, level 5. Camp or combat.

- cast range: touch (1 square)
- target: one creature
- saving throw: none
- casting time: 8 initiative steps

Heals 3d8+3 hit points. A follower of deity 4 heals an extra 1d8. A target that is already unhurt is still reported as fully healed.

### Dispel Evil

Spell 73. Cleric, level 5. Combat only.

- target: the caster
- duration: 1 round per caster level
- saving throw: none
- casting time: 8 initiative steps

For the duration the caster is Dispelling Evil:

- Evil attackers have 7 less on their attack rolls against the caster.
- When the caster hits with a weapon, an evil creature they are attacking must save or is dispelled: it leaves the fight, and the
  spell ends. One that saves "resists dispel evil" and the spell stays.

### Flame Strike

Spell 74. Cleric, level 5. Combat only.

- cast range: 6
- target: one creature
- saving throw: half damage
- casting time: 8 initiative steps

Flame Strike: 6d8 fire damage; a save halves it.

### Raise Dead

Spell 75. Cleric, level 5. Camp only.

- target: one dead character
- saving throw: none
- casting time: 10 initiative steps

Raise Dead: brings a dead or animated target back at 1 hit point, cured of poison, at the cost of one point of base Constitution. It fails on Silvanesti and Qualinesti elves and on a character with no Constitution left to lose. Camp only.

### Slay Living

Spell 76. Cleric, level 5. Combat only.

- cast range: 3
- target: one creature
- saving throw: negates
- casting time: 10 initiative steps

Slay Living: the target dies unless it saves. A target that saves, or cannot be slain outright, takes 2d8+1 instead. A target that resists the spell is unaffected.

What you see: "**is slain**" when it dies.

### Harm

Spell 40. Cleric, level 6. Combat only.

- cast range: touch (1 square)
- target: one creature touched
- saving throw: none
- casting time: 10 initiative steps

Harm leaves the target 1d4 hit points or fewer.

### Heal

Spell 53. Cleric, level 6. Camp or combat.

- cast range: touch (1 square)
- target: one creature
- saving throw: none
- casting time: 10 initiative steps

Heal: cures blindness and feeblemindedness, then heals all but 1d4 of the lost hit points. A target within 1d4 of full health gets nothing.

### Ressurection

Spell 7. Cleric, level 7. Camp only.

- target: one dead character
- saving throw: none
- casting time: 10 initiative steps

Brings a dead character back at full hit points and cures poison. It fails on Silvanesti and Qualinesti elves and on a character with no Constitution left to lose. Camp only.

### Restoration

Spell 17. Cleric, level 7. Camp only.

- target: one dead or drained character
- saving throw: negates
- casting time: 1 initiative step

Gives back one lost experience level, in the class that needs the least experience for it, with a share of the lost hit points. Camp only.

## Ranger spells

Cast by rangers above level 7 with Wisdom above 8.

### Detect Magic

Spell 77. Ranger, level 1. Camp or combat.

- cast range: 3
- target: the caster
- duration: 12 rounds
- saving throw: none
- casting time: 3 initiative steps

The caster is Detecting Magic for the duration. The spell does nothing else by itself.

### Entangle

Spell 78. Ranger, level 1. Combat only.

- cast range: 8
- target: a group of creatures
- duration: 10 rounds
- saving throw: negates
- casting time: 3 initiative steps

Entangle: outdoors only. Each target is Entangled unless it saves. An entangled
creature loses its turns and makes no free attack when someone steps away.

What you see: "**is entangled**".

### Faerie Fire

Spell 79. Ranger, level 1. Combat only.

- cast range: 8
- target: a group of creatures
- duration: 4 rounds per caster level
- saving throw: negates
- casting time: 3 initiative steps

Faerie Fire: the targets are Magically Highlighted: their armor class is 2 worse, front and rear. Each creature picked, the last one too, saves or is highlighted. A pick that takes the total past the limit is not affected. (The original games never affect the last creature picked, even within the limit; that is fixed here.)

What you see: "**is highlighted**" for each target that fails its save, and "**is unaffected**" for the others.

### Invisibility to Animals

Spell 80. Ranger, level 1. Camp or combat.

- cast range: touch (1 square)
- target: one creature
- duration: 10 rounds plus 1 round per caster level
- saving throw: none
- casting time: 4 initiative steps

Invisibility to Animals: attacks on the target by an animal, or another creature of certain kinds, are 4 worse, unless the attacker can see invisible. In *The Dark Queen of Krynn* the game checks the protected creature instead, so there the spell does nothing for your party; this port checks the attacker.

### Barkskin

Spell 2. Ranger, level 2. Camp or combat.

- cast range: touch (1 square)
- target: one creature
- duration: 4 rounds plus 1 round per caster level
- saving throw: none
- casting time: 3 initiative steps

The target is toughened: armor class 1 better, front and rear, and 1 better on saving throws other than saves against spells.

### Charm Person/Mammal

Spell 4. Ranger, level 2. Combat only.

- cast range: 8
- target: one person or mammal
- duration: 60 rounds
- saving throw: negates
- casting time: 4 initiative steps

Charms a person (any character race, not a monster) or a monster marked as a mammal. A charmed creature fights for the caster's side. See *Charm Person* for how a charm is shown and countered.

What you see: "**is Charmed**" when it takes hold, "**is not Charmed**" for a creature that is neither a person nor a mammal.

## Divine gifts

Spells a deity grants. The caster needs the cleric rules above and must have the gift memorized.

### Protection From Evil 10' Radius

Spell 101. Divine gift, no level. Camp or combat.

- cast range: touch (1 square)
- target: one creature (it shares the protection with those beside it)
- duration: 2 rounds per caster level
- saving throw: none
- casting time: 3 initiative steps

You pick one creature, and the protection is placed on it. It covers that creature and, in combat, everyone in a square touching it (diagonals too), friend or foe, and moves with it. Cast it on the caster to cover the allies around the caster, or on a front-line fighter to cover the line. Outside combat, one carrier covers the whole party.

Only the creature you picked lists the effect and shows "**is protected**"; the others are covered while they stay beside it.

### Silence 15' radius

Spell 102. Divine gift, no level. Combat only.

- cast range: 12
- target: a creature or an empty square
- duration: 2 rounds per caster level
- saving throw: negates
- casting time: 5 initiative steps

Silence: creatures within 1 square of the target (or the aimed square) that fail a save are silenced for the duration: they can't cast spells or use items. See the CoK entry for the radius rule.

### Detect Magic

Spell 103. Divine gift, no level. Camp or combat.

- target: the caster
- duration: 10 rounds
- saving throw: none
- casting time: 0 initiative steps

The caster is Detecting Magic for the duration. The spell does nothing else by itself.

### Remove Curse

Spell 104. Divine gift, no level. Camp or combat.

- cast range: touch (1 square)
- target: one character
- saving throw: none
- casting time: 6 initiative steps

Remove Curse: lifts Bestow Curse from the target. If there is none, the target's first cursed item is un-equipped, and any special effect it carried is removed.

### Bless

Spell 105. Divine gift, no level. Camp or combat.

- cast range: 6
- target: your own side within range
- duration: 6 rounds
- saving throw: none
- casting time: 10 initiative steps

Everyone on your side in range is Blessed: +1 on attack rolls and +5 morale for the duration. Enemies are not affected.

### Charm Person

Spell 106. Divine gift, no level. Combat only.

- cast range: 12
- target: one creature
- saving throw: negates
- casting time: 1 initiative step

Charms a monster that is allowed to be charmed (not one flagged against it) and no bigger than one combat square. A charmed creature fights for the caster's side. See *Charm Person* for how a charm is shown and countered.

### Burning Hands

Spell 107. Divine gift, no level. Combat only.

- cast range: touch (1 square)
- target: one creature touched
- saving throw: none
- casting time: 1 initiative step

Fire damage: 1 point per caster level.

## Mage spells

Cast with Intelligence above 8 by mages, and by rangers above level 8. A human in armor can't cast in combat unless they are a ranger above level 8.

### Burning Hands

Spell 9. Mage, level 1. Combat only.

- cast range: touch (1 square)
- target: one creature touched
- saving throw: none
- casting time: 1 initiative step

Fire damage: 1 point per caster level.

### Charm Person

Spell 10. Mage, level 1. Combat only.

- cast range: 12
- target: one creature
- duration: 60 rounds plus 60 rounds per caster level
- saving throw: negates
- casting time: 1 initiative step

Charms a monster that is allowed to be charmed (not one flagged against it) and no bigger than one combat square. A charmed creature fights for the caster's side. See *Charm Person* for how a charm is shown and countered.

### Detect Magic

Spell 11. Mage, level 1. Camp or combat.

- target: the caster
- duration: 2 rounds per caster level
- saving throw: none
- casting time: 1 initiative step

The caster is Detecting Magic for the duration. The spell does nothing else by itself.

### Enlarge

Spell 12. Mage, level 1. Camp or combat.

- cast range: 2 per caster level
- target: one creature
- duration: 10 rounds per caster level
- saving throw: none
- casting time: 1 initiative step

Enlarge: the target's Strength is raised to a value set by the caster level. It changes only Strength, not the target's size.

| Caster level | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9 | 10-11 | 12 and up |
|---|---|---|---|---|---|---|---|---|---|---|---|
| Strength | 18 | 18/01 | 18/51 | 18/76 | 18/91 | 18/00 | 19 | 20 | 21 | 22 | 18 |

A target whose own Strength is already as good is unaffected. The drop back to 18 at level 12 is as in the original game.

### Reduce

Spell 13. Mage, level 1. Camp or combat.

- cast range: 2 per caster level
- target: one creature
- duration: 10 rounds per caster level
- saving throw: negates
- casting time: 1 initiative step

Reduce: a target that has Enlarge and fails its save loses the effect. Anyone else is unaffected.

### Friends

Spell 14. Mage, level 1. Camp only.

- target: the caster
- duration: 1 per caster level
- saving throw: none
- casting time: 1 initiative step

Friends: the caster's Charisma is raised by 2d4 (worked out again) for the duration.

### Magic Missile

Spell 15. Mage, level 1. Combat only.

- cast range: 6 plus 4 per caster level
- target: one or more creatures
- saving throw: none
- casting time: 1 initiative step

Magic missiles: (caster level + 1) / 2 missiles of 1d4+1 magic damage each.

### Protection From Evil

Spell 16. Mage, level 1. Camp or combat.

- cast range: touch (1 square)
- target: one creature
- duration: 2 rounds per caster level
- saving throw: none
- casting time: 1 initiative step

The target is Protected from Evil for the duration.

### Read Magic

Spell 18. Mage, level 1. Camp only.

- target: the caster
- duration: 2 per caster level
- saving throw: none
- casting time: 10 initiative steps

Read Magic: the caster can read unidentified scrolls for the duration.

### Shield

Spell 19. Mage, level 1. Camp or combat.

- target: the caster
- duration: 5 rounds per caster level
- saving throw: none
- casting time: 1 initiative step

Shield: armor class improves for the duration.

### Shocking Grasp

Spell 20. Mage, level 1. Combat only.

- cast range: touch (1 square)
- target: one creature touched
- saving throw: none
- casting time: 1 initiative step

Electrical damage: 1d8 plus the caster level.

### Sleep

Spell 21. Mage, level 1. Combat only.

- cast range: 3 plus 4 per caster level
- target: a group of creatures
- duration: 5 rounds per caster level
- saving throw: none
- casting time: 1 initiative step

Sleep: a pool of 4d4 hit dice is spent on the targets in order. A target costs 1 (level 0 or 1), 2, 4, 6, 10 (level 5, or a monster) or 20; animated or already sleeping targets and any the pool can't pay for are skipped. The sleeping can't act.

What you see: "**falls asleep**" for each creature put to sleep.

### Detect Invisibility

Spell 29. Mage, level 2. Camp or combat.

- target: the caster
- duration: 5 rounds per caster level
- saving throw: none
- casting time: 2 initiative steps

Sees invisible creatures for the duration.

### Invisibility

Spell 30. Mage, level 2. Camp or combat.

- cast range: touch (1 square)
- target: one creature, or a group
- saving throw: none
- casting time: 2 initiative steps

Invisibility: the target is invisible for the duration. It ends when the creature attacks. The 10' radius spell and Mass Invisibility cover everyone in their area.

### Knock

Spell 31. Mage, level 2. Camp only.

- target: a lock
- saving throw: none
- casting time: 1 initiative step

Knock: the spell is resolved, and nothing else happens.

### Mirror Image

Spell 32. Mage, level 2. Camp or combat.

- target: the caster
- duration: 2 rounds per caster level
- saving throw: none
- casting time: 2 initiative steps

Mirror Image: 1d4 images appear. An attack that would hit the caster may hit an image instead, which then disappears.

### Ray of Enfeeblement

Spell 33. Mage, level 2. Combat only.

- cast range: 1 plus 1 per caster level
- target: one creature
- duration: 1 round per caster level
- saving throw: negates
- casting time: 2 initiative steps

Ray of Enfeeblement: the target is Weakened (a quarter off its damage), unless it saves.

### Stinking Cloud

Spell 34. Mage, level 2. Combat only.

- cast range: 3
- target: an area
- duration: 1 round per caster level
- saving throw: negates (poison save)
- casting time: 2 initiative steps

Stinking Cloud: a cloud of 4 squares around the aimed square lasts a round per caster level, even if the caster falls. Creatures in it who fail the save are nauseated. "Creates a noxious cloud" is shown (the original *Death Knights* said nothing). See also *Cloud Kill*.

### Strength

Spell 35. Mage, level 2. Camp only.

- target: one creature
- duration: 60 per caster level
- saving throw: none
- casting time: 10 initiative steps

Strength: adds 1d4 (mage), 1d6 (cleric, thief) or 1d8 (fighter, ranger, knight, paladin) to the target's Strength, by the last class it holds. A fighter type past 18 gains exceptional Strength. It lasts only if it beats the target's own Strength. Knights and Rangers get the 1d8 without any Fighter levels, in camp too.

### Blink

Spell 45. Mage, level 3. Camp or combat.

- target: the caster
- duration: 1 round per caster level
- saving throw: none
- casting time: 1 initiative step

Blink: the caster blinks in and out. A creature that has used its turn cannot be targeted, and attacks on it may miss.

### Dispel Magic

Spell 46. Mage, level 3. Camp or combat.

- cast range: 12
- target: an area
- duration: 1 round per caster level
- saving throw: none
- casting time: 3 initiative steps

Dispel Magic: each effect on the target with a strength under 255 is removed on a d100 roll against 50, plus 5 per caster level above the effect's level and minus 2 per level below. Every creature the spell catches is rolled for. Each cloud square on the aimed square or the 8 around it gets its own roll against the level the cloud was cast at, and one success removes the whole cloud. A cloud that resists can be tried again.

### Fireball

Spell 47. Mage, level 3. Combat only.

- cast range: 10 plus 1 per caster level
- target: an area
- saving throw: half damage
- casting time: 3 initiative steps

Fireball: caster-level d6 fire damage to everyone in the burst (everyone within 2 squares of the aimed square outdoors, the caster included); a save halves it. Delay Blast Fireball has the same damage. A burst of fire shows where it lands (added 2026-12-25 from *Death Knights of Krynn*).

### Haste

Spell 48. Mage, level 3. Camp or combat.

- cast range: 6
- target: your own side
- duration: 3 rounds plus 1 round per caster level
- saving throw: none
- casting time: 3 initiative steps

Haste: the targets act twice as often and move twice as far. Each hasted creature ages one year the first time the effect takes hold. Targets that are slowed lose the slowing instead.

That year can be fatal. After the next fight, anyone in the party past their race's age limit dies of old age, and anyone within 10 years of it gets a warning (in both Krynn games; added to *Champions of Krynn* on 2026-12-25). The limits are 1600 for elves, 525 for dwarves, 325 for half-elves, 199 for kender and 120 for humans.

### Hold Person

Spell 49. Mage, level 3. Combat only.

- cast range: 12
- target: one to four creatures
- duration: 2 rounds per caster level
- saving throw: negates
- casting time: 3 initiative steps

Holds the targets, who can't act: the save is penalized by their number (-2 for Hold Person by a cleric, or -3 for one target; -1 for two; none for three or four).

### Invisibility, 10' Radius

Spell 50. Mage, level 3. Camp or combat.

- cast range: touch (1 square)
- target: one creature, or a group
- saving throw: none
- casting time: 3 initiative steps

Invisibility: the target is invisible for the duration. It ends when the creature attacks. The 10' radius spell and Mass Invisibility cover everyone in their area.

### Lightning Bolt

Spell 51. Mage, level 3. Combat only.

- cast range: 4 plus 1 per caster level
- target: a line
- saving throw: half damage
- casting time: 3 initiative steps

Lightning Bolt: caster-level d6 electrical damage along the bolt, first on the aimed square and then on up to 7 squares beyond; it rebounds off dungeon walls. A save halves it.

### Protection From Evil, 10' Radius

Spell 52. Mage, level 3. Camp or combat.

- cast range: touch (1 square)
- target: one creature (it shares the protection with those beside it)
- duration: 2 rounds per caster level
- saving throw: none
- casting time: 3 initiative steps

You pick one creature, and the protection is placed on it. It covers that creature and, in combat, everyone in a square touching it (diagonals too), friend or foe, and moves with it. Cast it on the caster to cover the allies around the caster, or on a front-line fighter to cover the line. Outside combat, one carrier covers the whole party.

Only the creature you picked lists the effect and shows "**is protected**"; the others are covered while they stay beside it.

### Protection From Normal Missiles

Spell 54. Mage, level 3. Camp or combat.

- cast range: touch (1 square)
- target: one creature
- duration: 10 rounds per caster level
- saving throw: none
- casting time: 3 initiative steps

Protection from Normal Missiles: the target is protected from normal missiles for the duration.

### Slow

Spell 55. Mage, level 3. Combat only.

- cast range: 9 plus 1 per caster level
- target: enemies in a group
- duration: 3 rounds plus 1 round per caster level
- saving throw: none
- casting time: 3 initiative steps

Slow: the targets are slowed: half the attack rate and half the movement. Hasted targets lose the haste instead.

### Charm Monsters

Spell 81. Mage, level 4. Combat only.

- cast range: 6
- target: a group of creatures
- saving throw: negates
- casting time: 4 initiative steps

Charm Monsters: each target that fails its save is charmed, and the charm effect takes hold at once. See *Charm Person*. A pick that takes the total past the limit is not affected. (The original games never affect the last creature picked, even within the limit; that is fixed here.)

### Confusion

Spell 82. Mage, level 4. Combat only.

- cast range: 12
- target: a group of creatures
- duration: 2 rounds plus 1 round per caster level
- saving throw: negates
- casting time: 4 initiative steps

Confusion: at most 2d8 targets are confused unless they save.

What you see: "**is confused**" for each target that takes it, "**is unaffected**" for one that saved.

### Dimension Door

Spell 83. Mage, level 4. Combat only.

- cast range: 3 per caster level
- target: the caster
- saving throw: none
- casting time: 1 initiative step

Dimension Door: the caster is put on the aimed square.

What you see: the caster shows "**teleports**".

### Fear

Spell 84. Mage, level 4. Combat only.

- cast range: 6
- target: a cone
- duration: 1 round per caster level
- saving throw: negates
- casting time: 4 initiative steps

Fear: a 3-ray cone 6 squares long; each target that fails its save runs away.

What you see: "**runs away**" for each target that fails its save; "**is unaffected**" for one that saves.

### Fire Shield

Spell 85. Mage, level 4. Camp or combat.

- target: the caster
- duration: 2 rounds plus 1 round per caster level
- saving throw: none
- casting time: 4 initiative steps

Fire Shield: choose a hot or a cold shield (a quick-fight character picks at random). The caster gets the shield and Shock Attacker for the duration. Any other answer asks whether to abort the spell. The caster is shown "is protected" when the shield goes up.

### Fumble

Spell 86. Mage, level 4. Combat only.

- cast range: 1 per caster level
- target: one creature
- duration: 1 round per caster level
- saving throw: negates
- casting time: 4 initiative steps

Fumble: a target that fails its save is Befuddled; one that makes it is only slowed.

What you see: "**is clumsy**" when the target fails its save, "**is slowed**" when it saves.

### Ice Storm

Spell 87. Mage, level 4. Combat only.

- cast range: 1 per caster level
- target: an area
- saving throw: none
- casting time: 4 initiative steps

Ice Storm: 3d10 cold damage. Resist Cold halves it in both games (a change made 2026-12-26 to *Death Knights of Krynn*, where it did not). A burst shows where it lands, as sparkles in *Champions of Krynn* (added 2026-12-25 from *Death Knights of Krynn*).

### Minor Globe Of Invulnerability

Spell 88. Mage, level 4. Camp or combat.

- target: the caster
- duration: 1 round per caster level
- saving throw: none
- casting time: 4 initiative steps

Minor Globe of Invulnerability: the caster is Within a Minor Globe of Invulnerability for the duration.

### Remove Curse

Spell 89. Mage, level 4. Camp or combat.

- cast range: touch (1 square)
- target: one character
- saving throw: none
- casting time: 4 initiative steps

Remove Curse: lifts Bestow Curse from the target. If there is none, the target's first cursed item is un-equipped, and any special effect it carried is removed.

### Bestow Curse

Spell 100. Mage, level 4. Combat only.

- cast range: 3 squares
- target: one creature
- duration: 3 rounds per caster level
- saving throw: negates
- casting time: 4 initiative steps

Bestow Curse: the target is Accursed unless it saves: -4 to its attack rolls and -4 to its saving throws. No touch attack is needed. Remove Curse lifts it, and Dispel Magic can. (In the original games this mage version did nothing; the port follows *The Dark Queen of Krynn* (changed 2026-12-26).)

### Iron Skin

Spell 90. Mage, level 5. Camp or combat.

- target: the caster
- duration: 1 round per caster level
- saving throw: none
- casting time: 5 initiative steps

Iron Skin: the caster is Armored for the duration.

### Cloud Kill

Spell 91. Mage, level 5. Camp or combat.

- cast range: 2
- target: an area
- duration: 1 round per caster level
- saving throw: none
- casting time: 5 initiative steps

Cloud Kill: a cloud of 9 squares around the aimed square lasts a round per caster level and catches the creatures in it, each once. Creatures of level 4 or lower die. Level 5 saves at -4 and level 6 saves normally, or die. Level 7 and above are unharmed. It affects anyone, including your own party and the undead. Computer-controlled characters below level 7 will not walk into it. In *Champions of Krynn* the spell did nothing before 2026-12-25; it now works as in *Death Knights of Krynn* and is drawn like a Stinking Cloud.

### Cone of Cold

Spell 92. Mage, level 5. Combat only.

- cast range: 6
- target: a cone
- saving throw: half damage
- casting time: 5 initiative steps

Cone of Cold: a cone of 2 rays, half the caster level long (at least 1); each target takes caster-level d4 plus the caster level in cold damage; a save halves it.

### Feeblemind

Spell 93. Mage, level 5. Combat only.

- cast range: 16
- target: one creature
- saving throw: negates
- casting time: 5 initiative steps

Feeblemind: unless it saves (a cleric saves 1 better, a mage 4 worse, anyone else 2 worse), the target's Intelligence and Wisdom drop to 3 and it cannot cast spells. A spell it is casting is lost. It lasts until a Heal (the spell or a temple's).

What you see: "**loses intellect**".

### Hold Monsters

Spell 94. Mage, level 5. Combat only.

- cast range: 1 per caster level
- target: a group of creatures
- duration: 1 round per caster level
- saving throw: negates
- casting time: 5 initiative steps

Hold Monsters: holds the targets, who can't act; the save is penalized by their number as for Hold Person.

### Fire Touch

Spell 98. Mage, level 5. Camp or combat.

- cast range: touch (1 square)
- target: the caster
- duration: 1 round per caster level
- saving throw: none
- casting time: 6 initiative steps

Fire Touch: the caster's touch carries fire for the duration.

### Death Spell

Spell 56. Mage, level 6. Combat only.

- cast range: 4 per caster level
- target: a group of creatures
- saving throw: none
- casting time: 5 initiative steps

Death Spell: a budget of 4d20 x 2 is spent on the targets in order; each costs 1, 2, 8, 16 or 20 by its highest level. A target the budget covers dies; immune ones and ones it can't cover are skipped.

What you see: "**drops dead**" for each creature the spell kills.

### Disentegrate

Spell 60. Mage, level 6. Combat only.

- cast range: 2 per caster level
- target: one creature
- saving throw: negates
- casting time: 6 initiative steps

Disintegrate: the target dies unless it saves. Despite the name, a party member it kills is ordinarily dead: the body stays on the battlefield and can be raised. Monsters leave no body, whatever kills them.

What you see: "**disentegrates**" (spelled as the game does) when it dies.

### Globe Of Invulnerability

Spell 63. Mage, level 6. Camp or combat.

- target: the caster
- duration: 1 round per caster level
- saving throw: none
- casting time: 1 initiative step

Globe of Invulnerability: the caster is Within a Major Globe of Invulnerability for the duration.

### Stone to Flesh

Spell 66. Mage, level 6. Camp or combat.

- cast range: 4 per caster level
- target: one stoned creature
- saving throw: none
- casting time: 6 initiative steps

Stone to Flesh: a stoned target comes back Okay with 1 hit point.

### Flesh to Stone

Spell 72. Mage, level 6. Combat only.

- cast range: 4 per caster level
- target: one creature
- saving throw: negates
- casting time: 6 initiative steps

Flesh to Stone: the target is turned to stone unless it saves.

### Delay Blast Fireball

Spell 108. Mage, level 7. Combat only.

- cast range: 10 plus 4 per caster level
- target: an area
- saving throw: half damage
- casting time: 1 initiative step

Fireball: caster-level d6 fire damage to everyone in the burst (everyone within 2 squares of the aimed square outdoors, the caster included); a save halves it. Delay Blast Fireball has the same damage.

### Mass Invisibility

Spell 109. Mage, level 7. Camp or combat.

- cast range: 4 per caster level
- target: one creature, or a group
- saving throw: none
- casting time: 7 initiative steps

Invisibility: the target is invisible for the duration. It ends when the creature attacks. The 10' radius spell and Mass Invisibility cover everyone in their area.

### Power Word Stun

Spell 110. Mage, level 7. Combat only.

- cast range: 2 per caster level
- target: one creature
- saving throw: none
- casting time: 1 initiative step

Power Word Stun: stuns the target for 4d4, 2d4 or 1d4 rounds by its hit points (1 to 30, 31 to 60, 61 to 90), and not at all above that.

What you see: "**is stunned**".

### Mass Charm

Spell 111. Mage, level 8. Combat only.

- cast range: 1 per caster level
- target: a group of creatures
- saving throw: negates
- casting time: 8 initiative steps

Mass Charm: charms the targets in order while their levels add up to no more than twice the caster level; each saves. Those that can't be charmed, or are bigger than one square, are unaffected.

### Mind Blank

Spell 112. Mage, level 8. Camp or combat.

- cast range: 3
- target: one creature
- saving throw: none
- casting time: 1 initiative step

Mind Blank: the target is Mind Blanked for the duration.

### Otto's Irresitable Dance

Spell 113. Mage, level 8. Combat only.

- cast range: touch (1 square)
- target: one creature
- saving throw: none
- casting time: 5 initiative steps

Otto's Irresistible Dance: an attack roll against the target's armor class makes it dance (entangled and dancing) for the duration.

### Power Word Blind

Spell 114. Mage, level 8. Combat only.

- cast range: 1 per caster level
- target: creatures in a group
- saving throw: none
- casting time: 1 initiative step

Power Word Blind: blinds the targets in order while their maximum hit points (each at most 100) add up to no more than 100.

What you see: "**is blind**" for each creature it blinds.

## Item and monster spells

Not memorized by any class. These come from items (scrolls, wands, potions) and from monsters. They have no name in the game, so they are named here by the item that casts them.

### Potion of Speed

Spell 57. Item or monster, level 6. Camp or combat.

- target: one creature
- duration: 5d4
- saving throw: none
- casting time: 0 initiative steps

Potion of Speed: removes Slow, or else makes the target Hasted for 5d4 ("is hasted").

### Potion of Giant Strength

Spell 59. Item or monster, level 6. Camp or combat.

- target: one creature
- duration: 1d4 x 10 + 40
- saving throw: none
- casting time: 0 initiative steps

Potion of Giant Strength: Frost Giant Strength (Strength 21) for 1d4 x 10 + 40.

### Wand of Paralyzation

Spell 61. Item or monster, level 6. Combat only.

- cast range: 6
- target: one creature
- duration: 5d4
- saving throw: negates
- casting time: 0 initiative steps

Wand of Paralyzation: holds the target for 5d4 unless it saves.

### Potion of Healing

Spell 62. Item or monster, level 6. Camp or combat.

- target: one creature
- saving throw: none
- casting time: 0 initiative steps

Potion of Healing: heals 2d4+2, and the target "is healed".

### Wand of Fireballs

Spell 64. Item or monster, level 6. Combat only.

- cast range: 7
- target: an area
- saving throw: half damage
- casting time: 0 initiative steps

Wand of Fireballs: 1d3 x 2 + 1 dice of fire damage to those in the burst; a save halves it.

### Wand of Magic Missiles

Spell 65. Item or monster, level 6. Combat only.

- cast range: 12
- target: one creature
- saving throw: none
- casting time: 0 initiative steps

Wand of Magic Missiles: 2d4+2 magic damage.

### Immunity to Dragon Breath

Spell 95. Item or monster, level 6. Camp or combat.

- target: the caster
- duration: 1 round per caster level
- saving throw: none
- casting time: 10 initiative steps

Immune to dragon breath for the duration.

### Youth

Spell 96. Item or monster, level 6. Camp or combat.

- target: the caster
- duration: 10 rounds per caster level
- saving throw: none
- casting time: 10 initiative steps

Youth: the caster becomes 1d4+1 years younger, and never under 18.

### Turn Invisible

Spell 97. Item or monster, level 6. Camp or combat.

- target: the caster
- duration: 6 rounds
- saving throw: none
- casting time: 0 initiative steps

Turn Invisible: the caster is invisible for the duration.

### Heal Self

Spell 99. Item or monster, level 6. Camp or combat.

- target: the caster
- saving throw: none
- casting time: 0 initiative steps

Heal Self: heals 2d4+2, and the caster "is healed".

### Unnamed item spell

Spell 36. Item or monster, level 7. Camp or combat.

- cast range: 1
- saving throw: negates
- casting time: 0 initiative steps

The spell has no effect.

## Champions of Krynn: spells only monsters and items cast

Player characters in *Champions of Krynn* never learn these, but monsters, scrolls or items may cast them. Spell numbers here are
*Champions of Krynn*'s own.

### Curse

Spell 2. Cleric, level 1. Combat only.

- cast range: 6 squares
- target: the other side within range
- duration: 6 rounds
- saving throw: none
- casting time: 10 initiative steps

Every enemy in range is Cursed: -1 on attack rolls and -5 morale.

### Cause Light Wounds

Spell 4. Cleric, level 1. Combat only.

- cast range: touch (1 square)
- target: one creature
- saving throw: none
- casting time: 5 initiative steps

1d8 damage.

### Protection from Good

Spell 7 (Cleric, level 1) and spell 17 (Mage, level 1). Camp or combat.

- cast range: touch (1 square)
- target: one creature
- duration: 3 rounds per caster level (Cleric), 2 (Mage)
- saving throw: none
- casting time: 4 (Cleric) or 1 (Mage) initiative steps

The mirror of Protection From Evil: the target is protected from good creatures.

### Cause Disease

Spell 40. Cleric, level 3. Combat only.

- cast range: touch (1 square)
- target: one creature
- saving throw: negates
- casting time: 100 initiative steps

The target "is diseased" unless it saves. Cure Disease removes it.

### Protection From Good, 10' Radius

Spell 53. Mage, level 3. Camp or combat.

- cast range: touch (1 square)
- target: one creature (it shares the protection with those beside it)
- duration: 2 rounds per caster level
- saving throw: none
- casting time: 3 initiative steps

The mirror of Protection From Evil, 10' Radius, against good creatures.

### Cause Serious Wounds

Spell 66. Cleric, level 4. Combat only.

- cast range: the caster's own square
- target: one creature
- saving throw: none
- casting time: 7 initiative steps

2d8+1 damage; 2d8+3 from a Cleric of Mishakal.

### Cause Critical Wounds

Spell 72. Cleric, level 5. Combat only.

- cast range: touch (1 square)
- target: one creature
- saving throw: negates
- casting time: 8 initiative steps

Does nothing, as in the original.

### Animate Dead

Spell 36 (Mage) and spell 90 (Druid). Camp or combat.

- target: dead creatures
- saving throw: none
- casting time: 0 or 5 initiative steps

Does nothing in *Champions of Krynn*, as in the original.
