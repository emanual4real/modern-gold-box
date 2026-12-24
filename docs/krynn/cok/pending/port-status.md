# Pascal Port Status: units not finished

Related: [finished units](../completed/port-status.md), and the
[Milestone 1 completion checklist](./cok-completion.md), which sorts every open
item into decisions, work, playthrough checks and dropped items.

Unit-level status of the port, with links to the detailed status document for
each subsystem. Status values and their requirements are defined in
[PLAN.md](../../../PLAN.md#status-values). No row below
is **Verified**: nothing has been compared with a reproducible reference run or
accepted by the user.

Routine-level status and current counts are in the generated
[routine tracker](../pascal-function-implementation-tracker.md), built from the
hand-maintained [routine mapping](../pascal-routine-mapping.csv) by
`tools/pascal_source_inventory.py`. Milestones and the recommended next slice
are in [PORTING_README.md](../PORTING_README.md#completion-milestones).

The table below gives unit status only; its rows are not tasks. The open tasks
are the `- [ ]` boxes in the linked documents. In every pending document a
`- [ ]` box is one open item, `- [x]` a finished item kept until it moves to
the completed doc, and a plain bullet needs no work (an item tracked in
another document, a kept source defect, a deliberate difference, or context).
Status and prerequisite tables describe what exists; their open parts are the
boxes under them.

| Pascal unit | Scope | Status | C# owner / evidence |
|---|---|---|---|
| `daxio.pas` | Bounded binary primitives and DAX directory/RLE extraction | Partial | `LittleEndianReader` / `LittleEndianWriter`; `DaxArchiveCodec` for the observed layout. Disk prompting, volume labels, and BIOS output are not ported |
| `saveload.pas` | Main-menu save/load game | Partial | `PartySaveReader` loads and `PartySaveService` writes one JSON file per slot (`slotA.cok-save.json`, world and party; 2026-12-20 user decision, original DAT slots and earlier port saves are no longer read). Shared `KrynnWorldState`/`GbvmMemory` carries mutations through exploration/ECL. Resource restoration and reference-runtime acceptance remain; see [pending/save-world.md](./save-world.md). |
| `money.pas` | Pool/share/trade/drop/take coin state, treasure generation, and appraisal | Partial | `PartyMoneyService`, `RandomItemGenerator`, `ItemAppraisalService`, and `BoundedNumberInput`; deterministic overload, remainder, NPC eligibility, transfer, source random-item tables, scroll generation, gem/jewelry appraisal, sell/keep, and bounded amount input are covered. Original menu drawing and production runtime presentation remain |
| `camp.pas` | Cast effects, display labels, save coordination, clock/effect aging, and console adapter | Partial | Headless core is partly done: see [completed/camp.md](../completed/camp.md) and "Remaining camp work" in [pending/camp.md](./camp.md) |
| `viewchar.pas` | Main-menu character sheet and shared presentation state | Partial | `CharacterViewSession` and `CharacterSheetBuilder` now own the MonoGame main-menu sheet and action state. The sheet renders source identity/class decorations, levels, experience, abilities, slots 1-6 money, HP/AC/encumbrance/THAC0/movement/damage, and readied equipment. Item and money actions are **Partial** Items supports ready/unready, eligible trade, drop, halve and join; spells display memorized entries; money supports target selection, bounded amount entry, trade and drop. No special item is refused; removal handlers that are not ported leave HandlerIncomplete set. Context-enabled item use, debug item details, complete recalculation, and user acceptance remain partial. |
| `explore.pas` | Doors, movement, search, automap policy, and map-menu input | Partial | `ChampionsOfKrynn.Core/Exploration` and `ChampionsOfKrynn.Formats/Maps`; see [pending/ecl-map.md](./ecl-map.md). The map menu (Move Area Cast View Encamp Search Look) is implemented except mouse input: see [completed/map-menu.md](../completed/map-menu.md) |
| `eclvm.pas` / `eclmenu.pas` | ECL/GBVM decoding, execution, and event callbacks | Partial | `ChampionsOfKrynn.Formats/Scripting`; see [pending/ecl-map.md](./ecl-map.md) |
| `combat.pas`, `cbtacts.pas`, `combatst.pas`, `combatai.pas`, `cbtmap.pas`, `pathing.pas`, `postcbt.pas` | Headless combat, pathing, and post-combat | Partial | `ChampionsOfKrynn.Core/Combat` and `ModernGoldBox.Core`; see [pending/combat.md](./combat.md), including its known defects, [pending/combat-spells.md](./combat-spells.md), and [effects.md](effects.md) |
| `chargen.pas` | Character creation, progression, and party management | Partial | `ChampionsOfKrynn.Core/Characters` and `ModernGoldBox.App`. The app starts with an empty party and supports creation, saved-character addition, removal, and dropping characters. Creation saves standalone character files and frees the candidate; it does not add the character to the active party. Players are saved before removal; on a filename conflict they can overwrite or choose a new filename. Drop permanently deletes player or NPC legacy save files after two confirmations. The menu changes when the party is populated. Train Character and Knight Change Classes follow source masks and rules. Creation now runs through source-order selection, stat reroll, name, appearance, and save confirmation; exact icon animation, original spell-choice presentation, mouse behavior, joystick support, and reference acceptance remain. |
| `shop.pas` | Shop pricing and purchases | Partial | `ChampionsOfKrynn.Core/Items/Shop`; see [shop.md](../shop.md) for implemented rules, the shop screen, and remaining gaps |
| `temple.pas` | Temple service rules and menus | Partial | `ChampionsOfKrynn.Core/Temple/TempleService`; see [temple.md](../temple.md) for implemented rules and missing effect integrations |
| `fixmain.pas` | Program lifecycle | Partial | `ChampionsOfKrynn.MonoGame` starts at an empty main menu; `GameLoopSession` owns phase transitions |
| UI/graphics/audio units | Presentation and emulation | Partial | `ModernGoldBox.Presentation` owns reusable screen, input, pacing, animation, and menu models; `ChampionsOfKrynn.Presentation` owns game-specific flows; MonoGame provides native PC-speaker PCM, original assets/font, 7x7 combat, ECL/combat targeting and animation, paging, remappable actions, scaling, fullscreen, screenshots, mute, and high contrast. The title music plays: the original AdLib driver from `MIDI.DAX` runs in `ModernGoldBox.Emulation` (`Cpu8086`, `ResidentSoundDriver`), matches a DOSBox-X OPL capture, and drives `Ym3812`, a port of ymfm, through `MonoGameTitleMusic` ([music-and-sound-research.md](../reference/music-and-sound-research.md)). The `sound.device` setting picks the CMS, AdLib, Tandy or PC-speaker music driver, whose real code runs on `CmsDevice`, `Ym3812`, `TandySoundDevice` or `PcSpeakerDevice`, or turns sound off; the Roland music driver is not implemented. In-game effects play on the Tandy chip in Tandy mode and on the speaker otherwise. Reference comparison of the in-game effects and DOS-only direct-video/device paths remain optional compatibility work, while production-area resource/palette composition remains game-specific. |

## Mouse input on every menu (TODO, added 2026-12-23)

The user asked for this to be recorded and left for when CoK work resumes. Today the CoK host takes a click in two places only: the
Play / Demo prompt on row 24, and the main menu list (`MonoGameMainMenu.Update`, `StartupMenuMode.MainMenu`). Every other screen takes
keys only: character creation (race, class, alignment and the rest), the party and save menus, the character sheet, the camp, shop and
temple menus (`temple.md` notes it), the map menu (`pending/ecl-map.md`) and combat.

- The original's click rules are `menucore.pas` (MenuHorizontal and MenuVertical's mouse branches). DKK's port of them is now the
  shared menu code in `ModernGoldBox.Presentation.Menus` (`MenuClickRules`, `HorizontalMenuView`, `VerticalMenuView`; moved
  2026-12-24, slice 1 of the shared screens in `docs/PLAN.md`).
- Plan (2026-12-24): CoK moves onto the shared menus one caller at a time, once the decisions in
  [`docs/krynn/dkk/compare/menucore.md`](../../dkk/compare/menucore.md) are made (MC-4 is the mouse on every menu). CoK first needs
  an `IndexedCanvas` for its menu rows.
- Initialize Mouse/Joystick (TODO, user, 2026-12-23): the party menu's choice to turn the mouse on and off, as DKK now has it
  (`CampMenu.MouseJoystickFlow`, from DKK `chargen.pas:2005-2147`). CoK's routine is `chargen.pas:104` `InitMouseJoystick`, deferred
  2026-12-20 in the mapping CSV; compare it with DKK's before sharing anything. The joystick stays out, as in DKK (D7).
- The window side is done: `ModernGoldBox.MonoGame.WindowPointer` reads the pointer relative to the window, which fixed clicks on
  Wayland for every game (2026-12-23).
