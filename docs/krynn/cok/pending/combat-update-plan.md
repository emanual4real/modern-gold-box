# Combat update plan: open items

Open combat presentation and rules work, grouped by the phases of the
2026-12-13 plan. `PORT DEFECT` and `Unimplemented` items are boxes in
[combat.md](./combat.md) and [combat-spells.md](./combat-spells.md), not here;
markers found only in the code are in the code and the
[routine mapping](../pascal-routine-mapping.csv). Spell work is in
[combat-spells.md](./combat-spells.md).

Each `- [ ]` box is one open item. `- [x]` marks a finished item kept until it
moves to the completed doc.

### Phase 1: creature grid

- [ ] **Partial**: expose raw terrain IDs with overlays from GetArenaContents
      and ProbeDirection (`CombatSession.GetArenaContents`,
      `GetArenaTerrainId`, `CombatProbeResult.TerrainId`).
- [ ] **Partial**: IsValidCreatureLoc moving=True branch, the revived party
      member body cleanup and terrain write-back (cbtmap.pas:597-611;
      `CombatSession.TryRestoreToArena`).

### Phases 2 and 3: spell events and messages

- [ ] **Partial**: damage, "lost a spell", "Goes Down", CreatureDowned,
      "is Unaffected" and "is Cured" are ordered events on
      `CombatSpellEffectResult.Events`. The other combat
      RemoveEffectWithMessage callers have not been re-checked since their
      spell profiles were added. New profiles record messages there (`CombatCreatureMessageEvent`, or
      `CombatSpellPresentationEvent` for PrintNameStringAnim effect text) and
      deal damage through `CombatNonWeaponDamageService`.

### Phase 4: timing

- [ ] Start spell flights from the caster's cell at rule time.
- [ ] Port the soundIds[8] command before the branch sound.
- [ ] Draw the attack frame only when the icon is visible.

### Phase 5: creature info panel

- [ ] Print the turn undead target's info (cbtacts.pas:708).
- [ ] Resolve the weapon name at rule time.
- [ ] Map DisplayCombatInterface.

### Phase 6: downed creatures

- [x] The combat end of Slow Poison. Done 2026-12-25 on the shared engine,
      with DKK's "collapses from poison" (EH-11).
- [ ] Turn undead's per-target scroll.
- [ ] The outside-combat CreatureDowned branch.

### Phase 7: AI turns

- [ ] User Acceptance of MonoGame key capture and pacing: moved to `User Acceptance.md`.

### Phase 8: remaining rules

- [ ] EndOfRound ScrollView (combat.pas:391).
- [ ] Carry the previous hostile hit-point percentage into each combat
      instead of 0.
- [ ] AttemptFlee: count targets through BuildTargetList.
- [ ] MakeAttack: CombatIconVisible guards on the facing redraws.
- [x] SelectCombatTargets: type-15 no-creature fallback. Done 2026-12-15; see
      `combat-spells.md`.
- [ ] SelectCombatTargets: pick targets when the cast resolves
      (magic.pas:946).
- [x] Production combat profiles for Charm Monsters 81, Hold Person 23/49 and Hold Monsters 94
      (group C). Done 2026-12-15; see `combat-spells.md`.
- [ ] VictoryCheat ScrollView / DisplayMapViewCentered recentring.
- [x] Decided 2026-12-25 (user, EH-10): not needed, CoK keeps DKK's rule.
      Was: track GDVars.currentEffectId for CheckSpellResistance
      (fxengine.pas:355, 363, 1042; effhndlr.pas:712-714). The port
      resists damage-only magical spells (Magic Missile) every time; the
      source only does so while that stale global is nonzero. Marked
      DECIDED in `CombatIncomingDamageEffectService`. Deferred
      2026-12-14 at the operator's request.

### Phase 9: verification

- [ ] Combat User Acceptance entries and DOSBox reference captures: moved to
      `User Acceptance.md`.
- [ ] Promote mapping rows to **Verified** from those comparisons.
