# Combat: scope and source evidence

Related: [pending](../pending/combat.md), [completed](../completed/combat.md), [update plan](../pending/combat-update-plan.md).

## Scope

This document tracks the headless combat slice derived from
`combat.pas`, `combatst.pas`, `cbtacts.pas`, `combatai.pas`, `fxengine.pas`,
`pathing.pas`, and `charhlp.pas`.

The current slice owns deterministic state transitions and returns command
results. Rendering, sound, the remaining AI adapters, ECL encounter inputs,
and broad effect dispatch remain adapter or future-core concerns.

## Evidence

Primary source evidence:

- `combat.pas`: round order, side/round-limit completion, end-of-round dying,
  and attack-budget refresh after view/use-item actions.
- `combatst.pas`: transient combat-record initialization.
- `cbtacts.pas`: movement costs, attacks, sweep target selection and per-target
  attack setup, flanking, opportunity/backstab rules, and hostile HP percentage
  calculation.
- `combat.pas` and `combatai.pas`: sweep-before-ordinary-attack call order for
  player movement attacks and AI attacks.
- `charhlp.pas`: weapon adjustment reads the equipped item in slot zero.
- `combatst.pas` and `combat.pas`: hostile HP percentage setup and round
  refresh call sites.
- `fxengine.pas` and `effhndlr.pas`: target-veto condition dispatch and
  Invisibility/Blink handler behavior.
- `fxengine.pas`: attack rolls, hit/damage thresholds, and HP-zero effect list.
- `postcbt.pas` and `gdconsts.pas`: party-member-only post-combat effect list.
- `pathing.pas`: direction cones, target filtering, and line/terrain concepts.

The encounter acceptance test is synthetic and contains no original game data.
