# Game Improvements

How this version differs, for the better, from the original games.

## All Games

These apply to *Champions of Krynn*, *Death Knights of Krynn* and *Pool of
Radiance*.

### Controls and display

- **Mouse on the menus.** You can click menu words and list rows, and party
  members on most screens. The party menu turns the mouse on or off.
- **Window options.** F11 toggles fullscreen, F10 sharp or stretched scaling,
  and F12 saves a screenshot.
- **No setup questions.** Sound and other choices are kept in a settings file.
- **Missing game files are explained.** If no game is installed, a screen shows
  which folders to copy your game files into.
- **No stray clicks.** Clicking an empty part of the screen no longer closes a
  menu.
- **Edit names in place.** Left and Right move the cursor while you rename a
  character.
- **No blank names.** Modify Character does not keep a name left blank.

### Party

- **See who's already aboard.** Add Character shows the characters already in
  your party, marked, so you can't add one twice.
- **Paladins can cure disease.** Cure on a paladin's sheet removes what that
  game's temple cure does (in *Death Knights of Krynn*, only a disease brought
  from *Champions of Krynn*), once a week and once more for each five levels. The
  originals offered nothing that worked. *Champions of Krynn* does not let you
  make a paladin yet.
- **Shared money is counted correctly.** Money is shared only among members who
  get paid, and taking more than you can carry is refused properly.

### Area map

- **It shows where you've been.** It draws only the places your party has walked
  through, and your save keeps them.
- **Doors stand out.** Doors are marked in yellow, so you can tell them from
  solid walls.
- **Hidden ways stay hidden.** A secret door, or a wall you can walk through,
  looks like any wall until your party finds it or walks through it. After that
  it shows as a dotted line.
- **See the way out.** A door that leads to another area is marked in its own
  color.

## Champions of Krynn

### Controls and settings

- **Copy protection can be turned off.** Set `skipCopyProtection` in the
  settings file to leave out the journal and rule book questions.
- **Escape is safe at the rule book question.** It cancels the save instead of
  counting what you typed as an answer.
- **F8 mutes the sound.** F9 switches to high-contrast text on the screens that
  still use plain text.
- **The intro waits for you.** A key skips the pictures to the credits, which
  stay until you press a key.
- **Leave the demo.** Escape or Q ends it.
- **No accidental character changes.** In camp, only the Up and Down arrows
  change the chosen character. In the original, other keys jumped to the first
  member.

### Party and characters

- **Companions can be set aside.** Remove Character saves a computer-run
  companion, and you can add them back later. The original deleted them.
- **A full party is asked who should go.** When someone offers to join a full
  party, you can dismiss one of your computer-run companions to make room, or
  turn the newcomer away. The original said nothing, left the newcomer behind and
  turned one of your own characters into a computer-run one.
- **Hit points survive a low Constitution.** A multi-class character with a
  Constitution penalty no longer gains about 127 hit points on a new level.
- **See who's ready to train.** A character's name turns purple when they have
  enough experience for a new level. This works like *Death Knights of Krynn*.
  Visit a training hall that teaches the class to gain the level.
- **Higher hit-point maximum for high levels.** Past the hit-dice limit,
  Constitution now counts toward the most hit points Modify Character lets you
  set, as in *Death Knights of Krynn*.
- Items that raise Intelligence or Wisdom work. In the original they do nothing.
- **Old age matters.** As in *Death Knights of Krynn*, a character past their
  race's age limit dies after a fight. The original had no death from age.

### Exploration

- Ways out of an area are magenta on the area map. Ways out that have no door are
  not marked.
- **Find the stairs.** Stairs are marked in magenta too, on the side of the
  square where they are.
- **Monsters are visible as they approach.** A monster that appears next to you
  in the 3D view is shown for a moment before its close-up.
- **Encounters show the monster.** The close-up picture now appears with the
  encounter menu.
- **Surprise works.** When a story encounter surprises one side, that side is now
  slower in the first round. The original threw the result away.
- **No accidental door actions.** At a locked door, arrow and function keys no
  longer pick or bash the door by mistake.

### Spells

- **Spells stay chosen after you cast them.** Your next rest memorizes them
  again, so you don't have to pick them again. This works like
  *Death Knights of Krynn*. A cast Knock comes back the same way, and so does a
  spell lost to an interruption.
- **Your spell choices are kept when you leave camp.** You can save or leave
  before resting without losing them. You can still clear them from the
  Memorize menu.
- **Spells that did nothing now work**, using the *Death Knights of Krynn*
  versions: Cure Critical Wounds, Raise Dead, Flame Strike, Slay Living,
  Entangle, Cone of Cold, Feeblemind, Cloud Kill, Dispel Evil and others.
- **Faerie Fire and Invisibility to Animals work.** Faerie Fire highlights its
  targets, making them easier to hit, and Invisibility to Animals protects its
  target from animals.
- **Bestow Curse curses.** The mage's spell did nothing before.
- **Mirror Image wears off properly.** Each hit on an image removes it, down to
  the last one.
- **Knights and Rangers cast at their full level.** The original took 8 levels
  off a Knight's or Ranger's caster level.
- **Stronger Silence.** As in *Death Knights of Krynn*, a silenced spellcaster
  loses the spell being cast, and Silence cast on an empty square affects
  creatures within 1 square.

### Combat

- **One combat menu.** As in *Death Knights of Krynn*, every command is on one
  menu. The original kept Guard, Delay, Quit, Bandage, Auto and Speed behind a
  Done word. Auto is now Quick, and Quit is End.
- **Weak blows stay weak.** Damage reduced below zero is now zero. It could wrap
  around to about 250.
- **Your Spiritual Hammer comes back.** A thrown one returns and stays readied.
- **A fumbled scroll isn't wasted.** After "oops!", you keep the scroll spell and
  your turn.
- **Knights can lead.** As in *Death Knights of Krynn*, at the start of a fight a
  Knight may win control of computer-run companions.
- **Turning undead** follows *Death Knights of Krynn*, so Paladins above level 2
  can turn too.
- **Smarter computer spellcasting.** Characters and monsters run by the computer
  choose and aim spells as in *Death Knights of Krynn*, instead of aiming an area
  spell at one random enemy.
- **Movement, haste and slow** are worked out as in *Death Knights of Krynn*.
- **Coughing breaks concentration.** As in *Death Knights of Krynn*, a creature
  that starts to cough loses the spell it was casting.
- **See who's silenced.** The combat panel shows "(Silenced)" for a creature
  that can't cast or use items because of Silence. It appears when the
  creature's turn starts and lasts until the round ends.
- **Clearer Baaz deaths.** The game tells you when a Baaz turns to stone, and
  that your weapon is stuck in the stone.
- A fallen body in a fight no longer sits in a bare square that cuts into the
  walls and plants around it.
- **A clean win doesn't crash.** Winning with every standing member animated no
  longer stops the game. It still gives no experience.
- **See what you found.** After a fight the game says whether there is any
  treasure, and the loot menu appears only when something is left to take.

### Camp and towns

- **Fix takes a fair amount of time.** Only members who can actually cast count
  towards how long it takes.
- **Scribing marks only scrolls you can read.** A wand can no longer be marked
  by mistake.
- **Large sums are safe.** Large amounts of money pool and share without being
  lost.
- **Fix does more.** As in *Death Knights of Krynn*, it uses your cure spells to
  cure conditions and raise the dead, not only to restore hit points.
- **Fix doesn't re-memorize spells.** Rest to get spent spells back.
- **Better shop screen.** It shows the buyer's steel and the pool, and bought
  items join a matching stack.
- **The pool helps in shops and temples.** A character short of a price pays what
  they have and the pooled money pays the rest. In the original shop the pool
  then paid the whole price, and in the temple one of the two had to cover it
  alone.
- **Fair shop prices.** A stack is priced by how many it holds, just as it is
  when you sell, and nothing is free. The original charged the same whatever the
  size of the stack.
- **Escape leaves shops and temples.**
- **Cleaner effects list.** The Display screen no longer highlights a blank
  line at the top of the list.
- **Clearer bonus spell label.** It now reads "Bonus Spells:".
- **Time is kept correctly in very long games.** After year 255, the original
  could age the party again and again. That no longer happens.

## Death Knights of Krynn

### Controls and saving

- **Copy protection can be turned off.** Set `skipCopyProtection` in the
  settings file to leave out the journal and rule book questions.
- **Escape is safe at the rule book question.** It cancels the save instead of
  counting what you typed as an answer.
- **Quick save and load.** F5 saves and F7 loads, separately from the ten save
  slots. The party menu offers "Quick" when there is a quick save.
- **Ctrl-S works both ways.** With AdLib or CMS sound, the original could turn
  sound off but not back on.

### Party and characters

- **Companions can be set aside.** Remove Character saves a computer-run
  companion, and you can add them back later. The original deleted them.
- **A full party is asked who should go.** When someone offers to join a full
  party, you can dismiss one of your computer-run companions to make room, or
  turn the newcomer away. The original said nothing, left the newcomer behind and
  turned one of your own characters into a computer-run one.
- **Hit points survive a low Constitution.** A multi-class character with a
  Constitution penalty no longer gains about 127 hit points on a new level.
- **Change Order only when you can.** A knight who is too inexperienced or does
  not qualify is no longer offered a change of order.
- **Thief skills can't wrap around.** A skill pushed below zero stays at zero
  instead of jumping to about 250.
- **Imported NPCs stay behind.** Bringing in a Champions of Krynn party leaves
  its NPCs out, as the original meant to.
- **Imported magic items keep their own powers.** A Champions of Krynn item
  does in Death Knights of Krynn what it did before. The original copied the
  item's number unchanged, so it could do something else: a ring of fire
  resistance made its wearer feebleminded. An item whose power Death Knights
  of Krynn does not have becomes an ordinary item, and the import tells you.

### Exploration

- On the area map, ways out of an area and stairs are white. A thief or elf who
  spots a secret door reveals it there.
- **Arches look open.** An arch you can walk through shows on the area map as an
  opening, not as a wall or a door.
- **Vingaard has an area map.** The original's script answers "not here" in the
  town.
- **Vingaard's dark figures say they attack.** The original started that fight
  with no message.

### Spells

- **Faerie Fire and Invisibility to Animals work.** Faerie Fire highlights its
  targets, making them easier to hit, and Invisibility to Animals protects its
  target from animals. In the original one replaced the target's attacks and the
  other gave a paralyzing touch.
- **Bestow Curse curses.** The mage's spell did nothing before.
- **Mirror Image wears off properly.** Each hit on an image removes it, down to
  the last one.
- **Feeblemind feebleminds.** It lowers Intelligence and Wisdom and stops
  spellcasting, instead of draining two levels.
- **Dispel Magic affects every target** you pick, not only the first.
- **Resist Cold works against Ice Storm.** It halves the damage; in the original it
  did nothing.
- **Paladins cast at their Paladin level** from level 9.
- **No empty spell lists.** Cast and Spells are left off when no spell is ready.

### Combat

- **Time to read before a battle.** When the story leads into a fight, the screen
  waits half a second before the battle opens.
- **Fighters sweep weak enemies.** Fighters, Knights, Paladins and Rangers can
  strike several level-0 enemies in one turn, as in Champions of Krynn. The
  original never let them.
- **Weak blows stay weak.** Damage reduced below zero is now zero. It could wrap
  around to about 250.
- **Your Spiritual Hammer comes back.** A thrown one returns and stays readied.
- **A fumbled scroll isn't wasted.** After "oops!", you keep the scroll spell and
  your turn.
- **Enemies use their items.** The computer now uses magic items. It never did.

### Camp and towns

- **Fix takes a fair amount of time.** Only members who can actually cast count
  towards how long it takes.
- **Scribing marks only scrolls you can read.** A wand can no longer be marked
  by mistake.
- **Large sums are safe.** Large amounts of money pool and share without being
  lost.
- **Remove Curse works.** The spell, scroll, temple service and Fix all lift a
  Bestow Curse.
- **Healing in camp works for everyone.** Half-elves can be raised, Cure
  Blindness cures the blind member, and conditions are cured even at full hit
  points.
- **Expensive items are priced correctly** in shops.
- **Fuller messages.** Several messages the original cut short, such as the
  temple greeting, are shown in full.
- **Time is kept correctly in very long games.** After year 255, the original
  could age the party again and again. That no longer happens.

## Pool of Radiance (early)

### Controls and display

- Click the view to walk and turn.
- Text and pauses are paced by the camp's Speed setting as in *Death Knights of
  Krynn*. A new game starts at speed 4.
- A key on the title screens skips to the credits, which wait for a key.
- Loading a saved game stays in the party menu until you begin adventuring.
- In camp, and when an event asks for a party member, the Up and Down arrows
  choose one, as in *Death Knights of Krynn*. The original used Home and End.
- In the menus of events and encounters, Enter chooses the highlighted word, as
  in the Krynn games.

### Party and characters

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
- A character with enough experience to gain a level has a magenta name, as in
  the *Krynn* games.
- A thief with low Dexterity no longer gets an enormous skill where the penalty is
  larger than the skill; it is 0.

### Exploration

- Doors that lead to another area are magenta on the area map. Ways out that have
  no door, and stairs, are not marked.
- Knock opens a locked door and stays memorized. It is offered only when it is
  memorized; the original also offered it at some doors, to no effect.
- A character with Strength 19 or more can bash an ordinary locked door. The
  original gave such a character no chance.

### Spells

- A spell you cast stays chosen, and your next rest memorizes it again. Your
  choices are also kept when you leave camp.
- Memorize and Scribe use the *Krynn* games' screens. Copies of a spell are
  counted on one line, and only a scroll's spell can be marked for scribing.
- Scribe shows only the scroll spells the character can learn. Spells they
  already know or can't use are left out.
- A level 1 magic-user's Magic Missile fires one missile, not none.
- Dispel Magic affects every target you pick, not only the first.
- Mirror Image's images take weapon blows as well as aimed spells.
- Silence loses the spell being cast.

### Combat

- The combat menu is the *Krynn* games' one menu; the original kept Guard,
  Delay, Quit, Bandage and Speed behind a Done word.
- A cleric is offered Turn only in a fight with undead.
- A charmed party member is back under your control when the charm ends.
- Detecting invisibility also removes the penalty to hit the invisible.
- Blink protects after the caster's turn, a poisoned character collapses rather
  than dies when Slow Poison ends, and a ghoul's paralysis lasts 100 minutes.
- Magic resistance no longer becomes certain against a low-level caster.
- The ogres', trolls' and giants' penalty to hit looks at the attacker.
- The computer casts no spells where no magic works.
- When monsters check whether your party is fast enough to flee, haste and slow
  count for every member. The original ignored them for the first member on one
  side of the check.
- A fallen body in a fight no longer sits in a bare square that cuts into the
  walls and plants around it.
- A hireling's "takes and hides his share." lines up with the battle result
  screen that follows it.

### Camp, shops and treasure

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
- Money from a sale that you can't carry goes to the pool.

## Missing improvements

Improvements that are wanted or planned but not here yet. None of them were in
the original games.

- **Quick save in *Champions of Krynn* and *Pool of Radiance*.** Only *Death
  Knights of Krynn* has it.
- **A window icon.**
- **A confirmation when you close the window.**
- **A save transfer tool** for saves from the original DOS games.
