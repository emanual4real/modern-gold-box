# Importing Champions of Krynn characters

DKK's `LoadChar`, `LoadCharlist` and `LoadGame` (`saveload.pas`, DKK) against
the CoK record. Source observations; DKK was not run.

## How the port does it

`DeathKnightsOfKrynn.Formats.Import.ChampionsCharacterImporter` reads CoK's
JSON character files and slot saves (user decision, 2026-12-21) and returns DKK
characters with a list of what changed, and the names of NPCs left behind. The
inputs are not modified.

## The conversion

The 409-byte CoK record becomes a 216-byte DKK record (lines 440-460).

| CoK | DKK |
|---|---|
| name, abilities, exceptional strength, race, class, order, deity, robe, age, maximum HP, icon, saves, movement, levels, thief skills, class levels, gender, alignment, attacks, unarmed dice, armor class, experience, items, status, combat values | same field |
| `levelBucket` | `cureAbility` |
| `classLevels2` | `oldLevels` |
| `hpRolled` ($11B) | `baseMaxHitPoints` |
| `xpBonusPerHp` ($132) | `hpRolled` |
| `charType`, `targetFlags` | `typeFlags`, `immunityFlags` |
| coins: steel, gems, jewelry | the only three DKK keeps |
| `npc`, `attackLevel`, `dualClassThreshold`, drained levels and hit points, `modified`, other coins | not copied |
| (none) | `oldExperience`, `oldMaxHitPoints`, `levelUpReady` start at 0 |

- **Spells** (lines 461-470): none for Fighter, Thief and Fighter/Thief. Others
  get 58 memorized slots, 107 known spells and slot levels 1-5.
- **Age** (lines 473-484): elves at most 1200, half-elves 200, dwarves 300,
  humans 50; a kender over 199 becomes 70.
- **Items** (line 513): types 42, 47, 58, 60, 63, 69 and 72 are dropped. On the
  user's two port saves these included potions and a periapt.
- **Effects** (lines 523-546): copied unchanged.
- **Vault** (lines 766-770): the word at zone 0 `$266` becomes the vault funds.
- **Adding one character** (lines 100-176): NPCs are not listed. The party
  takes at most six player characters, eight members and three rangers.

## Not yet ported

- Done 2026-12-22: `RecalcStats`, `RecalcAbility` (Strength) and `RecalcClassStats` run after
  the load (lines 551-553) when the importer is given the base item table. Without a table the
  derived values (armor class, THAC0, saves, spell slots, thief skills, encumbrance, item count) stay CoK's.
- The rest of `LoadGame` (options, clearing the party) and a screen or command
  that runs the import.

## Party limits (done 2026-12-22)

`PartyLimits` (chargen.pas 1206-1270) runs in file order over what `PartyFileLoader` reads: no duplicate (same name and creature id),
at most six player characters, eight members (checked for NPCs only, so a ninth member can be a sixth player: a source defect, kept)
and three rangers. Refused characters are listed in `ImportedParty.Refused` with the reason.

## Differences between the games that the conversion ignores

- **Effect ids.** Many are numbered differently, and neither effect records nor
  item effect bytes are translated. For example, CoK's 9 (protection from good)
  is DKK's magic boots and 48 becomes barkskin. See [unified-ids](unified-ids.md).
- **Spell ids.** For example, CoK's 17 (protection from good) is DKK's
  Restoration, and CoK's 56 (Restoration) is DKK's Death Spell.
- **Item name parts** 75, 76 and 96 differ (CoK "Dust", "Disappearance",
  "Opening").
- The `ITEMS` base tables of the local game files differ only for types 39
  and 45.

## Decisions

The port follows DKK, source defects included, unless a row says otherwise.

| # | Question | DKK as shipped | Alternative | Answer |
|---|---|---|---|---|
| 1 | NPCs in an imported party | The source means to leave them out, but never copies the `npc` byte, so they join as player characters (lines 446-455, 785-801) | Leave them out, as intended | **Leave them out** (2026-12-21). The source defect is fixed. A player character the computer was running (`npc` $B3) is kept |
| 2 | Effect and spell ids | Copied unchanged, so some change meaning | Translate them by meaning | **One list of ids for both games** (2026-12-21), built before phase 4; see [unified-ids.md](./unified-ids.md). Done 2026-12-22 (**port defect**, user decision): the importer reads each saved spell and effect name and writes the shared number, which is DKK's own. A CoK-only spell or effect has no DKK number: it is dropped and listed in the changes report (a dropped scroll spell leaves an empty slot). A standard item's `effect` byte is still copied unchanged, because its meaning depends on the item; it needs its own comparison |
