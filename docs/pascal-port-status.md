# Pascal Port Status

Status values:

- **Not started**
- **Investigating**
- **Specified**
- **Implemented**
- **Verified**
- **User acceptance pending**
- **Intentionally deferred**
- **Not applicable**

| Pascal unit | Scope | Status | C# owner / evidence |
|---|---|---|---|
| `types.pas` | Character/item types and declarations needed by camp | Implemented | `ChampionsOfKrynn.Core`; all 86 declarations mapped in `step-4-types-map.md` |
| `daxio.pas` | Bounded binary primitives only | Implemented | `LittleEndianReader` / `LittleEndianWriter`; DAX format remains not started |
| `saveload.pas` | 409-byte character, 63-byte item, 9-byte effect, and companion collections | Implemented | `ChampionsOfKrynn.Formats`; synthetic round-trip and integration tests |
| `camp.pas` | Headless spell prep, memorization, scribing, party order, options, rest, Fix, and request dispatch | Implemented | `ChampionsOfKrynn.Core/Camp` and `Magic`; see `camp-port-status.md` |
| `camp.pas` | Cast effects, display labels, full save coordination, full clock/effect aging, and UI | Not started | Acceptance and presentation adapters remain |
| `gameboot.pas` | DOS boot/configuration and overlays | Intentionally deferred | Native .NET startup will not reproduce DOS overlays |
| `fixmain.pas` | Program lifecycle | Intentionally deferred | `ModernGoldBox.App` will orchestrate after core slices exist |
| `eclvm.pas` / `eclmenu.pas` | ECL/GBVM | Not started | Deferred until map, encounter, and command foundations exist |
| `combat*.pas` | Combat systems | Not started | Deferred until character/item effects and pathing foundations are stable |
| UI/graphics/audio units | Presentation and emulation | Not started | `ModernGoldBox.Presentation`, `ChampionsOfKrynn.Presentation`, and adapters |

## Function-level tracking

- Regeneratable tracker: [Pascal routine implementation tracker](./pascal-function-implementation-tracker.md)
- Machine-readable CSV: [Pascal routine implementation tracker CSV](./pascal-function-implementation-tracker.csv)
- Generator: [pascal_source_inventory.py](../tools/pascal_source_inventory.py)
- The exact-match count is a conservative static metric, not a claim that
  routines with no exact name match are absent or unimplemented. Renamed,
  split, and behavior-folded implementations require evidence review.

## Milestone status

- [x] Pascal module inventory complete.
- [x] `types.pas` mapping complete.
- [x] Character/item binary boundaries implemented with synthetic tests.
- [x] Headless camp rules substantially implemented.
- [ ] User acceptance of observable camp behavior.
- [ ] Complete camp presentation/save/copy-protection adapters.
- [ ] Full M2 Camp milestone.

