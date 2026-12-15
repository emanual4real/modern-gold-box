# Combat Update Plan

Date: 2026-12-13. Scope: Champions of Krynn combat (`combat.pas`,
`cbtacts.pas`, `cbtmap.pas`, `combatai.pas`, `combatst.pas`, `charhlp.pas`
combat routines, `fxengine.pas` combat messages) compared with the C# port.
The per-system status lives in [combat-port-status.md](combat-port-status.md);
this document orders the work needed to make combat play like the source.

## Assessment

The deterministic rules layer is broad: initiative, attacks, damage,
saves, effects, AI decisions, placement and arena generation are mostly
**Partial** or **Implemented** in `docs/pascal-routine-mapping.csv`. What
the player sees and the timing of each step are thin. Many presentation
behaviors were approximated instead of ported, and the approximations show
up in play:

| Finding | Source | Port | Evidence |
|---|---|---|---|
| Attacks print nothing in the side panel | `cbtacts.pas` ProcessAttackResult (lines 299-362) prints "Attacks" / "-Backstabs-" / "slays helpless", the defender's name, "(from behind) Hitting for N points of damage" or "and Misses", then "goes down", "and is Dying", "is killed" | `CombatActionMessageBuilder` builds only spell, item, yell and "lost a spell" steps; `CombatScreenSession` writes invented status text `HIT n`, `MISS`, `MOVED`, `BLOCKED`, `SPELL RESOLVED` (around line 2458) | grep of both files; mapping row `charhlp.PrintCreatureMessage` |
| One attack result per action instead of one per swing | `RollAttacks` calls ProcessAttackResult once per swing inside the `for phase ... while curAtt[phase] > 0` loop, each with its own hit sound and pause | `CombatAttackResult` aggregates `AttacksAttempted`/`Hits`/`DamageApplied` | `CombatAttackResult.cs`; cbtacts.pas RollAttacks |
| Invented animation timing | MakeAttack: attack frame, `Delay(100)` (cbtacts.pas:914); messages `PauseOnly` = gameDelay × 100 ms; CreatureDowned 9 × `Delay(10)` + PauseOnly; moves have no delay | `MonoGameCombat` uses 0.35 s per action scaled by `1 + gameDelay × 0.12` (lines ~2010-2022) | Source lines above; MonoGameCombat.cs |
| Creature grid not ported | `BuildArenaArrays` / `GetArenaContents` / `ProbeDirection` / `IsValidCreatureLoc` answer occupancy from one grid of in-play icon footprints | **Not started**; occupancy is re-derived in at least 10 Core/Presentation files, inconsistently (dead creatures blocked movement until 2026-12-13) | Mapping rows for `cbtmap`; grep of `IsInPlay &&` / `.Position ==` |
| Creature info panel approximated | `CombatPrintCreatureInfo` (charhlp.pas) prints name, Hitpoints via PrintHitPoints, AC via PrintArmorClass, the readied-weapon name via PrintItemString, then the status name, "(Helpless)" or "(Casting)" | Inline drawing in `MonoGameCombat` (lines ~768-826): raw weapon name or invented "Unarmed", no status line, own HP colour rule | Mapping rows `PrintHitPoints`, `PrintArmorClass`, `CombatPrintCreatureInfo` are **Not started** |
| Most bottom-line messages missing | `PrintBottomLine` callers: "Not with that weapon", "Escape is blocked", "Already been targeted", "Cannot target yourself", "Camp Only Spell", "The Gods intervene!", "Your Teammate is Dying", "Magic On/Off", "That doesn't work", "Nothing Happens..." | Only "can't go there" is routed | Mapping row `charhlp.PrintBottomLine` |
| Downed creature presentation incomplete | CreatureDowned erases the icon into the view buffer before the first flushed skull frame (cbtmap.pas:541), keeps the last skull frame through the pause, then redraws the cell (a corpse for the party) and calls ScrollView; also called from fxengine.pas:257, 1026, 1135 and turn undead (cbtacts.pas:714) | Skull timing fixed 2026-12-13 for the main target of a weapon attack only | MonoGameCombat `pendingDownedCreature` |
| Only some AI-turn and effect messages | combatai.pas "flees in panic", "is forced to flee"; cbtacts.pas "sweeps", "turns undead...", "Is destroyed"; fxengine.pas "is Cured", "is Unaffected", "explodes.", effect messages | Not emitted, apart from the spell, item and yell steps above | grep of PrintCreatureMessage callers |

Bottom line: combat needs a presentation pass driven by an ordered event
stream from Core, not more one-off fixes in `MonoGameCombat`.

## Plan

The phases follow dependency order. Each phase ends with focused tests whose
expectations cite the Pascal lines, a mapping/tracker update, and a short
User Acceptance check.

### Phase 1: Creature grid (cbtmap)

Port `BuildArenaArrays`, `GetArenaContents`, `ProbeDirection`,
`IsValidCreatureLoc`, `CombatSlot`, `CombatCellX/Y` as a `CombatCreatureGrid`
owned by `CombatSession` and rebuilt wherever the source calls
`BuildArenaArrays` (moves, downs, placement, revive/transform).

- Replace the ad hoc occupancy checks in `CombatSession` (`TryMove`,
  `ReachableCells`, `CanOccupyCurrentPosition`, `IsOccupied`,
  `GetInPlayAt`), `CombatAiStepService`, `CombatPlacementService`,
  `LightningPathService`, `LightningAttackService` and
  `CombatScreenSession.MoveCurrent` with grid queries.
- Port ProbeDirection's footprint-wide terrain probe (highest cost across
  the mover's leading tiles, adjacent corpse/water flags) and use it in
  player MoveMenu and AiCanStep.
- Tests: whole-domain footprint × direction probes; downed, Removed and
  Gone creatures absent from the grid; large icons blocking every tile.

### Phase 2: Ordered combat event stream (Core)

Have attack, sweep, opportunity, guard, turn-undead, flee, morale, spell and
effect paths append typed events to the action result in source order
instead of only returning aggregates:

- `AttackAnnounced(attacker, defender, manner)`,
  `SwingResolved(hit, shownDamage, fromBehind)` once per swing,
  `SpellLost`, `CreatureDowned(status)`, `CreatureKilled`,
  `MissileFired`, `SoundCue`, `Pause`, `BottomLine(text)`, and the
  `PrintCreatureMessage` / `PrintNameStringAnim` messages from
  combatai/fxengine/cbtacts.
- Keep `CombatAttackResult` totals for rules callers; the presentation
  reads only the event list.
- Tests: per-swing event sequences for multi-attack, backstab, helpless
  ("slays helpless", hp+5), miss, kill mid-sequence (stops the loop),
  opportunity and guard attacks.

### Phase 3: Message panel and bottom line (Presentation)

Replace `CombatActionMessageBuilder` and the invented status strings with a
renderer-agnostic `CombatPresentationTimeline` built from Phase 2 events:

- ProcessAttackResult layout: rows 10/12/13, `displayMessageWindow` wrap at
  columns 23-38, row advance for "goes down" / "and is Dying" /
  "is killed", ClearMessageWindow at the end.
- Route every `PrintBottomLine` caller listed above.
- Port `Uint8Str`/`Int32Str`/`Uint16Str` only if formatting differs from
  plain conversion; otherwise map them as Not applicable with a reason.
- Tests: exact row/text output per event sequence.

### Phase 4: Source timing

Drive `MonoGameCombat` from the timeline's explicit durations and remove
the 0.35 s / `1 + gameDelay × 0.12` heuristics:

- Attack: attack frame then 100 ms (cbtacts.pas:914); missile pace from
  `AnimateMissile`; per-swing hit sound; PauseOnly after each message.
- Player moves are instant with the step sound and ScrollView;
  AI moves only redraw/scroll (combatai.pas:443-455).
- CreatureDowned 9 × 10 ms + PauseOnly with the icon kept until the end.
- `Delay(200)` at combat.pas:297 and 571.
- Tests: timeline durations for every gameDelay 0-9.

### Phase 5: Creature info panel

Port `CombatPrintCreatureInfo`, `PrintHitPoints`, `PrintArmorClass` and
`DisplayCombatInterface`, including the `panelDirty` redraw points, the
`PrintItemString` weapon name, and status / "(Helpless)" / "(Casting)".
Tests: panel text for in-play, helpless, casting and each out-of-play
status.

### Phase 6: Downed and removed creatures everywhere

Emit CreatureDowned for every source caller (attacks, sweeps, spell
damage fxengine.pas:1026, effect kills 257/1135, turn undead destroy) and
complete its presentation: scroll into view first, skull over the still-drawn
icon, clear and ScrollView after. Include the source duplicate-check defect
(uninitialized `animationFrame`) as a labeled `SOURCE DEFECT`.

### Phase 7: AI turn and manual-control fidelity

- `CheckKeystroke` early manual takeover during AI turns.
- ScrollView rules for AI attacks and moves (combatai.pas:558-560).
- Manual sweep interaction and sweep narration ("sweeps").
- Flee/morale messages and the "Escape is blocked" path.

### Phase 8: Remaining rule gaps (from the mapping)

- EndOfRound: game-time advancement and condition-19/terrain triggers
  (Partial 2026-12-14; see Changes already made).
- Thrown-weapon copies into `treasureItems` (cbtacts.pas MakeAttack)
  (done 2026-12-14; see Changes already made).
- Zone modifiers for movement/flee (`HighestEnemyMovement`, `AttemptFlee`)
  (done 2026-12-14; see Changes already made).
- Spell multi-target selection limits (`SelectCombatTargets`,
  "Already been targeted", "Cannot target yourself") (Partial 2026-12-14:
  type 5 and separate picks for player and computer; type-15 fallback,
  resolution-time picking and the aim range check remain; see the mapping
  row).
- `VictoryCheat` (Partial 2026-12-14: ported, unlocked by
  `developer.unlocked` in appsettings.json or `--developer`; the source
  ScrollView/DisplayMapViewCentered recentring is not reproduced).

### Phase 9: Verification

- Add a combat User Acceptance checklist covering each phase (the
  operator owns `User Acceptance.md`; propose entries, do not edit it).
- Reference observation of fixed scenarios (single swing kill, multi-attack,
  backstab, ranged miss, party member downed, spell area kill) in the
  original under DOSBox, recording panel text and ordering in `evidence/`.
- Promote rows to **Verified** only from those comparisons.

## Recommended order of first work

1. Phase 1 (grid) to remove the occupancy class of bugs.
2. Phase 2 + 3 for weapon attacks only (largest visible gap), then extend
   to the other event sources.
3. Phase 4 timing once the timeline exists.

Updated 2026-12-14: do spell step 0 (the "Spell profiles" checklist
below) before continuing, because an AI caster with an unprofiled spell can
throw out of the combat loop. Port spell groups B-D only after Phase 2 and
Phase 3 cover spells.

Phases 5-7 can then proceed independently.

## Remaining work checklist

Open items from the phase entries below, as of 2026-12-14. Items tracked
only as `SOURCE DEFECT` or `PORT DEFECT` are left out; search the code and
the mapping for those markers.

### Spell profiles (do step 0 first)
The full list is the "Spell profile checklist" in
`combat-spell-coverage.md`. Summary:
- [x] Step 0: failed casts show on the bottom line, and the AI
      class-check throw (marked PORT DEFECT) is fixed. Done 2026-12-14: the
      AI skips spells without a profile, the scroll check is fixed, and the
      empty-handler spells have no-op profiles.
- [x] Step 1: group A (2026-12-13; two leftovers in that doc).
- [ ] Steps 2-4: groups B, C and D, after Phase 2 and Phase 3 below
      cover spells.
- [ ] Step 5: finish the incomplete profiles (Magic Missile, Lightning
      Bolt and others).

### Phase 1: creature grid
- [x] Expose raw terrain IDs with overlays from GetArenaContents and
      ProbeDirection (2026-12-14: `CombatSession.GetArenaContents`,
      `GetArenaTerrainId`, `CombatProbeResult.TerrainId`).
- [x] IsValidCreatureLoc moving=True branch: revived party member body
      cleanup and terrain write-back (cbtmap.pas:597-611). 2026-12-14:
      `CombatSession.TryRestoreToArena`.
- [x] IsValidCreatureLoc: set the arena position before probing another
      cell. `CombatSession.TryRestoreToArena(combatant, position, moving)`.
- [x] IsValidCreatureLoc: `$7F` icon mask (sizes 5-127 rejected, SOURCE
      DEFECT).
- [x] Condition 15 / EffGateInDeadAllies: terrain-23 check, and the
      repeated target and placement retry search. 2026-12-14:
      `CombatConditionFifteenTargetService.GateInDeadAllies`,
      `CombatGateInDeadAlliesTests`.
- [x] Check whether rebuilding the grid on each query can differ from the
      source's BuildArenaArrays call points. 2026-12-14: only after an
      IsValidCreatureLoc failure (line 594) or VictoryCheat (cbtacts.pas:1979)
      can the grid go stale; see the Phase 1 notes.
- [x] UndoMove through `TryRestoreToArena(position)`. 2026-12-14:
      `CombatScreenSession.UndoMove` (combat.pas:425-434) checks the start
      cell with moving=False, leaves through MoveMenu's common tail
      (movement below 2 dropped, lines 498-499), and ends the turn when the
      start cell is no longer valid. Covered by
      `EscapeUndoDropsMovementBelowTwoHalfSteps` and
      `EscapeUndoOntoACoveredStartCellEndsTheTurn`.
- [x] Dimension Door through `TryRestoreToArena(position)`: the source
      moves the caster on success; on failure it leaves a stale grid entry
      at the old cells, then drops the creature from the grid while it
      stays in play. 2026-12-14:
      `CombatSpellEffectDispatcher.DispatchDimensionDoor` calls it with
      the ground cell and moving=False (`DimensionDoorSpellTests`). The
      failure case reduces to the existing PORT DEFECT: the caster stays
      on the grid at the rejected cell.

### Phase 2: event stream
- [x] Spell events in the ordered stream: damage, "Goes Down", "is
      Cured", "is Unaffected". Done 2026-12-14; see Changes already made.
      Steps still described by `SpellPresentationEvent` ride in the
      stream as `CombatSpellPresentationEvent`.
- [x] Route the effect and terrain InflictNonWeaponDamage callers
      (explosions, immolate, zap, acid pool, LightningAttackAt) through
      `CombatNonWeaponDamageService`. 2026-12-14: the queued explosion
      (fxengine.pas:1129, mask 0 from line 1115), removal explosion
      (effhndlr.pas:1371), immolate (effhndlr.pas:1293, after
      'immolates' at line 1287), zap (effhndlr.pas:1466, after 'gets
      zapped!' at line 1465), the acid pool (fxengine.pas:542-543) and
      `LightningAttackService.AttackAt` (magic.pas:1823, now taking the
      handler's element mask) record the damage, lost-spell, "Goes Down"
      and clear events. `Inflict` takes the condition-13 attacker
      (GDVars.curChar) so immolate and zap keep the disarm handler's
      attacker. Remaining PORT DEFECT at each site: conditions 6 and 20
      (fxengine.pas:978-986) are not run for these non-spell callers, and
      all but the queued explosion use mask 0 where the source reads the
      GDVars.elementMask the last writer left. The removal explosion's
      'is stunned' line (effhndlr.pas:1373) is still not recorded.
      Covered by `CombatAdjacencyEffectServiceTests`,
      `AcidPoolRecordsNonWeaponDamageEvents`,
      `AcidPoolThatDownsRecordsGoesDownBeforeCreatureDowned`,
      `RecordsNonWeaponDamageEventWithHandlerElementMask` and the updated
      `CombatCreatureDownedTests` explosion sequences.
- [x] Movement step events. 2026-12-14: `CombatMoveResult.Events`
      records the attacks of opportunity, `CombatMoveStepEvent` with
      `CombatSoundCue.Step` (soundIds[6], cbtacts.pas:420-431), then the
      guard attacks (line 432); `CombatEncounterAction.Events` carries
      them. `CombatMoveCommand` now resolves the attacks of opportunity
      before the step, as combat.pas:484-488 and combatai.pas:448-453
      do, so a mover they down stays on its starting cell, and a creature
      with no movement left does not step. Covered by
      `CombatMoveCommandTests`.
- [x] Events for the ranged Protection from Normal Missiles avoidance
      path.
- [x] Run the attack loop over every phase, as RollAttacks does.
      2026-12-15: `CombatAttackCommand.RollInternal` swings every phase
      from `AttackPhase` down to 1 while the phase has attacks and the
      defender is up (cbtacts.pas:829-858), setting `AttackPhase` per
      swing; one miss line covers all phases. The profile's attack count
      caps phase-1 swings only (the ammunition limit), and the ranged
      command spends items by `PhaseOneAttacksAttempted` (attacksMade[1],
      line 926). The sweep no longer forces phase 1, so the first swept
      target also takes phase-2 swings (SOURCE DEFECT, lines 646-648).
      PORT DEFECTs left: phase-2 swings roll the weapon profile, not
      curRolls/curDice/curMod[2]; an attacker put out of play keeps
      swinging; a ranged attack with only phase-2 attacks left is refused.
      Covered by `CombatAttackPhaseLoopTests`,
      `PhaseTwoSwingsDoNotSpendAmmunition` and
      `FirstSweptTargetAlsoTakesThePhaseTwoSwings`.

### Phase 3: message panel
- [x] Skip the attack line for a GONE status (cbtacts.pas:334).
      2026-12-15: `CombatAttackEvent.DefenderGone` holds the defender's
      status after InflictDamage (hit) or at the miss; the builder then
      skips the result window and takes the next row from the cursor
      after "Attacks" (row 12 for a one-line name). InflictDamage never
      sets Gone, so only a defender already Gone reaches it. Covered by
      `GoneDefenderSkipsTheResultAndGoesDownBelowTheAttackLine`,
      `GoneDefenderMissSkipsAndMisses` and the `CombatAttackCommandTests`
      Gone cases.
- [x] Move flee and remaining effect messages, "uses an item" and
      "Begins Casting" from one-message steps to Phase 2 events.
      2026-12-15: see Changes already made. `CombatActionMessageBuilder`
      now lays out only `CombatEncounterAction.Events`.
- [x] Show the cast line (CastMessage, magic.pas:2606-2612
      PrintCastSpellMsg) in combat. 2026-12-15: the builder prints
      "Casts a Spell" with PrintCreatureMessage's pause and clear (for
      "casts" and "miscasts" alike; the text argument is not printed in
      combat), then row 23 holds "Spell:" and the name
      (`CombatMessageStep.SpellLine`, replacing any "Item:" line) until
      `CombatItemLineClearedEvent` (magic.pas:984), which an action now
      also emits after a cast line. An effect-74 miscast's cast line
      reaches the action through `CombatEncounterAction.MiscastEvents`.
      `MonoGameCombat` now draws row 23 for panel-snapshot steps too; it
      returned before the "Item:" line for them. New `PORT DEFECT` in
      `CombatSpellCommand`: the miscast roll runs when a delayed cast
      begins, not when it resolves. Covered by
      `CastLinePausesThenShowsTheSpellOnRowTwentyThreeUntilCleared`,
      `MiscastShowsTheSameCastLine`, `CastLineReplacesTheItemLine` and
      `PlayerMiscastCarriesItsCastLineAndClearsRowTwentyThree`. Awaiting
      User Acceptance.

### Phase 4: timing
- [x] Show attacks of opportunity between the turn and
      CombatMoveCreature, not before the move step. 2026-12-14: after
      opportunity-attack lines the step is its own message step
      (`CombatMessageStep.MoveStep`, step sound, no delay); MonoGame
      draws the mover on the cell it leaves until then, and the AI view
      scroll is split into `ScrollForFacing` and `ScrollForStep`.
      Awaiting User Acceptance.
- [ ] Start spell flights from the caster's cell at rule time.
- [ ] Port the soundIds[8] command before the branch sound.
- [ ] Draw the attack frame only when the icon is visible.

### Phase 5: creature info panel
- [ ] Print the turn undead target's info (cbtacts.pas:708).
- [ ] Resolve the weapon name at rule time.
- [ ] Map DisplayCombatInterface.

### Phase 6: downed creatures
- [x] Interleave spell downs with the spell's damage messages
      (2026-12-14, with the Phase 2 spell events).
- [ ] The combat "dies from poison" caller.
- [ ] Turn undead's per-target scroll.
- [ ] The outside-combat CreatureDowned branch.

### Phase 7: AI turns
- [ ] User Acceptance of MonoGame key capture and pacing.

### Phase 8: remaining rules
- [ ] EndOfRound ScrollView (combat.pas:391).
- [ ] Carry the previous hostile hit-point percentage into each combat
      instead of 0.
- [ ] AttemptFlee: count targets through BuildTargetList.
- [ ] MakeAttack: CombatIconVisible guards on the facing redraws.
- [ ] SelectCombatTargets: type-15 no-creature fallback
      (cbtacts.pas:1180-1193).
- [ ] SelectCombatTargets: pick targets when the cast resolves
      (magic.pas:946).
- [ ] Production combat profiles for Faerie Fire 79 (a no-op, step 0),
      Charm Monsters 81, Hold Person 23/49 and Hold Monsters 94
      (group C). Tracked in the spell profile checklist in
      `combat-spell-coverage.md`.
- [ ] VictoryCheat ScrollView / DisplayMapViewCentered recentring.
- [ ] Track GDVars.currentEffectId for CheckSpellResistance
      (fxengine.pas:355, 363, 1042; effhndlr.pas:712-714). The port
      resists damage-only magical spells (Magic Missile) every time; the
      source only does so while that stale global is nonzero. Marked
      PORT DEFECT in `CombatIncomingDamageEffectService`. Deferred
      2026-12-14 at the operator's request.

### Phase 9: verification
- [ ] Propose combat User Acceptance entries (the operator edits
      `User Acceptance.md`).
- [ ] DOSBox reference captures of the fixed scenarios in `evidence/`.
- [ ] Promote mapping rows to **Verified** from those comparisons.

## Changes already made

- 2026-12-13: `CombatSession.TryMove` / `ReachableCells` use in-play
  occupancy (dead creatures no longer block movement).
- 2026-12-13: the skull flash now plays after the attack's messages, for
  9 × 10 ms plus PauseOnly (`CombatDownedAnimation`).
- 2026-12-13, Phase 1 (Partial): `CombatCreatureGrid` ports
  BuildArenaArrays/GetArenaContents, and `CombatSession.ProbeDirection`
  ports ProbeDirection. `TryMove`, `GetStepCost`, `ReachableCells`,
  `CanOccupyCurrentPosition` (IsValidCreatureLoc, moving=False), player
  MoveMenu, AiCanStep, placement, lightning, condition-15 gating and the
  manual aim cursor now use them. Large icons block on every tile, steps
  are checked over the mover's whole footprint, an Exploded creature blocks
  until its explosion runs, and a placed Removed creature is put out of
  play.

  Remaining (rechecked against the mapping 2026-12-14):
  - Done 2026-12-14: raw terrain IDs with overlays.
    `CombatSession.GetArenaContents`/`GetArenaTerrainId` and
    `CombatProbeResult.TerrainId` report the source terrain index (0 off
    the arena; overlays 29/30/31 folded in). Covered by
    `CombatArenaContentsTests` and `CombatProbeDirectionTests`.
  - Done 2026-12-14: the IsValidCreatureLoc moving=True branch
    (lines 597-611). `CombatSession.TryRestoreToArena` clears a revived
    party member's body entries and writes the restored terrain back
    through `CombatTerrainState.WriteCellTerrain`; the revive-as-mad and
    transform-on-death handlers use it. Covered by
    `CombatRestoreToArenaTests`. Labelled divergences: cleared entries
    are removed rather than zeroed (cell (0,0) only), live cloud/pool
    overlays still mask the written terrain, and a failed revive leaves
    the creature on the grid.
  - Done 2026-12-14: IsValidCreatureLoc (cbtmap.pas:576-617) at another
    cell. `TryRestoreToArena(combatant, position, moving)` sets the arena
    position before the probe (lines 590-591) and leaves it set on
    failure. The icon size uses the line 589 `$7F` mask; sizes 1-4 agree
    with placement's `$07`, and sizes 5-127, which index past
    iconDelta[1..4] in the source (SOURCE DEFECT), are rejected before any
    state changes. Covered by `CombatRestoreToArenaTests`, including all
    256 icon-dimension bytes.
  - Done 2026-12-14: combat.pas:425-434 UndoMove goes through
    `TryRestoreToArena` at the start cell with moving=False and shares
    MoveMenu's exit tail (movement below 2 half-steps dropped). If the
    start cell is no longer valid, the creature is still put back there
    and its turn ends (line 429, ManualControl lines 245-250). PORT
    DEFECT (shared with the revive callers): the source then drops the
    creature from the grid at the next BuildArenaArrays while it stays
    in play; the port keeps it on its start cells.
  - Done 2026-12-14: magic.pas:2142 SpellDimensionDoor goes through
    `TryRestoreToArena` at the spell's ground cell with moving=False
    (`CombatSpellEffectDispatcher.DispatchDimensionDoor`).
  - Remaining: condition-15 gate-in does not go through
    `TryRestoreToArena`.
  - Condition 15 / EffGateInDeadAllies (effhndlr.pas:1646-1724): ported
    with the terrain-23 check and the full target/placement retry
    search (2026-12-14). Remaining: ReviveDeadCreature's recentering,
    "gates in" message and CountTeams; the source's off-arena hang and
    nil reads are labelled SOURCE DEFECT and skipped or ended.
  - The grid is rebuilt for each query instead of at each source
    BuildArenaArrays call. Checked 2026-12-14 (static source reading, no
    runtime capture). BuildArenaArrays runs at combatst.pas:738 and 792
    (placement), cbtacts.pas:426 (each move step), cbtmap.pas:567
    (CreatureDowned), cbtmap.pas:613 (IsValidCreatureLoc success) and
    fxengine.pas:673 (PutOutOfPlayWithStatus). Every arenaLoc
    x/y/size write is followed by one of these before a grid read, with
    two exceptions:
    - cbtmap.pas:594 (IsValidCreatureLoc failure) zeroes size after
      lines 590-591 have already moved x/y, and does not rebuild. Until
      the next rebuild, the grid still shows the creature at its old
      cells. After that rebuild it is not on the grid at all, though it
      stays in play. For the revive callers (fxengine.pas:1088) size was
      already 0, so this reduces to the existing PORT DEFECT in
      TryRestoreToArena. For combat.pas:429 UndoMove and
      magic.pas:2142 SpellDimensionDoor, the creature was on the grid.
      UndoMove and Dimension Door now go through TryRestoreToArena, so
      their failures reduce to the same PORT DEFECT.
    - cbtacts.pas:1977-1979 VictoryCheat zeroes the enemies' size
      without a rebuild. The AI turn continues (combatai.pas:641-643
      ignores the result), so a grid read before combat ends would still
      see the dead enemies. No such read has been traced; not verified.
    - Not a timing difference: from charhlp.pas:1331 (inPlay := 0) to
      CreatureDowned (cbtacts.pas:358-360, fxengine.pas:1022-1026), the
      source grid still holds the downed creature, but the port does not.
      Only the HP-zero handlers run in that window. Revive-as-mad and
      transform probe through ProbeDirection, which skips the creature's
      own slot (cbtmap.pas:496-497). Explode-on-removal and
      ProcessExplodingCreatures list neighbours with
      Pathing.BuildTargetList, which reads arenaLoc.size directly
      (pathing.pas:273), not the grid. So nothing observable differs.
    - Out of combat scope: SpellSlowPoison and SpellNeutralizePoison set
      inPlay := 1 without restoring size (magic.pas:1384, 2021). They are
      CombatOk 0, so this cannot happen in combat.
    - Corrected 2026-12-14: the magic,SpellDimensionDoor mapping row
      said the caster is never moved. IsValidCreatureLoc writes
      arenaLoc.x/y (lines 590-591) and rebuilds the grid on success
      (line 613), so the caster moves. The SOURCE DEFECT is that locOk is
      never checked.

  Status: Partial.
- 2026-12-13, Phase 2 (Partial, weapon attacks): `ChampionsOfKrynn.Core.Combat.Events`
  defines ordered events (sound cue, attack line with manner and shown
  damage, lost spell, goes down with status, CreatureDowned, creature
  message). Melee, ranged, no-weapon, sweep ("sweeps" first), opportunity
  (from behind, cbtacts.pas:520) and guard attacks record them on
  `CombatAttackResult.Events` / `CombatSweepAttackResult.Events`, and
  `CombatEncounterAction.Events` concatenates an action's attack events.
  The RollAttacks helpless branch ("slays helpless", hpCur + 5 as a
  wrapped Byte) and disruption through KillCreature (condition 13 and
  CreatureDowned) are now ported. Remaining for Phase 2: events for spells,
  turn undead, flee, morale, effect kills, missile flight and movement
  steps; the ranged Protection from Normal Missiles avoidance path records
  no events; the per-call single-phase attack loop still differs from the
  source's loop over every phase. Presentation does not read the events
  yet (Phase 3).
- 2026-12-13, Phase 3 (Partial, weapon attacks and bottom line):
  `CombatMessagePanel` models the combat message area (columns 23-38,
  rows 10-21: PrintCreatureMessage, DisplayCreatureName colours,
  DisplayMessageWindow wrap and curRow, ClearMessageWindow), and
  `CombatAttackMessageBuilder` lays out the Phase 2 events as
  ProcessAttackResult and KillCreature print them. Each step carries its
  panel lines, the sound it starts (hit/miss per swing, CreatureDowned)
  and the downed creature whose skull flashes during it; MonoGame draws
  the lines, plays the step sounds, and no longer plays attack sounds from
  the action cue or runs a separate skull phase. Bottom-line messages are
  queued in order: "can't go there", "Not with that weapon"
  (combat.pas:510-511), "Magic On"/"Magic Off" (284-286), "Your Teammate is
  Dying" (388-389), "Escape is blocked", "Nothing Happens..." and the
  camp-only spell refusals. The plan's `CombatPresentationTimeline` name
  was not used; the step list from `CombatActionMessageBuilder` serves as
  the timeline. Remaining (the GONE-status skip of the attack line,
  cbtacts.pas:334, and the move of the last one-message steps to
  events were done 2026-12-15, and the spell cast line (CastMessage)
  the same day): "That doesn't work" is routed by the locked victory cheat;
  `Uint8Str` formatting matches plain conversion for the attack line and
  is not mapped separately; step durations are PauseOnly-based but the
  attack frame, missile and move timings are Phase 4.
- 2026-12-13, Phase 4 (Partial, source timing): `MonoGameCombat` no
  longer uses the 0.35 s action frame or the `1 + gameDelay × 0.12`
  scaling. Every MakeAttack (main, sweep target, opportunity, guard,
  ranged) records `CombatAttackFrameEvent` / `CombatAttackFrameEndedEvent`
  (cbtacts.pas:910-914, 955-958); `CombatAttackMessageBuilder` turns them
  into a 100 ms attack-frame step, keeps the attack frame through the
  swing lines, and for a ranged attack adds a missile flight step that
  starts the missile's sound. `CombatMovingIconAnimation` ports
  CombatAnimateMovingIcon (charhlp.pas:1048-1243) as timed blits with their
  view scrolls; weapon missiles use AnimateMissile's pace in ms and spells
  fly picture 18 in 4 frames at pace 30 (magic.pas:964, and each further
  target, 1147-1153). Player moves are instant; a drawn AI move shows for
  one display frame (no source Delay); Auto and party quick fight hold
  Delay(200) (combat.pas:297, 571). `CombatViewportState.ScrollTo` now
  moves only the axis outside the delta box (cbtmap.pas:357-366).
  Tests: `CombatAttackTimingTests` (gameDelay 0-9),
  `CombatMovingIconAnimationTests`, `CombatMovingIconFacingTests`,
  viewport and session holds. SOURCE DEFECT found: the flight's walk back
  reapplies the step it stopped on, which can repeat forever; the port
  ends such a flight on the target. A readied primary weapon of item type
  28 or 29 flies a second missile on every attack (cbtacts.pas:917-919;
  SOURCE DEFECT: no nil check on equipped[0]). Phase 4 scope is complete.
  Left to later phases: opportunity
  attacks are still shown before the move step instead of between the turn
  and CombatMoveCreature; spell flights start from the caster's cell at
  presentation time; the soundIds[8] command before the branch sound;
  the attack frame is drawn whatever the icon's visibility. No reference
  timing capture, so nothing is Verified.
- Phase 5, creature info panel (2026-12-13). `CombatCreatureInfoLayout`
  ports CombatPrintCreatureInfo (charhlp.pas:606-641) together with
  PrintHitPoints (585-604, combat-panel call only) and PrintArmorClass
  (573-583):
  - The name in DisplayCreatureName colours.
  - "Hitpoints" with the value at column 33: 14 below the maximum, else 10.
  - "AC" with |acCur[0] - 60| at column 26, with "-" above 60.
  - The readied weapon through PrintItemString in the message window from
    row 7, including the Detect Magic mark.
  - statusNames / "(Helpless)" / "(Casting)" in White at curRow + 2.

  `CombatCreatureInfoPanel` keeps the panelDirty rule: it prints only
  while dirty, then clears the flag.

  Core records a `CombatCreatureInfoEvent` snapshot at the redraw points
  the rules own, because the AI runs ahead of presentation:
  - turn start (combat.pas:209);
  - MakeAttack's attacker (cbtacts.pas:898/911);
  - the mover again after an attack of opportunity (cbtacts.pas:494/524);
  - the player's cast (cbtacts.pas:1279).

  MonoGame redraws live for:
  - the command menu (combat.pas:311);
  - the aim target (cbtacts.pas:1532);
  - the manual cursor, with ClearBox when the cell is empty
    (cbtacts.pas:1656).

  Calls with no panelDirty := 1 before them (combatai.pas:895,
  effhndlr.pas:1034/1499, magic.pas:2426/2459/2497/2564) are no-ops in the
  source and are not recorded. The invented "Unarmed" line is gone.

  SOURCE DEFECT: statusNames holds only 0-8 (gdconsts.pas:400-401). Removed
  (9) and Exploded (10) read past the table. The port shows "Battle Axe" and
  "" for them, an inference from declaration order only.

  Tests: `CombatCreatureInfoLayoutTests` (every byte of HP pairs and AC,
  every status, the status-row placement),
  `CombatCreatureInfoPanelTests`, the print-attachment test in
  `CombatAttackTimingTests`, the cast print in `CombatScreenSessionTests`,
  and the Core redraw-point tests.

  Remaining:
  - The turn undead target print (cbtacts.pas:708), because
    CombatTurnResult carries no events.
  - The weapon name is resolved when presented, not at rule time.
  - PrintHitPoints' forceMagenta/showMaximum branches, which are used
    outside combat.
  - DisplayCombatInterface (palette, frame, forced ScrollView) stays
    renderer-owned and unmapped to Phase 5.

  Status: Partial.
- Phase 6, downed and removed creatures (2026-12-13).

  Correction to the plan text: CreatureDowned does not draw the skull over
  the still-drawn icon. `UpdateCombatMapTile` (cbtmap.pas:541) writes the
  terrain into the view buffer before the first `FlushView`, so the skull is
  shown over the pre-corpse terrain. What the source does keep is the icon
  through the messages before CreatureDowned, which the port had lost
  because the rules run ahead of presentation.

  Core:
  - `CombatSession.CreatureDowned` ports the rules half of cbtmap.pas:516-574
    and records a `CombatCreatureDownedEvent` for every source caller:
    ProcessAttackResult, KillCreature, InflictNonWeaponDamage paths
    (through `ResolveHitPointZeroEffects`), ProcessExplodingCreatures and
    turn undead's destroy branch (now called, while the target is still
    in play, cbtacts.pas:713-714).
  - `CombatSession.KillCreature` is shared by disruption, the poison kill
    ('is Poisoned', PauseOnly, 'is killed'; effhndlr.pas:1421-1426) and
    the effect-60 removal explosion ('explodes!', effhndlr.pas:1365), with
    explicit `CombatPauseEvent` / `CombatMessageWindowClearedEvent`.
  - `PutOutOfPlayWithStatus` takes the message and records a
    `CombatCreatureRemovedEvent` ('Got Away', 'is turned').
  - `ProcessExplosionQueue` records 'explodes.' with the pause.
  - Session events are drained into the command's own events where they
    happen (attacks, turn undead); the coordinator and screen session
    attach the rest to the action (`TrailingEvents`), and `EndRound` to
    `CombatRoundResult.Events`.
  - `CombatTurnResult.Events` records 'turns undead...', each target's
    side-panel print, the destroy/turn messages and the clears.
  - SOURCE DEFECT: the already-downed check reads an uninitialized index
    (cbtmap.pas:533-536). The port treats it as never matching, which is an
    inference. A second CreatureDowned (KillCreature on a Dying party
    member) flashes again and records a second body over the corpse.
    Another SOURCE DEFECT: `downedCount` has no bound against the
    eight-entry array.
  - Port guard: `ResolveHitPointZeroEffects` skips creatures already off
    the arena until `RestoreArenaIcon` (revive, transform, condition-15
    gate).

  Presentation:
  - Skull slot fixed: slot 24 (COMSPR 11), not 25 (the cursor).
  - The skull is drawn on each footprint tile in view.
  - Icons of creatures with pending downed/removed events stay drawn until
    the skull step starts or the removal message ends. Exploded icons are
    drawn (cbtmap.pas:398).
  - A party body's pre-corpse terrain shows until the skull step ends.
  - Removal steps centre the view (delta 3).
  - Round-end events play after the round's last action.

  Tests: `CombatCreatureDownedTests`, plus new cases in
  `CombatTurnUndeadCommandTests`, `CombatFleeCommandTests`,
  `CombatAttackMessageBuilderTests` and `CombatActionMessageBuilderTests`.
  The KillCreature expectations in `CombatAttackEventTests` and
  `CombatAttackMessageBuilderTests` now include fxengine.pas:258-259.

  Remaining:
  - Done 2026-12-14: spell downs now follow their own damage messages
    (Phase 2 spell events).
  - Surrender bypasses PutOutOfPlayWithStatus (PORT DEFECT in
    `CombatMoralePolicy`).
  - The combat 'dies from poison' caller.
  - Turn undead's per-target scroll.
  - The outside-combat CreatureDowned branch.
  - `MonoGameCombat` icon holding, terrain hold and round-event ordering
    have no unit tests and need User Acceptance.

  Status: Partial.

- Phase 7, AI turn and manual-control fidelity (2026-12-14).

  Core:
  - `CombatAiTurn` runs a computer turn one policy pass at a time
    (`CombatEncounterCoordinator.BeginTurn`); `RunCurrentTurn` and `Run`
    drain it as before.
  - CombatAiControl's opening now runs once per turn in source order
    (combatai.pas:72-92): CheckKeystroke, end of actions when out of play,
    the approach-pattern roll (moved out of `CombatAiPolicy.Decide`, which
    rolled it on every pass), CheckMorale unless the turn already ended,
    then "flees in panic". Morale moved out of `Decide` too.
  - `CombatAiKeystrokeService` ports CheckKeystroke (lines 606-648), read
    from `CombatEncounterOptions.ReadKey` at the source's three call sites
    (lines 72, 105, 384). Space clears quick fight for every combatant with
    npc < $80 that is not Animated; when that is the current creature, its
    initiative becomes 20 and its turn ends. The source does not step
    `roundIndex` back here (contrast combat.pas:289), so the creature does
    not act again that round. Alt-M records a `CombatBottomLineEvent`.
    SOURCE DEFECT kept: an unprefixed '2' or '-' matches Alt-M or Alt-X.
  - CheckMorale corrections (lines 659-702):
    - A turned creature prints "is forced to flee" and keeps effects 74/75.
    - The morale check no longer resets movement.
    - A slow creature with Intelligence 5 or less now fights on
      (`CombatMoraleOutcome.Falters`) instead of fleeing.
    - A surrender goes through `PutOutOfPlayWithStatus` ("Surrenders",
      hit points zeroed, actions ended). This closes the PORT DEFECT that
      Phase 6 recorded.
  - Actions from a computer turn are marked `ComputerControlled`; a move
    records its `From`/`To` cells.

  Presentation:
  - With `PaceComputerTurns` (on in MonoGame), each pass waits until the
    queued presentation is shown, including the first pass after another
    creature's actions. MonoGame buffers the first key pressed meanwhile
    for the next CheckKeystroke. No menu is drawn during a computer turn.
  - The row-24 "Move/Attack, Move Left = n" line is shown for each AI step
    (lines 380-382).
  - The screen session passes the party's facing, so fleeing computer
    creatures run to the arena edge before AttemptFlee.
  - `CombatComputerViewRules` covers ScrollView for AI movement
    (gfxEnabled, SetCreatureFacing, and CombatMoveCreature's delta 2 and 3
    scrolls) and for AI attacks and sweeps (combatai.pas:558-560). The
    player's attacks no longer scroll the view.
  - Alt-Q/Alt-A (combat.pas:288-298) put every combatant on quick fight
    through TurnOnAuto and replay the same creature's turn under the
    computer at once. Before, that creature's turn simply ended. Done/Auto
    calls CombatAiControl without a second CreatureAction preparation.
  - Manual sweeps are also tried after a confirmed ally attack that turned
    the ally hostile. SOURCE DEFECT recorded in `CombatSweepRules` for a
    defender not among the adjacent enemies.
  - "Escape is blocked" and "Got Away" were already routed (Phase 3/6) for
    both the AI and the player's Flee prompt.

  Tests: `CombatAiKeystrokeServiceTests` (whole key × magic × creature
  domain), `CombatAiTurnTests`, `CombatComputerViewRulesTests`, new
  `CombatMoralePolicyTests` cases, the bottom-line case in
  `CombatAttackMessageBuilderTests`, and the paced-turn and Alt-Q cases in
  `CombatScreenSessionTests`.

  Remaining:
  - Done 2026-12-14: Alt-X runs VictoryCheat when `developer.unlocked`
    is set.
  - Done 2026-12-14: a key still waiting when a player's menu opens is
    now read by the menu (combat.pas:354) instead of dropped
    (`CombatScreenSession.TakeMenuKey`, replayed by `MonoGameCombat`).
    Only the first key since the last check is kept (PORT DEFECT).
    Tests: `KeyAfterTheLastComputerCheckIsHandedToTheMenu`,
    `KeyReadByCheckKeystrokeIsNotHandedToTheMenu`,
    `ComputerTurnKeyIsBufferedOnlyDuringAComputerTurn`,
    `InputEdgeTrackerTests.InjectedInputIsPressedUntilTheNextUpdate`.
  - Done 2026-12-14: no-weapon and launcher sweeps. The swept MakeAttack
    has no weapon argument (cbtacts.pas:648), so damage is CalcWeaponDamage's
    current profile (cbtacts.pas:272-278): the readied weapon's profile, a
    launcher's included, else the runtime current rolls/dice/modifier
    (`CombatAttackCommand.ExecuteSweep(session, attacker, defender)`), used
    by the AI and the screen. A runtime profile with no rolls or fewer than
    two sides does not sweep (PORT DEFECT). Tests:
    `LauncherSweepUsesTheReadiedLauncherDamage`,
    `UnconfiguredWeaponSweepUsesTheCurrentDamageProfile`,
    `UnconfiguredWeaponWithNoDamageRollsDoesNotSweep`.
  - Done 2026-12-14: the stale `inRange` term of AI gfxEnabled. A
    fleeing creature's step is also drawn while GDVars.inRange is left
    True by the last AiMoveAttack pass (combatai.pas:444, 499-503).
    `CombatSession.AiInRange` is set by attack passes, cleared by
    approach and guard passes, and reaches the view as
    `CombatEncounterAction.StaleInRange`. PORT DEFECT: inRange starts
    False in each combat instead of carrying over from the previous one.
    Tests: `FleeStepReadsInRangeLeftByAnEarlierAttack`,
    `FleeStepReadsInRangeClearedByAnEarlierApproach`,
    `StaleInRangeDrawsAnEnemyStepOutOfView`.
  - Done 2026-12-14: a reversing AI step is now taken.
    `CombatAiNavigation` ports the stuck handling (combatai.pas:421-440).
    A step back along lastMoveDir, or no walkable step, counts as stuck
    and rotates the approach pattern. The second stuck drops the target
    and calls AcquireTarget(255, 1, 0), finishing the round when there is
    none. The third sets movement to 0 without ending the turn. The
    reversing step is still taken unless it completes the action, and
    lastMoveDir records it either way. A flee step finishes the round
    when movement div 2 = 0 (line 386). Tests: `CombatAiNavigationTests`,
    `FleeingAiStopsWhenItsMovementIsSpent`.
  - Done 2026-12-14: the order of item/spell/turn selection relative to
    fleeing. CheckMorale only sets the flee flag (combatai.pas:87-90); a
    fleeing creature still tries SelectItemToUse, its queued spell,
    TurnUndeadAi and SelectSpellToCast (lines 93-102) before the
    move/attack loop. `CombatAiPolicy.Decide` now returns Flee after turn
    undead and spell selection, and only once a target is acquired
    (lines 107-111: otherwise FinishRound). A party-side fleeing creature
    bandages before its flee steps (lines 491-493). PORT DEFECTs:
    AcquireTarget, condition 14 and equipment swaps still run before turn
    undead and spell selection; the bandage follows the step's
    CheckKeystroke. Tests: `FleeingCreatureWithoutTargetFinishesInsteadOfFleeing`,
    `FleeingCreatureStillCastsAvailableSpell`,
    `FleeingClericStillTurnsUndead`, `FleeingCreatureStillUsesItsItemFirst`,
    `FleeingPartyCreatureBandagesBeforeRunning`.
  - Done 2026-12-14: condition 14 fires once per turn, on the first pass
    (combatai.pas:490; `CombatAiTurn.ConditionFourteenTriggered`), instead
    of on every pass. Its placement before turn undead and spell selection
    stays the PORT DEFECT above. Test:
    `ConditionFourteenFiresOncePerTurnAcrossApproachSteps`.
  - MonoGame key capture and pacing need User Acceptance.

  Status: Partial.
- Phase 8, EndOfRound (2026-12-14). combat.pas:366-389 now runs in
  source order in `CombatSession.EndRound`.

  Core:
  - Game time: AdvanceTime(1, 1) adds a minute, then TimeOutEffects
    ages every creature through `Character.TimeOutEffects` (renamed from
    `AdvanceCampEffects`, now shared with camp). The walk is head-first,
    and a run-out effect's handler is called while it is still listed and
    only when it was added with onRemove (fxengine.pas:285-286). The
    second-effect head revisit (gametime.pas:139-141) is kept as a SOURCE
    DEFECT. The previous combat aging walked tail-first, removed each
    effect before its handler and ran the cloud, acid, effect-60 and
    regeneration hooks whatever their onRemove; it has been deleted.
  - The walk now applies RemoveEffect's ability recalculation for
    effects 14, 12 and 38 after unlinking (fxengine.pas:297-300). Camp
    skipped it too.
  - UpdateHostileHpPercent is session state
    (`CombatSession.HostileHitPointPercent`), sampled at `Start`
    (combatst.pas:863) and in EndRound after the aging (line 375).
    Computer turns read it; before, every turn recomputed it from live
    hit points.
  - Condition 19 (effects 23, 56 and 11), ConsiderTerrainEffects(b = 0)
    and the dying bleed run per creature. The port's extra end-of-round
    Feebleminded scan was removed: only condition 13 queues an explosion.
  - SOURCE DEFECT (inferred): TransformOnDeath adds effect 60 without
    onRemove (effhndlr.pas:1045), so the animated corpse's timer runs out
    without exploding.

  Tests: `CombatEndOfRoundTests` (aging order, head revisit, tail stop,
  onRemove gate, Friends recalculation, hostile percentage start, carry,
  in-round wound and post-aging sample). Updated the Feebleminded tests
  in `CombatSessionTests` and `CombatCreatureDownedTests` to queue
  through condition 13, and two `CombatAiTurnTests` morale cases to
  wound the hostile before the start-of-combat sample.

  Remaining:
  - PORT DEFECT: acid-pool damage bypasses InflictNonWeaponDamage
    (conditions 6 and 20, damage and Goes Down messages, lost spell).
  - PORT DEFECT: the explosion queue is processed at round end, not
    after each creature's action (combat.pas:126).
  - ScrollView (line 391) is not modeled.
  - The screen session carries 0 into each combat as the previous
    hostile percentage (seen only with no hostile maximum HP).

  Status: Partial.

- Phase 8, thrown-weapon treasure (2026-12-14). Rechecked the
  implementation from the Phase 8 WIP commit against
  cbtacts.pas:925-949 and updated the mapping. Nothing in the C#
  code needed fixing.
  - `CombatSession.SpendRangedItem`: unless a hoopak is readied, a stack
    above quantity 0 loses attacksMade[1] (reset per RollAttacks,
    line 789). An item left at quantity 0 is removed. When the readied
    weapon is throwable and the item's effect is not 23, an unreadied
    copy first goes to `ThrownTreasure`, in throw order. SOURCE DEFECT:
    the Byte decrement wraps.
  - List position: prevTreasure is reset each combat (combatst.pas:842).
    ECL treasure (eclvm.pas:1080-1090) and hostile items
    (postcbt.pas:75-92) are prepended. So the copies are the tail of
    treasureItems, which is what `PostCombatLoot.AppendThrown` builds. Both
    post-combat paths (`PostCombatScreenSession`, `EclCombatEventHandler`)
    drop them when the party fled or was destroyed (postcbt.pas:660-683).
  - DetermineLootExp stops at prevTreasure (postcbt.pas:101-105), so the
    last copy earns no plus experience (`PostCombatLoot.ExperienceItems`,
    SOURCE DEFECT, now recorded in the mapping).
  - After a removal, the AI and manual paths re-resolve the readied weapon
    (RecalcStats, line 949). An adjacent throwable is a melee attack and
    spends nothing (combatai.pas:569-572, cbtacts.pas:1567-1572).
  - Tests: `CombatThrownWeaponTests`, `PostCombatLootThrownTreasureTests`.
  - Remaining for MakeAttack: the CombatIconVisible guards on the facing
    redraws.

  Status: MakeAttack stays Partial (facing guards only).

- Phase 8, zone movement modifier for movement and flee (2026-12-14).
  The zone modifier is zone1 `modPartyMove` (0x6E4), added to the
  party side's movement in CalcCreatureMovement (cbtacts.pas:246-250),
  which AttemptFlee (lines 531-553), HighestEnemyMovement
  (lines 1436-1453) and CheckMorale (combatai.pas:693-694) all use.
  - The plumbing was already in place: the ECL path reads the word from
    GBVM memory, the MonoGame path reads `KrynnWorldState` through
    `ExplorationSession.CombatMovementModifier`, and both reset it after
    combat (postcbt.pas:696). It had no tests; added them.
  - Fixed: `CombatMoralePolicy` halved its own movement twice, so a
    failed check fled only when the creature was twice as fast as every
    enemy. The source compares HighestEnemyMovement with
    CalcCreatureMovement div 2, both in squares, so it flees when no
    enemy is faster. The routine's own doc comment ("at least twice as
    fast", combatai.pas:655) disagrees with its code; the code governs.
    `CombatAiTurnTests.SlowIntelligentCreatureSurrenders` relied on the
    old halving and now makes the creature slower than the player.
  - Tests: `CombatFleeCommandTests` (ZoneModifierSpeedsAFleeingPartyMember,
    ZoneModifierSpeedsPursuingPartyMembers,
    HighestEnemyMovementTakesTheFastestInPlayEnemy,
    ZoneModifierUsesTheSourceByteAssignment), `CombatMoralePolicyTests`
    (FleesWhenNoEnemyIsFaster, ZoneModifierDoesNotSpeedAnEnemyCreature,
    ZoneModifierSpeedsAPartySideCreature), `CombatScreenSessionTests`
    (ZoneMovementModifierReachesThePartysRoundMovement).

  Remaining:
  - AttemptFlee's CountTargets(creature, 255) is modeled as "any in-play
    opposing creature" rather than through BuildTargetList.
  - Reference comparison.

  Status: HighestEnemyMovement Implemented; AttemptFlee, CheckMorale
  and CalcCreatureMovement stay Partial.

- Phase 8, spell multi-target selection (2026-12-14).
  `CombatSpellTargetSelection` (from the Phase 8 WIP) ports
  cbtacts.pas:1114-1248 SelectCombatTargets for area type 5 and the
  separate (area and 3) + 1 picks; the screen and the AI coordinator drive
  it.
  - Fixed: leaving the aim menu before the first pick of a type-5 spell
    returned to the command menu. The source sets cast True (line 1124)
    and only clears it for the separate picks (line 1244), so the spell
    is cast and spent on no target. Ported as a `SOURCE DEFECT`
    (`CombatScreenSession.CancelSpellPicks`).
  - Tests: `CombatScreenSessionTests`
    (HoldPersonTakesSeparatePicksAndRefusesRepeatsAndTheCaster,
    HoldPersonWithNoPickIsNotCast,
    WeightedSpellLeftBeforeAnyPickIsSpentOnNoTarget,
    ItemSpellCastsOnEverySeparatePickInOrder), plus the existing
    `CombatSpellTargetSelectionTests` and `CombatEncounterCoordinatorTests`.
  - Marked `PORT DEFECT`: the player's spell aim list has no
    CalcSpellRange check (AimTargetMenu, lines 1508-1527), so an
    out-of-range pick is accepted and the whole cast is then refused.
  - Remaining: type 15's no-creature fallback (lines 1180-1193); picks
    are made when the cast begins, not when it resolves (magic.pas:946);
    Faerie Fire 79, Charm Monsters 81, Hold Person 23/49 and Hold
    Monsters 94 have no production combat profile, so only item spell 63
    casts through the loop end to end.

  Status: SelectCombatTargets stays Partial.

- Phase 2/3, spell events in the ordered stream (2026-12-14).

  Core:
  - `CombatNonWeaponDamageService` ports the in-combat part of
    fxengine.pas:974-1033 InflictNonWeaponDamage that follows the damage
    reduction. It does nothing for zero damage or a creature out of play
    (lines 989-990). Otherwise it records
    `CombatNonWeaponDamageEvent` (the damage and elementMask), clears
    castOk, and records `CombatSpellLostEvent` for a caster, whose spell
    and actions end. For a creature now out of play it records
    `CombatNonWeaponGoesDownEvent` (its status), then RemoveEffectsHp0,
    condition 13, and CreatureDowned or `CombatPauseEvent`. It ends with
    `CombatMessageWindowClearedEvent`. `DamageText` and `GoesDownText`
    give the source strings; every elementMask is tested, and masks 0 and
    8 read "from Magic".
  - ResolveSpell (including Bless/Curse through `CastOneSideService`) and
    the dispatcher's single and area damage use it.
  - Per target, ResolveSpell records "is Unaffected" as a paused
    `CombatCreatureMessageEvent`, after that target's damage events. It
    records a taken effect's message as a `CombatSpellPresentationEvent`.
  - The Potion of Speed's "is Cured", and Enlarge's and Reduce's
    messages, are paused `CombatCreatureMessageEvent`s. Enlarge now
    prints the source's lowercase 'is unaffected' (magic.pas:1279).
  - `CombatSpellEffectDispatcher.Dispatch` records the cast's own steps
    first, then collects the session's events into
    `CombatSpellEffectResult.Events`. `CombatEncounterAction.Events`
    places them after the other action events and before the trailing
    ones. `PresentationEvents` is unchanged for the console and the cue
    service.

  Presentation:
  - `CombatAttackMessageBuilder` lays out the new events:
    - The damage line from row 10 with damageSnd (command 3) and one pass
      of the slot-23 damage flash, then PauseOnly.
    - "lost a spell" at row 12, and "Goes Down" at curRow + 1.
    - Spell flights and target messages, in event order.
  - `CombatActionMessageBuilder` reads spells only from the stream and
    puts "uses an item" before the spell's events.
  - MonoGame draws the damage flash for its four frames and scrolls to
    the creature.

  Tests: `CombatSpellEventStreamTests` and
  `CombatSpellMessageBuilderTests`. In `CombatActionMessageBuilderTests`,
  the potion and cure tests now build their actions from the stream.

  Marked `PORT DEFECT`, still applying damage directly without the
  events:
  - the effect explosion (fxengine.pas:1129);
  - the removal explosion (effhndlr.pas:1371);
  - immolate (effhndlr.pas:1293);
  - zap (effhndlr.pas:1466);
  - LightningAttackAt (magic.pas:1823, not yet reachable);
  - the existing acid pool note.

  Also marked `PORT DEFECT`: `EffectCureService`'s lowercase "is cured".

  Remaining:
  - The other combat RemoveEffectWithMessage callers (Cure Blindness,
    Cure Disease, Remove Curse, Haste/Slow) wait on their profiles.
  - The cast line is shown since 2026-12-15 (Phase 3).
  - Damage-flash timing has no reference capture.

  Status: InflictNonWeaponDamage, AddEffectWithMessage and
  RemoveEffectWithMessage are Partial.

- Phase 2/3, the last one-message steps as events (2026-12-15).

  Core:
  - `CombatFleeCommand` records `CombatBottomLineEvent("Escape is
    blocked")` in the session's events for a blocked escape
    (cbtacts.pas:552), where an escape records "Got Away".
  - `CombatTurnUndeadCommand` records `CombatBottomLineEvent("Nothing
    Happens...")` before the final ClearMessageWindow when nothing was
    turned (lines 729-730). `turnedAny` (and `CombatTurnResult.AnyTurned`)
    is now set when the roll succeeds (line 706), before
    PutOutOfPlayWithStatus, as in the source.
  - `CombatSpellCommand` records "Begins Casting" as a paused
    `CombatCreatureMessageEvent` on both delayed paths (cbtacts.pas:1291).
  - New `CombatYellCommand` wraps `YellTauntService`, locks each taunted
    creature's target, and records `CombatEffectMessageEvent` "wants to
    kill <name>" per creature (fxengine.pas:240, AddEffectWithMessage's
    PrintNameStringAnim with the effect flash and ClearMessageWindow).
  - `CombatEncounterAction.ItemUse` (`CombatItemUsedEvent`, viewchar.pas:
    782-790) comes before the spell's events in `Events`, and
    `CombatItemLineClearedEvent` (magic.pas:984) after them. The
    coordinator sets it for a non-scroll item that was not delayed, on
    all three item paths; `ExecutePlayerSpellAt` and the AI item path now
    also set `CastDelayed`, which they left false.
  - Marked `PORT DEFECT` in `CombatSpellCommand`: item and scroll casts
    take the castTime delay; the source's UseItem calls Magic.CastSpell at
    once (viewchar.pas:795-806, combatai.pas:240).

  Presentation:
  - `CombatAttackMessageBuilder` lays out `CombatEffectMessageEvent`
    (effect flash, wrapped in the message window), `CombatItemUsedEvent`
    ("uses an item" from row 10, PauseOnly, clear; the item line set
    until `CombatItemLineClearedEvent`). Its `itemLine` parameter is gone.
  - `CombatActionMessageBuilder.Build` is now a thin wrapper over the
    action's events; the follow-up steps built from `Flee`,
    `TurnUndead`, `Taunted` and `CastDelayed` are removed.
  - Visible change: "uses an item", "Begins Casting" and the taunts are
    now panel lines, so a message longer than 16 characters wraps
    (for example "wants to kill" / "Tas").

  Tests: `CombatYellCommandTests`,
  `CombatFleeCommandTests.BlockedEscapePrintsEscapeIsBlocked`,
  `CombatTurnUndeadCommandTests.NoUndeadPrintsNothingHappensOnTheBottomLine`
  and `FailedRollsPrintNothingHappens`,
  `CombatSpellCommandTests.CastWithACastingTimeRecordsBeginsCasting`
  (castTime 0-9), `CombatEncounterCoordinatorTests`
  (`PlayerItemUsePrintsUsesAnItemOnlyForANonScroll` and the AI item
  event order), and the updated `CombatActionMessageBuilderTests`,
  `CombatSpellMessageBuilderTests.ItemLineStaysOnEverySpellStep` and
  `CombatScreenSessionTests.YellRecordsTheCreaturesItTaunts`.

  Remaining: the cast line (CastMessage); the condition-9 "is
  Unaffected" veto for the yell taunt. Awaiting User Acceptance.
