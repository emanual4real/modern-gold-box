# Developer command line (add item, add spell, change stats)

## Context
Testing ported systems (combat spells, items, camp) needs a fast way to put a
party into a specific state: give an item, teach or memorize a spell, or set
abilities, HP, level, or money. The Pascal source has no such tool. Its only
developer features, gated by `ParamStr(2) = cmpStr`, are the free-training
toggle (chargen.pas:238), the automap override (explore.pas:340), skipping copy
protection (fixmain.pas:115), and the Alt-X victory cheat (cbtacts.pas:1970).
The port maps that gate to `--developer` / `developer.unlocked`
([DeveloperSettings.cs](src/ChampionsOfKrynn.MonoGame/DeveloperSettings.cs)).
These tools are therefore port-only tooling, not ported behavior.

The user chose to build both front ends: first a shared command layer with an
offline save-editing CLI, then an in-game console overlay.

## Approach

### Slice 1: shared command layer (`src/ChampionsOfKrynn.Core/Developer/`)
Pure and deterministic, with no I/O. It works on a `Party`, and catalogs are injected.
- `DeveloperCommand`: records, one per command.
- `DeveloperCommandParser`: text → command, or a parse error with usage text.
- `DeveloperCommandExecutor(BaseItemCatalog, CharacterDerivedStatCalculator,
  AbilityRecalculationService, EquipmentRecalculationService,
  CharacterInventoryCalculator)`: applies a command to a `Party` and returns
  `DeveloperCommandResult` (success flag and message lines).
- Initial commands (`<who>` is a 1-based party index or a name prefix):
  - `party`, `show <who>`: abilities, HP, levels, XP, money, inventory with
    index/type/plus, known and memorized spells, effects.
  - `give <who> item <typeId> [plus] [qty]`: builds an `Item` from
    `BaseItemCatalog.Require` the same way
    [KnightStartingEquipmentService.cs](src/ChampionsOfKrynn.Core/Items/KnightStartingEquipmentService.cs) does
    (`StandardItemData`). It assigns the id as `ItemInventoryService.AllocateItemId`
    does ([ItemInventoryService.cs](src/ChampionsOfKrynn.Core/Items/ItemInventoryService.cs)),
    by making that allocator internal/shared rather than duplicating it.
    Afterwards it recalculates inventory and equipment, warning but not
    blocking past the 16-item or carrying-capacity limit.
  - `take <who> item <index>`: removes the item through `ItemInventoryService.TryRemove`.
  - `learn <who> spell <id|name>`: `SpellbookState.SetKnown`. Names resolve
    through `KnownSpellNames` / `KnownSpellDefinitions`.
  - `memorize <who> <spell>`: `SpellbookState.SetMemorized` in the first free
    slot. `forget <who> <spell>`: `RemoveFirstMemorized`.
  - `set <who> str|int|wis|dex|con|cha <value>`: sets the base and current
    `AbilityScore`, then runs `AbilityRecalculationService` and
    `CharacterDerivedStatCalculator.Recalculate`.
  - `set <who> hp|maxhp|xp|level <class> <n>|money <coin> <n>|status <name>`
    (`CharacterProgression.SetClassLevel`, `Money`, `CreatureStatus`).
  - `heal all`: full HP; status set to OK.
- Every file is labeled `// Developer tool: not present in the Pascal source;
  gated like cmpStr (modeinit.pas:10).` Commands that skip source rules
  (stat ranges, class item masks) say so in a comment.

### Slice 2: offline CLI (in `src/ModernGoldBox.App/`)
- New `DeveloperCliRunner.cs`, entered with `--dev --save-directory <dir> --slot <A-J>
  [--content <dir>] [--dry-run] -- <command> [; <command>...]`. If there is no
  trailing command, it opens a REPL on stdin.
- Load: `PartySaveReader.Read(dir, slot)` → `CampSession`. Base item catalog:
  reuse [ItemsCatalogLoader.cs](src/ModernGoldBox.App/ItemsCatalogLoader.cs).
- Save: `PartySaveService.Save(session, slot, overwrite: true)` only after
  every command succeeds. Before overwriting, copy the slot files to
  `<dir>/.dev-backup/<timestamp>/`, which keeps it disposable-copy safe.
  `--dry-run` prints the results and writes nothing.

### Slice 3: in-game console (MonoGame)
- `src/ChampionsOfKrynn.Presentation/Developer/DeveloperConsoleSession.cs`:
  input line, history, scrollback, and calls to the parser and executor. It is
  testable headless.
- `src/ChampionsOfKrynn.MonoGame/MonoGameDeveloperConsole.cs`: overlay drawn
  with the existing text renderer
  ([MonoGameTextScreen.cs](src/ChampionsOfKrynn.MonoGame/MonoGameTextScreen.cs)).
- [KrynnGame.cs](src/ChampionsOfKrynn.MonoGame/KrynnGame.cs): the backtick (`` ` ``)
  key toggles the console only when `developerUnlocked`. While it is open, it
  takes `Window.TextInput` and suppresses screen updates (the same pattern as
  the existing F8–F12 handling around line 130).
- Live target: the active party (`exploration.CombatParty` / camp session
  party). Allowed in exploration, camp, and the main menu. It is disabled in
  combat for v1, because combatants copy character state; combat support is
  listed as a follow-up.

### Docs
- Add `docs/pending/developer-tools.md`: command list, slice status, and the
  follow-ups (combat-time console, `effect add/remove`, the free-training
  toggle from chargen.pas:238, scroll/wand charge creation).
- No routine-mapping status changes, since no Pascal routine is ported. Run
  `python3 tools/pascal_source_inventory.py` once at the end to confirm the
  trackers are unaffected.

## Tests (synthetic, `tests/ChampionsOfKrynn.Core.Tests/Developer/`)
- Parser: each command, `<who>` resolution, and errors/usage.
- Executor: give adds an item with a unique id and correct weight/encumbrance;
  take removes it; learn/memorize/forget change the spellbook; setting STR or
  CON recalculates derived values as the existing ability tests expect (reuse
  their fixtures); bad index/type/spell returns failure without changing the
  party.
- Presentation tests for `DeveloperConsoleSession` (history, scrollback,
  echoing results).
- CLI: a round trip on a temp-directory synthetic save (write a party, apply
  `give`/`set`, re-read, assert) and a check that `--dry-run` writes nothing.

## Verification
1. `dotnet test tests/ChampionsOfKrynn.Core.Tests --filter Developer`, then the
   full `dotnet test`.
2. Offline: `dotnet run --project src/ModernGoldBox.App -- --dev --save-directory
   <copy of saves> --slot A -- "show 1"`, then `give 1 item 36 2` and confirm with `show 1`.
3. In-game: run MonoGame with `developer.unlocked: true`, load a party, press
   `` ` ``, run `give 1 item ...`, close the console, and check the item on
   the character's View/Items screen.
