# Combat spells: pending work

Related: [completed](../completed/combat-spells.md), [how casting works](../reference/combat-spells-notes.md).

## Summary

| Group | Spells | Notes |
|---|---|---|
| B: cure and side-wide | (none) | Cure Blindness, Remove Curse, Dispel Magic, Haste and Slow, Fire Shield, Giant Strength **done** 2026-12-15 |
| D: area and cloud | (none) | Dimension Door (also area 8) **done** 2026-12-14, Fireball 2026-12-15, Stinking Cloud 2026-12-15; see the [Dimension Door source note](../reference/combat-spells-notes.md#source-handlers-with-empty-bodies-this-release-source-defects). |
| Have a profile but incomplete | (none) | Lightning Bolt, Javelin of Lightning, Wand of Magic Missiles and Ice Storm **done** 2026-12-15 |

## Spell profile checklist

Smallest first. This is the only list of spell-profile work;
`combat-update-plan.md` points here. Details and source lines for each group
follow in the sections below.

### Step 1: group A (one effect plus a message)

Dust of Disappearance and the Silence no-creature fallback are done
(2026-12-15); see the completed doc. Nothing is left in step 1.

### Step 2: group B (cure, remove, side-wide)

37 Cure Blindness, 43, 89, 104 Remove Curse, 41, 46 Dispel Magic,
48 Haste and 55 Slow, 85 Fire Shield and 59 Giant Strength (item) are
done (2026-12-15); see the completed doc. Nothing is left in step 2.

### Step 3: group C (several targets, special rules), one at a time

Sleep and Hold Person are the most common enemy casts; take them first,
or earlier if the step 0 AI stub hides problems in acceptance testing.
Sleep, Hold Person/Hold Monsters, Charm Person, Charm Monsters,
Confusion, Fear, Fumble, Snake Charm, Sticks to Snakes, Cause Serious
Wounds and Poison are done (2026-12-15); see the completed doc. Nothing
is left in group C.

### Step 4: group D (area, ground, cloud)

Fireball and the item Fireball (47, 64) and 34 Stinking Cloud are done
(2026-12-15); see the completed doc.

### Step 5: finish incomplete profiles

The "message only" catalog entries (5, 6, 7, 8, 11, 16, 17, 52, 53, 69,
101, 103) were checked spell by spell on 2026-12-15; see the completed doc.
Nothing is left in step 5.

## Dimension Door leftovers

Remaining:

- PORT DEFECT: after a failure the port keeps the caster on the grid at
  the rejected cell, possibly sharing cells with the blocker; the source
  takes it off the grid at the next BuildArenaArrays.
- The source's target-list 'T' (AimTargetMenu ignores attackGate) can still
  aim spell 83 at a creature; the port offers only the manual cursor for
  ground spells, so that path is not reachable.
- Line 2141's old-cell redraw and line 2143's ScrollView are presentation
  only and are not modelled.

## Giant Strength leftovers

- Static source reading and unit tests only; no runtime comparison. Not
  checked in play: the AI's use of the item (aiPriority 2).

## Dispel Magic leftovers

- The target list and the creature aimed at are taken when the cast
  begins, not after the cast delay (shared PORT DEFECT; cast time 4 and 3).
- Removing an effect whose handler needs combat state beyond the
  character (for example Charm's side, effect 11) has the same gaps as
  every other removal path; see the Charm leftovers and
  [effect-on-remove](effect-on-remove.md). Effect 40 (the cloud) is
  handled.
- Effect 74 (EffRandomDispelMagic, effhndlr.pas:1632-1634) calls
  spellDispatch[41] but still runs its own two copies of the target pass
  (`CombatSpellEffectDispatcher.DispelMagic`,
  `CombatAiSpecialEffectService.ApplyDispelMagic`), without the cloud pass,
  the 'is affected' message or the one-pass-per-target loop.
- Static source reading and unit tests only; no runtime comparison. Not
  checked in play: the AI's aim (aiPriority 1, aiRadius 1).

## Haste and Slow leftovers

- The target list is taken when the cast begins, not after the cast
  delay (shared PORT DEFECT; cast time 3).
- The round-rate path (`RateEffectService`) marks Haste's $10 bit and ages
  the creature without the 'ages' message.
- Static source reading and unit tests only; no runtime comparison.

## Fire Shield leftovers

- PORT DEFECT: the combat flame menu starts on Hot; the source's
  highlight is the shared `horizontalChoice`, left by whatever menu ran
  last (menucore.pas MenuHorizontal).
- PORT DEFECT: a caster with quickfight 0 that reaches the handler with no
  answer flips the coin. Only the all-computer demo shell
  (`CombatScreenSession` with `automatic`) gets there; the source would
  show the menu (magic.pas:2182).
- PORT DEFECT (combat.pas:238-242): only a queued Fire Shield resolves
  through `CompleteQueuedPlayerSpell`. Every other queued spell of a
  manual creature still resolves through `RunCurrentTurn`, which runs
  the computer turn's opening and SelectItemToUse first.
- Camp: no 'Abort spell?' prompt (Escape leaves the flame menu and keeps
  the spell), and the camp runs the effects' add handlers.
- The area-0 aim change in `CombatSpellCommand.Begin` and the delayed AI
  cast fix apply to every spell. Only Fire Shield was checked end to end;
  other area-0 spells (Mirror Image, Blink, Prayer, Strength, Spiritual
  Hammer, Snake Charm, Minor Globe) and delayed AI casts in general have
  not been checked in play.
- Static source reading and unit tests only; no runtime comparison.

## Minor Globe pre-check on Enlarge and Reduce

- `CombatSpellEffectDispatcher` stops every non-ResolvedSingle profile
  below spell level 4 on a Minor Globe before its handler runs, Enlarge
  (12) and Reduce (13) included. SpellEnlarge and SpellReduce
  (magic.pas:1255-1296) never run condition 9, so the globe does not stop
  them in the source. Found while fixing the camp handlers (2026-12-15);
  the camp no longer checks it. Not yet checked for the other profiles
  the pre-check covers.

## Sleep leftovers

- Sleep's targets are collected when the cast begins, not when it resolves
  (shared PORT DEFECT; cast time 1 has no delay, so it does not show here).
- Static source reading and unit tests only; no runtime comparison. Not
  checked in play: the AI's choice of Sleep target (`CombatAiSpellDecisionService`,
  aiRadius 1) and how the sleeping effect 53 then plays out in later turns.

## Hold leftovers

- The picks are made when the cast begins, not when it resolves (shared
  PORT DEFECT, `CombatSpellEffectDispatcher.DispatchEffectToTargets`). All
  three spells have a cast delay of 1, so a target downed or moved during
  the delay is still held.
- The per-bolt `SoundCommand(defaultSpellSound)` (magic.pas:1148) is not
  recorded as an event.
- Static source reading and unit tests only; no runtime comparison. Not
  checked in play: the AI's choice of Hold targets and how the paralysis
  effect 52 then plays out in later turns.

## Charm leftovers (Charm Person and Charm Monsters)

- When EffCharm runs anywhere other than the two charm casts, the
  combatant's `Side` and `Target` are not updated. That covers conditions 15
  and 19, and removal by expiry, dispel or HP zero. A charm that ends in
  combat restores the hostile byte but leaves the combatant on the
  charmer's side until combat ends. This is the effect 11 row in
  [effect-on-remove](effect-on-remove.md).
- EffCharm's morale write goes to `Runtime.Morale`, not the global
  `effectScratch.morale` (effhndlr.pas:854). That global is what the
  movement test reads (combatai.pas:390).
- Static source reading and unit tests only; no runtime comparison. Not
  checked in play: the AI's choice of charm targets (Charm Monsters'
  weighted picks), or how a charmed party member is controlled (NPC $B3,
  quick fight).
- Charm Monsters' charms have duration 0 and onRemove 0 (SOURCE DEFECT), so
  only post-combat cleanup ends them. What happens to a charmed monster or
  party member after combat (`CombatSession.EndAndCleanup`,
  `PostCombatResolver`) has not been checked against the source.

## Confusion leftovers

- PORT DEFECT (shared with every area 8-14 spell): the radius-3 target
  list is built when the cast begins (`CombatSpellCommand.Begin`), not by
  CastSpell when the spell resolves (magic.pas:946) after the castTime 4
  delay. A creature that moves into or out of the area during the delay
  is counted as it stood when the cast began.
- The list is BuildTargetList's, so it can hold the caster and its own
  side (cbtacts.pas:1201-1210). Kept as in the source; whether the AI's
  aim avoids its own side (aiRadius 0) has not been checked.
- Effect 35's per-round behavior is the EffConfusion row (condition 21,
  `CombatConfusionEffectService`), still Partial, and is not re-verified
  here.
- Static source reading and unit tests only; no runtime comparison.

## Fear leftovers

- The aimed cell for a creature-aimed cast is the chosen creature's cell
  when the spell resolves (`CombatSpellEffectDispatcher.DispatchFear`).
  The creature itself is still the one chosen when the cast began
  (`CombatSpellCommand.Begin`). In the source, SelectSpellTarget runs in
  CastSpell after the castTime 4 delay (magic.pas:946, cbtacts.pas:1068-1113),
  so the AI's AcquireTarget or the player's aim menu could pick another
  creature. This is the shared "target chosen at cast begin" behavior,
  not specific to Fear.
- SOURCE DEFECT kept (magic.pas:2160-2166): a target that fails its save
  but is kept clear of effect 111 by condition 9 (magic resistance,
  reflection, immunity, Minor Globe) prints "is Unaffected" and still
  runs in terror. It has no effect 111, so no removal ever restores its
  NPC byte or quick fight.
- The cone can hold the caster's own side; only the caster is left out
  (magic.pas:1118-1127). Kept as in the source.
- Effect 111's per-round behavior (EffFear) and its removal
  (`SideEffectRemovalHandler`) are not re-verified here.
- Cast animation toward targetX/targetY (magic.pas:950-966) is
  presentation and not modelled here.
- Static source reading and unit tests only; no runtime comparison.

## Fumble leftovers

- PORT DEFECT (shared): the pick is made when the cast begins
  (`CombatSpellCommand.Begin`), not by CastSpell when the spell resolves
  (magic.pas:946) after the castTime 4 delay.
- PORT DEFECT (shared with every ResolveSpell caller): with damage 0 the
  port still runs condition 6 (`CombatIncomingDamageEffectService.Apply`:
  magic-resistance d100, reflection, effect 59). ResolveSpell calls
  InflictNonWeaponDamage, and so condition 6, only when damage is above 0
  (magic.pas:866-867). Against a magic-resistant target, Fumble's closing
  ResolveSpell draws an extra d100 and can be resisted twice. This came in
  with condition 6 (commit 39873f82) and has not been changed here.
- Effect 27's later behavior (EffHelpless each turn, its removal with
  onRemove 1) and effect 42's (EffSlow) are not re-verified here.
- Static source reading and unit tests only; no runtime comparison. The
  AI's choice of Fumble target (aiPriority 4, offensive) has not been
  checked in play.

## Snake Charm leftovers

- PORT DEFECT (shared with every ResolveSpell caller): with damage 0 the
  port still runs condition 6, so a magic-resistant snake draws an extra
  d100 (see [Fumble leftovers](#fumble-leftovers)).
- Effect 51's later behavior (EffHelpless each turn, effhndlr.pas:2172)
  is not re-verified here; the cast adds it with duration 0 and runs no
  handler.
- Since 2026-12-15 `CombatSpellCommand.Begin` aims every area-0 cast
  (area 240 and $F is 0) at the caster, whatever creature the UI or AI
  passed, as the source does with no pick (cbtacts.pas:1131-1135). Snake
  Charm itself has not been checked in play since that change.
- Static source reading and unit tests only; no runtime comparison. The
  AI's use of Snake Charm (aiPriority 0, offensive 1) has not been
  checked in play.

## Sticks to Snakes leftovers

- PORT DEFECT (shared with every ResolveSpell caller): with damage 0 the
  port still runs condition 6, so a magic-resistant target draws an extra
  d100 (see [Fumble leftovers](#fumble-leftovers)).
- Unimplemented: on the round-setup path (`CombatSession.ApplySticksToSnakes`)
  EffSticksToSnakes's 'is fighting with snakes' message
  (effhndlr.pas:777-778) is still not recorded; the cast path records it.
- Effect 3's later turns (EffSticksToSnakes at round setup) are covered by
  `CombatSessionTests` and are not re-verified here.
- Static source reading and unit tests only; no runtime comparison. The
  AI's choice of target (aiPriority 4, offensive 1) has not been checked
  in play.

## Cause Serious Wounds leftovers

- Static source reading and unit tests only; no runtime comparison. The
  AI's choice of target (aiPriority 3, offensive 1) has not been checked
  in play.
- The cast animation and the damage presentation for the hit are not
  re-verified here.

## Stinking Cloud leftovers

- PORT DEFECT (shared): the aimed creature (no ground pick, as for a
  computer caster) is chosen when the cast begins
  (`CombatSpellCommand.Begin`), not in CastSpell after the cast delay
  (magic.pas:946, cbtacts.pas:1068-1113).
- PORT DEFECT: a corpse cell under a cloud saves Corpse, not the downed
  creature's own terrain (magic.pas:1493-1498), so a cloud that clears
  after the body is gone puts the corpse overlay back
  (`CombatTerrainState.CreateStinkingCloud`).
- `ConsiderTerrainEffects` (`CombatTerrainEffectService`) now prints
  "starts to cough", "chokes and gags from nausea" and EffCoughing's
  "is coughing". Unimplemented there: AddEffectWithMessage's condition 9
  and "is Unaffected" (fxengine.pas:1042-1044), and EffCoughing's AC rule
  (drop 2 above 52, else 50; effhndlr.pas:1027-1031), which
  `CombatEffectLifecycleService` sets straight to 50.
- Line 1505's ScrollView and the cloud tiles' drawing are presentation and
  are not modelled.
- Not checked: the AI's aim (aiRadius 1) and whether the AI picks the
  spell in play. Static source reading and unit tests only; no runtime
  comparison.

## Fireball leftovers

- PORT DEFECT (shared): the aimed creature is chosen when the cast
  begins, and on a 3D map the radius-3 list is built then too
  (`CombatSpellCommand.Begin`). The source does both in CastSpell after
  the cast delay (magic.pas:946, cbtacts.pas:1068-1113, 1201-1210). Only
  47 has a delay (cast time 3).
- PORT DEFECT: the radius-2 list is taken from the in-play combatants
  (`CombatSession.CollectSpellTargets`), not from the arena arrays
  (pathing.pas:245-300).
- `CombatSession.View3D` is set only by `EclCombatEventHandler`. The demo
  runner and any test session fight as a 2D map.
- CastSpell's Fireball sound (magic.pas:950-952) and line 1759's
  ScrollView are presentation and are not modelled.
- Effect 78 EffThrowFireball (magic.pas:2374-2394,
  `CombatAiSpecialEffectService.ApplyFireball`) is a separate routine and
  still Partial; it does not use this handler.
- Static source reading and unit tests only; no runtime comparison. The
  AI's aim (aiRadius 3) and its choice of the item over the spell have
  not been checked in play.

## Poison leftovers

- SOURCE DEFECT kept (magic.pas:2035, effhndlr.pas:1582-1589): when
  effect 71 reflects the spell, only spellTargets is rewritten. The
  caster's combat target is still the one poisoned, not the caster.
- Unimplemented: effect 71's 'reflects the spell' message and icon flight
  (effhndlr.pas:1584-1592). The shared condition 9 port records neither,
  for any spell.
- PORT DEFECT (fxengine.pas:355-356): CheckSpellResistance skips the
  magic-resistance roll when the global currentDamage is above 0 and
  elementMask has no bit $08. SpellPoison does not clear currentDamage,
  so in the source an earlier attack or spell can switch off magic
  resistance against Poison. The port keeps no currentDamage and always
  rolls.
- PORT DEFECT (shared with every ResolveSpell caller): with damage 0 the
  port still runs condition 6. Here nothing is pending, so there is no
  extra d100, but a target with effect 71 draws an extra reflection d10.
- PORT DEFECT (shared): the pick is made when the cast begins, not after
  the castTime 7 delay. The combat target the handler reads is the one
  set at cast begin.
- SOURCE DEFECT kept (effhndlr.pas:1423, fxengine.pas:607): Poison
  Resistance strength is added to the ShortInt saveMod, which wraps, and
  the result goes into the Byte saveRoll. A strength that takes saveMod
  past 127 lowers the save instead of raising it (4 + 250 is -2).
- Static source reading and unit tests only; no runtime comparison. The
  AI's choice of target (aiPriority 6, offensive 1) has not been checked
  in play.

## Group A leftovers

Remaining:

- Camp Spiritual Hammer was fixed on 2026-12-13. It now adds effect 23 at
  caster-level strength with onRemove 1, so the hammer goes when the effect
  expires. It also prints "is Unaffected" through a Minor Globe and
  "Gains an item" (`CampCastCommandTests`). Before, it used strength 0 and
  onRemove 0.
- The effect handlers' own behavior (for example 21 Silence, 29 Enfeeble, 37
  Blink) belongs to their effect-handler rows and is not re-verified here.
- Static source reading and unit tests only; no runtime comparison.

## Combat-legal spells with no combat profile (cannot be cast)

`combatOk` 1 = combat only, 2 = both. Grouped by what the source handler does.

Every combat-legal spell now has a profile (59 Giant Strength was the
last, 2026-12-15). The "Combat spell profile N is unavailable." refusal
in `CombatSpellCatalog` is no longer reachable with a source spell, and
no test covers it any more.

### B. Cure, remove and side-wide handlers

All done; see the completed doc.

### D. Area, ground and cloud spells

All done; see the completed doc.

## In the catalog but still Partial

From `pascal-routine-mapping.csv`: Dimension Door (see its leftovers).

## Confidence and unknowns

- Static source reading only; no runtime comparison yet.
- Group membership is from the handler body; targeting (`SelectCombatTargets`
  with `spellTbl` area/targeting) still has to be checked per spell.
- The spell-definition IDs 57-65 and 95-99 (item spells) were not parsed by
  the survey script; their rows come from the dispatch table only.
