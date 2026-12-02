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

| Pascal unit | Scope | Status | C# owner / evidence |
|---|---|---|---|
| `types.pas` | Character/item types and declarations needed by camp | Implemented | `ChampionsOfKrynn.Core`; all 86 declarations mapped in `step-4-types-map.md` |
| `daxio.pas` | Bounded binary primitives and DAX directory/RLE extraction | Partial | `LittleEndianReader` / `LittleEndianWriter`; `DaxArchiveCodec` for the observed layout. Disk prompting, volume labels, and BIOS output are not ported |
| `saveload.pas` | 409-byte character, 63-byte item, 9-byte effect, and companion collections | Implemented | `ChampionsOfKrynn.Formats`; synthetic round-trip and integration tests. Legacy `SAVGAMx.DAT` state is not ported |
| `money.pas` | Pool/share/trade/drop/take coin state and weight | Partial | `PartyMoneyService`; deterministic overload, remainder, NPC eligibility, and transfer tests. Menus, treasure generation, appraisal, and production capacity ownership remain |
| `camp.pas` | Headless spell prep, memorization, scribing, party order, options, rest, Fix, and request dispatch | Implemented | `ChampionsOfKrynn.Core/Camp` and `Magic`; see `camp-port-status.md` |
| `camp.pas` | Cast effects, display labels, save coordination, clock/effect aging, and console adapter | Partial | See "Remaining camp work" in `camp-port-status.md` |
| `explore.pas` | Doors, movement, search, automap policy, and map-menu input | Partial | `ChampionsOfKrynn.Core/Exploration` and `ChampionsOfKrynn.Formats/Maps`; see `ecl-map-port-status.md` |
| `eclvm.pas` / `eclmenu.pas` | ECL/GBVM decoding, execution, and event callbacks | Partial | `ChampionsOfKrynn.Formats/Scripting`; see `ecl-map-port-status.md` |
| `combat.pas`, `cbtacts.pas`, `combatst.pas`, `combatai.pas`, `cbtmap.pas`, `pathing.pas`, `postcbt.pas` | Headless combat, pathing, and post-combat | Partial | `ChampionsOfKrynn.Core/Combat` and `ModernGoldBox.Engine`; see `combat-port-status.md`, including its known defects |
| `chargen.pas` | Character creation, progression, and party management | Partial | `ChampionsOfKrynn.Core/Characters` and `ModernGoldBox.App`; 8 routines implemented, 8 partial, 8 not started. The app starts with a two-option menu and an empty party. Console character creation adds accepted characters in memory without saving, unlike the original save-and-free flow. Rerolls, icon customization, spell choices, saving, full menu routing, drop flow, save selection UI, interactive editing, joystick support, and other party integration remain. See the [routine tracker](./pascal-function-implementation-tracker.md#routine-tracker). |
| `shop.pas` | Shop pricing and purchases | Partial | `ChampionsOfKrynn.Core/Items/Shop`; see `shop-port-status.md` for implemented rules and missing menu integration |
| `temple.pas` | Temple service rules and menus | Partial | `ChampionsOfKrynn.Core/Temple/TempleService`; see `temple-port-status.md` for implemented rules and missing presentation/effect integrations |
| `gameboot.pas` | DOS boot/configuration and overlays | Intentionally deferred | Native .NET startup will not reproduce DOS overlays |
| `fixmain.pas` | Program lifecycle | Partial | `ModernGoldBox.App` starts at an empty two-option main menu; `--camp-demo` preserves the camp loop, and `--exploration-demo` runs the synthetic exploration demo; `GameLoopSession` owns phase transitions |
| UI/graphics/audio units | Presentation and emulation | Not started | Console adapters only; `ModernGoldBox.Presentation`, `ChampionsOfKrynn.Presentation`, and adapters |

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
- [ ] Full M2 Camp milestone.
- [x] Minimum M3 synthetic GEO-event-to-ECL-exploration milestone.
- [x] M4 minimum synthetic setup-to-post-combat encounter milestone.
- [ ] M5 save compatibility and shared-state advancement.

