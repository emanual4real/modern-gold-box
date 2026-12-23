# DKK roster character files (the port's own format)

Decided 2026-12-22: the port does not write the original DKK file format (see `docs/archived/dkk/port-queue.md`).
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
| Slot save | `slotA.cok-save.json` | `slotA.dkk-save.json` (the quick save, F5/F7, is `dkk-quicksave.json`) |

CoK's old `.character.json` and `.save.json` files are no longer found; old port saves need not be read (CLAUDE.md).

## Vault file (2026-12-22)

`DkkVaultStore` (Formats/Saves): the slot's vault file is the vault; leaving the vault writes `dkk-vault.pending.json` (the original's tmpvault.dat), the
next game save moves it over the slot's vault file, and a load reads the pending file first. It holds the steel, gems and jewelry and the items
(`modern-gold-box.vault` envelope). With no file the vault starts with the zone's vaultFunds times 100 steel (saveload.pas:1006-1015).
One vault per slot since 2026-12-23: `dkk-vault-A.json` and so on, and `dkk-vault-quick.json` for the quick save. A new game still finds an older vault file; the main menu (D6)
will decide whether it clears it.

## Decision 2026-12-23 (D2)

Slot saves, letters A to J, as in the original and CoK: `slotA.dkk-save.json` and so on, one vault per slot, a slot list on Save and Load. Built the same day: `DkkSaveSlots` (`slotA.dkk-save.json` to `slotJ.dkk-save.json`, `Existing`, `KeyOf`), the slot menu `CampMenu.SlotFlow` ("save which game: " with all ten letters, "load which game: " with only the saved ones, Escape leaves; the camp's Save and the party menu's Load use it) and a vault per slot (`dkk-vault-A.json`, `dkk-vault-quick.json`; `DkkVaultStore.Commit(key)` moves the pending vault to the slot or copies the game's vault to a new letter, saveload.pas:955-965). Not ported: loading Champions of Krynn saves ("load from where?", saveload.pas:690-702) and the disk-space and retry prompts. The party menu's Save still writes the members to the roster (no game exists yet to resume). The user also wants a quick save and quick load option later; `dkk-quicksave.json` (F5/F7) stays outside the slots until then.
