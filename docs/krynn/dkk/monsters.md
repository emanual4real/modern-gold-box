# DKK monster records

Status 2026-12-22: the files are read (`MonsterLibrary`, `DeathKnightsRecordReader`)
and `$0B` LOAD MONSTER puts them in an encounter (`ScriptMachine.Monsters`).

## Where a monster comes from

`saveload.pas:LoadCreatureData` (lines 556-632) reads four DAX archives of disk 1
(DKK always uses archive number `1`), each entry numbered by the monster id:

| Archive | Entries | Holds |
| --- | --- | --- |
| `MON1CHA` | 64 (ids 0-97), 216 bytes each | the character record (`TCharacter`) |
| `MON1WIZ` | 14, 220 bytes each | the spell block (`TSpellBlock`), only for casters |
| `MON1SPC` | 52, 9 to 90 bytes | effects, 9 bytes each |
| `MON1ITM` | 17, 126 to 378 bytes | items, 63 bytes each |

A missing `MON1CHA` entry stops the game in the source (Keep, user 2026-12-23); here it is a
`KeyNotFoundException`. The other three are optional. Pascal packs its records,
so each offset is the running sum of the field sizes (a pointer is 4 bytes, a
`String[n]` is `n + 1`). The sum is 216, the size of every `MON1CHA` entry, which
checks the layout; the five pointer fields (effects, items, next, combat, spells)
are skipped, as the source sets them to nil after the copy. The offsets are in
the comments and tests of
[`DeathKnightsRecordReader`](../../../src/DeathKnightsOfKrynn.Formats/Characters/DeathKnightsRecordReader.cs).

## Checked on the user's DKK data

All 64 monsters read without errors (a scratch harness, not a test). Names,
levels, hit points, THAC0, experience awards, spell counts and effect counts are
plausible (Nightmare level 7, 33 hp; Lich fighter 18 and mage 14 with 13 spells
memorized; Dread Wolf 88 hp). Armor class is 60 for every monster with nothing
worn, which is 0 after `60 - armorClass` (`charhlp.pas:621-623`).

## Source quirks

- The `name` of an item in `MON1ITM` is leftover memory, such as "File
  specification Tags": the game builds item names from `nameIds`, so the text
  is never shown. The reader keeps it as read.
- The `Enemy` side (`side = 1`) is set in the record: most monsters are enemies,
  a few (Skomp, Sir Dryden, Tanar, Flavius, Solamnic Knight 64, Durfey, Igorf)
  fight for the party.

## LOAD MONSTER (`eclvm.pas:383-487`)

`ScriptMachine.MonsterSource` reads a monster (the app gives it `MonsterLibrary.Load`;
with none, `$0B` is passed on as before). The monsters go to `Monsters`, apart from
the party (the source links them after the last member). Per call:

- Nothing happens once 63 monsters are loaded; copies stop at 63 too.
- An enemy (`side` 1) at difficulty 1 to 5 has hit points and maximum scaled to
  `hp x (difficulty + 1) div 4`, and to 1 when either would be 0 (`405-415`).
  A new game's difficulty is 3, so it is unchanged then.
- `undeadCount` rises once per call for an undead monster, not per copy.
- The copies share the record and take the next combat icon slot (8 on, kept in
  `PartyOrder`); `CombatIcons` keeps the CPIC picture id of each slot. A copy's
  items and effects come out in reverse order, because the source links each new
  node in front (`446-472`).
- On the user's data the opening (script 16) loads 12 monsters: the Nightmare,
  Skeleton Warrior and Solamnic Knight of the vision.

`$1C` CLEAR MONSTERS forgets them.

## Open

- The combat icon picture itself (`MapTiles.LoadIconAnim`).
- Item templates (`ITEMS`, `ITEM0.DAX`), which `$27` TREASURE also needs.
- Combat (`$24`) does not use `Monsters` yet.
