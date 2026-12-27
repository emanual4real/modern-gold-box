# Developer tools (port-only)

## Open

The three planned slices are done: shared command layer, offline save editor
and in-game console. These follow-ups are not started.

| Item | Status | Notes |
|---|---|---|
| Console in combat, shops and post-combat | Not started | The console opens there, but every command replies that it is not available. Combatants and staged screens copy character state, so changes need to reach both the copy and the party |
| Free-training toggle | Not started | The source's other developer option (chargen.pas:238), gated by cmpStr |
| Scrolls, wands and other multi-part magic items | Not started | `give` sets charges, effect and special, but names items by their own type name only. Names like "Wand of Fireballs" need the name-part layout of real treasure |
| Slot and known-spell checks for `memorize` | Not started | `memorize` ignores spell slots per level and whether the spell is known; decide whether a strict mode is wanted |

## Done

Developer tools are port-only tooling, not ported behavior: the Pascal source
has no command line for changing a party. They are gated like the source's
developer password, `ParamStr(2) = cmpStr` (modeinit.pas:10). No Pascal
routine is ported, so the routine trackers do not change.

### Implemented behavior

| Behavior | C# owner | Status | Evidence/tests |
|---|---|---|---|
| Command parsing: `help`, `party`, `show`, `heal`, `give`, `take`, `learn`, `unlearn`, `memorize`, `forget`, `set`, `effect add`, `effect remove` | `DeveloperCommandParser`, `DeveloperCommand` records | Implemented | `DeveloperCommandParserTests` |
| Choosing members by position, `all`, exact name or unique name prefix; spells by id, exact name or unique prefix | `DeveloperCommandExecutor.TryResolveMembers` / `TryResolveSpell` | Implemented | `DeveloperCommandExecutorTests`; ambiguous names list the matching ids |
| `give`: identified item with table weight, quantity, value and name layout, a new id, and equipment recalculation | `DeveloperItemFactory`, `DeveloperCommandExecutor` | Implemented | `DeveloperCommandExecutorTests`; uses `RandomItemGenerator.Weight/Quantity/Value` without dice |
| `take`: remove by `show` position, then recalculate equipment and abilities | `DeveloperCommandExecutor` | Implemented | `DeveloperCommandExecutorTests` |
| `learn`, `unlearn`, `memorize`, `forget` | `DeveloperCommandExecutor` | Implemented | `DeveloperCommandExecutorTests` |
| `set` abilities (with exceptional strength), `hp`, `maxhp`, `xp`, `level`, coins, `status`; `heal` | `DeveloperCommandExecutor` | Implemented | `DeveloperCommandExecutorTests`; the CON case expects the fxengine.pas:792-812 hit-point rule |
| `effect add` / `effect remove`: by id, name prefix, or the `blind`, `disease`, `curse`, `poison`, `held` shortcuts with the source's onRemove values; add replaces a timed first copy (fxengine.pas:1046-1048) without calling the handler; remove runs the on-remove handler (fxengine.pas:274-300). Default strength is 255, not the caster level the cause spells store, so Dispel Magic (magic.pas:1641) ignores it unless `strength` is given | `DeveloperCommandParser`, `DeveloperCommandExecutor.TryResolveEffect` / `AddEffect` / `RemoveEffect` | Implemented | `DeveloperCommandExecutorTests`, `DeveloperCommandParserTests`. Skips AddEffectWithMessage's condition-9 immunity check and saving throw, and does not change status |
| Command validation before any change | `DeveloperCommandExecutor` | Implemented | Bad member, item type or spell leaves the party unchanged |
| Offline save editor: batch and interactive modes, `--dry-run`, backup before writing, original or modern format kept | `DeveloperCliRunner` (`ModernGoldBox.App`, `--dev`) | Implemented | `DeveloperCliRunnerTests` (10). Checked by hand on 2026-12-15 on a copy of `saves/` slot A: `give 1 item 18 plus 2 ; learn 1 3` survived save and reload |
| In-game console: input line, history, scrollback, wrapping, `clear`, `close` | `DeveloperConsoleSession` (Presentation) | Implemented | `DeveloperConsoleSessionTests` (10) |
| In-game overlay: backtick toggle in developer mode, game paused while open, held keys suppressed on close, glyph substitution for the 64-glyph font | `MonoGameDeveloperConsole`, `KrynnGame`, `MonoGameTextScreen.DrawText` | Implemented | Checked by hand on 2026-12-15: `give 1 item 18 plus 2` added the Long Sword +2, shown on the character's Items screen |
| Live party in the main menu, exploration and camp | `KrynnGame.DeveloperConsoleParty` | Implemented | Exploration and camp share `menu.CampSession.Party` |
| User documentation: every command, examples, item types and spells | [user/developer.md](../../user/developer.md) | Implemented | Item names taken from a dry run of `give` for every type |

### Test totals at completion

- `tests/ChampionsOfKrynn.Core.Tests/Developer/`: 60 tests (40 before the effect commands).
- `tests/ChampionsOfKrynn.Formats.Tests/DeveloperCliRunnerTests.cs`: 10 tests.
- `tests/ChampionsOfKrynn.Presentation.Tests/DeveloperConsoleSessionTests.cs`:
  10 tests.

## Notes

### Source basis

The Pascal source has no tool for changing a party. Its only developer
features, gated by `ParamStr(2) = cmpStr` (modeinit.pas:10), are the
free-training toggle (chargen.pas:238), the automap override
(explore.pas:340), skipping copy protection (fixmain.pas:115) and the Alt-X
victory cheat (cbtacts.pas:1970). The port maps that gate to `--developer` /
`developer.unlocked`
([DeveloperSettings.cs](../../../src/ChampionsOfKrynn.MonoGame/DeveloperSettings.cs)).
Every developer-tool file carries a comment saying it is not in the Pascal
source.

### Layout

| Layer | Location | Role |
|---|---|---|
| Commands | `src/ChampionsOfKrynn.Core/Developer/` | Parser, command records, executor and item factory. No I/O; works on a `Party` |
| Offline editor | `src/ModernGoldBox.App/DeveloperCliRunner.cs` | Loads a slot with `PartySaveReader`, saves with `PartySaveService` |
| Console session | `src/ChampionsOfKrynn.Presentation/Developer/DeveloperConsoleSession.cs` | Input, history, scrollback, wrapping; headless |
| Overlay | `src/ChampionsOfKrynn.MonoGame/MonoGameDeveloperConsole.cs`, `KrynnGame.cs` | Keys, drawing and choosing the live party |

### Command behavior and limits

- `give` builds an identified item without dice. Weight, default quantity,
  value and name-part layout come from the source tables in
  `RandomItemGenerator` (its `Weight`, `Quantity` and `Value` are `internal`
  for this; a visibility change only). The item gets id
  `max existing id + 1` and is not readied. Other types are named by their
  own name part, which assumes the type id matches the name-part id. This
  holds for weapons and armor.
- Spell names defined twice in `KnownSpellDefinitions` are ambiguous; the
  reply lists the ids. For example, "Bless" is #1 and #105.
- `memorize` uses the first empty slot, then `SortMemorized`, like
  `CampMemorizeCommand`, but the spell is ready at once instead of pending.
  Slot counts per level are not enforced.
- `set <ability>` sets the base value, then recalculates the current value,
  derived stats and equipment. CON rebuilds maximum HP through the source
  rule (fxengine.pas:792-812).
- `set maxhp` also stores rolled HP
  (`CharacterHitPointRules.RecalculateRolledHitPoints`), so a later CON
  recalculation keeps the new maximum.
- `set level` does not roll HP or train. Level is capped at 12 because the
  thac0 table in `CharacterDerivedStatCalculator` stops there.
- With `all`, a failure for one member does not undo the members already
  changed; `Succeeded` is false and `Changed` is true.
- Front ends pass `ItemDisplayNameService.Format` as the item namer.

### Offline editor

- Batch mode saves only if every command succeeds and at least one changed
  the party. Exit codes: 0 success; 1 load, command or save failure; 2 usage.
- Before every write, the slot's file (`slot{slot}.cok-save.json`) is copied to
  `<save-directory>/.dev-backup/<yyyyMMdd-HHmmss>-<slot>/`, with a `-2`, `-3`
  suffix if that folder exists.
- `PartySaveService.Save` writes the slot as one JSON file (world and party),
  atomically through a temporary file (2026-12-20; the original `SAVGAMx.DAT`
  and `CHRDATxN` files are no longer read or written).

### In-game console

- While open, `KrynnGame.Update` returns before any screen updates, and one
  text-input handler sends characters to the console instead of the screens.
- On close, held keys are suppressed in the menu, exploration and camp
  (`SuppressHeldInput`; the menu gained one for this).
- The overlay draws with `MonoGameTextScreen.DrawText`, which draws at once
  and stores no cell, so the screen's own text is untouched after closing.
- The original font has 64 glyphs, indexed by character mod 64
  (`GameFontCodec.Glyph`). The overlay shows `[ ] { } | \ _ ^ @` as
  `( ) ( ) / / - ' A`, and the cursor is a solid block.
- The party is `menu.CampSession.Party`, shared by exploration and camp. It
  is null before the title sequence ends and while combat, a shop or
  post-combat runs.
- `give` uses the ITEMS catalog from the exploration start content; with no
  content it uses an empty catalog, and every type is reported unknown.

### Differences from the original plan

- Item ids are `max existing id + 1` instead of a shared
  `ItemInventoryService` allocator.
- The executor takes only the item catalog, an optional derived-stat
  calculator and an optional item namer; the other services are created
  inside it.
