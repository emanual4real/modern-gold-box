# Developer Commands

To start dos with alt-x cheat, run `start.exe x helm`

In *Champions of Krynn* that password allows the Alt-X victory cheat, free
training and the area map where an area forbids it, and skips the copy
protection. The port's developer mode stands in for it, except that *Death
Knights of Krynn* still forbids the area map where an area does. The originals
have no command for changing a party.

Developer commands put a party into a known state for testing: give items,
teach spells, change abilities, hit points, levels, money and status. They are
a testing aid added by this port; the original game has no such feature.

The same commands work in two places:

- **In the game**: the developer console, in all three games. It changes the party in
  memory.
- **From the command line**: the save editor, for Champions of Krynn only. It
  changes a save slot on disk.

The examples, item types and spell numbers below are Champions of Krynn's. For
what differs in the other game, see
[Death Knights of Krynn](#death-knights-of-krynn).

## Turning on developer mode

The in-game console exists only in developer mode. Turn it on in either of
these ways:

- Start the game with `--developer`.
- Set `"unlocked": true` in the `developer` section of
  `src/ModernGoldBox.Desktop/appsettings.json`.

## Skipping the copy protection

Both games ask a rule book question on every tenth camp save, and Death Knights
of Krynn also asks a journal question at startup. To turn both off, set
`"skipCopyProtection": true` in the `developer` section of `appsettings.json`.
Developer mode is not needed. On the command line, use `--skip-copy-protection`.

## The in-game console

Press the backtick key (`` ` ``) to open or close the console. The game pauses
while it is open.

| Key | What it does |
| --- | --- |
| Enter | Runs the command |
| Backspace | Deletes the last character |
| Esc | Clears the line, or closes the console when the line is empty |
| Up / Down | Steps through earlier commands |
| Page Up / Page Down | Scrolls the output |

Two commands belong to the console only:

| Command | What it does |
| --- | --- |
| `clear` (or `cls`) | Empties the console's output |
| `close` (or `exit`) | Closes the console |

Notes:

- The console works in the main menu (Death Knights: the party menu), while
  exploring, and in camp. In combat,
  shops and after a battle it opens, but commands reply that they are not
  available.
- Changes are not saved by themselves. Save the game normally to keep them.
- The game's font has no `[`, `]`, `|` or `_`. The console shows them as `(`,
  `)`, `/` and `-`.

## Death Knights of Krynn

The console has the same keys and commands, with these differences.

| Command | In Death Knights |
| --- | --- |
| `templates [name]` | Lists the game's own items by template number, such as potions, wands and magic weapons. With a name, lists only those that contain it. |
| `give <who> template <n>` | Gives a copy of one of those items. |
| `give <who> item <type>` | Takes types 1 to 128. The item is built from a template of that type, so a type with no template is refused. |
| `set <who> <coin> <n>` | The coins are `steel`, `gems` and `jewelry`, 0 to 65535. |
| `set <who> level <class> <n>` | The highest level is 18. |
| `set <who> status <status>` | `removed` and `exploded` are refused. |

- Use `show` for the items a character has, and `templates` for the ones `give`
  can copy. The [item types](#item-types) table below is Champions of Krynn's.
- Spell numbers differ too: see
  [Spells (Death Knights of Krynn)](#spells-death-knights-of-krynn). A name
  that matches several spells or effects is refused with their numbers.
- The effect shortcuts are `blind`, `curse`, `poison` and `held`. There is no
  `disease`.
- In the party menu and camp, the party list shows a change the next time the
  screen is drawn.
- With `--developer`, Alt-X in combat also wins the fight.
- In Champions of Krynn with `--developer`, `J` in the party menu switches free
  training on and off: Train Character is offered anywhere and needs no
  experience.

## Pool of Radiance

The console has the same keys and commands, with these differences.

| Command | In Pool of Radiance |
| --- | --- |
| `templates [name]` | Lists the game's own items by template number. With a name, lists only those that contain it. |
| `give <who> template <n>` | Gives a copy of one of those items. |
| `give <who> item <type>` | Copies a template of that type. A type or plus with no template is refused. |
| `set <who> str\|int\|wis\|dex\|con\|cha <n>` | 3 to 18. |
| `set <who> <coin> <n>` | The coins are `copper`, `silver`, `electrum`, `gold`, `platinum`, `gems` and `jewelry`, 0 to 65535. |
| `set <who> level <class> <n>` | The classes are `cleric`, `druid`, `fighter`, `paladin`, `ranger`, `magic-user`, `thief` and `monk`; the highest level is 9. |
| `set <who> status <status>` | `removed` and `exploded` are refused. |

- Spell and effect numbers are Pool of Radiance's own.
- The effect shortcuts are `blind`, `curse`, `disease`, `held` and `poison`.
- The console works in the party menu, while exploring and in camp.
- In developer mode, Alt-X in combat wins the fight, and `J` in the party menu
  allows training anywhere, free and without the experience, until you begin
  adventuring.

## The save editor (command line)

```
dotnet run --project src/ModernGoldBox.App -- --dev \
    --save-directory saves --slot A \
    --content "original content/Champions of Krynn/GAME/COK" \
    -- "give 1 item 18 plus 2 ; learn 1 3"
```

| Option | Meaning |
| --- | --- |
| `--dev` | Starts the save editor. It must be the first option. |
| `--save-directory DIR` | The folder that holds the saves. |
| `--slot A`–`J` | The save slot to edit. |
| `--content DIR` | The game folder; its `ITEMS` file is read for `give`. |
| `--items-file PATH` | The `ITEMS` file itself, instead of `--content`. |
| `--dry-run` | Runs the commands but never writes the save. |
| `-- "cmd ; cmd"` | Commands to run, separated by `;`. |

- With commands after `--`, the editor runs them all. It saves only if every
  command worked and at least one changed something.
- Without commands, it shows a `dev>` prompt. Type commands one at a time,
  `save` to write the slot, and `quit` to leave. `quit` warns once if there
  are unsaved changes.
- The slot is one file, `slotA.cok-save.json` for slot A. Before each save, it
  is copied to `<save folder>/.dev-backup/<date-time>-<slot>/`.
- Exit codes: 0 success; 1 a load, command or save failed; 2 wrong usage.

## Choosing who a command affects

Most commands start with `<who>`:

| `<who>` | Meaning | Example |
| --- | --- | --- |
| A number | Party position, starting at 1 | `show 2` |
| `all` | Every party member | `heal all` |
| A name | The exact name, or the start of one name | `show stu` |

Capital letters do not matter in names or keywords.

A command that names a wrong member, item type or spell changes nothing. With
`all`, a failure for one member does not undo the members already changed.

## Commands

### help

Lists the commands.

```
help
```

### party

Lists the party: position, name, class, hit points and status.

```
party
```

### show

Shows one character: abilities, hit points, levels, experience, money,
numbered items, known and memorized spells.

```
show 1
```

The item numbers from `show` are the numbers `take` uses.

### heal

Restores full hit points and sets the status to Okay.

```
heal all
```

### give

Gives a new item. The item is already identified.

```
give <who> item <type> [plus N] [qty N] [charges N] [effect N] [special N] [cursed]
```

```
give 1 item 18 plus 2
give tanis item 30 qty 40
give 2 item 51 charges 10
give all item 37 plus -1 cursed
```

| Option | Values | Meaning |
| --- | --- | --- |
| `plus N` | -3 to 5 | Magic bonus; it becomes part of the name, e.g. "Long Sword +2" |
| `qty N` (or `quantity N`) | 0 to 255 | How many, for items that stack |
| `charges N` | 0 to 255 | Charges, for wands and similar items |
| `effect N` | 0 to 255 | The item's effect value |
| `special N` | 0 to 255 | The item's special value |
| `cursed` | — | Makes the item cursed |

- The new item is not readied.
- The weight and default quantity come from the game's item tables. Some types
  arrive as a stack of 20 unless you give `qty`.
- The editor warns, but still gives the item, when a character carries more
  than 16 items or more than they can carry.
- For the list of types, see [Item types](#item-types).

### take

Removes an item. Use the item's number from `show`.

```
take 1 item 3
```

### learn and unlearn

Adds a spell to, or removes it from, the character's known spells.

```
learn 1 3
learn elistan cure light wounds
unlearn 1 3
```

A spell can be its number or its name. The start of a name is enough when only
one spell matches. Several spells share a name (for example Bless is 1 and
105); use the number for those. See [Spells](#spells-champions-of-krynn).

### memorize and forget

`memorize` (or `mem`) puts a spell in the first empty memorized-spell slot.
`forget` removes one memorized copy.

```
memorize 2 bless
forget 2 1
```

`memorize` does not check whether the character knows the spell or has slots
for its level; it fails only when every memorized slot is full.

### set: abilities

```
set <who> str|int|wis|dex|con|cha <1-25> [exceptional]
```

```
set 1 str 18 100
set all con 17
```

- Sets the base score. The current score is then recalculated.
- Only strength takes the extra exceptional value (0 to 100), e.g. 18/100.
- Hit points from constitution are recalculated, as in the game.
- Long names also work: `strength`, `intelligence`, `wisdom`, `dexterity`,
  `constitution`, `charisma`.

### set: hit points

```
set <who> hp <0-255>
set <who> maxhp <0-255>
```

```
set 1 hp 1
set 1 maxhp 60
```

- `hp` sets current hit points. It may go above the maximum; the reply says so.
- `maxhp` sets the maximum and lowers current hit points if they are higher.
  It also stores the rolled hit points, so a later change of constitution keeps
  the new maximum.

### set: experience

```
set <who> xp <n>
```

```
set all xp 25000
```

`experience` also works. This sets the number only; it does not train the
character or raise levels.

### set: level

```
set <who> level <class> <0-12>
```

```
set 1 level fighter 6
set 3 level mage 5
```

| Class |
| --- |
| `cleric`, `druid`, `fighter`, `paladin`, `ranger`, `mage`, `thief`, `knight` |

- Hit points are not rolled; use `set maxhp` as well.
- The highest level is 12.

### set: money

```
set <who> <coin> <n>
```

```
set 1 steel 5000
set all gems 3
```

| Coin |
| --- |
| `silver`, `copper`, `bronze`, `platinum`, `steel`, `gems`, `jewelry` |

The amount replaces what the character has.

### set: status

```
set <who> status <status>
```

```
set 2 status unconscious
set all status okay
```

| Status |
| --- |
| `okay`, `animated`, `running`, `unconscious`, `dying`, `dead`, `stoned`, `gone`, `removed`, `exploded` |

`heal` is the quick way back to `okay` with full hit points. It does not
remove effects; use `effect remove` for those.

### effect add and effect remove

```
effect add <who> <effect> [duration N] [strength N] [onremove]
effect remove <who> <effect> [all]
```

Use these to set up afflictions for testing cures, for example blind a
character, then cast Cure Blindness on them in camp:

```
effect add 1 blind
effect add all disease
effect remove 2 curse
effect remove 1 33 all
```

`<effect>` is an effect id (1 to 255), an effect name or a unique start of one
(`cause b`), or one of these shortcuts:

| Shortcut | Effect | Cured by |
| --- | --- | --- |
| `blind` | Cause Blindness #33 | Cure Blindness |
| `disease` | Cause Disease #34 (on-remove set) | Cure Disease |
| `curse` | Bestow Curse #36 | Remove Curse |
| `poison` | Poisoned #55 | Neutralize Poison (Slow Poison needs it, but leaves it) |
| `held` | Hold Person #52 | Dispel Magic, only with `strength` below 255 |

Each shortcut uses the effect id and removal setting of the game's own spell
or attack. The game's spells store the caster's level as the strength, while
`effect add` defaults to 255. Dispel Magic only removes effects whose strength
is below 255, so give a caster level when testing it:
`effect add 1 held strength 5`.

| Option | Range | Meaning |
| --- | --- | --- |
| `duration N` | 0 to 65535 | Time before the effect wears off; 0 (default) never wears off |
| `strength N` | 0 to 255 | The effect's strength; default 255 |
| `onremove` | | Run the effect's removal handler when it is removed |
| `all` | | `effect remove` only: remove every copy, not just the first |

`effect add` replaces an existing copy only when that copy has a duration,
as the game does. It skips the immunity check and saving throw, and it does
not change status: a poisoned character in the game is also killed, so add
`set <who> status dead` when you want that. `effect remove` runs the
effect's removal handler, as the game does. `show` lists a character's
effects.

## Item types

`give` accepts types 1 to 127. The name is what the game shows for an item of
that type with no bonus.

The game builds many magic item names from several parts, such as "Wand of
Fireballs" or "Bracers AC 4". `give` uses only the type's own name, so some
types show as a single word, such as "Fireballs" or "AC 4", or as a fragment
of a name, such as "Cler" or "of". Types 124 to 127 have no name.

| Type | Name | Type | Name | Type | Name |
| ---: | --- | ---: | --- | ---: | --- |
| 1 | Battle Axe | 44 | Cloak | 87 | Diamond |
| 2 | Hand Axe (×20) | 45 | Boots | 88 | Lightning |
| 3 | Club (×20) | 46 | Ring | 89 | Fireballs |
| 4 | Dagger | 47 | Mail | 90 | of |
| 5 | Dart (×20) | 48 | Armor | 91 | Vulnerability |
| 6 | Hammer | 49 | Of Prot | 92 | Speed |
| 7 | Javelin | 50 | Bracers | 93 | Silver |
| 8 | Mace | 51 | Wand | 94 | Extra |
| 9 | Morning Star | 52 | Amulet | 95 | Healing |
| 10 | Military Pick | 53 | Potion | 96 | Opening |
| 11 | Awl Pike (×20) | 54 | Holy Water | 97 | Fear |
| 12 | Quarrel | 55 | Ruby | 98 | Magic Missiles |
| 13 | Scimitar | 56 | Boulder | 99 | Missiles |
| 14 | Spear | 57 | Dragon Breath | 100 | 1 Spell |
| 15 | Quarter Staff | 58 | Displacement | 101 | 2 Spells |
| 16 | Bastard Sword | 59 | Ring Of Prot | 102 | 3 Spell |
| 17 | Broad Sword | 60 | Drow | 103 | Paralyzation |
| 18 | Long Sword | 61 | Elven Chain | 104 | Invisibility |
| 19 | Short Sword | 62 | Ice Storm | 105 | Footman's |
| 20 | Two-Handed Sword | 63 | Saphire | 106 | AC 10 |
| 21 | Trident (×20) | 64 | Emerald | 107 | AC 6 |
| 22 | Composite Long Bow | 65 | Wizardry | 108 | AC 4 |
| 23 | Composite Short Bow | 66 | Hornet's Nest | 109 | AC 3 |
| 24 | Long Bow | 67 | Hoopak | 110 | AC 2 |
| 25 | Short Bow | 68 | Solamnic Plate | 111 | +1 |
| 26 | Fine (×20) | 69 | Dragonlance | 112 | +2 |
| 27 | Light Crossbow (×20) | 70 | Flail | 113 | +3 |
| 28 | Sling | 71 | Halberd | 114 | +4 |
| 29 | Staff | 72 | Gauntlets | 115 | +5 |
| 30 | Arrow | 73 | Periapt | 116 | -1 |
| 31 | Leather Armor | 74 | Proof vs Poison | 117 | -2 |
| 32 | Ring Mail | 75 | Dust | 118 | -3 |
| 33 | Scale Mail | 76 | Disappearance | 119 | White |
| 34 | Chain Mail | 77 | Disruption | 120 | Red |
| 35 | Banded Mail | 78 | Ogre Power | 121 | Spiritual |
| 36 | Plate Mail | 79 | Girdle | 122 | Gem |
| 37 | Shield | 80 | Giant Strength | 123 | Jewelry |
| 38 | Cler | 81 | Mirror | 124 | (no name) |
| 39 | Scroll | 82 | Necklace | 125 | (no name) |
| 40 | MU Scroll | 83 | Dragon | 126 | (no name) |
| 41 | Helm | 84 | vs Reptiles | 127 | (no name) |
| 42 | Belt | 85 | Frost Brand |  |  |
| 43 | Robe | 86 | Berserker |  |  |

"(×20)" marks types that arrive as a stack of 20 unless you give `qty`.

## Spells (Champions of Krynn)

These numbers are for Champions of Krynn; Death Knights has
[its own](#spells-death-knights-of-krynn). Use the number or the name. Spells without a name in the game data (57, 59 to
65 and 95 to 99) cannot be used.

| Kind | Meaning |
| --- | --- |
| Cleric | Cleric spells |
| Druid | Druid spells |
| Mage | Magic-user spells |
| Special | Level 0 special spells (101 to 107) |
| Monster | Monster abilities; the camp Memorize command refuses them |

| Number | Name | Level | Kind |
| ---: | --- | ---: | --- |
| 1 | Bless | 1 | Cleric |
| 2 | Curse | 1 | Cleric |
| 3 | Cure Light Wounds | 1 | Cleric |
| 4 | Cause Light Wounds | 1 | Cleric |
| 5 | Detect Magic | 1 | Cleric |
| 6 | Protection From Evil | 1 | Cleric |
| 7 | Protection from Good | 1 | Cleric |
| 8 | Resist Cold | 1 | Cleric |
| 9 | Burning Hands | 1 | Mage |
| 10 | Charm Person | 1 | Mage |
| 11 | Detect Magic | 1 | Mage |
| 12 | Enlarge | 1 | Mage |
| 13 | Reduce | 1 | Mage |
| 14 | Friends | 1 | Mage |
| 15 | Magic Missile | 1 | Mage |
| 16 | Protection From Evil | 1 | Mage |
| 17 | Protection From Good | 1 | Mage |
| 18 | Read Magic | 1 | Mage |
| 19 | Shield | 1 | Mage |
| 20 | Shocking Grasp | 1 | Mage |
| 21 | Sleep | 1 | Mage |
| 22 | Find Traps | 2 | Cleric |
| 23 | Hold Person | 2 | Cleric |
| 24 | Resist Fire | 2 | Cleric |
| 25 | Silence, 15' Radius | 2 | Cleric |
| 26 | Slow Poison | 2 | Cleric |
| 27 | Snake Charm | 2 | Cleric |
| 28 | Spiritual Hammer | 2 | Cleric |
| 29 | Detect Invisibility | 2 | Mage |
| 30 | Invisibility | 2 | Mage |
| 31 | Knock | 2 | Mage |
| 32 | Mirror Image | 2 | Mage |
| 33 | Ray of Enfeeblement | 2 | Mage |
| 34 | Stinking Cloud | 2 | Mage |
| 35 | Strength | 2 | Mage |
| 36 | Animate Dead | 7 | Monster |
| 37 | Cure Blindness | 3 | Cleric |
| 38 | Cause Blindness | 3 | Cleric |
| 39 | Cure Disease | 3 | Cleric |
| 40 | Cause Disease | 3 | Cleric |
| 41 | Dispel Magic | 3 | Cleric |
| 42 | Prayer | 3 | Cleric |
| 43 | Remove Curse | 3 | Cleric |
| 44 | Bestow Curse | 3 | Cleric |
| 45 | Blink | 3 | Mage |
| 46 | Dispel Magic | 3 | Mage |
| 47 | Fireball | 3 | Mage |
| 48 | Haste | 3 | Mage |
| 49 | Hold Person | 3 | Mage |
| 50 | Invisibility, 10' Radius | 3 | Mage |
| 51 | Lightning Bolt | 3 | Mage |
| 52 | Protection From Evil, 10' Radius | 3 | Mage |
| 53 | Protection From Good, 10' Radius | 3 | Mage |
| 54 | Protection From Normal Missiles | 3 | Mage |
| 55 | Slow | 3 | Mage |
| 56 | Restoration | 7 | Cleric |
| 58 | Cure Serious Wounds | 4 | Cleric |
| 66 | Cause Serious Wounds | 4 | Cleric |
| 67 | Neutralize Poison | 4 | Cleric |
| 68 | Poison | 4 | Cleric |
| 69 | Protection Evil, 10' Radius | 4 | Cleric |
| 70 | Sticks to Snakes | 4 | Cleric |
| 71 | Cure Critical Wounds | 5 | Cleric |
| 72 | Cause Critical Wounds | 5 | Cleric |
| 73 | Dispel Evil | 5 | Cleric |
| 74 | Flame Strike | 5 | Cleric |
| 75 | Raise Dead | 5 | Cleric |
| 76 | Slay Living | 5 | Cleric |
| 77 | Detect Magic | 1 | Druid |
| 78 | Entangle | 1 | Druid |
| 79 | Faerie Fire | 1 | Druid |
| 80 | Invisibility to Animals | 1 | Druid |
| 81 | Charm Monsters | 4 | Mage |
| 82 | Confusion | 4 | Mage |
| 83 | Dimension Door | 4 | Mage |
| 84 | Fear | 4 | Mage |
| 85 | Fire Shield | 4 | Mage |
| 86 | Fumble | 4 | Mage |
| 87 | Ice Storm | 4 | Mage |
| 88 | Minor Globe Of Invulnerability | 4 | Mage |
| 89 | Remove Curse | 4 | Mage |
| 90 | Animate Dead | 5 | Monster |
| 91 | Cloud Kill | 5 | Mage |
| 92 | Cone of Cold | 5 | Mage |
| 93 | Feeblemind | 5 | Mage |
| 94 | Hold Monsters | 5 | Mage |
| 100 | Bestow Curse | 4 | Mage |
| 101 | Protection From Evil 10' Radius | 0 | Special |
| 102 | Silence 15' radius | 0 | Special |
| 103 | Detect Magic | 0 | Special |
| 104 | Remove Curse | 0 | Special |
| 105 | Bless | 0 | Special |
| 106 | Charm Person | 0 | Special |
| 107 | Burning Hands | 0 | Special |

## Spells (Death Knights of Krynn)

Use the number or the name. Spells without a name in the game data
(36, 57, 59, 61, 62, 64, 65, 95, 96, 97, 99) cannot be used.

Listed by kind, then level.

| Kind | Level | Number | Name |
| --- | ---: | ---: | --- |
| Cleric | 1 | 1 | Bless |
| Cleric | 1 | 3 | Cure Light Wounds |
| Cleric | 1 | 5 | Detect Magic |
| Cleric | 1 | 6 | Protection From Evil |
| Cleric | 1 | 8 | Resist Cold |
| Cleric | 2 | 22 | Find Traps |
| Cleric | 2 | 23 | Hold Person |
| Cleric | 2 | 24 | Resist Fire |
| Cleric | 2 | 25 | Silence, 15' Radius |
| Cleric | 2 | 26 | Slow Poison |
| Cleric | 2 | 27 | Snake Charm |
| Cleric | 2 | 28 | Spiritual Hammer |
| Cleric | 3 | 37 | Cure Blindness |
| Cleric | 3 | 38 | Cause Blindness |
| Cleric | 3 | 39 | Cure Disease |
| Cleric | 3 | 41 | Dispel Magic |
| Cleric | 3 | 42 | Prayer |
| Cleric | 3 | 43 | Remove Curse |
| Cleric | 3 | 44 | Bestow Curse |
| Cleric | 4 | 58 | Cure Serious Wounds |
| Cleric | 4 | 67 | Neutralize Poison |
| Cleric | 4 | 68 | Poison |
| Cleric | 4 | 69 | Protection Evil, 10' Radius |
| Cleric | 4 | 70 | Sticks to Snakes |
| Cleric | 5 | 71 | Cure Critical Wounds |
| Cleric | 5 | 73 | Dispel Evil |
| Cleric | 5 | 74 | Flame Strike |
| Cleric | 5 | 75 | Raise Dead |
| Cleric | 5 | 76 | Slay Living |
| Cleric | 6 | 40 | Harm |
| Cleric | 6 | 53 | Heal |
| Cleric | 7 | 7 | Ressurection |
| Cleric | 7 | 17 | Restoration |
| Druid | 1 | 77 | Detect Magic |
| Druid | 1 | 78 | Entangle |
| Druid | 1 | 79 | Faerie Fire |
| Druid | 1 | 80 | Invisibility to Animals |
| Druid | 2 | 2 | Barkskin |
| Druid | 2 | 4 | Charm Person/Mammal |
| Mage | 1 | 9 | Burning Hands |
| Mage | 1 | 10 | Charm Person |
| Mage | 1 | 11 | Detect Magic |
| Mage | 1 | 12 | Enlarge |
| Mage | 1 | 13 | Reduce |
| Mage | 1 | 14 | Friends |
| Mage | 1 | 15 | Magic Missile |
| Mage | 1 | 16 | Protection From Evil |
| Mage | 1 | 18 | Read Magic |
| Mage | 1 | 19 | Shield |
| Mage | 1 | 20 | Shocking Grasp |
| Mage | 1 | 21 | Sleep |
| Mage | 2 | 29 | Detect Invisibility |
| Mage | 2 | 30 | Invisibility |
| Mage | 2 | 31 | Knock |
| Mage | 2 | 32 | Mirror Image |
| Mage | 2 | 33 | Ray of Enfeeblement |
| Mage | 2 | 34 | Stinking Cloud |
| Mage | 2 | 35 | Strength |
| Mage | 3 | 45 | Blink |
| Mage | 3 | 46 | Dispel Magic |
| Mage | 3 | 47 | Fireball |
| Mage | 3 | 48 | Haste |
| Mage | 3 | 49 | Hold Person |
| Mage | 3 | 50 | Invisibility, 10' Radius |
| Mage | 3 | 51 | Lightning Bolt |
| Mage | 3 | 52 | Protection From Evil, 10' Radius |
| Mage | 3 | 54 | Protection From Normal Missiles |
| Mage | 3 | 55 | Slow |
| Mage | 4 | 81 | Charm Monsters |
| Mage | 4 | 82 | Confusion |
| Mage | 4 | 83 | Dimension Door |
| Mage | 4 | 84 | Fear |
| Mage | 4 | 85 | Fire Shield |
| Mage | 4 | 86 | Fumble |
| Mage | 4 | 87 | Ice Storm |
| Mage | 4 | 88 | Minor Globe Of Invulnerability |
| Mage | 4 | 89 | Remove Curse |
| Mage | 4 | 100 | Bestow Curse |
| Mage | 5 | 90 | Iron Skin |
| Mage | 5 | 91 | Cloud Kill |
| Mage | 5 | 92 | Cone of Cold |
| Mage | 5 | 93 | Feeblemind |
| Mage | 5 | 94 | Hold Monsters |
| Mage | 5 | 98 | Fire Touch |
| Mage | 6 | 56 | Death Spell |
| Mage | 6 | 60 | Disentegrate |
| Mage | 6 | 63 | Globe Of Invulnerability |
| Mage | 6 | 66 | Stone to Flesh |
| Mage | 6 | 72 | Flesh to Stone |
| Mage | 7 | 108 | Delay Blast Fireball |
| Mage | 7 | 109 | Mass Invisibility |
| Mage | 7 | 110 | Power Word Stun |
| Mage | 8 | 111 | Mass Charm |
| Mage | 8 | 112 | Mind Blank |
| Mage | 8 | 113 | Otto's Irresitable Dance |
| Mage | 8 | 114 | Power Word Blind |
| Special | 0 | 101 | Protection From Evil 10' Radius |
| Special | 0 | 102 | Silence 15' radius |
| Special | 0 | 103 | Detect Magic |
| Special | 0 | 104 | Remove Curse |
| Special | 0 | 105 | Bless |
| Special | 0 | 106 | Charm Person |
| Special | 0 | 107 | Burning Hands |

## Not supported yet

- Commands in combat, shops and after a battle.
- Names built from several parts, such as "Wand of Fireballs", for `give item`.
  In Death Knights, `give template` copies the game's own items.
- A strict `memorize` that checks spell slots and known spells. Whether one is
  wanted is not decided.

## For programmers

The commands are port-only: no Pascal routine is ported, so the routine trackers
do not change. Every developer-tool file says so in a comment.

