# Step 4: `types.pas` Mapping

## Status

This is a declaration map for
`origin source/champions-of-krynn/src/types.pas` at source revision
`bc5b8679b5ba2b5effa686de2ae07143c7019812`.

It maps Pascal records to C# ownership and intended representation. It does
not yet assert every binary field width or semantic meaning. Those details are
verified and implemented in Step 5 when individual formats are established.

## Mapping rules

1. Pascal pointer aliases (`PItemRec`, `PCharRecord`, and similar) become normal
   references or value IDs. They are not exposed as unsafe pointers.
2. Linked lists become owned collections unless pointer identity affects a rule
   or format. Stable IDs represent cross-references where needed.
3. Packed records, unions, and absolute byte overlaps become DTOs only at file
   and emulation boundaries.
4. Named semantic records become C# records or classes. Primitive arrays with a
   fixed meaning become collection-like domain values rather than raw arrays.
5. Transient UI, graphics, DOS register, and overlay state does not belong in
   `ChampionsOfKrynn.Core`.
6. Unknown or unestablished persistent bytes remain opaque in format DTOs.
7. A single Pascal record may be split into an immutable format DTO and a
   mutable domain model.
8. Use direct references inside an owning aggregate, such as a party owning
   its characters and a character owning inventory items. Give characters and
   items stable IDs from the start for references across aggregates,
   serialization, combat, effects, commands, and ECL. Direct references are
   therefore preferred within the initial camp slice, without preventing
   later ID-based cross-reference resolution.

## First implementation target

The first implementation uses only these dependencies:

```text
Character/item constants
    -> ChampionsOfKrynn.Core domain types
    -> ChampionsOfKrynn.Formats DTOs
    -> ModernGoldBox.Formats primitive readers
```

The first concrete types are:

- `TItemRec`
- `TCharacterListNode`
- `TEffectRec`
- `TMoney`
- `TClassProgression`
- `TSpellRec`
- `TIconColors`
- `TStatPair`
- `TCharRecord`
- `TBaseItem`
- `TRaceLimits`
- `TStartAge`
- `TAgeLimits`

Combat, ECL, graphics, and DOS records remain mapped in this document but
deferred from code until their systems are ported.

## Character, inventory, and rule types

| Pascal type | Current meaning | Proposed C# type | Destination | Notes |
|---|---|---|---|---|
| `TStr2` | Fixed 2-byte Pascal string | No standalone domain type; `string` plus validation at boundaries | Formats | Length belongs to the original format, not normal domain state. |
| `TStr8` | Fixed 8-byte Pascal string | `string` plus format-length validation | Formats | Used for DOS stems and short identifiers. |
| `TStr40` | Fixed 40-byte Pascal string | `string` plus length validation | Formats | Item/menu names retain established limits. |
| `TStr80` | Fixed 80-byte Pascal string | `string` plus path/text validation | Formats/Adapters | Do not treat untrusted paths as safe. |
| `PItemRec` | Pointer/link to an inventory item | Direct `Item` reference or `ItemId` | Core | Collection owns item lifetime. |
| `TItemRec` | Inventory item/treasure node and scroll union | `Item` base plus `StandardItemData` and `ScrollData`; separate `ItemRecordDto` | Core + Formats | Main discriminator: scroll versus normal item. Replace UI-linked `next` node with a collection. |
| `PCharacterListNode` | String-list pointer | No domain type; `IReadOnlyList<CharacterSummary>` or menu item | Presentation | Pascal allocation/layout detail. |
| `TCharacterListNode` | Menu/list character node | `CharacterSummary` | Presentation/Core query model | Keep persistent character data out of menu nodes. |
| `PEffectRec` | Pointer/link to an active effect | Direct `ActiveEffect` reference or collection entry | Core | No pointer alias. |
| `TEffectRec` | Active effect node | `ActiveEffect` | Core | Format DTO needed only when `.SFX` semantics are established. |
| `TMoney` | Seven LongInt currency counters | `Money` value object with named denomination fields or indexed `CoinType` map | Core | Use `int`/`long` per verified range and checked arithmetic. |
| `TClassProgression` | XP thresholds and spell slots by level | `ClassProgression` with immutable level rows | Core | Loaded from immutable game-specific tables. |
| `TSpellRec` | Spell definition row | `SpellDefinition` | Core | Numeric IDs and flags become typed enums/bit sets where meanings are confirmed. |
| `TIconColors` | Six character icon colors | `IconPalette` or immutable six-element value | Core + Presentation | Semantic palette belongs to character state; actual RGBA/color mapping belongs to presentation. |
| `TStatPair` | Base/current ability score pair | `AbilityScore` | Core | Validate ability index through `Ability` enum. |
| `PCharRecord` | Character/creature pointer | Direct `Character` reference or stable `CharacterId` | Core | Party and combat should own identity explicitly. |
| `TCharRecord` | Large persistent and combat character record | `Character`, `CombatantState`, and `CharacterRecordDto` | Core + Formats | Must be split; do not reproduce pointer fields or UI/combat scratch in one persistent model. |
| `TRaceLimits` | Race ability limits by gender | `RaceLimits` | Core | Immutable rule data. |
| `TStartAge` | Character starting-age dice | `StartingAgeRoll` or `DiceExpression` | Core | Depends on injected randomness at use time. |
| `TAgeLimits` | Five age-band limits | `AgeBands` | Core | Immutable rule data. |
| `TBaseItem` | One row from the `ITEMS` file | `BaseItemDefinition` and `BaseItemRecordDto` | Core + Formats | Exact external size and field meanings must be verified before implementation. |

### Proposed `TCharRecord` split

`TCharRecord` currently combines multiple lifetimes and concerns. The first
domain model should split it conceptually:

| Pascal fields | C# ownership |
|---|---|
| Name, race, class, order, deity, gender, alignment, age, NPC identity | `CharacterIdentity` / `Character` |
| Base/current ability scores, levels, XP, saves, attacks, AC, HP, movement | `CharacterStats` and class-derived calculation state |
| Memorized/known spells and spell preparation | `SpellbookState` |
| Effects | `ActiveEffect` collection |
| Coins, inventory, equipped items, encumbrance | `Inventory` and `Money` |
| Icon head/body/size/colors | `CharacterAppearance` |
| `combatAddr`, current attacks/damage, status, hostility, initiative-related current values | `CombatantState` |
| `next`, `itemsAddr`, `equipped` pointers | Collections and IDs |
| Modified/unknown tail bytes and target-tail fields | Opaque `CharacterRecordDto` data where format support is required |

Persistent fields and runtime-computed fields should not be saved as if they had
the same semantics.

### Character-field persistence taxonomy

Every `TCharRecord` field should eventually receive one primary classification.
The whole record is written and read by the legacy save routines, but that does
not mean every stored value carries persistent meaning.

| Classification | Description | Initial examples from `TCharRecord` | C# treatment |
|---|---|---|---|
| **Persistent** | A meaningful player/creature value that must survive save and load and is not reconstructed from another source. | `name`, `stats`, `race`, `charClass`, `knightOrder`, `deity`, `age`, `hpMax`, `experience`, `classLevels`, `coinsA`, `alignment`, `gender`, `orderNumber`, `status` | Model it in the domain `Character` and map it explicitly through the format DTO. |
| **Runtime-only** | A value exists while the process is active to coordinate UI, combat, effects, or temporary activity, but has no established long-term semantic meaning. | `inPlay`, `quickfight`, `targetFlags`, `targetFlagsTail`, likely portions of current combat state | Store it in the relevant session/combat/UI object rather than ordinary persistent character state. Preserve raw compatibility bytes only when format requirements call for them. |
| **Derived/recalculated** | A meaningful runtime value that can be computed again from persistent inputs and rule tables. The original may store it, but the loader or rules recalculate it. | `thac0Adj`, `acCur`, `curAtt`, `curRolls`, `curDice`, `curMod`, `movementCur`, and class-derived fields recalculated by `CharHlp.RecalcStats` and `ClassCal.RecalcClassStats` | Do not trust it as the only source during load. Recompute it and validate or diagnose unexpected source values where compatibility matters. |
| **Pointer/reconstructed** | A Pascal address or linked-list relationship. The bytes are process-local; the logical content is restored from another file or rebuilt as object references. | `itemsAddr`, `equipped`, `effects`, `next`, `combatAddr` | Never serialize the C# reference/pointer. Rebuild items from `.STF`, effects from `.SFX`, equipment relationships from established item state, party links from session order, and combat state from the combat session. |
| **Unknown/preserved bytes** | Bytes whose semantic meaning is not established enough to edit, but which must remain available for lossless or investigative round trips. | `modifiedTail`, `xpBonusPerHpTail`, `targetFlagsTail`; any currently unclassified field or padding bytes | Retain as bounded opaque data in `CharacterRecordDto`. Do not expose it as guessed domain behavior, and do not modify it unless the meaning and valid range are established. |

### Classification cautions

- **Serialized is not the same as persistent.** `SaveChar` writes the complete
  `TCharRecord`, including pointer and runtime fields.
- `LoadChar` explicitly clears `itemsAddr`, `effects`, `combatAddr`, and `next`,
  then reconstructs inventory and effects from `.STF` and `.SFX`.
- A field called "current" may still be persistent gameplay state. For example,
  `hpCur` is a meaningful saved hit-point value even though combatants also have
  transient combat state.
- A field that is recalculated after load can still matter for normalized
  compatibility checks and evidence gathering.
- The example classifications above are the starting classification, not a
  claim that every field in a broad runtime group has been fully traced.
- Before Step 5 marks a field final, trace its writes, reads, save/load use, and
  recalculation.

## Combat and pathing types

| Pascal type | Current meaning | Proposed C# type | Destination | Notes |
|---|---|---|---|---|
| `TArenaLoc` | Arena position and combatant slot | `ArenaLocation` | Engine | Stable coordinates and actor ID. |
| `PCombatRec` | Pointer from a character to transient combat data | `CombatantState` reference or combatant ID | Engine/Core | State is owned by the combat session, not the persistent character. |
| `TTargetRec` | Path target and doubled distance | `PathTarget` | Engine | Convert doubled-distance convention at a documented boundary. |
| `TTerrainRec` | Movement, clearance, blocking, and tile ID | `TerrainDefinition` | Engine/Core game data | Visual tile ID should remain separate from traversal semantics where practical. |
| `TIconDelta` | Sprite position offset | `IconOffset` | Presentation | Not used by combat rules unless visibility relies on dimensions. |
| `TCombatRec` | Per-combat transient creature state | `CombatantState` | Engine/Core | Do not persist automatically. |
| `TPathState` | Bresenham/path-walk working state | Internal `LineWalker` state or stateless path result | Engine | Likely local command state, not a public domain record. |
| `TArena` | Arena origin/cursor flags/cells | `Arena` | Engine | Renderer cursor state should be separated. |
| `PArena` | Pointer to the arena | Direct `Arena` reference | Engine | Arena lifetime is owned by the combat session. |
| `PCloudNode` | Pointer to area-effect node | Direct collection entry | Engine/Core | Replace pointer linkage. |
| `TCloudNode` | Cloud/acid-pool effect and affected cells | `AreaEffectState` | Engine/Core | Preserve active-cell and owner semantics. |
| `TDownedRec` | Downed combatant and terrain-under-creature data | `DownedCombatant` | Engine/Core | Combat-scene transient state. |
| `TBandRec` | Team placement columns | `PlacementBand` | Engine | Internal immutable placement rule. |
| `PBankNode` | Pointer-linked temporary item bank | `BankedItem` collection entry | Engine/Core | Replace linked-node allocation. |
| `TBankNode` | Item removed from a creature during combat and restored afterward | `BankedItem` | Engine/Core | Store the item plus owner identity; combat-session lifetime only. |

## Effect, spell, and random-rule callbacks

| Pascal type | Current meaning | Proposed C# type | Destination | Notes |
|---|---|---|---|---|
| `TEffectHandler` | Untyped callback receiving a creature, handler data, and removal flag | `IEffectHandler` with typed context and `EffectEvent` | Core | No `object`/pointer-shaped handler data. |
| `TSpellProc` | Zero-argument procedure dispatched through global state | `ISpellEffect` handler with typed context | Core | Dispatch must consume explicit spell/session context. |
| `TCastTargetProc` | Global-state cast-target callback | `ICastTargetSelector` or command-result flow | Core/Presentation | Selection input belongs to Presentation; validation belongs to Core. |
| `TEffectScratch` | Shared scratch state for effect processing | Local `EffectContext` | Core | Never global. |

## ECL/GBVM types

| Pascal type | Current meaning | Proposed C# type | Destination | Notes |
|---|---|---|---|---|
| `PEclRet` | GOSUB stack pointer node | `EclFrame` in a stack | Engine | Replace linked node. |
| `TEclRet` | GOSUB return address | `EclReturnFrame` | Engine | Validate address. |
| `TEclEntryPoints` | Five script entry addresses with union views | `ScriptEntryPoints` and script-format DTO | Engine + Formats | Named fields replace union overlay. |
| `PZone0` / `TZone0` | GBVM bank 0 with raw array and named views | `ScriptMemoryBank` + explicit semantic views | Engine/Core | Preserve raw address support at compatibility boundary only. |
| `PZone1` / `TZone1` | GBVM encounter/combat bank with raw/named views | `EncounterScriptState` + raw memory adapter | Engine/Core | Split typed state from raw byte/word access. |
| `PZone2` / `TZone2` | GBVM word bank | `ScriptWordBank` | Engine | Bounded address mapping. |
| `PZone3` / `TZone3` | ECL script bytes | `ImmutableArray<byte>` or script byte memory | Formats/Engine | Bounds-check instruction fetch. |

## Map and world types

| Pascal type | Current meaning | Proposed C# type | Destination | Notes |
|---|---|---|---|---|
| `TMapState` | Party map cell, facing, wall-ahead, and event | `PartyMapState` | Core | This is semantic state and may persist. |
| `TWallSetSlot` | Loaded wall resource ID and renderer slot | `WallSetReference` plus renderer cache | Core/Presentation | Loaded slot belongs to Presentation, file ID to game state. |
| `TGeoPlane` | 16x16 byte plane | `Grid<byte>` or fixed immutable plane wrapper | Formats/Engine | Preserve indexed row/column order at parse boundary. |
| `TGeoMap` | Four GEO planes | `GeoMap` and `GeoMapDto` | Formats/Engine | Keep event interpretation separate from raw byte planes. |
| `PGeoMap` | Map pointer | Direct `GeoMap` reference | Engine | No pointer alias. |

## Graphics, animation, and presentation types

| Pascal type | Current meaning | Proposed C# type | Destination | Notes |
|---|---|---|---|---|
| `TColorMap` | EGA-to-CGA nibble pairs | `ColorMap` | Presentation | Format adapter may decode packed bytes. |
| `PBytes` / `TBytes` | Open-ended byte buffer | `ReadOnlyMemory<byte>` for immutable assets; bounded DTO-owned memory | Formats | Size is bounded by parser input. |
| `PImgBuf` / `TImgBuf` | Image header, masks, and open-ended data | `ImageAsset` plus `ImageAssetDto` | Formats/Presentation | Do not flatten pointer transparency fields into Core. |
| `TColorTab` | Remap source/destination colors | `ColorRemap` | Presentation | Immutable mapping. |
| `TAnimationFrame` | Timing value and image pointer | `AnimationFrame` | Presentation | Timing may become `TimeSpan`, with original ticks retained at adapters. |
| `TAnimation` | Loaded animation and rotating frame index | `AnimationState` | Presentation | Renderer-owned transient state. |
| `TPortraitSlot` | Loaded portrait ID/image | `PortraitSlot` | Presentation | Game references an asset ID; renderer owns pixels. |
| `TMonFlags` | Two shown-monster flags | `MonsterDisplayFlags` | Presentation/ECL UI | Presentation state, not save state. |
| `TCursorMask` / `PCursorMask` | Mouse cursor masks | `CursorAsset` adapter data | Emulation/Presentation | Retain binary form only for DOS compatibility. |
| `TGlyph` | 8x8 glyph bitmap | `GlyphBitmap` | Formats/Presentation | Fixed 8-byte value. |
| `PFontTable` | Pointer to the font table | Direct `BitmapFont` reference | Formats/Presentation | No pointer alias. |
| `TFontTable` | 177 glyphs | `BitmapFont` plus parsed font DTO | Formats/Presentation | Validate glyph count before allocation. |
| `TWallDef` | Five 156-byte wall-symbol rows | `WallDefinitionData` | Formats/Presentation | Raw dimension preserved at adapter boundary. |
| `PWallGfx` / `TWallGfx` | Union of wall sets and slices | `WallGraphicsSet` with explicit views | Presentation | Do not reproduce the overlapping union in domain code. |
| `TViewSliceTable` | Per-slice renderer dimensions/positions | `ViewSliceLayout` | ChampionsOfKrynn.Presentation | Game-specific projection table. |
| `TVideoMode` | CGA/EGA/Tandy mode | `VideoMode` | Presentation/Emulation | Core must not depend on this. |
| `TBreakCharSet` | Punctuation used for line wrapping | Predicate or `HashSet<char>` policy | Presentation | Language/UI policy. |
| `TMenuEntry` | Menu name and enabled flag | `MenuEntry` view model | ChampionsOfKrynn.Presentation | No rule ownership. |

## Clock, input, and DOS-adapter types

| Pascal type | Current meaning | Proposed C# type | Destination | Notes |
|---|---|---|---|---|
| `TClock` | Seven-component game clock | `GameClock` | Core/Engine | Components remain explicit because wrap ordering is observable. |
| `TJoyAxis` | Seven joystick calibration values | `JoystickAxisCalibration` | Emulation/Presentation | Device-specific. |
| `TJoyCalibration` | X/Y joystick calibration | `JoystickCalibration` | Emulation/Presentation | Device-specific. |
| `TOverlayReadFunc` | DOS overlay callback | No native equivalent | Emulation only if DOS compatibility is required | Mark `NotApplicable` in port-status tracking. |
| `TRegisters` | Software-interrupt register block/union | Optional raw `RegisterBlock` DTO | Emulation | Never expose to Core. |

## Copy-protection and compatibility types

| Pascal type | Current meaning | Proposed C# type | Destination | Notes |
|---|---|---|---|---|
| `THeadRec` | Copy-protection heading letter metadata | `ProtectionHeading` | ChampionsOfKrynn.Core compatibility policy | Source-derived, optional, and externalized from general game rules. |
| `TWordRec` | Copy-protection question/answer metadata | `ProtectionWord` | ChampionsOfKrynn.Core compatibility policy | Immutable game-specific data. |
| `TCodeRec` | Displayed lookup coordinates and letter regeneration | `ProtectionChallenge` | ChampionsOfKrynn.Core compatibility policy | Presentation prompts should receive a challenge, not raw tables. |

## Implementation order

1. Add enums for established IDs: race, class, ability, item type, status,
   effect, NPC flags, direction, and money denomination.
2. Add `AbilityScore`, `Money`, `ActiveEffect`, `ClassProgression`,
   `SpellDefinition`, and small rule-data records to
   `ChampionsOfKrynn.Core`.
3. Split `Item` into normal/scroll item domain data, without file pointers.
4. Create a character aggregate with explicit inventory, stats, spells,
   identity, appearance, and transient combat state.
5. Create format DTOs only for records whose layout is being supported now.
6. Add synthetic tests before reading original data.
7. Map combat and ECL types when their first end-to-end slices begin.
8. Keep graphics and DOS records deferred until their adapters are required.

## Open questions for review

- Which `TCharRecord` fields are definitely serialized versus runtime-only?
- Review and decide every `TCharRecord` field in
  [tcharrecord-field-review.md](./tcharrecord-field-review.md).
- Should `Character` be mutable inside command reducers, or should commands
  return replacement state?
- Which spell/item constants should be enums versus opaque IDs during initial
  format work?
- What compatibility defects in pointer, overflow, or unknown-field handling
  must be reproduced explicitly?

These questions do not block mapping and test creation, but they must be
resolved before a parser or camp reducer is considered final.

