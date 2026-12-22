# JSON save format: inventory and decisions (Phase 2 of byte-code-readability)

Status: all decisions made and steps 1-4 done (2026-12-20); a save and a load were confirmed working in the real app by the user; the port saves and loads only
through the JSON files. The "What a save writes today" table below describes the removed
formats and is kept as history. Phase 1 is done and its tests pass (see
[byte-code-readability.md](./byte-code-readability.md)).

## What a save writes today

| File | Written by | Contents |
|---|---|---|
| `SAVGAMx.DAT` | `LegacyGameSaveWriter` | `LegacyGameSave`, below |
| `CHRDATxN.sav` (`.who` for a roster character) | `CharacterSaveWriter` | one 409-byte `TCharRecord` |
| `CHRDATxN.stf` | `CharacterSaveWriter` | the item records |
| `CHRDATxN.sfx` | `CharacterSaveWriter` | the effect records (id, duration, strength, on-remove, 4 zero bytes) |
| `CHRDATxN.cok` | `CharacterSaveWriter`, `ModernCharacterSaveCodec` | JSON: version, the seven clock words, natural-healing carry (minutes), saves since the last challenge |
| `SAVGAMx.COK` | `PartySaveWriter`, `ModernPartySaveCodec` | JSON: version, slot, selected character id, members (file stem and id) |

`PartySaveService.Save` writes the original-layout files when the camp has a world, and the
`.COK` bundle otherwise.

## Values the game keeps (`LegacyGameSave`)

Outside the zones:
- `CurrentDisk`. It is also copied into zone 1 byte `0x624` (`KrynnWorldLayout.Zone1.SavedDisk`),
  which `types.pas` does not name.
- Map state: X, Y, facing, wall ahead, event.
- `PreviousLocationType` and `InterfaceState`. On load the saved interface state becomes
  `PreviousLocationType` and the interface state is reset to the main menu
  (`saveload.pas:711-712`); the saved `PreviousLocationType` is not kept.
- Three wall slots: wall-set id and slot.
- Character count and the name table (eight 41-byte Pascal strings holding file stems).

Inside the three zones (stored whole: 2,048, 2,048 and 1,024 bytes). Words the game reads by name
(`KrynnWorldLayout`): overland position, map id, the seven clock words, anti-magic, 3D view,
previous map position and script, area lock, game delay, display option bits, difficulty,
top-border phases and counters, facing offset, bank flag, and in zone 1 the encounter, combat,
rest, shop, temple and party-modifier words. Every other word is script state that scripts keep
for story progress. The port itself defines the storage of three of the words (game delay at
`$1F8`, display bits at `$1FE`, top-border counters at `$3F8`): `types.pas` leaves them inside
unnamed lead arrays.

Per character (`CharacterRecordMapper.ToRecord`): name, race, class, knight order, deity, robe
order, age, NPC and character type, creature id, gender, alignment, status, in-play flag, current
and maximum hit points, saving throws, abilities (base and current), exceptional strength,
memorized and known spells, spell preparation, class levels (both sets), experience and award,
coins, thief skills, movement, THAC0 values, armor classes, level drain, magic resistance, icon
and colors, quick-fight, hostile flag, hands equipped, encumbrance, item count, attacks,
equipped-item slots. The record also has pointer fields (effects, items, equipped, next, combat:
bytes 227-230, 323-382, 383-390). They hold memory addresses in the original and mean nothing
here. To confirm in Phase 2: whether the writer leaves them zero and whether anything reads them.

Per character, outside the record: the items (`ItemRecordMapper`) and the effects.

Session state in the JSON files: clock (seven components, which also live in zone 0),
natural-healing carry, saves since the last challenge, party order and selected character.

## Decisions needed

Phase 1:
1. ~~Game delay, display bits and top-border counters.~~ **Decided (2026-12-20): named JSON
   fields.** The new save writes game delay, the pictures and animations options and the three
   top-border counters as named fields. The zone words stay as scripts see them, and the engine
   reads and writes the named values. The zone words are kept in step with the named values
   (decided 2026-12-20): one write updates both, and a load sets the zone words from the named
   fields, so the two never disagree.
2. ~~A single view over raw zones and `GbvmMemory`.~~ **Decided (2026-12-20): keep the shared
   table (`KrynnWorldLayout`); no single view.**

Phase 2:
3. ~~Save layout.~~ **Decided (2026-12-20): one JSON file per slot holding the world and the
   party, and one JSON file per roster character.**
4. ~~How the zones are stored.~~ **Decided (2026-12-20): named fields for the values outside the
   zones.** Read as the recommendation: the three zones are stored whole (base64) as the single
   source of script state; the disk, map state, interface states, wall slots and party are named
   fields. The named zone words of decision 1 are the only named values that mirror zone words.
5. ~~Characters in JSON.~~ **Decided (2026-12-20): named fields** from the domain `Character`
   (items and effects included), not the 409-byte record.
6. ~~Envelope shared by all games.~~ **Decided (2026-12-20): a shared header.** Every JSON save
   and character file starts with `format`, `version` and `game`. The header and the shared
   safety code (transaction, conflict detection, `SaveDirectoryGuard`) live in
   `ModernGoldBox.Formats`; each game's fields stay in its own project.
7. ~~Death Knights' import of Champions of Krynn characters.~~ **Decided (2026-12-20): both.**
   Keep the original-record reader permanently, drop the original-record writer, and make the DKK
   conversion (`saveload.pas:436-507`) start from the domain `Character`, so the original record
   and the new Champions of Krynn JSON both work as sources.
8. ~~When to delete the original-layout writers.~~ **Decided (2026-12-20): yes, after the JSON
   path passes the replaced tests.** The reader of original saves goes with them, except the
   character reader from decision 7.
9. ~~File names.~~ **Decided (2026-12-20), proposed names; confirmed working in a real save and load by the user: `slotA.cok-save.json` for a
   slot and `<name>.cok-character.json` for a roster character.** Not the `SAVGAMx`/`CHRDATxN` names.
10. ~~Tools.~~ **Decided (2026-12-20): retire `tools/InspectLegacySave`** together with the
    original-save readers (decision 8). Until then it builds (fixed after Phase 1). Remove the
    tool and the command in `docs/krynn/cok/reference/save-world-evidence.md` when the readers go. The
    `--dev` party-save editor (`ModernGoldBox.App`) moves to the JSON format.
11. **Monster data** uses the same `TCharRecord`, so the record codec stays for reading.
    This is a note rather than a choice.

## Plan once decided

1. ~~Add the envelope and the world-save codec, with a round-trip test that sets every value in
   the lists above to a non-default.~~ **Done 2026-12-20.** `SaveEnvelope` and `SaveHeader`
   (`ModernGoldBox.Formats`), and `KrynnWorldSave`, `KrynnWorldSaveMapper` and
   `KrynnSaveFileCodec` (`ChampionsOfKrynn.Formats/Saves`). Tests: `SaveEnvelopeTests`,
   `KrynnWorldSaveTests`. Not wired in yet: nothing saves or loads through them until step 2, so
   they do not count toward port status. `KrynnSaveFile` holds only the world; step 2 adds the
   party. The world section stores the disk once, as a named field; the legacy copy at zone 1
   `$624` is not written. The saved previous-location value is not stored, because the load rule
   (`saveload.pas:711-712`) discards it.
2. ~~Add the character JSON and switch `PartySaveService`, `PartySaveReader`, the main-menu
   roster and the `--dev` editor.~~ **Done 2026-12-20.** `KrynnCharacterSave`,
   `KrynnCharacterSaveMapper`, `KrynnCharacterFileCodec`, `KrynnSessionSaveMapper`, `SaveFiles`
   (`ModernGoldBox.Formats`) and `KrynnSaveFileNames`. The services keep their public API.
3. ~~Replace the legacy save tests~~ **Done 2026-12-20** (`PartySaveServiceTests`,
   `CreatedCharacterSaveServiceTests`, `CharacterSaveReaderTests`, `KrynnCharacterSaveTests`,
   `KrynnWorldSaveTests`, `M7WorldSaveAcceptanceTests`, `DeveloperCliRunnerTests`).
4. ~~Delete the writers named in decision 8;~~ **Done 2026-12-20.** Also removed
   `tools/InspectLegacySave` (decision 10). Docs updated:  update M5 and M7 in `docs/krynn/cok/PORTING_README.md`, the
   save/world documents and `User Acceptance.md`.
