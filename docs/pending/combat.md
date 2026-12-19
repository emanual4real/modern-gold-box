# Combat: pending work

Related: [completed](../completed/combat.md), [notes](../reference/combat-notes.md), [update plan](combat-update-plan.md).

Each `- [ ]` box is one open item. `- [x]` marks a part that is done and is
kept for context until it moves to the completed doc. Plain bullets need no
work: items tracked in another document, and context. The tables describe
what exists; their open parts are the boxes under them.

## Partially implemented

| Area | C# owner | Status | Scope |
|---|---|---|---|
| Combat record initialization | `CombatSession.Start` / `CombatantState.ClearTransientState` | Partial | Combat-local state is zeroed; source stat recalculation and map-derived facing remain composition responsibilities |
| Base arena terrain state | `CombatArenaState` / `SourceCombatTerrainCatalog` | Partial | Bounded 50×25 raw terrain storage, byte round trip, and all 65 source terrain movement/clearance/blocking/tile rows are ported; procedural dungeon/wilderness generation and production tile/resource loading remain |
| Wilderness arena generation | `WildernessArenaGenerator` | Partial | All 32 terrain classes plus river, tree, scatter, and final build ordering are source-derived; production zone selection, map persistence, and tile/resource loading remain |
| Dungeon arena generation | `DungeonArenaGenerator` / `GeoDungeonArenaSource` | Partial | Source 13×5 skewed wall/floor/corner/event generation consumes production GEO-compatible wall, barrier, and event planes; live exploration/ECL ownership, tile loading, and reference observation remain |
| Encounter placement | `CombatPlacementService` | Partial | Source 11×6 team bands, ring quadrant traversal, skewed origins, icon footprints, occupied-cell rejection against creatures on the arena, passability, wall-passage transitions, and Removed creatures put out of play are ported; corpse/downed handling and production ECL composition remain |
| Creature grid | `CombatCreatureGrid` / `CombatSession.ProbeDirection` | Partial | cbtmap.pas BuildArenaArrays/GetArenaContents/ProbeDirection: footprint occupancy in slot order, in-play or pending-Exploded membership, shifted-footprint probes with off-arena, impassable, costliest-tile, cloud and acid results; shared by player and AI movement, placement, revive fit checks, lightning and aim. Raw overlay terrain IDs and the IsValidCreatureLoc moving branch are Partial; see the [update plan](./combat-update-plan.md) |
| Sweep attacks | `CombatSweepRules` / `CombatAttackCommand` / `CombatEncounterCoordinator` / `CombatScreenSession` | Partial | Source-ordered adjacent enemy list and configured-weapon sweep execution before AI and manual (MoveMenu bump, Aim, confirmed hostile-turned ally) melee attacks; one attack per selected low-level target and action completion; "sweeps" and per-target attack lines presented; launcher and no-weapon sweeps use the current damage profile (a runtime profile with no damage rolls does not sweep, PORT DEFECT); a taunted sweeper's list puts the yell target first before the defender swap (CountTargets, `charhlp.pas:1406-1419`) |
| Opportunity attacks | `CombatMoveCommand` / `CombatAttackCommand` | Partial | Adjacency/front-arc checks, ranged throwable-weapon eligibility, target vetoes, selected-then-lower attack-phase consumption, stop-on-defeat behavior, target preservation, and action cleanup; production item/catalog provisioning and AI weapon selection remain deferred |
| Turn undead and flee | `CombatTurnUndeadCommand` / `CombatFleeCommand` | Partial | Highest-level targeting, source turn table, turn/destroy, affected counts, movement comparison, tie roll, Running status. The turn undead target scroll, and counting flee targets through BuildTargetList, remain |
| Saving throws and spell effects | `SavingThrowService` / `CombatSpellEffectDispatcher` | Partial | Natural 1/20, persisted save tables/bonus, healing/damage/timed-effect dispatch, save-negation |
| Safe effect handlers | `CombatSpellEffectDispatcher` | Partial | Explicit registry for portable timed/status/poison handlers, including Coughing action veto and AC floor; unknown IDs fail clearly |
| Active effect modifiers | `EffectModifierService` / `RateEffectService` / `ElementVulnerabilityService` | Partial | Attack roll, AC, saves, weapon damage, condition-18 Haste/Slow rates and one-time aging, and condition-20 failed-save elemental damage with Byte wrap; supported duplicate IDs apply once as in the source dispatcher |
| Morale | `CombatMoralePolicy` / `CombatEffectConditionService` / `CombatAiTurn` / `CombatEncounterCoordinator` | Partial | Once per computer turn (combatai.pas:85-90): PC immunity, turned flight with "is forced to flee", own/group HP checks, and condition-17 Bless/Curse/Charm effects in first-match source order; flight in panic ("flees in panic", effects 74/75 dropped), surrender through PutOutOfPlayWithStatus ("Surrenders"), or fighting on when neither applies; hostile HP percentage refreshes from live combat state using source Word arithmetic and 5% flooring. Zone movement modifier and reference comparison remain |
| Headless AI/presentation | `CombatAiPolicy` / `CombatAiTurn` / `CombatAiKeystrokeService` / `CombatComputerViewRules` | Partial | Intent selection, source item/spell/equipment priority services, random two-pass target acquisition, condition-14 effects, the once-per-turn CombatAiControl opening (CheckKeystroke, approach pattern, morale), CheckKeystroke takeover at the source call sites with computer turns paced one pass at a time, AI ScrollView rules, the AI move line, bandaging, finish-round behavior, unarmored-Mage/NPC advance gates, and deterministic attack/round/end text; scroll reliability, taunt-yell selection and reference capture remain |
| Encounter coordinator | `CombatEncounterCoordinator` | Partial, headless | Repeats up to 20 source move/attack policy passes per turn, tracks reversal/stuck state, dispatches item/spell/equipment/move/attack/ranged/turn/flee actions, and can walk fleeing creatures to the arena edge when `PartyFacing` is supplied; pure-missile edge cases and UI/runtime adapters remain |
| Condition dispatch | `CombatEffectConditionService` / `CombatSession` | Partial | Exact 0–24 table is represented; every nonempty family is wired and conditions 0/22/23 are explicit no-ops. Condition 14 now uses the ported `CollectConeTargets` geometry through a headless aim context; original cursor selection, shared scratch, animation, and reference-runtime verification remain adapter work. |
| Terrain effects | `CombatTerrainEffectService` | Partial | Movement and round-end footprint probes apply source cloud saves/coughing/helpless and acid 1d6 damage through combat state; cloud-owner lookup and original messages remain |
| Combat completion cleanup | `CombatSession.EndAndCleanup` | Partial | Clears cloud/acid runtime state, applies Charm's source end-state, removes HP-zero effects for every combatant, restores disarmed weapons, and clears transient action state; renderer/palette/menu lifecycle remains |
| Surprise and mapped runtime state | `CombatSession` / `CombatantState` | Partial | Source side bits (enemy 1, player 2), first-round surprise, runtime movement/AC/THAC0/attack/sweep/undead fields, and stinking-cloud casting veto across source icon footprints; arena terrain data and terrain-effect setup remain composition responsibilities |
| Hit-point-zero cleanup | `Character.RemoveHitPointZeroEffects` / `CombatHitPointZeroEffectService` / `CombatDownedBody` | Partial | Source list of 16 effects, removal callbacks, and condition-13 handlers run across combat damage. Revive/Transform validate footprint occupancy/passability; every CreatureDowned caller runs `CombatSession.CreatureDowned`, which records a `CombatCreatureDownedEvent`; party members get a body over the underlying terrain and Corpse unless covered by a stinking cloud. The source's duplicate check is a SOURCE DEFECT (uninitialized index), so a repeated down records a second body; the port's resolve path skips creatures already off the arena. MonoGame keeps the icon until the skull step, flashes the skull per footprint tile over the pre-corpse terrain, then draws the corpse |
| Post-combat cleanup | `Character.RemovePostCombatEffects` / `CombatSession.EndAndCleanup` | Partial | Source list of 11 effects is removed through the shared OnRemove dispatcher and combat lifecycle adapter; noncombat callers and team-list synchronization remain |
| Post-combat party resolution | `PostCombatResolver` | Partial | Source-derived flee detection, victory/defeat checks, Running/Dying/Unconscious restoration, revive-zone behavior, and abandonment/destruction removal; effect cleanup remains incomplete |
| Combat lifecycle | `CombatSession` | Partial | Start, initiative order, turns, rounds, outcomes and cleanup. `combat.EndOfRound` and `combatst.CombatStart` are Partial |
| Movement | `CombatMoveCommand` | Partial | Terrain and diagonal cost, opportunity and guard attacks. `cbtacts.CombatMoveCreature` and `combat.MoveMenu` are Partial |
| Basic attacks | `CombatAttackCommand` | Partial | Hit comparison, damage, status changes, attack phases and facing. `cbtacts.MakeAttack` and `RollAttacks` are Partial; zone THAC0 is unimplemented |
| Weapons | `CombatWeaponCatalog` / `CombatSession` | Partial | Readied-weapon lookup and ammunition refresh, injected. Unarmed creatures share one catalog profile (PORT DEFECT) |
| Ranged attacks | `CombatRangedAttackCommand` | Partial | Line of sight, range bands, attack counts and ammunition. Carries PORT DEFECTs from `cbtacts.MakeAttack` |
| Combat spell queue | `CombatSpellCommand` | Partial | Checks, casting delay, completion and interruption. See the cast-delay leftovers in [combat-spells.md](./combat-spells.md) |

Open parts of the table:

- [ ] Combat record initialization: source stat recalculation and
      map-derived facing.
- [ ] Wilderness arena generation: production zone selection.
- [ ] Dungeon arena generation: live exploration/ECL ownership and reference
      observation.
- [ ] Encounter placement: corpse/downed handling and production ECL
      composition.
- [ ] PORT DEFECT: a runtime weapon profile with no damage rolls does not
      sweep (`CombatSweepRules`).
- [ ] Opportunity attacks: production item/catalog provisioning and AI weapon
      selection.
- [ ] Morale: zone movement modifier and reference comparison.
- [ ] Condition dispatch: original cursor selection, shared scratch,
      animation and reference-runtime verification for condition 14.
- [ ] Terrain effects: cloud-owner lookup and original messages.
- [ ] Combat completion cleanup: renderer, palette and menu lifecycle.
- [ ] Surprise and mapped runtime state: arena terrain data and
      terrain-effect setup.
- [ ] Post-combat cleanup: noncombat callers and team-list synchronization.
- [ ] Post-combat party resolution: complete effect cleanup.
- [ ] Basic attacks: zone THAC0 (Unimplemented).
- Arena terrain, tile and resource loading, and map persistence are one box
  under "Deferred".
- The creature grid's raw overlay terrain IDs and IsValidCreatureLoc moving
  branch, turn undead's target scroll, counting flee targets through
  BuildTargetList, and `EndOfRound` are boxes in the
  [update plan](./combat-update-plan.md).
- The AI's scroll reliability, taunt-yell selection, pure-missile edge cases
  and runtime adapters are the first box under "Deferred".
- The spell queue's leftovers are in [combat-spells.md](./combat-spells.md);
  `CombatStart` is in [encounter-setup.md](./encounter-setup.md).

## Stubbed prerequisites and unverified behavior

Each box below is one open item. `[x]` marks a part that is done and is kept
only for context.

### Removal callbacks

- [x] Charm removal in combat moves `CombatantState.Side` to the restored
      hostile byte (`CombatEffectLifecycleService.ApplyExpired` and
      `ApplyRemoval`; effhndlr.pas:835-843). Team counts are live, so they
      follow `Side`. PORT DEFECT: like the source, removal does not clear
      the combat target.
- [x] Confused Berserk removal in combat moves `Side` the same way
      (effhndlr.pas:2011-2014: hostile is set to the node's strength).
- [x] Conditions 15 and 19 run EffCharm through
      `CombatEffectLifecycleService.RunCharmHandler`, shared with the spell
      dispatch: the first call on a node clears `Target` and moves `Side`
      (effhndlr.pas:835-856). Condition 17 (morale) does the same through the
      combatant overload of `CombatEffectConditionService.ApplyMoraleCondition`
      (`CombatMoralePolicy`, `CombatAiPolicy`); the character-only overload
      remains for callers outside combat.
- [x] Audit of the explicit removal callers (2026-12-17). Removals that run
      the combat adapter (`CombatEffectLifecycleService.ApplyRemoval`): timed
      expiry, HP-zero cleanup (damage, `KillCreature`,
      `PutOutOfPlayWithStatus`), post-combat cleanup, and the dispel and cure
      spells (`RemoveEffectInCombat`, the opposing-effect cure). Plain
      `Character.RemoveEffect` calls in combat that skip it need none: the
      effects they remove (Invisibility, Slowed 42, Blind 33, Confusion 35,
      Feebleminded 68, poison 55/22/15, 4, 48, 57, Animated, Immolate, 74/75,
      78, 76) have no combat adapter. Two cases are left as they are:
      `CombatSession.EndAndCleanup` runs `RemoveHitPointZeroEffects` with no
      adapter, because combat is over and the transient state is cleared
      anyway; Cure Disease removes Helpless (31) with a plain removal,
      skipping the `EndActions` adapter (magic.pas:1583-1586,
      effhndlr.pas:734-740), but its target is the caster and a helpless
      creature cannot cast, so the path is unreachable.
- [x] Verified the combat poison removals (2026-12-17). Neutralize Poison
      (magic.pas:2005-2025) removes 55, 22 and 15 under effectBusy: 55's
      handler is empty (effhndlr.pas:1324); 22's (924-934) ignores `removed`
      but finds 55 already gone, so no one dies, and removes the first 15;
      15's (879-888) ignores `removed` but `AddEffectIfNoLock` fails under
      the lock. The port matches, except when the target has two effect 15
      nodes: the source removes both (the 22 handler's and line 2018's), the
      port one. Slow Poison (1374-1388) adds 22 and 15 and removes nothing.
- [ ] PORT DEFECT: Neutralize Poison removes only one of a target's two
      effect 15 nodes; the source removes both, the 22 handler's and line
      2018's (`DispatchNeutralizePoison`).
- [ ] Unimplemented: timed expiry in combat of effect 15 (re-adds itself and
      deals 1 damage) and of 22 (kills a still-poisoned creature) runs no
      handler (`CombatEffectLifecycleService.ApplyExpired`; only the camp
      does, `CampSession.cs:323-330`).
- [x] End-actions removal handlers (effects 27, 31, 51, 52, 53, 106;
      effhndlr.pas:734-740, 1989-1995) end the combatant's actions on every
      combat removal path: HP-zero cleanup, timed expiry, post-combat
      cleanup, and the dispel and cure spells
      (`CombatEffectLifecycleService.ApplyRemoval`; see the removal audit
      above). Outside combat (camp death, camp dispel, temple, developer
      removal) `CharHlp.EndActions` writes through a nil or stale
      `combatAddr` (charhlp.pas:1440-1443, SOURCE DEFECT), so the port runs
      no combatant step there.
- [ ] PORT DEFECT: the noncombat end-actions removals above still report
      `HandlerIncomplete`, because `RemovalNeedsOuterLayer` flags the ids.
- [x] Silence (effect 21; effhndlr.pas:916-922) clears item-use and casting
      flags and prints 'is silenced' (pause) only while item use is still
      allowed, on every combat path that runs the combat adapter (condition
      15, HP-zero, timed expiry, dispel and cure). The handler ignores
      `removed`, so a removal prints and clears too. Combatants route the
      message through `CombatantState.EventSink`, set by `CombatSession`.
      Applying the spell runs no handler in the source (`AddEffect`,
      fxengine.pas:637-655), so none runs in the port. Outside combat
      (camp, temple) the handler writes through a nil or stale `combatAddr`
      (SOURCE DEFECT, see End-actions above) and the port runs nothing.
- [x] Fear (effect 111; effhndlr.pas:2037-2046) acts only on removal: an
      NPC `$B3` returns to 0 with quick-fight 0 (`SideEffectRemovalHandler`),
      and the combatant's turned flag clears
      (`CombatEffectLifecycleService.ApplyRemoval`). Runs on HP-zero cleanup,
      timed expiry, and dispel/cure, only for a node with onRemove set.
      Application has no handler work in the source; the spells that cause
      fear set turned, target, quick-fight and NPC themselves. Outside
      combat the turned write goes through a nil or stale `combatAddr`
      (SOURCE DEFECT, see End-actions above); the NPC half still runs.
- [x] Item-unready removal handlers of every flagged effect run in combat
      (`CombatSession.ApplyItemRemovalOuterLayer`). Camp and post-combat
      views do not run them; see [character-items](character-items.md).

### Effect modifiers

- [ ] Saving throws apply the full source condition-12 list in source order
      (`fxengine.pas:429-436`) but omit handler damage side effects and
      robe/zone modifiers (`fxengine.pas:601-607`); runtime comparison
      remains. Effects 45, 46 and 49 also apply as auras (see the audit
      below). Combined element masks are not represented. Fire and cold
      vulnerability each add 2 against the other element, once per effect ID.
      Non-natural save totals wrap as a byte before comparison, keeping the
      source defect where negative totals can succeed. Constitution outside 4-20
      reads an uninitialized bonus in the source (`effhndlr.pas:1907-1919`);
      C# uses 0.
- [x] Shield (effect 17) adds 1 to saving throws once per effect ID and
      floors armor class at 3 (stored 57) each time a save triggers it. Its
      spell-15 damage zeroing during a save (`effhndlr.pas:896`) is omitted
      deliberately: `currentSpell` is 15 only inside the Magic Missile
      handler, which rolls no save, and every later read of `currentDamage`
      follows an assignment, so nothing observes it. Magic Missile damage is
      cancelled in `CombatIncomingDamageEffectService`.
- [x] Effect 99 (Immune Paralysis/Poison) sets save type 0 to 100 once per
      non-natural roll; it does not affect natural 1/20 or other save types.
- [x] Prayer (effect 49) adds +1 to attack and save rolls when
      `hostile` equals strength bit `$10`, otherwise -1 (`effhndlr.pas:1296-1305`),
      from the first node only (`fxengine.pas:422,432`). The handler prints
      nothing and `hostile` is the team byte, so no composition or
      presentation work remains; the cast message is in `SpellPrayer`.
- [x] Protection From Evil/Good (effects 8/45 and 9/46): `EffProtEvil` and
      `EffProtGood` (`effhndlr.pas:809-825`) only add 2 to `saveRoll` and
      subtract 2 from `gAttackRoll` when `curChar` has the matching
      alignment; they have no damage or nullification. Condition 12 saves
      and condition 11 armor class are ported, and every save call site
      passes the source's `curChar` as the opposing character: the
      attacker for paralysis (`effhndlr.pas:691-698`), the yeller
      (`fxengine.pas:239`), the Reduce caster (`magic.pas:1290`), the
      creature itself for confusion (`effhndlr.pas:1105`) and the AI cloud
      step (`combatai.pas:350`), the breather (`magic.pas:2337`), the mover
      or Stinking Cloud caster for terrain (`fxengine.pas:521`), and the
      party's current character for ECL damage (`eclvm.pas:1528-1541`).
- [ ] PORT DEFECT: the effect-60 removal explosion save
      (`effhndlr.pas:1373`) reads a stale `curChar` the port does not track,
      so it passes no opposing character.
- [x] Haste (effect 39) precedes Slow (42) in condition 18
      (`fxengine.pas:459-461`) on the Byte `moveAttackMultiplier`: Haste
      doubles with wrap, then Slow halves (`effhndlr.pas:1124-1132`,
      `1240-1243`). The first trigger sets the first node's `$10` bit,
      ages the Word age by one with wrap, and records 'ages' (pause) on
      every combat rate path (round movement, primary/secondary attack
      rates, flee, morale). `AddEffect` runs no handler
      (`fxengine.pas:636-655`), so a generic Haste profile adds the node
      unmarked.
- [ ] PORT DEFECT: the `CombatantState` constructor seeds movement without
      aging, since the source has no trigger there.
- [x] Effect 29 (Ray of Enfeeblement): `EffEnfeeble` (`effhndlr.pas:1016-1019`)
      subtracts `(currentDamage shr 1) shr 1` once, from the first node,
      in condition 4 after effect 7 (`fxengine.pas:388`). Every
      condition-4 step stores into the Byte `currentDamage`
      (`gdvars.pas:396`), and both the ordinary and the guard/opportunity
      attack paths wrap a negative roll plus modifier as a Byte, as
      `CalcWeaponDamage` does (`cbtacts.pas:274-279, 846`). Spell 33
      (`magic.pas:1435-1438`) is a ResolveSpell profile with onRemove
      False, so no removal handler runs.
- [x] Effect 117 (Disruption): `EffDisruption` (`effhndlr.pas:2086-2093`),
      the last condition-4 effect (`fxengine.pas:387-391`), doubles the
      Byte damage for level-zero undead (charType $02) and kills leveled
      undead Gone with "is disrupted" through `KillCreature`
      (`fxengine.pas:245-262`). It reads the wielder's target, which
      `MakeAttack` sets to the defender (`cbtacts.pas:913`). On both the
      ordinary and the guard/opportunity paths the kill counts as a hit for
      the miss line, the out-of-play defender's condition-5 effects still
      run (`cbtacts.pas:280`, e.g. Zap Attacker), and `ProcessAttackResult`
      is skipped (line 840). The removal-time kill on unreadying the mace
      is a kept SOURCE DEFECT (`CombatSession.ApplyItemRemovalOuterLayer`).
- [x] Effect 7 (`SetAttackDamage`): `EffSetAttackDamage`
      (`effhndlr.pas:784-806`) runs from the attacker's condition 10 (a d20
      above 1, before condition 16) and condition 4, on every attack path.
      Each run draws its die (1d6 adjacent, 1d4 at range), measured to the
      defender (`MakeAttack` sets the target, `cbtacts.pas:913`), and sets
      the persistent `thac0Adj` to `thac0Base` plus the Strength to-hit or
      Dexterity missile adjustment, which the hit test then reads. In
      condition 4 the replacement adds the readied weapon's Byte plus
      (`equipped[0]`, not the ammunition or the damage modifier), and its
      die follows the weapon dice and precedes Dragon Slayer's. SOURCE
      DEFECT: with no readied weapon the plus is uninitialized; the port
      reads 0.
- [ ] PORT DEFECTS in effect 7: cell distance instead of footprint
      `CalcDistance`, no global `diceCount`, and the touch-spell roll
      measures to the spell target rather than the caster's combat target.
- [x] Effect 75 (Dragon Slayer): `EffDragonSlayer` (`effhndlr.pas:1637-1643`)
      against a target with targetFlags $01 runs last in the attacker's
      condition 10 (`fxengine.pas:419-421`, a d20 above 1): +2 to the attack
      roll and a d12 whose damage is overwritten. In condition 4 (line 388,
      after the weapon dice and effect 7's die) it replaces the damage with
      `RollDice(1, 12) * 3 + 4 + StrDamageAdjust` as a Byte. Against other
      targets it draws nothing. The target is the defender (`MakeAttack`,
      `cbtacts.pas:913`). Its condition-4 +2 lands after the hit test and
      nothing reads `gAttackRoll` before the next roll; `effectScratch.other`
      is rewritten before every read.
- [x] Effects 118/119: `EffAttackPenaltyTwo/One` (`effhndlr.pas:2099-2107`)
      take 2 or 1 from the attack roll once per id in condition 10. They
      ignore the removed flag, so a removal takes 2 or 1 from the global
      `gAttackRoll`, which every roll overwrites (`fxengine.pas:552, 568`);
      its one other reader, `EffDisplaced` (`effhndlr.pas:1889`), runs at
      combat start just after the reset (`combatst.pas:836-860`, no removal
      in between) or after a roll. The removal therefore changes nothing,
      and the port's former lasting +2/+1 attack bonus after removal
      (`AttackRollPenaltyAdjustment`) is gone. Only 119 is added with
      onRemove set (`effhndlr.pas:1864`).
- [x] Audit of the other modifier categories (conditions 1, 4, 5, 6, 10,
      11, 15, 16, 17, 18, 20) for duplicate-node dispatch, auras and
      source ordering:
      - Duplicate nodes: every condition path takes each ID once, from its
        first node (`TriggerEffect`, `fxengine.pas:309-342`). The one
        exception, `EffectModifierService.ModifyDamage`, walks every node in
        list order; no production path calls it (condition 6 is
        `CombatIncomingDamageEffectService`, condition 20
        `ElementVulnerabilityService`), and it is marked PORT DEFECT; see the
        box after this audit.
      - Auras (`fxengine.pas:322-338`): `Character.FindTriggerNode` gives
        effects 21, 45, 46 and 49 a carrier's node when the creature has none.
        In combat `CombatEffectAuraScope` walks the combatants in partyHead
        order and takes the first carrier whose BuildTargetList (range 6 for
        Prayer, 1 otherwise) holds the creature. Out-of-play carriers and
        creatures are excluded (icon size 0). Outside combat `Party` takes
        its first member carrying the effect. The session installs its scope
        and restores the party's when it ends. Conditions 10 (Prayer),
        11 (45/46), 12 (45/46/49) and 15 (Silence) all resolve through it,
        and Prayer reads the carrier's side bit, so enemies within 6 cells
        lose 1.
      - Ordering, weapon attacks (`cbtacts.pas:816-842`,
        `fxengine.pas:562-585`): every weapon swing now uses the source
        `AttackRoll`. Only the natural d20 is tested for 1 (the port used to
        test the adjusted roll). The attacker's condition 10 runs before the
        defender's condition 16, and a hit needs gAttackRoll ≥ 0. The defense
        value is read once after condition 11. Condition 11's own gAttackRoll
        changes are no longer added: the source overwrites them when it
        redraws gAttackRoll at line 568. SOURCE DEFECT, kept: protection from
        evil/good never penalises an attack roll.
      - Ordering, attackerless rolls (`fxengine.pas:548-559`): only condition
        16 runs. The port no longer adds the defender's own condition-10
        modifiers.
      - Kept PORT DEFECT: effect 57's -2 armor class is applied whenever the
        armor class is read. In the source it comes only from the creature's
        own condition 10, and the defender's RecalcStats clears it before
        condition 11 (`effhndlr.pas:1331-1336`, `cbtacts.pas:816`).
      - Conditions 4, 5, 6, 16, 17, 18 and 20 already followed the source
        lists' order.
- [ ] PORT DEFECT: `EffectModifierService.ModifyDamage` walks every node in
      list order instead of each ID's first node. No production path calls
      it; fix it or remove it.
- [x] Attack-roll, AC, saving-throw and movement/attack-rate modifiers invoke
      each supported effect ID once, as `TriggerEffect` selects the first
      node; 105, 114 and 115 each apply once to weapon damage.

### Post-combat

- [x] `PostCombatResolver` tests each party member's side and NPC before
      removing post-combat effects (`postcbt.pas:180-193`). Removal takes the
      first node of each `clearedEffectIds` entry, in source order.
- [x] XP award timing: `DetermineCombatResults` awards experience
      (`postcbt.pas:196-199`) before it restores survivors (lines 213-251).
      `PostCombatResolution.ExperienceRecipients` snapshots the members in
      play and not animated during classification (nonAnimCount, lines
      205-206). The share's divisor and the award use that snapshot, so a
      member who ends the fight unconscious, dying or running comes back but
      earns nothing. SOURCE DEFECT: a win with only animated members standing
      divides by zero (line 107); PORT DEFECT: the port awards nothing.
- [x] Flight and treasure money: `PostCombat` frees only the treasure items
      on a flight (lines 662-672). `NpcTreasureShare` then still takes the
      NPCs' cut of the ECL treasure money pending before the fight, and shows
      its notice. `PostCombatSummary` clears the rest when monsters were
      fought (lines 290-300). Both the MonoGame and ECL paths follow this.
- [x] Loot menu View drops money into the treasure: `PostCombat` sets
      interfaceState LOOT (`postcbt.pas:654`), so `Money.DropMoney`
      (`money.pas:387-393`) adds coins dropped from View
      (`postcbt.pas:490`) to treasureMoney. Dropped items are not added.
      `CharacterViewSession` takes a `moneyDropped` pool callback, and the
      loot screen passes `PostCombatLootSession.AddDroppedMoney`.
- [x] Loot menu Detect goes through `Magic.CastSpell` (`postcbt.pas:494`):
      `PostCombatLootSession.DetectMagic` runs `CampCastCommand` with ai 0
      (`CampCastDecision.AnnounceCast` false, no "casts" message,
      `magic.pas:943-944`). `CampMenuChecked` skips the camp Cast menu's
      activity and class checks, which CastSpell does not make. A miscast
      keeps the spell. PORT DEFECT: the cast messages show on the bottom
      line, not in the message window (`magic.pas:2611-2618`).
- [x] The loot item list pages like `MenuVertical` (`postcbt.pas:355`,
      `menucore.pas:484-700`). It uses `LabeledVerticalMenu` over 22 rows
      with Take [Next] [Prev] Exit and Page Up/Page Down. Up/Down wrap
      within the page. idx and the page top are kept between takes.
      PORT DEFECT: `Item` has no inUse byte, so no treasure item is drawn
      as a label. Mouse row picks are not ported.
- [x] `BankPoolClone` (`postcbt.pas:617-638`): `CombatSession.EndAndCleanup`
      returns the bank in disarm order (`effhndlr.pas:1481-1494`) through
      `ShopPurchaseService.GiveItemCopyToCreature` (carry check, copy,
      recalculation, `shop.pas:100-125`). A weapon the owner cannot carry
      is lost with its node and reported in `CombatEndResult.BankReturns`;
      `PostCombatScreenSession` queues one "OverLoaded" bottom line per
      loss. `CombatEndResult.LastBankOwner` is the curChar the routine
      leaves (line 629), which the duel experience share reads
      (`postcbt.pas:57-58`) in the screen and ECL paths.
- [ ] PORT DEFECT: without a base-item catalog, `BankPoolClone` always
      returns the weapon and does not recompute stats.
- [ ] PORT DEFECT: the "OverLoaded" lines show over the first post-combat
      screen, not over the combat screen before results; the ECL path has no
      bottom line for them.
- [x] Post-combat screens compared line by line with `postcbt.pas`
      (2026-12-18). Fixed: a destroyed party (lines 684-692) ran the NPC
      share, summary ("The party has won.") and loot menu over an empty
      party; it now shows only `PostCombatScreenMode.PartyDestroyed`, with
      "The monsters rejoice for the party has been destroyed" in the window
      2,5-37,22 and the light magenta "Press any key to continue", and any
      key leaves. The leave question (lines 499-502) now continues on row
      17 after "There is still treasure left.  ", since the second
      `DisplayMessageWindow` call does not clear. Its Up/Down now change
      the current character (`eclmenu.pas:947-951`). `TextWindowFlow` ports
      the source placement (`textrend.pas:331-414`), keeping the dead
      `= lrCol` branch (SOURCE DEFECT, lines 386-389). The NPC share
      notices use it too. SOURCE DEFECT: the destroyed path never frees
      `treasureItems`; PORT DEFECT: the port drops it. Summary and NPC
      share texts, rows and conditions matched the source.
- [ ] Post-combat screens have not been compared against the original
      runtime: **requires user acceptance**. See "Post-combat runtime
      acceptance" below.
- [x] `CombatSession.EndAndCleanup` runs the source HP-zero cleanup first;
      hostile party-member cleanup and the first-removed-creature bank flag
      are connected.

### Post-combat runtime acceptance

This check **requires user acceptance**: the original game cannot be driven to
these screens from the synthetic test suite. Work only on copies.

1. Launch the original with `python3 tools/run_original_game.py`. It runs
   DOSBox-X on the writable copy in
   `~/.local/share/modern-gold-box/original-game/GAME`. Save a game in a
   free slot just before a fight that can be won and drops coins. If you
   can, use a party with an NPC (`npc > $7F`) that has a nonzero share
   weight. Copy that slot's save files to a separate directory, which the
   port then loads.
2. Play each scenario below in the original, then load the copied slot in
   the port (`--load-slot`, see
   [running-and-building.md](../reference/running-and-building.md)) and
   play it again. Take an F12 screenshot of each screen in the port and a
   DOSBox-X screenshot in the original.
3. Record the save slot, the keys pressed, and every difference in text,
   row/column, color, prompt or flow, with its screenshot pair.

| Scenario | Expected (source) |
|---|---|
| Win with an NPC in the party and coins dropped | Window frame; from column 5, row 5, one "<name> takes and hides his/her share." per okay NPC, 2 rows apart, wrapped at column 34; white "press <enter>/<return> to continue" (`postcbt.pas:596-612`) |
| Summary after a win | Row 3 "The party has won."; row 5 "Each character receives N"; row 7 "experience points." Record N and each character's XP gain: +10% for a single-class character with high prime abilities, half for two classes, a third for three (lines 115-139, 309-325) |
| Party flees (a member Running at the end, nobody okay) | "The party has fled.", experience 0, treasure discarded (lines 291-300) |
| Loot menu | View frame and PIC 60; options "View Take Pool Share Exit" with money, "View Take Pool Exit" with items only, " Detect" before Exit when the current character is in play with spell 5/11/77/103 memorized and items remain (lines 467-486); Up/Down change the current character |
| Exit with treasure left | Rows 17-19: green "There is still treasure left.  " then, in white from column 32, "Do you" / "want to go back and claim your" / "treasure?"; Yes/No, Enter takes the highlight, Escape does nothing, Up/Down change the current character, Yes goes back, No leaves (lines 495-510) |
| Every player character dies | No share, summary or loot; window frame with "The monsters rejoice for the party" / "has been destroyed" from column 2, row 5; light magenta "Press any key to continue" on row 24; any key goes on (lines 684-692) |

### Prerequisites stood in for

Combat was advanced before Step 9 items 1–3 were complete. The headless combat
slice is reproducible, but it does not yet use the source systems that normally
construct and populate its combatants:

This table is not a list of boxes: each row clears when its prerequisite's own
document does, or through the boxes under "Deferred".

| Missing prerequisite | Current stand-in | Behavior still unverified |
|---|---|---|
| Character generation, progression, and complete derived-stat recalculation | Tests and demos construct `Character`/`CombatantState` directly with THAC0, AC, movement, HP, and attack fields | Original class/race generation, class progression, complete recalculation, drained levels, encumbrance, and save-table ownership |
| Inventory and equipment | `CombatWeaponCatalog`, injected profiles, optional `ReadiedItemQuery`, `CombatAiEquipmentService`, `CombatAiItemSelectionService`, and `ItemUseService` | Production base-item catalog ownership, scroll AI reliability, quantities outside the injected query, thrown-item cleanup, armor/equipment presentation, and complete item-effect callbacks. Combat View uses the shared `CharacterViewSession`; its remaining item actions are Partial. |
| Full spell and effect dispatch | Explicit spell profiles and a small `CombatSpellEffectDispatcher` registry | Portable and action-control `OnRemove` behavior is centralized and the remaining unsupported ID set is recorded in [effects.md](../effects.md); other trigger/callback ordering, transformations, clouds/pools, and broad targeting interactions remain |
| Encounter and arena setup from `combatst.pas` and `cbtmap.pas` | Injected positions, source-compatible raw arena storage, deterministic wilderness/dungeon generation, and icon-size inputs | Production creature placement, live map/resource ownership, visibility, icon footprint occupancy, downed creatures, and view/origin state |
| Zone/ECL policy | `CombatEncounterOptions`, encounter groups, and injected surprise/morale values | Production encounter thresholds, zone movement/modifier flags, surprise ownership, parlay/flee policy, ECL handoff, and post-combat zone results |
| Shops/economy and post-combat loot | Random treasure generation, plus-value XP, NPC shares, pool/share, and the loot menus are ported; see the `money` and `postcbt` mapping rows | The remaining `PostCombatSummary` and `LootMenu` behavior, complete item ownership, and reference comparison |
| Production tables and data catalogs | Source turn-undead table, injected weapon/spell catalogs, and deterministic random | Deity/ClassCal mapping, full weapon/spell catalogs, and source-compatible `Randomize` behavior |
| Rendering/input/sound | `MonoGameCombat`, `CombatScreenSession`, `CombatViewportState`, `CombatPresentationCueService` | Aim uses Next/Prev/Manual/Target/Center/Exit with a focused name/HP/AC/status panel, source-ordered main and Done choices render horizontally, Move supports live arrow/diagonal input plus flee/ally prompts and undo, Yell applies taunts, Auto/quickfight and Alt-M magic use combat AI, command-letter shortcuts dispatch, attack budgets refresh after View/Use, Speed persists the source delay word, and natural-size party/enemy icons use source footprint visibility/clipping. Spell/item aims use the source aim list with the CalcSpellRange gate and ground spells aim through it (2026-12-18). Exact target-list scratch, full footprint terrain repaint, Tandy/reference audio, and reference capture of the Phase 4 source timing (attack frame Delay(100), missile flights, PauseOnly, Delay(200)) remain |

`EclCombatEventHandler` accepts per-event arena and placement policies. The
exploration demo uses a GEO-derived arena and the source ring/band placement
service. Production equipment, corpse/removal handling, and production tile
rendering still remain prerequisites.

No open defects are recorded for the reviewed pathing slice. Future
compatibility differences must be added here with source and
test evidence rather than hidden in the status table.

## Deferred

- [ ] Autonomous AI adapters: scroll reliability, pure-missile re-equipping
      edge cases, effect-91 yell-target state, production
      `PartyFacing`/zone ownership, encounter setup and ECL policy.
- [x] Full action sound coverage. Every combat `SoundCommand` site has a
      sound: step (`cbtacts.pas:431`), hit, miss and helpless hit (lines
      796, 844, 861), missiles (lines 1362-1408), CreatureDowned
      (`cbtmap.pas:543`), PrintNameStringAnim's effect and damage sounds
      (`charhlp.pas:1268-1271`), the cast sound after the cast line
      (`magic.pas:957-961`) and each further bolt's `defaultSpellSound`
      (`magic.pas:1148`). Tandy output and comparison against hardware
      remain under Rendering/input/sound.
- [x] No-weapon attack-profile sourcing: `CombatWeaponCatalog.Resolve` uses
      the creature's current phase-1 rolls/dice/modifier (runtime index 0).
      PORT DEFECT: 0 dice or a 1-sided die fall back to the catalog-wide
      profile.
- [x] Phase-2 damage: a phase-2 swing rolls curRolls/curDice/curMod[2]
      (runtime index 1), not the readied weapon, on the main and
      opportunity paths (`cbtacts.pas:274-276`). Red dragons (3d10) and
      sivaks (2d6) use it.
- [x] Yell-target-specific ordering for sweep target lists: `CombatSession.YellTarget`
      (set by YellTaunt, new per combat as `combatst.pas:841` clears it)
      feeds CountTargets' effect-91 swap for the sweep only; the effect
      handlers' plain BuildTargetList lists keep their order.
- [ ] AcquireTarget's yell preference (`cbtacts.pas:1931-1936`): the port's
      acquisition picks from its own list, so Yell locks each taunted
      creature's target to the yeller instead (PORT DEFECT in
      `CombatYellCommand`).
- [ ] Encounters requiring map/ECL setup, inventory ammunition selection and
      production turn-undead tables.
- [ ] Deity/ClassCal turn-undead level ownership and production catalog wiring.
- [ ] Production base-arena terrain/resource loading, terrain persistence and
      complete line-of-sight clearance. Runtime cloud and acid-pool overlays
      are owned by `CombatTerrainState`.
- [ ] Thrown-item cleanup and weapon-specific ammunition item selection.
- [ ] Full active-effect dispatch, other effect-condition dispatch, damage
      modifiers, and handlers requiring item, map, animation or broader
      combat state.
- [x] Ground multi-selection/one-side policy, ranged/ammunition gates and
      aim-view scrolling (2026-12-18). Ground spells (areas 8-14) open the
      player's `CombatAimMenu` list (`cbtacts.pas:1199`, groundMode 1) and
      aim at a listed creature's cell or a bare manual cell; `CastOneSide`
      then filters the area list at that cell (Bless/Curse,
      `magic.pas:1175-1192`). Spell and item aims use `BuildAimTargets`,
      gate Target on `CalcSpellRange` and on ManualAimCursor's returned
      `valid` (line 1830), and the manual cursor checks range, terrain,
      CanTarget and Dimension Door's closed attackGate (lines 1635-1673).
      Weapon ranged/ammunition gates were already ported (lines 1517-1526,
      1665-1670). Center, Exit, Escape and leaving the cursor recentre the
      view (lines 1716, 1874-1890).
- [ ] Remaining from the same item: the computer's ground-cell selection
      (the AI still aims area spells at a creature, as SelectSpellTarget's
      computer branch does, but no AI-specific ground policy is verified),
      the `AdvanceAimTarget` moving-icon flight between aim targets, and
      the target-list scratch buffer.
- [ ] Reference captures (need the original game run in DOSBox-X through
      `tools/run_original_game.py`, with `--audio-capture` for audio):
      exact message delay calibration of PauseOnly/`Delay` against the
      running original, and reference-audio comparison of the native
      PC-speaker/Tandy driver output. Neither can be derived from the
      Pascal source alone; the port uses the source's constants
      (`CombatTiming`, `textrend.pas:514-517`).
- [x] Combat status reveal, with a configurable characters-per-second adapter.
