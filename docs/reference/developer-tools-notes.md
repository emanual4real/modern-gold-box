# Developer tools: notes

Related: [pending](../pending/developer-tools.md),
[completed](../completed/developer-tools.md),
[user guide](../user/developer.md).

## Source basis

The Pascal source has no tool for changing a party. Its only developer
features, gated by `ParamStr(2) = cmpStr` (modeinit.pas:10), are the
free-training toggle (chargen.pas:238), the automap override
(explore.pas:340), skipping copy protection (fixmain.pas:115) and the Alt-X
victory cheat (cbtacts.pas:1970). The port maps that gate to `--developer` /
`developer.unlocked`
([DeveloperSettings.cs](../../src/ChampionsOfKrynn.MonoGame/DeveloperSettings.cs)).
Every developer-tool file carries a comment saying it is not in the Pascal
source.

## Layout

| Layer | Location | Role |
|---|---|---|
| Commands | `src/ChampionsOfKrynn.Core/Developer/` | Parser, command records, executor and item factory. No I/O; works on a `Party` |
| Offline editor | `src/ModernGoldBox.App/DeveloperCliRunner.cs` | Loads a slot with `PartySaveReader`, saves with `PartySaveService` |
| Console session | `src/ChampionsOfKrynn.Presentation/Developer/DeveloperConsoleSession.cs` | Input, history, scrollback, wrapping; headless |
| Overlay | `src/ChampionsOfKrynn.MonoGame/MonoGameDeveloperConsole.cs`, `KrynnGame.cs` | Keys, drawing and choosing the live party |

## Command behavior and limits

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

## Offline editor

- Batch mode saves only if every command succeeds and at least one changed
  the party. Exit codes: 0 success; 1 load, command or save failure; 2 usage.
- Before every write, the slot's files (`SAVGAM{slot}.*`,
  `CHRDAT{slot}{1-8}.*`) are copied to
  `<save-directory>/.dev-backup/<yyyyMMdd-HHmmss>-<slot>/`, with a `-2`, `-3`
  suffix if that folder exists.
- `PartySaveService.Save` writes the original format when the session has
  world state (a slot loaded from `SAVGAM?.DAT`) and the modern format
  otherwise, atomically with rollback.

## In-game console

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

## Differences from the original plan

- Item ids are `max existing id + 1` instead of a shared
  `ItemInventoryService` allocator.
- The executor takes only the item catalog, an optional derived-stat
  calculator and an optional item namer; the other services are created
  inside it.
