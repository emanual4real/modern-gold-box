# Game Improvements

How this version differs, for the better, from the original games.

## Both games

### Controls and display

- **Mouse on the menus.** You can click menu words and list rows, and party
  members on most screens. The party menu turns the mouse on or off.
- **Window options.** F11 toggles fullscreen, F10 sharp or stretched scaling,
  and F12 saves a screenshot.
- **No setup questions.** Sound and other choices are kept in a settings file.
- **Missing game files are explained.** If no game is installed, a screen shows
  which folders to copy your game files into.

### Party

- **Companions can be set aside.** Remove Character saves a computer-run
  companion, and you can add them back later. Champions of Krynn and Death
  Knights of Krynn deleted them.
- **A full party is asked who should go.** When someone offers to join a full
  party in Champions of Krynn or Death Knights of Krynn, you can dismiss one of
  your computer-run companions to make room, or turn the newcomer away. The
  originals said nothing, left the newcomer behind and turned one of your own
  characters into a computer-run one.

### Camp and treasure

- **Fix takes a fair amount of time.** Only members who can actually cast count
  towards how long it takes.
- **Scribing marks only scrolls you can read.** A wand can no longer be marked
  by mistake.
- **Shared money is counted correctly.** Large amounts pool and share without
  being lost, money is shared only among members who get paid, and taking more
  than you can carry is refused properly.

## Champions of Krynn

### Spells

- **Spells stay chosen after you cast them.** Your next rest memorizes them
  again, so you don't have to pick them again. This works like
  *Death Knights of Krynn*. A cast Knock comes back the same way, and so does a
  spell lost to an interruption.
- **Your spell choices are kept when you leave camp.** You can save or leave
  before resting without losing them. You can still clear them from the
  Memorize menu.
- **Fix doesn't re-memorize spells.** Rest to get spent spells back.

### Exploration

- **The area map shows where you've been.** It draws only the places your party
  has walked through, so the rest of the map stays blank until you explore it.
  Your explored places are kept in your save.
- **Doors stand out on the area map.** Doors are marked in yellow, so you can
  tell them from solid walls.
- **Secret doors stay secret.** A hidden door looks like a wall on the area map
  until your party finds it or walks through it. After that it shows as a
  dotted line.
- **See the way out.** A door that leads to another area or out to the overland
  map is marked in magenta. Ways out that have no door are not marked.
- **Find the stairs.** Stairs are marked in magenta too, on the side of the
  square where they are.
- **Monsters are visible as they approach.** A monster that appears next to you
  in the 3D view is shown for a moment before its close-up.
- **A shorter scribe list.** Scribe shows only the scroll spells the character
  can learn. Spells they already know or can't use are left out.
- **No accidental door actions.** At a locked door, arrow and function keys no
  longer pick or bash the door by mistake.

### Combat

- A fallen body in a fight no longer sits in a bare square that cuts into the
  walls and plants around it.
- **See who's silenced.** The combat panel shows "(Silenced)" for a creature
  that can't cast or use items because of Silence. It appears when the
  creature's turn starts and lasts until the round ends.
- **Stronger Silence.** As in *Death Knights of Krynn*, a silenced spellcaster
  loses the spell being cast, and Silence cast on an empty square affects
  creatures within 1 square.
- **Clearer Baaz deaths.** The game tells you when a Baaz turns to stone, and
  that your weapon is stuck in the stone.
- **Knights and Rangers cast at their full level.** The original took 8 levels
  off a Knight's or Ranger's caster level.
- **Spells that did nothing now work**, using the *Death Knights of Krynn*
  versions: Cure Critical Wounds, Raise Dead, Flame Strike, Slay Living,
  Entangle, Faerie Fire, Cone of Cold, Feeblemind, Cloud Kill, Dispel Evil and
  others.

### Camp and menus

- **Higher hit-point maximum for high levels.** Past the hit-dice limit,
  Constitution now counts toward the most hit points Modify Character lets you
  set, as in *Death Knights of Krynn*.
- **Fix does more.** As in *Death Knights of Krynn*, it uses your cure spells to
  cure conditions and raise the dead, not only to restore hit points.
- **Better shop screen.** It shows the buyer's steel and the pool, and bought
  items join a matching stack.
- **Temples take pooled money for the rest.** In *Champions of Krynn* a
  character short of a cure's price pays what they have and the pool pays the
  rest, as in the shop. In the original one of the two had to cover it alone.
- **Escape leaves shops and temples.**
- **The intro waits for you.** A key skips the pictures to the credits, which
  stay until you press a key.
- **F8 mutes the sound.** F9 switches to high-contrast text on the screens that
  still use plain text.
- **See who's ready to train.** A character's name turns purple when they have
  enough experience for a new level. This works like *Death Knights of Krynn*.
  Visit a training hall that teaches the class to gain the level.
- **Escape is safe at the rule book question.** It cancels the save instead of
  counting what you typed as an answer.
- **Cleaner effects list.** The Display screen no longer highlights a blank
  line at the top of the list.
- **Clearer bonus spell label.** It now reads "Bonus Spells:".

### Other fixes

- **Very long games keep time correctly.** After year 255, the original game
  aged the party a year every time it checked the clock. That no longer
  happens.
- Items that raise Intelligence or Wisdom work. In the original they do nothing.

## Death Knights of Krynn

### Exploration

- **The area map works as in *Champions of Krynn*.** It draws only the places
  your party has walked through, and your save keeps them. Doors are yellow.
  A secret door looks like a wall until you walk through it or a thief or elf
  spots it, and then shows as a dotted line. Doors that leave the area, and
  stairs, are white.
- **Vingaard's dark figures say they attack.** The original started that fight
  with no message.
- **Arches look open.** An arch you can walk through shows on the area map as an
  opening, not as a wall or a door.
- **Vingaard has an area map.** The original's script answers "not here" in the
  town.

### Characters

- Modify Character does not let you keep a blank name. The original did.

### Saving

- **Quick save and load.** F5 saves and F7 loads, separately from the ten save
  slots. The party menu offers "Quick" when there is a quick save.
- **Imported NPCs stay behind.** Bringing in a Champions of Krynn party leaves
  its NPCs out, as the original meant to.
- **Imported magic items keep their own powers.** A Champions of Krynn item
  does in Death Knights of Krynn what it did before. The original copied the
  item's number unchanged, so it could do something else: a ring of fire
  resistance made its wearer feebleminded. An item whose power Death Knights
  of Krynn does not have becomes an ordinary item, and the import tells you.

### Combat

- **Time to read before a battle.** When the story leads into a fight, the screen
  waits half a second before the battle opens.
- **Fighters sweep weak enemies.** Fighters, Knights, Paladins and Rangers can
  strike several level-0 enemies in one turn, as in Champions of Krynn. The
  original never let them.
- **Paladins can cure disease.** In all three games, Cure on a paladin's sheet
  removes what that game's temple cure does (in DKK, only a disease brought from
  CoK), once a week and once more for each five levels. The originals offered
  nothing that worked. CoK does not let you make a paladin yet.
- **Paladins cast at their Paladin level** from level 9.

### Camp and towns

- **Remove Curse works.** The spell, scroll, temple service and Fix all lift a
  Bestow Curse.
- **Healing in camp works for everyone.** Half-elves can be raised, Cure
  Blindness cures the blind member, and conditions are cured even at full hit
  points.
- **Expensive items are priced correctly** in shops.
- **Full messages.** Text the original cut short, such as the temple greeting,
  is shown in full.
- **Thief skills can't wrap around.** A skill pushed below zero stays at zero
  instead of jumping to about 250.

## Pool of Radiance (early)

- The mouse works as in the *Krynn* games: click the view to walk and turn, a
  name to choose that member, or a word on the menu.
- The area map draws only the squares you have walked, and saved games keep them.
- Doors are marked in yellow on the area map. A wall you can walk through looks
  like any wall until you have walked through it, and then shows as a dotted
  line. A door that leads to another area is magenta. Ways out that have no
  door, and stairs, are not marked.
- A fallen body in a fight no longer sits in a bare square that cuts into the
  walls and plants around it.
- A character with enough experience to gain a level has a magenta name, as in
  the *Krynn* games.
- A hireling's "takes and hides his share." lines up with the battle result
  screen that follows it.
- A cleric is offered Turn only in a fight with undead.
- A spell you cast stays chosen, and your next rest memorizes it again. Your
  choices are also kept when you leave camp.
- The combat menu is the *Krynn* games' one menu; the original kept Guard,
  Delay, Quit, Bandage and Speed behind a Done word.
- Text and pauses are paced by the camp's Speed setting as in *Death Knights of
  Krynn*. A new game starts at speed 4.
- Knock opens a locked door and stays memorized. It is offered only when it is
  memorized; the original also offered it at some doors, to no effect.
- A character with Strength 19 or more can bash an ordinary locked door. The
  original gave such a character no chance.
- In camp, and when an event asks for a party member, the Up and Down arrows
  choose one, as in *Death Knights of Krynn*. The original used Home and End.
- In the menus of events and encounters, Enter chooses the highlighted word, as
  in the Krynn games.
- Memorize and Scribe use the *Krynn* games' screens. Copies of a spell are
  counted on one line, and only a scroll's spell can be marked for scribing.
- Camp has the Fix command and a difficulty Level, from the *Krynn* games. As in
  *Death Knights of Krynn*, the level changes enemy hit points, from half at
  Novice to half as much again at Champion. Fix heals the party with its
  clerics' spells and slots, and cures blindness and curses with memorized
  spells. The switches for monster pictures and portraits are gone.
- Join puts otherwise identical stacks together even when their weights differ.
- In shops and temples, a character short of the price pays what they have and
  the pooled money pays the rest, as in the *Krynn* games. In the original one of
  the two has to cover it alone.
- Bought arrows and other stacks join a matching stack you already carry.
- Traded coins weigh on the receiver at once. In the original, repeated trades
  could load a character past what they can carry.
- A thief with low Dexterity no longer gets an enormous skill where the penalty is
  larger than the skill; it is 0.
- Two more classes: humans can be paladins, and humans and half-elves rangers,
  with the rules of *Death Knights of Krynn*. A paladin can lay on hands from View
  Character, and the party refuses evil characters beside a paladin and a fourth
  ranger.
- A paladin has protection from evil, which also covers those standing beside, and
  a ranger adds their level to the damage against goblins, orcs, ogres, trolls,
  giants and the like.
- The character sheet and creation use the same screens as *Death Knights of
  Krynn*.
- The head and body portrait has its own corner of the sheet, and the rest of
  the sheet is arranged around it.
- Modify Character also changes the name. Lowering a score stops at the class's
  minimum; in the original it could drop below it, to the race's.
- Fighters, paladins and rangers, multi-class ones too, get the higher
  Constitution hit point bonus. The original gave it only to single-class fighters.
- Hit dice are rolled twice and the better roll is kept, as in the Krynn games.
- Bonus experience for high scores follows the Krynn games: paladins and rangers
  earn the extra tenth too, and clerics from Wisdom 15. The original started
  clerics at 16.
- When monsters check whether your party is fast enough to flee, haste and slow
  count for every member. The original ignored them for the first member on one
  side of the check.

- **Mirror Image wears off properly.** In *Champions of Krynn* and *Death
  Knights of Krynn*, each hit on an image now removes it, down to the last one.

## Pool of Radiance

Where its original differs from the Krynn games or has a mistake:

- A level 1 magic-user's Magic Missile fires one missile, not none.
- Dispel Magic affects every target you pick, not only the first.
- Mirror Image's images take weapon blows as well as aimed spells.
- A charmed party member is back under your control when the charm ends.
- Silence loses the spell being cast.
- Detecting invisibility also removes the penalty to hit the invisible.
- Blink protects after the caster's turn, a poisoned character collapses rather
  than dies when Slow Poison ends, and a ghoul's paralysis lasts 100 minutes.
- Magic resistance no longer becomes certain against a low-level caster.
- The ogres', trolls' and giants' penalty to hit looks at the attacker.
- The computer casts no spells where no magic works.

