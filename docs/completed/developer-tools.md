# Developer tools: completed work

Related: [pending](../pending/developer-tools.md),
[notes](../reference/developer-tools-notes.md),
[user guide](../user/developer.md).

Developer tools are port-only tooling, not ported behavior: the Pascal source
has no command line for changing a party. They are gated like the source's
developer password, `ParamStr(2) = cmpStr` (modeinit.pas:10). No Pascal
routine is ported, so the routine trackers do not change.

## Implemented behavior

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
| User documentation: every command, examples, item types and spells | [user/developer.md](../user/developer.md) | Implemented | Item names taken from a dry run of `give` for every type |

## Test totals at completion

- `tests/ChampionsOfKrynn.Core.Tests/Developer/`: 60 tests (40 before the effect commands).
- `tests/ChampionsOfKrynn.Formats.Tests/DeveloperCliRunnerTests.cs`: 10 tests.
- `tests/ChampionsOfKrynn.Presentation.Tests/DeveloperConsoleSessionTests.cs`:
  10 tests.
