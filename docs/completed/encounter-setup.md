# Combat encounter setup: completed

Related: [pending](../pending/encounter-setup.md).

Statuses come from the [routine mapping](../pascal-routine-mapping.csv), which
holds the full notes, tests and source lines. Only the production wiring listed
in the pending file was checked against the C# code. No row is **Verified**.

## Arena generation and placement

| Routine | What it does | C# owner |
|---|---|---|
| `combatst.PlotCell` | Skewed cell plotting | `DungeonArenaGenerator` |
| `combatst.WallBetween` | Wall between cells | `DungeonArenaGenerator.WallBetween` |
| `combatst.GetWallKind` | Wall type | `DungeonArenaGenerator` |
| `combatst.DrawFloorWestWall` | Floor and west wall | `DungeonArenaGenerator` |
| `combatst.DrawNorthWall` | North wall | `DungeonArenaGenerator` |
| `combatst.TerrainClassOf` | Overland terrain class | `SourceWildernessTerrainCatalog` |
| `combatst.PlaceRiver` | River | `WildernessArenaGenerator.PlaceRiver` |
| `combatst.PlotFord` | Ford | `WildernessArenaGenerator.PlaceRiver` |
| `combatst.PlaceTrees` | Trees | `WildernessArenaGenerator.PlaceTrees` |
| `combatst.ScatterFeatures` | Scatter features | `WildernessArenaGenerator.ScatterFeatures` |
| `combatst.ScatterOneCell` | Scatter one cell | `WildernessArenaGenerator.ScatterFeatures` |
| `combatst.QuadFullyOff` | Off-grid test | `CombatPlacementService.QuadFullyOff` |
| `combatst.TryPlaceAt` | Try a cell | `CombatPlacementService` |

## Arena map and view

| Routine | What it does | C# owner |
|---|---|---|
| `cbtmap.GetArenaContents` | Cell contents | `CombatSession.GetArenaContents` |
| `cbtmap.ProbeDirection` | Movement probe | `CombatSession.ProbeDirection` |

## Post-combat and loot screens

| Routine | What it does | C# owner |
|---|---|---|
| `postcbt.AwardExperience` | Award XP | `PostCombatExperienceCalculator.Award` |

## Not applicable

No .NET equivalent is needed: `combatst.PrimeCombatSt`, `cbtmap.CombatCellX`, `cbtmap.CombatCellY`, `cbtmap.CombatSlot`.
