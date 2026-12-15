# Developer tools: pending work

Related: [completed](../completed/developer-tools.md),
[notes](../reference/developer-tools-notes.md),
[user guide](../user/developer.md).

The three planned slices are done: shared command layer, offline save editor
and in-game console. These follow-ups are not started.

| Item | Status | Notes |
|---|---|---|
| Console in combat, shops and post-combat | Not started | The console opens there, but every command replies that it is not available. Combatants and staged screens copy character state, so changes need to reach both the copy and the party |
| `effect add` / `effect remove` | Not started | No command changes spell effects yet; `show` lists them |
| Free-training toggle | Not started | The source's other developer option (chargen.pas:238), gated by cmpStr |
| Scrolls, wands and other multi-part magic items | Not started | `give` sets charges, effect and special, but names items by their own type name only. Names like "Wand of Fireballs" need the name-part layout of real treasure |
| Slot and known-spell checks for `memorize` | Not started | `memorize` ignores spell slots per level and whether the spell is known; decide whether a strict mode is wanted |
