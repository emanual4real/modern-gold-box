# Combat spells: pending work

Related: [completed](../completed/combat-spells.md), [how casting works](../reference/combat-spells-notes.md).

Reconciled with the shared combat code on 2026-12-26. CoK casts through
`CombatSpellActions`, `SpellCaster` (`Krynn.Core.Combat.Spells`) and
`ChampionsSpellCaster`. Items that described the removed CoK combat classes
were checked against the shared code; the results are under
[Closed by the rewrite](#closed-by-the-rewrite). The completed doc still names
the old classes, as history.

Each `- [ ]` box is one open item. Checks in play are acceptance testing and are
listed separately.

## Open

- [ ] 'casts a spell' prints after the targets are picked; CoK prints it before
      (magic.pas:943-944; `SpellCaster.CastSpell`). No comment marks this.
- [ ] A computer creature's item cast that miscasts (effect 74) keeps the
      charge or scroll spell; the source spends it (`CombatSpellActions.UseItem`,
      viewchar.pas:807-825). The player's item cast spends it.
- [ ] The combat Fire Shield menu starts on a fixed word; the source's highlight
      is whatever the last horizontal menu left (`CombatControl`).

## Dimension Door leftovers

No open work. A failed teleport now takes the caster off the grid, as the
source does (`CombatMap.IsValidCreatureLoc`).

## Sleep leftovers

No code work open.

## Hold leftovers

No code work open. Each further bolt has its own flight and sound.

## Charm leftovers (Charm Person and Charm Monsters)

No code work open. The shared `EffCharm` handler changes and restores the side,
sets morale, and runs wherever the effect runs (`StatusEffects.Charm`). The
end of a fight follows `CombatLoop.DoneCleanup`.

## Confusion leftovers

No code work open.

## Fear leftovers

No code work open. A delayed cast now picks its target when it resolves
(`CombatSpellActions.CastBegun`).

## Fumble leftovers

No code work open.

## Snake Charm leftovers

No code work open.

## Sticks to Snakes leftovers

No code work open. A queued spell now resolves after the turn-start and
action-start conditions (`CombatLoop.CreatureAction`).

## Cast-delay aim leftovers

Delayed spells are aimed when they resolve. The open items are the message
order and the computer's miscast, under [Open](#open).

## Cause Serious Wounds leftovers

No code work open.

## Stinking Cloud leftovers

No code work open. The reflected spell's flight is in [combat.md](./combat.md).

## Fireball leftovers

No code work open. Both radius lists come from the arena.

## Poison leftovers

No code work open.

- SOURCE DEFECT kept (magic.pas:2035, effhndlr.pas:1582-1589): a reflected
  spell rewrites only the spell's target list, so the caster's combat target is
  still the creature poisoned.
- SOURCE DEFECT kept (effhndlr.pas:1423, fxengine.pas:607): a large Poison
  Resistance strength wraps the ShortInt save modifier and lowers the save.

## Checks in play (acceptance testing)

- Compare combat spells with a runtime reference; every spell rests on source
  reading and unit tests.
- A delayed cast interrupted by a hit.
- The computer's aim and choice for Sleep, Hold, Charm, Confusion, Fumble,
  Snake Charm, Fireball, Stinking Cloud, Poison, Dispel Magic and Giant Strength.
- Later turns of effects 27, 42, 51, 52, 53 and 111.
- The area-0 spells (Mirror Image, Blink, Prayer, Strength, Spiritual Hammer,
  Snake Charm, Minor Globe) and delayed computer casts.

## Closed by the rewrite

| Old item | Now |
|---|---|
| AI skips spells without a profile | The profile check is gone |
| No 'Abort Spell?' for an abandoned aim | Asked (`CastStatus.NeedAbort`) |
| Item and scroll casts take the cast delay | They cast at once |
| Player's miscast item keeps the charge | Spent (`ChampionsManualActions.UseItem`) |
| No ground-or-creature choice for area spells | `SpellAim` lists creatures and has the manual cursor |
| Effect 74 ran a partial Dispel Magic | Runs `SpellDispelMagic` (its aim is a `PORT DEFECT`, `ChampionsSpellCaster.Monsters.cs`) |
| Fire Shield coin flip for a demo caster | The all-computer shell is gone |
| Minor Globe stopped Enlarge and Reduce | Only condition 9 applies the globe |
| Fireball radius from in-play combatants, `View3D` unset | The list comes from the arena; the encounter sets `InDungeon` |
| Stinking Cloud condition 9 state, coughing without a catalog, 'is coughing' | Shared engine state, encounter always has items, shared handler |
| Effect 71 'reflects the spell' message | Printed; the flight is still not shown (see [combat.md](./combat.md)) |
| Magic resistance ignored the damage left by the last attack | `EffectEngine.CheckSpellResistance` reads it |
| Neutralize Poison left a second effect 15 | Removes both, as the source |
