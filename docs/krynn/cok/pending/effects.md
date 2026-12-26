# Effects: pending work

Related: [completed](../completed/effects.md), [notes and catalog](../reference/effects-notes.md).

Status of `effhndlr.pas` and of the effect removal (`OnRemove`) handlers.
Status values are defined in [PLAN.md](../../../PLAN.md#status-values).
Routine-level status, tests and source lines are in the
[routine mapping](../pascal-routine-mapping.csv), including the handlers already
**Implemented**. No row is **Verified**.

## State after the combat rewrite (reconciled 2026-12-26)

In a fight every condition and removal runs on `ChampionsEffectEngine`: the
shared handlers in `Krynn.Core/Combat/Effects` and CoK's own in
`ChampionsOfKrynn.Core/Combat/Effects`. Camp and other noncombat paths still use
`EffectHandlerDispatcher`, `EffectModifierService`, `CampSession` and the related
services.

The old per-handler "Missing" table described the removed combat services and
is gone. The [routine mapping](../pascal-routine-mapping.csv) still marks 67
`effhndlr.pas` routines **Partial**, and many of their notes predate the move.
They have not been compared with the Pascal again, so the list below is only
what the code marks.

## Open in a fight

- [ ] Reflected spell: no flight on screen; it ends at the caster (effect 71).
- [ ] No view centring on a revived creature (effects 13, 32, 76).
- [ ] No pause after the confusion messages; no info redraw for a coughing
      creature.
- [ ] PORT DEFECT: damage with no element is worded with mask 0, where the
      source keeps the last writer's (`ChampionsDamageEffects.cs`, effects 60,
      66).
- [ ] PORT DEFECT: rolls made by scripts outside a fight ignore effect 47 and
      never see invisible creatures (`ScriptAttackRoll.cs`).
- [ ] Refresh the `effhndlr.pas` rows of the routine mapping against the shared
      handlers.

## Open outside a fight

- [ ] Camp-clock removal of effects 15, 22, 34, 43, 44, 62 and 80: other removal
      callers, full dispatch order and messages (`CampSession`).
- [ ] Effects 12 and 38 (Strength bonus): complete application and removal.
- [ ] Effect 108 (Lasting Invisibility): full renewal and removal.
