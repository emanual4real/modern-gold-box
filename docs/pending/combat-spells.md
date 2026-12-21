# Combat spells: pending work

Related: [completed](../completed/combat-spells.md), [how casting works](../reference/combat-spells-notes.md).

Every combat-legal source spell has a combat profile (2026-12-15), so only
the leftovers below are open.

Each `- [ ]` box is one open item. `- [x]` marks a finished item kept until it
moves to the completed doc. Plain bullets under **Notes** need no work: kept
source defects, presentation the port does not model, and context.

## Every spell

- [ ] Compare combat spells with a runtime reference. Every section below rests
      on static source reading and unit tests only.

## Profile guard

- [ ] Remove the AI's skip of spells without a profile
      (`CombatEncounterCoordinator.HasCombatProfile`). No source spell needs
      the check now, and no test covers the "Combat spell profile N is
      unavailable." refusal.
- [ ] Verify targeting (`SelectCombatTargets` with `spellTbl` area and
      targeting) spell by spell.

## Cast-delay aim leftovers

Delayed spells are aimed when they resolve since 2026-12-16; see the
[completed doc](../completed/combat-spells.md#cast-delay-aim-timing-every-delayed-spell).

- [ ] PORT DEFECT: for a player cast with no delay, leaving the aim returns
      to the command menu and keeps the spell. The source is already in
      CastSpell there and asks 'Abort Spell? ' (magic.pas:982-988).
- [ ] PORT DEFECT: 'casts' (magic.pas:943-944) comes before the target pick
      in the source; the port returns it with the facing and flight, after
      the pick.
- [ ] PORT DEFECT: item and scroll casts take the cast delay too
      (`CombatSpellCommand.Queue`); UseItem casts at once
      (viewchar.pas:795-806, combatai.pas:240).
- [ ] PORT DEFECT: an item or scroll cast that miscasts (effect 74) keeps the
      charge or scroll spell, for the player and the computer. In combat the
      source uses it up: UseItem takes EndActions' True for a combat spell
      (viewchar.pas:807-825; `CombatSpellCommand.RollMiscast`).
- [ ] Give the player the ground-or-creature choice for an area of 8-14. A
      spell that `UsesGroundTarget` still gets the ground cursor only.
- [ ] Check in play: a delayed cast interrupted by a hit
      (cbtacts.pas:339-342), now more visible because the aim waits for the
      resumed turn, and the AI's choice of target at resolution.

## Dimension Door leftovers

- [ ] PORT DEFECT: after a failure the port keeps the caster on the grid at
      the rejected cell, possibly sharing cells with the blocker; the source
      takes it off the grid at the next BuildArenaArrays.
- [ ] Make the target-list 'T' path reachable. The source's AimTargetMenu
      ignores attackGate, so 'T' can still aim spell 83 at a creature; the
      port offers only the manual cursor for ground spells.

**Notes**

- Line 2141's old-cell redraw and line 2143's ScrollView are presentation
  only and are not modelled.

## Giant Strength leftovers

- [ ] Check in play: the AI's use of the item (aiPriority 2).

## Dispel Magic leftovers

- [ ] Effect 74 (EffRandomDispelMagic, effhndlr.pas:1632-1634) calls
      spellDispatch[41], but the port still runs its own two copies of the
      target pass (`CombatSpellEffectDispatcher.DispelMagic`,
      `CombatAiSpecialEffectService.ApplyDispelMagic`), without the cloud
      pass, the 'is affected' message or the one-pass-per-target loop.
- [ ] Check in play: the AI's aim (aiPriority 1, aiRadius 1).

**Notes**

- Removing an effect whose handler needs combat state beyond the character
  (for example Charm's side, effect 11) has the same gaps as every other
  removal path; they are tracked under the Charm leftovers and in
  [effects.md](../pending/effects.md). Effect 40 (the cloud) is handled.

## Haste and Slow leftovers

- [x] The round-rate path (`RateEffectService`, through
      `CombatantState.CalculateMovementRate`) records the 'ages' message when
      it marks Haste's $10 bit and ages the creature.

## Fire Shield leftovers

- [ ] PORT DEFECT: the combat flame menu starts on Hot; the source's
      highlight is the shared `horizontalChoice`, left by whatever menu ran
      last (menucore.pas MenuHorizontal).
- [ ] PORT DEFECT: a caster with quickfight 0 that reaches the handler with
      no answer flips the coin. Only the all-computer demo shell
      (`CombatScreenSession` with `automatic`) gets there; the source would
      show the menu (magic.pas:2182).
- [ ] Camp: add the 'Abort spell?' prompt (Escape leaves the flame menu and
      keeps the spell), and stop the camp running the effects' add handlers.
- [ ] Check in play the area-0 spells other than Fire Shield (Mirror Image,
      Blink, Prayer, Strength, Spiritual Hammer, Snake Charm, Minor Globe) and
      delayed AI casts in general. The area-0 aim change in
      `CombatSpellCommand.Begin`, the delayed AI cast fix and the cast-delay
      aim timing (2026-12-16) apply to every spell; only Fire Shield was
      checked end to end.

## Minor Globe pre-check on Enlarge and Reduce

- [ ] Stop the Minor Globe pre-check for Enlarge (12) and Reduce (13).
      `CombatSpellEffectDispatcher` stops every non-ResolvedSingle profile
      below spell level 4 on a Minor Globe before its handler runs. SpellEnlarge
      and SpellReduce (magic.pas:1255-1296) never run condition 9, so the
      globe does not stop them in the source. Found while fixing the camp
      handlers (2026-12-15); the camp no longer checks it.
- [ ] Check the pre-check against the source for the other profiles it
      covers.

## Sleep leftovers

- [ ] Check in play: the AI's choice of Sleep target
      (`CombatAiSpellDecisionService`, aiRadius 1) and how the sleeping effect
      53 then plays out in later turns.

## Hold leftovers

- [ ] Record the per-bolt `SoundCommand(defaultSpellSound)` (magic.pas:1148)
      as an event.
- [ ] Check in play: the AI's choice of Hold targets and how the paralysis
      effect 52 then plays out in later turns.

## Charm leftovers (Charm Person and Charm Monsters)

- [ ] Update the combatant's `Side` and `Target` when EffCharm runs anywhere
      other than the two charm casts: conditions 15 and 19, and removal by
      expiry, dispel or HP zero. A charm that ends in combat restores the
      hostile byte but leaves the combatant on the charmer's side until
      combat ends. This is the effect 11 row in [effects.md](../pending/effects.md).
- [ ] Write EffCharm's morale to the global `effectScratch.morale`
      (effhndlr.pas:854), which the movement test reads (combatai.pas:390),
      not to `Runtime.Morale`.
- [ ] Check what happens to a charmed monster or party member after combat
      (`CombatSession.EndAndCleanup`, `PostCombatResolver`) against the
      source.
- [ ] Check in play: the AI's choice of charm targets (Charm Monsters'
      weighted picks), and how a charmed party member is controlled (NPC
      $B3, quick fight).

**Notes**

- SOURCE DEFECT: Charm Monsters' charms have duration 0 and onRemove 0, so
  only post-combat cleanup ends them.

## Confusion leftovers

- [ ] Check whether the AI's aim avoids its own side (aiRadius 0).
- [ ] Re-verify effect 35's per-round behavior: the EffConfusion row
      (condition 21, `CombatConfusionEffectService`), still Partial.

**Notes**

- The list is BuildTargetList's, so it can hold the caster and its own side
  (cbtacts.pas:1201-1210). Kept as in the source.

## Fear leftovers

- [ ] Choose the creature when the spell resolves. The aimed cell for a
      creature-aimed cast is the chosen creature's cell at resolution
      (`CombatSpellEffectDispatcher.DispatchFear`), but the creature is still
      the one chosen when the cast began (`CombatSpellCommand.Begin`). In the
      source, SelectSpellTarget runs in CastSpell after the castTime 4 delay
      (magic.pas:946, cbtacts.pas:1068-1113), so the AI's AcquireTarget or the
      player's aim menu could pick another creature. This is the shared
      "target chosen at cast begin" behavior, not specific to Fear.
- [ ] Re-verify effect 111's per-round behavior (EffFear) and its removal
      (`SideEffectRemovalHandler`).

**Notes**

- SOURCE DEFECT kept (magic.pas:2160-2166): a target that fails its save but
  is kept clear of effect 111 by condition 9 (magic resistance, reflection,
  immunity, Minor Globe) prints "is Unaffected" and still runs in terror. It
  has no effect 111, so no removal ever restores its NPC byte or quick fight.
- The cone can hold the caster's own side; only the caster is left out
  (magic.pas:1118-1127). Kept as in the source.
- The cast animation toward targetX/targetY (magic.pas:950-966) is
  presentation and is not modelled.

## Fumble leftovers

- [x] ResolveSpell no longer runs condition 6 with damage 0, so Fumble's
      closing ResolveSpell draws no extra d100 (2026-12-16, with the Sticks to
      Snakes leftovers; see the
      [completed doc](../completed/combat-spells.md#sticks-to-snakes)).
- [ ] Re-verify effect 27's later behavior (EffHelpless each turn, its
      removal with onRemove 1) and effect 42's (EffSlow).
- [ ] Check in play: the AI's choice of Fumble target (aiPriority 4,
      offensive).

## Snake Charm leftovers

- [x] With damage 0 ResolveSpell skips condition 6, so a magic-resistant
      snake draws no extra d100 (2026-12-16).
- [ ] Re-verify effect 51's later behavior (EffHelpless each turn,
      effhndlr.pas:2172); the cast adds it with duration 0 and runs no
      handler.
- [ ] Check Snake Charm in play since `CombatSpellCommand.Begin` aims every
      area-0 cast (area 240 and $F is 0) at the caster, whatever creature the
      UI or AI passed, as the source does with no pick (cbtacts.pas:1131-1135;
      changed 2026-12-15).
- [ ] Check in play: the AI's use of Snake Charm (aiPriority 0, offensive 1).

## Sticks to Snakes leftovers

Finished 2026-12-16; see the
[completed doc](../completed/combat-spells.md#sticks-to-snakes). Effect 3's
later turns run at the turn start (condition 7), with their message;
ResolveSpell skips condition 6 with damage 0; the AI's choice and aim were
checked against the source.

- [ ] PORT DEFECT found on the way (not specific to 70): a player's queued
      spell (`CombatScreenSession`, combat.pas:238-242) resolves without
      `PrepareTurn`, so conditions 7 and 15 (combat.pas:200, 211) do not run
      first. Effect 3 cannot be on such a creature, but 51, 52, 53, 31, 27
      and the condition-15 effects can.

## Cause Serious Wounds leftovers

The AI's choice and aim and the cast and damage presentation were checked
against the source on 2026-12-16; see the
[completed doc](../completed/combat-spells.md#cause-serious-wounds). No open
work beyond the runtime comparison under "Every spell".

## Stinking Cloud leftovers

The corpse-cell terrain, AddEffectWithMessage's condition 9 and EffCoughing's
armor class were fixed on 2026-12-16; see the
[completed doc](../completed/combat-spells.md#stinking-cloud).

- [ ] PORT DEFECT: condition 9 in ConsiderTerrainEffects keeps no
      currentDamage and uses elementMask 0. The source reads whatever the last
      attack or spell left (fxengine.pas:355-357, effhndlr.pas:1941-1944), and
      GetCasterLevel's mage-robe adjustment is taken as 0
      (charhlp.pas:1503-1507). The move and turn-start paths take
      usingItemFlag as 0.
- [ ] PORT DEFECT: EffCoughing runs RecalcStats only in a session with an
      item catalog. Without one, a repeated cough drops the armor class again.
- [ ] Unimplemented: effect 71's "reflects the spell" message, icon flight
      and spellTargets rewrite (effhndlr.pas:1584-1592).
- [ ] Unimplemented: EffCoughing's "is coughing" on the condition-11/15 and
      dispatcher paths, and its CombatPrintCreatureInfo when the creature is
      curChar (effhndlr.pas:1032-1033).
- [ ] Check in play: the AI's aim (aiRadius 1) and whether the AI picks the
      spell.

**Notes**

- Line 1505's ScrollView and the cloud tiles' drawing are presentation and
  are not modelled.

## Fireball leftovers

- [ ] PORT DEFECT: the radius-2 list is taken from the in-play combatants
      (`CombatSession.CollectSpellTargets`), not from the arena arrays
      (pathing.pas:245-300).
- [ ] PORT DEFECT (shared): effect 78 EffThrowFireball's radius-3 list
      (cbtacts.pas:1201-1210) is also taken from the in-play combatants.
- [ ] Set `CombatSession.View3D` outside `EclCombatEventHandler`. The demo
      runner and any test session fight as a 2D map.
- [ ] Check in play: the AI's aim (aiRadius 3), its choice of the item over
      the spell, and which monsters carry effect 78.

**Notes**

- CastSpell's Fireball sound (magic.pas:950-952), line 1759's ScrollView, and
  effect 78's ScrollView, icon facings and icon flight (magic.pas:2386-2391)
  are presentation and are not modelled.

## Poison leftovers

- [x] With damage 0 ResolveSpell skips condition 6, so a target with effect
      71 no longer draws an extra reflection d10 (2026-12-16).
- [ ] Unimplemented: effect 71's 'reflects the spell' message and icon flight
      (effhndlr.pas:1584-1592). The shared condition 9 port records neither,
      for any spell. (Same work as the Stinking Cloud item.)
- [ ] PORT DEFECT (fxengine.pas:355-356): CheckSpellResistance skips the
      magic-resistance roll when the global currentDamage is above 0 and
      elementMask has no bit $08. SpellPoison does not clear currentDamage,
      so in the source an earlier attack or spell can switch off magic
      resistance against Poison. The port keeps no currentDamage and always
      rolls.
- [ ] Check in play: the AI's choice of target (aiPriority 6, offensive 1).

**Notes**

- SOURCE DEFECT kept (magic.pas:2035, effhndlr.pas:1582-1589): when effect 71
  reflects the spell, only spellTargets is rewritten. The caster's combat
  target is still the one poisoned, not the caster.
- SOURCE DEFECT kept (effhndlr.pas:1423, fxengine.pas:607): Poison Resistance
  strength is added to the ShortInt saveMod, which wraps, and the result goes
  into the Byte saveRoll. A strength that takes saveMod past 127 lowers the
  save instead of raising it (4 + 250 is -2).

## Group A leftovers

No open work beyond the runtime comparison under "Every spell".

**Notes**

- The effect handlers' own behavior (for example 21 Silence, 29 Enfeeble, 37
  Blink) belongs to their effect-handler rows and is not re-verified here.
