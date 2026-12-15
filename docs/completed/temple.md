# Temple: completed work

Related: [pending](../pending/temple.md), [notes and defects](../reference/temple-notes.md).

## Implemented behavior

| Behavior | C# owner | Status | Evidence/tests |
|---|---|---|---|
| Blindness cure | `TempleService` | Implemented | `temple.pas:82-98`; effect present/absent cases |
| Raise Dead | `TempleService` | Implemented | `temple.pas:193-258`; tests cover valid raise, Constitution/max-HP loss, and the restricted-elf confirmation/payment no-op |
| Neutralize Poison | `TempleService` | Implemented | `temple.pas:264-291`; poison removal and revival state are tested |
| Stone to Flesh | `TempleService` | Implemented | `temple.pas:330-352`; status, in-play, and HP restoration are tested |
| Heal menu and prompts | `TempleHealSession` | Implemented | `temple.pas:36-79, 355-409`; `TempleHealSessionTests`. Cure effects stay Partial as listed above |
| ECL COMBAT temple route | `ExplorationSession.TempleRequested/BeginTemple/CompleteTemple`, `KrynnGame` | Implemented | `eclvm.pas:920, 937-952, 995-1000`; `ExplorationTempleTests` |
