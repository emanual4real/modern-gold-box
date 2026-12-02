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
| `camp.pas` | Headless spell prep, memorization, scribing, party order, options, rest, Fix, and request dispatch | Implemented | `ChampionsOfKrynn.Core/Camp` and `Magic`; see `camp-port-status.md` |
| `camp.pas` | Cast effects, display labels, save coordination, clock/effect aging, and console adapter | Partial | See "Remaining camp work" in `camp-port-status.md` |
| `explore.pas` | Doors, movement, search, automap policy, and map-menu input | Partial | `ChampionsOfKrynn.Core/Exploration` and `ChampionsOfKrynn.Formats/Maps`; see `ecl-map-port-status.md` |
| `eclvm.pas` / `eclmenu.pas` | ECL/GBVM decoding, execution, and event callbacks | Partial | `ChampionsOfKrynn.Formats/Scripting`; see `ecl-map-port-status.md` |
| `combat.pas`, `cbtacts.pas`, `combatst.pas`, `combatai.pas`, `cbtmap.pas`, `pathing.pas`, `postcbt.pas` | Headless combat, pathing, and post-combat | Partial | `ChampionsOfKrynn.Core/Combat` and `ModernGoldBox.Engine`; see `combat-port-status.md`, including its known defects |
| `chargen.pas`, `shop.pas`, `temple.pas` | Character generation, shops, and temples | Not started | No C# owner |
| `gameboot.pas` | DOS boot/configuration and overlays | Intentionally deferred | Native .NET startup will not reproduce DOS overlays |
| `fixmain.pas` | Program lifecycle | Partial | `ModernGoldBox.App` runs the camp loop and a synthetic exploration demo; `GameLoopSession` owns phase transitions |
| UI/graphics/audio units | Presentation and emulation | Not started | Console adapters only; `ModernGoldBox.Presentation`, `ChampionsOfKrynn.Presentation`, and adapters |

## Function-level tracking

- Regeneratable tracker: [Pascal routine implementation tracker](./pascal-function-implementation-tracker.md)
- Machine-readable CSV: [Pascal routine implementation tracker CSV](./pascal-function-implementation-tracker.csv)
- Generator: [pascal_source_inventory.py](../tools/pascal_source_inventory.py)

The tracker is not a coverage measure. The generator marks a routine
"Implemented" when its name appears as any identifier token in a C# file under
`src/` or `tools/`, so it is wrong in both directions:

- False matches: `eclvm.GameLoop` matches the local variable `gameLoop`;
  `postcbt.PostCombat` and `combat.MeleeAttack` match enum members;
  `border.ClearBox` matches an ECL event kind; `copyprot.Decode` matches
  `EclScriptCodec.Decode`.
- Missed ports: a routine implemented under an idiomatic C# name, or split
  across services, is listed as "Not started".

The tracker's own summary wording comes from the generator and still describes
these as exact symbol matches. Do not edit the generated files by hand. The
planned replacement, a hand-maintained routine mapping that the generator
merges and never overwrites, is described in Step 13 of
[PORTING_README.md](./PORTING_README.md).

## Milestone status

- [x] Pascal module inventory complete.
- [x] `types.pas` mapping complete.
- [x] Character/item binary boundaries implemented with synthetic tests.
- [x] Headless camp rules substantially implemented.
- [ ] User acceptance of observable camp behavior.
- [ ] Complete camp presentation/save/copy-protection adapters.
- [ ] Full M2 Camp milestone.

