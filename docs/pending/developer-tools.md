# Developer command line (add item, add spell, change stats)

## Context
Testing ported systems (combat spells, items, camp) needs a fast way to put a
party into a specific state: give an item, teach or memorize a spell, or set
abilities, HP, level, or money. The Pascal source has no such tool. Its only
developer features, gated by `ParamStr(2) = cmpStr`, are the free-training
toggle (chargen.pas:238), the automap override (explore.pas:340), skipping copy
protection (fixmain.pas:115), and the Alt-X victory cheat (cbtacts.pas:1970).
The port maps that gate to `--developer` / `developer.unlocked`
([DeveloperSettings.cs](../../src/ChampionsOfKrynn.MonoGame/DeveloperSettings.cs)).
These tools are therefore port-only tooling, not ported behavior.

The project builds both front ends: first a shared command layer with an
offline save-editing CLI, then an in-game console overlay.

## Status

| Slice | State |
| --- | --- |
| 1. Shared command layer | Done: `src/ChampionsOfKrynn.Core/Developer/`, 40 tests in `tests/ChampionsOfKrynn.Core.Tests/Developer/` |
| 2. Offline CLI | Done: `src/ModernGoldBox.App/DeveloperCliRunner.cs`, 10 tests in `tests/ChampionsOfKrynn.Formats.Tests/DeveloperCliRunnerTests.cs` |
| 3. In-game console | Done: `src/ChampionsOfKrynn.Presentation/Developer/DeveloperConsoleSession.cs`, `src/ChampionsOfKrynn.MonoGame/MonoGameDeveloperConsole.cs`, 10 tests in `tests/ChampionsOfKrynn.Presentation.Tests/DeveloperConsoleSessionTests.cs`. Not yet checked by hand in a running game. |

### Command syntax (as implemented)

```
help | party | show <who> | heal <who>
give <who> item <type> [plus N] [qty N] [charges N] [effect N] [special N] [cursed]
take <who> item <n>                      (n is the position shown by `show`)
learn | unlearn | memorize | forget <who> <spell id or name>
set <who> str|int|wis|dex|con|cha <1-25> [exceptional 0-100, strength only]
set <who> hp|maxhp <0-255> | xp <n> | level <class> <0-12>
set <who> silver|copper|bronze|platinum|steel|gems|jewelry <n>
set <who> status okay|animated|running|unconscious|dying|dead|stoned|gone|removed|exploded
```

`<who>` is a 1-based party position, `all`, or a name (exact match first,
then a unique prefix).

### Behavior notes and limits (slice 1)

- `give` builds an identified item without dice. Weight, default quantity,
  value, and name-part layout come from the source tables in
  `RandomItemGenerator` (its `Weight`, `Quantity`, and `Value` are now
  `internal`; this is a visibility change only). The item gets id
  `max existing id + 1` and is not readied. Other types are named by their
  own name part, which assumes the type id matches the name-part id. This
  holds for weapons and armor; check unusual types with `show`.
- Unknown spell names, and names defined twice in `KnownSpellDefinitions`,
  fail and list the matching ids. For example, "Bless" is #1 and #105.
- `memorize` uses the first empty slot, then `SortMemorized`, like
  `CampMemorizeCommand`, but the spell is ready at once instead of pending.
  Slot counts per level are not enforced.
- `set <ability>` sets the base value, then recalculates the current value
  (equipment), derived stats, and equipment. CON rebuilds maximum HP through
  the source rule (fxengine.pas:792-812).
- `set maxhp` also stores rolled HP (`CharacterHitPointRules.RecalculateRolledHitPoints`),
  so a later CON recalculation keeps the new maximum.
- `set level` does not roll HP or train. Level is capped at 12 because the
  thac0 table in `CharacterDerivedStatCalculator` stops there.
- With `all`, a failure for one member does not undo the members already
  changed; `Succeeded` is false and `Changed` is true.
- Item display uses an injected namer; front ends should pass
  `ItemDisplayNameService.Format` from the Formats project.

### Offline CLI usage (slice 2)

```
dotnet run --project src/ModernGoldBox.App -- --dev \
    --save-directory saves --slot A \
    --content "original content/Champions of Krynn/GAME/COK" \
    [--dry-run] [-- "give 1 item 18 plus 2 ; learn 1 3"]
```

- `--dev` must be the first argument. `--content DIR` reads `DIR/ITEMS`, or
  pass `--items-file PATH` instead. ITEMS is only read.
- Batch mode (commands after `--`, separated by `;`) saves only if every
  command succeeds and at least one changed the party. Exit codes: 0 success,
  1 load, command, or save failure, 2 usage.
- Without commands, a `dev>` prompt reads commands. `save` writes the slot.
  `quit` warns once about unsaved changes.
- Before every write, all files of the slot (`SAVGAM{slot}.*`,
  `CHRDAT{slot}{1-8}.*`) are copied to
  `<save-directory>/.dev-backup/<yyyyMMdd-HHmmss>-<slot>/`.
- Writing goes through `PartySaveService.Save(session, …)`, so a slot loaded
  from original-format files (`SAVGAM?.DAT`) is written back in the original
  format, and a modern slot in the modern format. This was checked by hand on
  a copy of `saves/` slot A.

### In-game console usage (slice 3)

- Start MonoGame with developer mode unlocked (`--developer`, or
  `developer.unlocked: true` in the settings). Without it the console does
  not exist and the backtick key does nothing new.
- The backtick key (`` ` ``, `Keys.OemTilde`) opens and closes the console.
  While it is open the game is paused: screens get no `Update` calls and no
  text input. When it closes, keys still held are suppressed in the menu,
  exploration and camp, so the closing key does not leak into the game.
- Enter runs a command. Backspace deletes, Esc clears the input (or closes
  when the input is empty), Up and Down walk the history (50 entries), and
  PageUp and PageDown scroll the scrollback (300 lines). `clear` empties the
  scrollback and `close` closes. Everything else goes to the shared parser.
- Commands change the live party (`menu.CampSession.Party`, which exploration
  and camp share). Nothing is written to disk; save the game normally to keep
  the changes.
- Available only after the title sequence, in the main menu, exploration and
  camp. In combat, shops and post-combat the console opens but every command
  replies that it is not available, because those screens copy or stage
  character state.
- The overlay covers rows 0 to 15 and is drawn with
  `MonoGameTextScreen.DrawText`, which draws immediately instead of storing a
  cell, so closing the console leaves the screen's own text untouched.
- `give` uses the ITEMS catalog from the exploration start content. Without
  content, `give` reports the item type as unknown.

## Original plan

The slice 1 notes above supersede this plan where they differ.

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
    [KnightStartingEquipmentService.cs](../../src/ChampionsOfKrynn.Core/Items/KnightStartingEquipmentService.cs) does
    (`StandardItemData`). It assigns the id as `ItemInventoryService.AllocateItemId`
    does ([ItemInventoryService.cs](../../src/ChampionsOfKrynn.Core/Items/ItemInventoryService.cs)),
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
  reuse [ItemsCatalogLoader.cs](../../src/ModernGoldBox.App/ItemsCatalogLoader.cs).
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
  ([MonoGameTextScreen.cs](../../src/ChampionsOfKrynn.MonoGame/MonoGameTextScreen.cs)).
- [KrynnGame.cs](../../src/ChampionsOfKrynn.MonoGame/KrynnGame.cs): the backtick (`` ` ``)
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
