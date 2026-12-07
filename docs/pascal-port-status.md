# Pascal Port Status

Status values:

- **Not started**
- **Investigating**
- **Specified**
- **Partial**
- **Implemented**
- **Verified**
- **User acceptance pending**
- **Intentionally deferred**
- **Not applicable**

Requirements for **Partial**, **Implemented**, and **Verified** are defined in
Step 13 of [PORTING_README.md](./PORTING_README.md). No row below is
**Verified**: nothing has been compared with a reproducible reference run or
accepted by the user. Rows marked **Implemented** before 2026-12-02 predate
the requirement that test expectations cite Pascal source lines and have not
been re-audited against it.

## Coverage baseline (2026-12-07)

The generated routine tracker contains 908 Pascal declarations:

- 241 Implemented (26.5%);
- 405 Partial;
- 242 Not started;
- 20 Intentionally deferred or Not applicable;
- 0 Verified.

An implementation mapping establishes ownership and focused test evidence, but
does not prove original-game parity. The immediate next work is the shared
View Character slice documented in
[PORTING_README.md](./PORTING_README.md#recommended-next-slice): complete its
sheet, item, equipment, spell, money, and recalculation behavior once, then
reuse it from the main menu, camp, combat, and post-combat. This is preferred
over adding separate screen-specific patches or broadening ECL coverage while
the same combat/menu interactions remain incomplete.

| Pascal unit | Scope | Status | C# owner / evidence |
|---|---|---|---|
| `types.pas` | Character/item types and declarations needed by camp | Implemented | `ChampionsOfKrynn.Core`; all 86 declarations mapped in `step-4-types-map.md` |
| `daxio.pas` | Bounded binary primitives and DAX directory/RLE extraction | Partial | `LittleEndianReader` / `LittleEndianWriter`; `DaxArchiveCodec` for the observed layout. Disk prompting, volume labels, and BIOS output are not ported |
| `saveload.pas` | 409-byte character, 63-byte item, 9-byte effect, and companion collections | Implemented | `ChampionsOfKrynn.Formats`; synthetic round-trip and integration tests. Legacy `SAVGAMx.DAT` state is not ported |
| `saveload.pas` | Main-menu save/load game | Partial | `PartySaveReader` loads modern or original A-J slots. `LegacyGameSaveReader` restores original DAT zones, party, map/wall/interface state, and clock; shared `KrynnWorldState`/`GbvmMemory` carries mutations through exploration/ECL. `LegacyGameSaveWriter` now stages original DAT plus `CHRDATxN.SAV/STF/SFX`, synchronizes world/clock, and rolls back failed commits. Opaque semantics, original file deletion, resource restoration, and reference-runtime acceptance remain. |
| `money.pas` | Pool/share/trade/drop/take coin state, treasure generation, and appraisal | Partial | `PartyMoneyService`, `RandomItemGenerator`, `ItemAppraisalService`, and `BoundedNumberInput`; deterministic overload, remainder, NPC eligibility, transfer, source random-item tables, scroll generation, gem/jewelry appraisal, sell/keep, and bounded amount input are covered. Original menu drawing and production runtime presentation remain |
| `camp.pas` | Headless spell prep, memorization, scribing, party order, options, rest, Fix, and request dispatch | Implemented | `ChampionsOfKrynn.Core/Camp` and `Magic`; see `camp-port-status.md` |
| `camp.pas` | Cast effects, display labels, save coordination, clock/effect aging, and console adapter | Partial | See "Remaining camp work" in `camp-port-status.md` |
| `viewchar.pas` | Main-menu character sheet and shared presentation state | Partial | `CharacterViewSession` and `CharacterSheetBuilder` now own the MonoGame main-menu sheet and action state. The sheet renders source identity/class decorations, levels, experience, abilities, slots 1-6 money, HP/AC/encumbrance/THAC0/movement/damage, and readied equipment. Items supports ready/unready, eligible trade, drop, halve and join; spells display memorized entries; money supports target selection, bounded amount entry, trade and drop. Unsupported equipment callbacks fail explicitly. Context-enabled item use, shop sell/identify, debug item details, camp/combat reuse, complete recalculation, and user acceptance remain partial. |
| `explore.pas` | Doors, movement, search, automap policy, and map-menu input | Partial | `ChampionsOfKrynn.Core/Exploration` and `ChampionsOfKrynn.Formats/Maps`; see `ecl-map-port-status.md` |
| `eclvm.pas` / `eclmenu.pas` | ECL/GBVM decoding, execution, and event callbacks | Partial | `ChampionsOfKrynn.Formats/Scripting`; see `ecl-map-port-status.md` |
| `combat.pas`, `cbtacts.pas`, `combatst.pas`, `combatai.pas`, `cbtmap.pas`, `pathing.pas`, `postcbt.pas` | Headless combat, pathing, and post-combat | Partial | `ChampionsOfKrynn.Core/Combat` and `ModernGoldBox.Engine`; see `combat-port-status.md`, including its known defects |
| `chargen.pas` | Character creation, progression, and party management | Partial | `ChampionsOfKrynn.Core/Characters` and `ModernGoldBox.App`. The app starts with an empty party and supports creation, saved-character addition, removal, and dropping characters. Eligible characters can be modified through a line-based ability, HP, and name editor; original keyboard and mouse editing remain unported. Players are saved before removal; on a filename conflict they can overwrite or choose a new filename that also renames the character. The new name is restricted to 1-8 ASCII letters, digits, hyphens, or underscores; save failure or end of input restores the original name. Drop permanently deletes player or NPC legacy save files after two confirmations; removing an NPC also drops it, reusing the first picker rather than invoking the original second picker. Deletion rejects ambiguous paths, symlinks, orphan companions, or mismatched WHO identity; partial deletion errors leave the character in the party, and modern COK sidecars are not deleted. Imported `inPlay` is not mapped, so farewell text may differ for imported characters. The menu changes when the party is populated; unconnected options are placeholders. Train Character and Knight Change Classes appear while the session's training mask is non-zero and run the training and knight-promotion rules; ECL does not set the mask yet, Begin Adventuring does not clear it, and post-training mage spell selection is now wired to available level slots and the known-spell table. The sting-mode toggle is unreachable in the source and is not modeled. Console creation saves confirmed characters and then attempts to add them to the in-memory party; the original saves and frees the new character instead. Core draws the source creature ID and supports the reroll pass, but the console does not yet offer rerolls. Icon customization, spell choices, full menu routing, joystick support, and other party integration remain. See the [routine tracker](./pascal-function-implementation-tracker.md#routine-tracker). |
| `shop.pas` | Shop pricing and purchases | Partial | `ChampionsOfKrynn.Core/Items/Shop`; see `shop-port-status.md` for implemented rules and missing menu integration |
| `temple.pas` | Temple service rules and menus | Partial | `ChampionsOfKrynn.Core/Temple/TempleService`; see `temple-port-status.md` for implemented rules and missing presentation/effect integrations |
| `gameboot.pas` | DOS boot/configuration and overlays | Intentionally deferred | Native .NET startup will not reproduce DOS overlays |
| `fixmain.pas` | Program lifecycle | Partial | `ModernGoldBox.App` starts at an empty main menu; `--camp-demo` preserves the camp loop, and `--exploration-demo` runs the synthetic exploration demo; `GameLoopSession` owns phase transitions |
| UI/graphics/audio units | Presentation and emulation | Partial | `ModernGoldBox.Presentation` owns reusable screen, input, pacing, animation, and menu models; `ChampionsOfKrynn.Presentation` owns game-specific flows; MonoGame provides native PC-speaker PCM, original assets/font, 7x7 combat, ECL/combat targeting and animation, paging, remappable actions, scaling, fullscreen, screenshots, mute, and high contrast. Tandy/reference audio and DOS-only direct-video/device paths remain optional compatibility work, while production-area resource/palette composition remains game-specific. |

## Function-level tracking

- Regeneratable tracker: [Pascal routine implementation tracker](./pascal-function-implementation-tracker.md)
- Machine-readable CSV: [Pascal routine implementation tracker CSV](./pascal-function-implementation-tracker.csv)
- Generator: [pascal_source_inventory.py](../tools/pascal_source_inventory.py)
- Hand-maintained source of truth: [Pascal routine mapping](./pascal-routine-mapping.csv)

The mapping is the source of truth for unit, routine, status, C# owner, focused
test, Pascal source lines, and notes. The generator does not infer
implementation from C# identifier names and never overwrites the mapping.
New Pascal declarations without a mapping row are reported as **Unmapped**.
Do not edit the generated Markdown or CSV by hand.

## Milestone status

- [x] Pascal module inventory complete.
- [x] `types.pas` mapping complete.
- [x] Character/item binary boundaries implemented with synthetic tests.
- [x] Headless camp rules substantially implemented.
- [x] M1 types/formats milestone satisfied with synthetic round-trip coverage.
- [ ] User acceptance of observable camp behavior.
- [ ] Complete camp presentation/save/copy-protection adapters.
- [x] M2 headless Camp milestone; graphics/audio and outer combat/map adapters
      remain deferred.
- [x] Minimum M3 synthetic GEO-event-to-ECL-exploration milestone.
- [x] M4 minimum synthetic setup-to-post-combat encounter milestone.
- [x] M5 minimum save compatibility: synthetic original-layout `SAVGAMx.DAT`
      loads its party and advances restored shared clock state. Full opaque
      world-state interpretation and original save writing remain partial.

