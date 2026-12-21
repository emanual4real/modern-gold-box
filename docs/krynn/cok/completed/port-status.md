# Pascal Port Status: finished and excluded units

No row is **Verified**. Related: [unfinished units](../pending/port-status.md).

| Pascal unit | Scope | Status | C# owner / evidence |
|---|---|---|---|
| `types.pas` | Character/item types and declarations needed by camp | Implemented | `ChampionsOfKrynn.Core`; all 86 declarations mapped in [types-pas-mapping.md](../reference/types-pas-mapping.md) |
| `saveload.pas` | 409-byte character, 63-byte item, 9-byte effect, and companion collections | Implemented | `ChampionsOfKrynn.Formats`; synthetic round-trip and integration tests; layout in [character-item-records.md](../reference/character-item-records.md). Game-level `SAVGAMx.DAT` save/load is tracked in [pending](../pending/port-status.md) |
| `gameboot.pas` | DOS boot/configuration and overlays | Intentionally deferred | Native .NET startup will not reproduce DOS overlays |
