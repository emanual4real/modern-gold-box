# JSON save format: inventory and decisions (Phase 2 of byte-code-readability)

Status: inventory and decisions only. No save code has changed for Phase 2, because the format
depends on the decisions below. Phase 1 is done and its tests pass (see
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
1. **Game delay, display bits and top-border counters.** The port keeps them in zone words the
   Pascal source does not assign to them. Keep that, or move them to named JSON fields in the
   new save (the zone words then stay as scripts see them)? Recommendation: named JSON fields.
2. **A single view over raw zones and `GbvmMemory`.** The plan asked for one; the shared layout
   already names each offset once. Recommendation: do not build it.

Phase 2:
3. **Save layout.** Recommendation: one JSON file per slot holding the world and the party, and
   one JSON file per character for the roster (the original keeps roster characters apart from
   party saves). The alternative is one file per slot holding everything.
4. **How the zones are stored.** Recommendation: the three zones whole (base64) as the single
   source, plus named fields only for the values that are not in a zone (disk, map state,
   interface states, wall slots, party). The alternative also writes the named zone words as
   readable fields, which can disagree with the zone bytes.
5. **Characters in JSON.** Recommendation: named fields from the domain `Character`, items and
   effects included, not the 409-byte record. This is the largest piece (the mapper has about
   100 literal offsets and the record fields listed above).
6. **Envelope shared by all games.** Recommendation: a versioned envelope that names the game
   (`format`, `version`, `game`) in `ModernGoldBox.Formats`, with each game's payload in its own
   project. Needed for Death Knights.
7. **Death Knights' import of Champions of Krynn characters.** Which source does it read: the
   original 409-byte record (what players have now), the new Champions of Krynn JSON, or both?
   Recommendation: both. Keep the original-record reader permanently, drop the original-record
   writer, and make the DKK conversion (`saveload.pas:436-507`) start from the domain
   `Character`, so either source works.
8. **When to delete the original-layout writers** (`LegacyGameSaveWriter`, `CharacterSaveWriter`
   record output). Recommendation: after the JSON path passes the replaced tests. The reader of
   original saves can go with them, except the character reader from decision 7.
9. **File names.** For example `slotA.save.json` and `<name>.character.json`, instead of
   `SAVGAMx`/`CHRDATxN`. Original-style names are only kept if you want them.
10. **Tools.** `tools/InspectLegacySave` reads original saves. Keep it as an inspector of
    original files, or retire it with the readers? The `--dev` party-save editor
    (`ModernGoldBox.App`) moves to the JSON format either way.
11. **Monster data** uses the same `TCharRecord`, so the record codec stays for reading.
    This is a note rather than a choice.

## Plan once decided

1. Add the envelope and the world-save codec, with a round-trip test that sets every value in the
   lists above to a non-default.
2. Add the character JSON and switch `PartySaveService`, `PartySaveReader`, `PartySaveWriter`,
   the main-menu roster and the `--dev` editor.
3. Replace the legacy save tests; re-read the Pascal source before changing any game-state
   expectation.
4. Delete the writers named in decision 8; update M5 and M7 in `docs/PORTING_README.md`, the
   save/world documents and `User Acceptance.md`.
