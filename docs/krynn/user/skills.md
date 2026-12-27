# Skills

Things a character can do apart from casting spells. Both Krynn games unless noted (CoK is *Champions of Krynn*, DKK is *Death
Knights of Krynn*).

- [Backstab](#backstab)
- [Thief skills](#thief-skills)
- [Locked doors: Bash, Pick and Knock](#locked-doors)
- [Search and Look](#search-and-look)
- [Turn Undead](#turn-undead)
- [Sweep](#sweep)
- [Bandage](#bandage)
- [Leadership](#leadership)
- [Lay on Hands and Cure](#lay-on-hands)
- [Yell](game.md#yell-the-kender-taunt) (kender)

## Backstab

Thieves. Combat only. It happens automatically when you attack and all the
conditions below are met. The message reads "**-Backstabs-**".

### Effect

- The target is attacked against its rear armor class, with a further +4 to
  hit.
- Damage is multiplied according to thief level. The multiplier applies to
  every hit in that attack.

| Thief level | Damage |
| --- | ---: |
| 1-4 | x2 |
| 5-8 | x3 |
| 9-12 | x4 |

### Conditions

- **The attacker has thief levels.** A dual-class character's earlier thief
  levels count once the new class level has passed the old one.
- **The hands are empty, or hold a suitable weapon:** hoopak, dagger, club,
  short sword, long sword or broad sword. Magic versions count. A hand axe
  does not.
- **The thief is next to the target.** Diagonals count.
- **The target takes up one square.** Larger creatures cannot be backstabbed.
- **The target has already been attacked** this round, since it last moved or
  began its turn. The first attack on a target is never a backstab.
- **The thief stands behind the target** (see below).

Your armor does not matter. Enemy thieves follow the same rules.

A helpless target is slain outright, so no backstab is needed.

### Where to Stand

A target turns to face the first creature that attacks it, and stays facing
that way.

1. A companion attacks the target first. A miss counts.
2. The thief attacks from the square directly opposite that companion.

```
F  E  T        F = companion who attacked first
               E = enemy
               T = thief
```

The same works vertically and diagonally. Later attacks from that square are
backstabs too, until the target moves or begins its turn.

A guard attack counts the same as any other attack. An attack on a fleeing
creature does not count, and does not turn the target.

## Thief skills

Percent chances, before adjustments for race and Dexterity. Only **Open locks** is used directly by the game's menus; the story
may check any of the others.

| Thief level | Pick pockets | Open locks | Find/remove traps | Move silently | Hide in shadows | Hear noise | Climb walls | Read languages |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 30 | 25 | 20 | 15 | 10 | 10 | 85 | 0 |
| 2 | 35 | 29 | 25 | 21 | 15 | 10 | 86 | 0 |
| 3 | 40 | 33 | 30 | 27 | 20 | 15 | 87 | 0 |
| 4 | 45 | 37 | 35 | 33 | 25 | 15 | 88 | 20 |
| 5 | 50 | 42 | 40 | 40 | 31 | 20 | 90 | 25 |
| 6 | 55 | 47 | 45 | 47 | 37 | 20 | 92 | 30 |
| 7 | 60 | 52 | 50 | 55 | 43 | 25 | 94 | 35 |
| 8 | 65 | 57 | 55 | 62 | 49 | 25 | 96 | 40 |
| 9 | 70 | 62 | 60 | 70 | 56 | 30 | 98 | 45 |
| 10 | 80 | 67 | 65 | 78 | 63 | 30 | 99 | 50 |
| 11 | 90 | 72 | 70 | 86 | 70 | 35 | 99 | 60 |
| 12 | 100 | 77 | 75 | 94 | 77 | 35 | 99 | 65 |

DKK thieves go to level 18; levels above 12 improve further.

Race adjustments, in the same order as the table:

| Race | Pockets | Locks | Traps | Silently | Hide | Noise | Climb | Read |
| --- | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| Silvanesti Elf | 0 | +10 | +15 | 0 | 0 | 0 | -10 | -5 |
| Qualinesti Elf | +5 | -5 | 0 | +5 | +10 | +5 | 0 | 0 |
| Half-elf | 0 | +5 | +10 | +5 | +5 | +10 | -15 | 0 |
| Mountain Dwarf | +10 | 0 | 0 | 0 | +5 | 0 | 0 | 0 |
| Hill Dwarf | +5 | +5 | +5 | +10 | +15 | +5 | -15 | -5 |
| Kender | -5 | +5 | +5 | 0 | 0 | +5 | +5 | -10 |
| Human | 0 | 0 | 0 | 0 | 0 | 0 | 0 | 0 |

Low Dexterity lowers the first five skills; 17 to 19 raises them. Some magic items improve thief skills.

## Locked doors

At a locked door the game offers **Bash**, **Pick**, **Knock** and **Exit**. A choice that can no longer work at this door is left off.

- **Bash**: each party member tries in turn, by Strength. An ordinary locked door gives 1 in 6 at Strength 3-7, up to 5 in 6 at
  18/00, and succeeds always at Strength 25. A held (wizard-locked) door needs Strength 18/91 or better.
- **Pick**: needs a thief in the party. Each member rolls against Open Locks. You get **one** attempt per door. Held doors cannot be
  picked.
- **Knock**: spends a memorized Knock spell and always opens the door.

## Search and Look

- **Search** (in the move menu) switches searching on or off. While searching, each step takes 10 minutes instead of 1. Searching
  is how you notice hidden things such as secret doors and traps.
- **Look** searches the square you stand in, taking 10 minutes.

## Turn Undead

Clerics, and in DKK Paladins from level 3, can turn undead from the combat menu. The game rolls a d20 against the table below. A
Cleric of Majere counts as two levels higher. A Paladin counts as two levels lower. Some places in DKK make turning harder.

- number: that d20 roll or better turns the undead, which flee
- **T**: turned automatically
- **D**: destroyed
- **-**: cannot be turned

| Undead strength | 1 | 2 | 3 | 4 | 5 | 6 | 7 | 8 | 9-13 | 14+ |
| ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: | ---: |
| 1 | 10 | 7 | 4 | 1 | 1 | T | T | D | D | D |
| 2 | 13 | 10 | 7 | 1 | 1 | T | T | T | D | D |
| 3 | 16 | 13 | 10 | 4 | 1 | 1 | T | T | T | D |
| 4 | 19 | 16 | 13 | 7 | 4 | 1 | 1 | T | T | D |
| 5 | 20 | 19 | 16 | 10 | 7 | 4 | 1 | 1 | T | T |
| 6 | - | 20 | 19 | 13 | 10 | 7 | 4 | 1 | 1 | T |
| 7 | - | - | 20 | 16 | 13 | 10 | 7 | 4 | 1 | T |
| 8 | - | - | - | 20 | 16 | 13 | 10 | 7 | 4 | 1 |
| 9 | - | - | - | - | 20 | 16 | 13 | 10 | 7 | 1 |
| 10 | - | - | - | - | - | 20 | 16 | 13 | 10 | 4 |
| 11 | - | - | - | - | - | - | 20 | 16 | 13 | 10 |
| 12 | - | - | - | - | - | - | - | 19 | 16 | 10 |
| 13 | - | - | - | - | - | - | - | 20 | 19 | 13 |

Weaker undead are dealt with first, and several (usually 1d12, or 7 to 12 when they would be destroyed) are affected per attempt.

## Sweep

A Fighter, Knight, Ranger or Paladin attacking an adjacent creature with no levels (the weakest enemies) sweeps: one attack on each
adjacent such creature, up to the character's level in attacks. It happens automatically when there are more such enemies
next to you than you have normal attacks.

## Bandage

If a party member is **Dying**, the combat menu offers **Bandage**. It uses your turn and leaves them Unconscious instead. A dying
character who is not bandaged dies after about 10 rounds.

## Leadership

At the start of a fight, a Knight tries to take charge of each NPC companion (Intelligence 4 or more), so that you control the NPC
instead of the computer. The chance is 20% for the Crown, 40% for the Sword and 80% for the Rose, plus 5% for each point of
Charisma above 13. The message reads "Using leadership ability".

## Lay on Hands

A Paladin (DKK; a CoK party only has one if imported) can **Heal** from the character sheet outside combat: a chosen party member
recovers twice the Paladin's level in hit points. It can be used once a day.

DKK's sheet also has a **Cure** (disease) choice. As in the original, it does nothing: cure disease with the Cure Disease spell or at a temple.
