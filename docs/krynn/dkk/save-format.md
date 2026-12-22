# DKK roster character files (the port's own format)

Decided 2026-12-22: the port does not write the original DKK file format (see [port-queue.md](./port-queue.md)).
The game save (`DkkGameSave`) was already the port's own JSON; this adds the roster of single characters.

## Design

- **One file per character**, `NAME.dkk-character.json`, in the save directory. The original wrote four binary files per character
  (character, spells, items, effects); the port keeps all of that in the one `DeathKnightsCharacter`.
- **Envelope.** `SaveEnvelope` header (`modern-gold-box.character`, game `death-knights-of-krynn`, version) followed by the character,
  written by `DeathKnightsCharacterFileCodec` (camel-case JSON, enums as names, bounded read, validated on read and write).
- **Suffix.** `.dkk-character.json`, not CoK's `.cok-character.json`, so the games can share a directory: each lists only its own files.
- **Stem.** The cleaned name (`saveload.pas:341`: dots removed, DOS-unsafe characters removed, eight characters, upper case) unless the
  caller gives one (1-8 ASCII letters, digits, `-`, `_`; no paths).
- **Writing.** Atomic (a temporary file, then a move). A file already there is a conflict unless the caller says to overwrite, which is
  where the screen asks the player.
- **Deleting.** Only when the file holds the same name and creature id, so a reused stem never removes someone else.
- **Versions.** `CurrentVersion = 1`; a later change adds an upgrade step through the `upgrade` hook of `SaveEnvelope.Read`, as CoK does.
- **Not stored.** The combat icon animation: `LoadCharIconAnim` rebuilds it from the saved head, body, size and six colours when the
  character joins a fight.

## Code

`DkkCharacterRoster` (`Discover`, `Save`, `Read`, `Delete`), `DkkSaveFileNames`, tests in `DkkCharacterRosterTests`.

## Open

- Wiring to the screens: the roster list on the main menu, the overwrite question and `DkkGameSave`'s member list
  (saved games name their members by stem in the original; the port's game save holds them inline).

## File suffixes by game (2026-12-22)

Each game's files carry its own suffix, so both can share one save directory and neither lists or replaces the other's:

| File | CoK | DKK |
| --- | --- | --- |
| Roster character | `NAME.cok-character.json` | `NAME.dkk-character.json` |
| Slot save | `slotA.cok-save.json` | (the game save is `dkk-quicksave.json` for now; a slot scheme is open) |

CoK's old `.character.json` and `.save.json` files are no longer found; old port saves need not be read (CLAUDE.md).

## Vault file (2026-12-22)

`DkkVaultStore` (Formats/Saves): `dkk-vault.json` is the vault; leaving the vault writes `dkk-vault.pending.json` (the original's tmpvault.dat), the
next game save moves it over `dkk-vault.json`, and a load reads the pending file first. It holds the steel, gems and jewelry and the items
(`modern-gold-box.vault` envelope). With no file the vault starts with the zone's vaultFunds times 100 steel (saveload.pas:1006-1015).
One file, not one per save letter, until the slot scheme (D2) is decided. A new game still finds an older vault file; the main menu (D6)
will decide whether it clears it.
