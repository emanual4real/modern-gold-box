# DKK monster records

Status 2026-12-22: the files are read (`MonsterLibrary`, `DeathKnightsRecordReader`).
`$0B` LOAD MONSTER, which puts them in an encounter, is not ported yet.

## Where a monster comes from

`saveload.pas:LoadCreatureData` (lines 556-632) reads four DAX archives of disk 1
(DKK always uses archive number `1`), each entry numbered by the monster id:

| Archive | Entries | Holds |
| --- | --- | --- |
| `MON1CHA` | 64 (ids 0-97), 216 bytes each | the character record (`TCharacter`) |
| `MON1WIZ` | 14, 220 bytes each | the spell block (`TSpellBlock`), only for casters |
| `MON1SPC` | 52, 9 to 90 bytes | effects, 9 bytes each |
| `MON1ITM` | 17, 126 to 378 bytes | items, 63 bytes each |

A missing `MON1CHA` entry stops the game in the source; here it is a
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

## Open

- `$0B` LOAD MONSTER (`eclvm.pas:383-487`): up to 63 monsters, hit points scaled
  by the difficulty (`eclvm.pas:405-415`), copies, and the combat icon. It needs
  an encounter list on `ScriptMachine` separate from the party.
- Item templates (`ITEMS`, `ITEM0.DAX`), which `$27` TREASURE also needs.
