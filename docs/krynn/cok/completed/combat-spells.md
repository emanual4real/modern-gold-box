# Combat spells: completed work

Related: [pending](../pending/combat-spells.md), [how casting works](../reference/combat-spells-notes.md).

| Group | Spells | Notes |
|---|---|---|
| Original does nothing (**source defects**, recorded 2026-12-13; **done** 2026-12-14) | Cure Critical Wounds, Cause Critical Wounds, Dispel Evil, Flame Strike, Slay Living, Entangle, Faerie Fire, Invisibility to Animals, Cloudkill, Cone of Cold, Feeblemind, Animate Dead, Restoration, Cone blast (item) | Empty handlers in this release, marked SOURCE DEFECT in `pascal-routine-mapping.csv`. No-op combat profiles cast and spend them.  |
| Camp-only (combatOk 0) from a scroll or effect item (**done** 2026-12-17) | Friends, Read Magic, Find Traps, Slow Poison, Knock, Strength, Cure Disease, Neutralize Poison, Raise Dead | Cast only through `viewchar.UseItem`, which never reads combatOk: at once (no cast delay), on SelectCombatTargets' targets (the caster for area 0, one pick for Slow Poison), with the camp handler. EndActions is skipped (viewchar.pas:807-809), so the caster keeps its initiative for the round. Profiles in `SourceCombatSpellCatalog.CampOnlyProfiles` (CombatAllowed false); memorized casts are still refused with 'Camp Only Spell'. Knock (effect 0) and Raise Dead (empty, SOURCE DEFECT) are spent to no effect. Tests: `CombatCampOnlySpellTests`. |
| A: one effect plus a message (**done** 2026-12-13) | Shield, Resist Fire, Invisibility (both), Mirror Image, Prayer, Protection From Normal Missiles, Minor Globe, Detect Invisibility, Detect Magic (77), Spiritual Hammer, Ray of Enfeeblement, Cause Blindness, Cause Disease, Bestow Curse, Blink, Silence, plus item spells | Production combat profiles added; see the group A section for what remains. |

`SpellDimensionDoor`, `SpellFireShield`, `SpellEnlarge` and `SpellReduce` are
still **Partial** in the mapping, although their combat work is recorded here.
Their gaps are in [pending](../pending/combat-spells.md).

## Completed spell profile items

### Step 0: plumbing (do before more combat work)

The problems are described in
["How a combat spell resolves"](../reference/combat-spells-notes.md#how-a-combat-spell-resolves).

- [x] Stop the AI casting a spell that has no profile. 2026-12-14:
      `CombatEncounterCoordinator.HasCombatProfile` is passed to
      `CombatAiPolicy.Decide` (memorized spells) and
      `CombatAiItemSelectionService.Select` (item spells, checked on the
      cast id, effect and $7F). A spell without a profile is declined as a
      failed pick, so the source's random draws are unchanged. Marked
      `// Unimplemented:` because the original AI would cast it; remove the
      check once groups B-D are done. Tests:
      `CombatAiPolicyTests.NpcDoesNotSelectMemorizedSpellWithoutCombatProfile`,
      `SpellWithoutCombatProfileUsesTheSourceDrawsOfADeclinedPick`,
      `CombatEncounterCoordinatorTests.AiDoesNotCastMemorizedSpellWithoutCombatProfile`,
      `AiDoesNotUseItemWhoseSpellHasNoCombatProfile`. Without the check,
      both coordinator tests throw "Combat spell profile 21 is unavailable."
- [x] Let the AI cast a memorized spell outside the caster's class.
      Done 2026-12-14: `CombatSpellCommand.Begin` takes `computerCaster`,
      which `CombatEncounterCoordinator` sets only on the AI's
      `CombatAiIntent.CastSpell` route, and then skips
      `MagicSpellRules.ClassCanCastSpell`. The source checks the class only
      when it builds the player's menu (magic.pas:733-737
      GenerateSpellList, reached through cbtacts.pas:1269-1270 SpellMenu
      when spell = 0); the AI gathers every memorized spell
      (combatai.pas:266-272) and casts through combatai.pas:294 ->
      cbtacts.pas:1252 CastSpellCombat -> magic.pas:907 CastSpell, which
      never checks it. The player's combat menu filters by class on its own
      (`SpellMenuListBuilder` Memorized mode and `SpellCastSelectionBuilder`,
      both `inCombat: true`), so the check stays as a port guard for player
      casts and `BeginAtPosition`. Test:
      `CombatSpellCommandTests.ComputerCasterSkipsTheClassCheckForAMemorizedSpell`.
      Still unverified: whether shipped monster records memorize a spell
      their class cannot cast.
- [x] Show a player's failed cast on the bottom line. Done in d75a26f8:
      `CombatScreenSession.ReportFailedCast` queues the refusal from
      `CastOnTargets` and `CastGroundTarget` for `TakeBottomLine`, which
      `MonoGameCombat.AdvanceBottomLine` draws for PauseOnly
      (charhlp.pas:965-971); `Status` keeps the text too. Test:
      `CombatScreenSessionTests.RefusedPlayerCastPrintsOnBottomLine`.
      The port-only "No spells are available to cast." and "The ground
      target is out of range or line of sight." stay on `Status`: the
      source prints nothing there (the Cast option needs a castable spell;
      AimTargetMenu, cbtacts.pas:1517-1528, simply omits 'Target ').
- [x] Fix `CombatScreenSession.SelectScrollSpell`: it reports "That is a
      camp-only spell." for any spell without a profile, including
      combat-legal ones.
- [x] No-op profiles that cast and spend the spell, each with a
      `// SOURCE DEFECT:` comment citing the empty handler (table in
      "Source handlers with empty bodies"): 72 Cause Critical Wounds,
      73 Dispel Evil, 74 Flame Strike, 76 Slay Living, 78 Entangle,
      80 Invisibility to Animals, 91 Cloudkill,
      92 Cone of Cold, 93 Feeblemind, 98 Cone blast, 36/90 Animate Dead,
      56 Restoration, and 71 Cure Critical Wounds. 2026-12-14:
      `SourceCombatSpellCatalog.EmptyHandlerProfiles` marks them
      `EmptySourceHandler`; `CombatSpellEffectDispatcher` returns before any
      roll, save or Minor Globe check (without it, a Minor Globe on the
      target of level-1 spells 78-80 was reported as nullifying them).
      Targeting still follows the spell's area through the existing paths.
      Tests: `EmptySourceHandlerSpellTests`;
      `CombatScreenSessionTests.WeightedSpellLeftBeforeAnyPickIsSpentOnNoTarget`
      now casts Faerie Fire instead of reporting a missing profile. The AI's
      `HasCombatProfile` check no longer declines these spells.
- [x] Decided 2026-12-25 (MG-1): 71 Cure Critical Wounds, 74 Flame Strike,
      76 Slay Living, 78 Entangle and 92 Cone of Cold run DKK's handlers in
      combat, and 71 and 75 Raise Dead in camp. They replace the no-op
      profiles above. Tests: `DeathKnightsSharedSpellTests`,
      `CampCastCommandTests`, `SpellCureWoundsTests`.
- [x] Decided 2026-12-25: 79 Faerie Fire (combat) and 80 Invisibility to
      Animals (camp and combat) run DKK's handlers and add DQK's effects, in
      CoK and DKK. Source bug fixed (user, 2026-12-25): the last Faerie Fire pick
      is unaffected only when it passed the caster-level budget.
- [x] Decided 2026-12-25: 93 Feeblemind runs DQK's rule in CoK and DKK.
      CoK's effect 68 (exploding creatures) is unchanged.
- [x] No-op profile for 79 Faerie Fire.
- [x] Move the mapping rows above from Partial once combat can cast them.
      2026-12-14: Implemented (not Verified; no runtime comparison).

### Step 1: group A (one effect plus a message)

- [x] Buffs, then debuffs. Done 2026-12-13.



### Step 3: group C (several targets, special rules)

- [x] 21 Sleep. Done 2026-12-15; see [Sleep](#sleep).
- [x] 23, 49 Hold Person and 94 Hold Monsters. Done 2026-12-15; see
      [Hold Person and Hold Monsters](#hold-person-and-hold-monsters).
- [x] 10, 106 Charm Person. Done 2026-12-15; see
      [Charm Person](#charm-person).
- [x] 81 Charm Monsters. Done 2026-12-15; see
      [Charm Monsters](#charm-monsters).
- [x] 82 Confusion. Done 2026-12-15; see [Confusion](#confusion).
- [x] 84 Fear. Done 2026-12-15; see [Fear](#fear).
- [x] 86 Fumble. Done 2026-12-15; see [Fumble](#fumble).
- [x] 27 Snake Charm. Done 2026-12-15; see [Snake Charm](#snake-charm).
- [x] 70 Sticks to Snakes. Done 2026-12-15; see
      [Sticks to Snakes](#sticks-to-snakes).
- [x] 66 Cause Serious Wounds. Done 2026-12-15; see
      [Cause Serious Wounds](#cause-serious-wounds).
- [x] 68 Poison. Done 2026-12-15; see [Poison](#poison).

### Step 4: group D (area, ground, cloud)

- [x] 83 Dimension Door, through
      `CombatSession.TryRestoreToArena(combatant, position, moving: false)`
      (moves the caster; see the [Dimension Door source note](../reference/combat-spells-notes.md#source-handlers-with-empty-bodies-this-release-source-defects)).
      2026-12-14: `SourceCombatSpellCatalog.DimensionDoorProfile`
      (`TeleportsCaster`), `CombatSpellEffectDispatcher.DispatchDimensionDoor`,
      and the attackGate 0 aim check in `CombatScreenSession`
      (`DimensionDoorSpellTests`,
      `DimensionDoorAimRejectsCreatureCellsAndMovesTheCaster`).
- [x] 47 Fireball and 64 item Fireball. Done 2026-12-15; see
      [Fireball](#fireball).
- [x] 34 Stinking Cloud. Done 2026-12-15; see
      [Stinking Cloud](#stinking-cloud).

### Step 5: finish incomplete profiles

- [x] 15 Magic Missile. Done 2026-12-15; see [Magic Missile](#magic-missile).
- [x] 20 Shocking Grasp. Done 2026-12-15; see [Shocking Grasp](#shocking-grasp).
- [x] 51 Lightning Bolt. Done 2026-12-15; see [Lightning Bolt](#lightning-bolt).
- [x] 60 Javelin of Lightning. Done 2026-12-15; see [Javelin of Lightning](#javelin-of-lightning).
- [x] 65 Wand of Magic Missiles. Done 2026-12-15; see [Wand of Magic Missiles](#wand-of-magic-missiles).
- [x] 87 Ice Storm. Done 2026-12-15; see [Ice Storm](#ice-storm).

### A. Single `ResolveSpell` with a timed effect and a message

The handler is one `ResolveSpell(spell, strength, …, message)` call; the effect,
duration, save and area come from `spellTbl`.

| Spell | combatOk | Handler / message |
|---|---|---|
| 19 Shield | 2 | `SpellShield` "is shielded" |
| 24 Resist Fire | 2 | `SpellResistFire` "is fire resistant" |
| 30 Invisibility | 2 | `SpellInvisibility` "is invisible" |
| 50 Invisibility, 10' Radius | 2 | `SpellInvisibility` |
| 32 Mirror Image | 2 | `SpellMirrorImage` (strength 1d4 shl 4 or level) "is duplicated" |
| 42 Prayer | 2 | `SpellPrayer` (strength level + side*16) "is praying" |
| 54 Protection From Normal Missiles | 2 | `SpellProtection` |
| 88 Minor Globe of Invulnerability | 2 | `SpellMinorGlobeOfInvulnerability` "is protected" |
| 29, 77 Detect Invisibility / Detect Magic | 2 | `SpellDetection` |
| 28 Spiritual Hammer | 2 | `SpellSpiritualHammer` + effect handler 23 |
| 33 Ray of Enfeeblement | 1 | `SpellRayOfEnfeeblement` "is weakened" |
| 38 Cause Blindness | 1 | `SpellCauseBlindness` "is blind" |
| 40 Cause Disease | 1 | `SpellCauseDisease` "is diseased" |
| 44, 100 Bestow Curse | 1 | `SpellBestowCurse` "has been cursed!" |
| 45 Blink | 1 | `SpellBlink` "is blinking" |
| 25, 102 Silence 15' Radius | 1 | `SpellSilence` "is silenced" |
| 61 Wand of Paralyzation (item) | – | `SpellWandOfParalyzation` "is paralyzed" |
| 63 Dust of Disappearance (item) | – | `SpellDustOfDisappearance` "is invisible" |
| 95, 96, 97 Immune breath / paralysis, turn invisible (items) | – | `ResolveSpell` with no message |

**Status (2026-12-13): implemented.** Every row above now has a
`ResolvedSingle` profile in `SourceCombatSpellCatalog.ResolveSpellProfiles`.
`CombatSpellEffectDispatcher` passes the handler's `eff` and `onRemove`
arguments to `ResolveSpellService`; before this, the ResolvedSingle path always
passed 0 and False. Two new profile fields carry the source differences:

- `StrengthMode`: `MirrorImage` is `(1d4 shl 4) or level`
  (magic.pas:1430-1431). `CasterLevelPlusSide` is `level + hostile * 16`
  (magic.pas:1702-1703). Otherwise `eff` is 0 and ResolveSpell uses the caster
  level (line 851).
- `GrantsSpiritualHammer`: after ResolveSpell, handler 23 runs on the target
  (magic.pas:1413). It grants the hammer once and prints "Gains an item"
  (effhndlr.pas:954-980), even when a Minor Globe cancelled the effect.

Tests: `CombatResolveSpellProfileTests`. They check every group A profile
against its handler, Shield, Mirror Image for all four die faces, Prayer for
both hostile values, Spiritual Hammer with and without an existing hammer and
through a Minor Globe, a Minor Globe "is Unaffected", spell 100, and
Invisibility 10' Radius over a ground area.

Behavior changes outside the new profiles:

- **Minor Globe.** The dispatcher used to return early, with no message, for
  any spell below level 4 cast on a Minor Globe holder. ResolvedSingle profiles
  now leave the globe to ResolveSpell's condition-9 check, so "is Unaffected"
  prints (fxengine.pas:1042-1045). This also changes the existing
  ResolvedSingle profiles below level 4 (5, 6, 7, 8, 9, 11, 15, 16, 17, 20,
  51, 52, 53, 101, 103). Other target modes still return early.
- **Spiritual Hammer add path.** `EffectHandlerDispatcher.Apply` passed effect
  23 to the removal handler, so adding the effect deleted an existing hammer
  (the spell then made a new, unready one). Source `AddEffect` calls no handler
  (fxengine.pas:637-656), so adding effect 23 now leaves the hammer alone.
- **Camp Spiritual Hammer** (2026-12-13). SpellSpiritualHammer
  (magic.pas:1410-1414) is the same in camp: ResolveSpell(spell, 0, True,
  0, 0, '') adds effect 23 at caster-level strength with onRemove 1, so the
  hammer goes when the effect expires. Then handler 23 grants the hammer
  and prints "Gains an item" (effhndlr.pas:954-980), even through a Minor
  Globe, which prints "is Unaffected". Before, camp used strength 0 and
  onRemove 0. Tests: `CampCastCommandTests`.

Source defect preserved: `spellTbl[100]` (the second Bestow Curse) has effect 0
(gdconsts.pas:903-905), so the spell is cast and spent with no effect and no
message.

## Silence no-creature fallback (25, 102)

Done 2026-12-15 (static source reading and focused tests, no runtime
comparison).

Source, area type 15 (Silence's area 31), cbtacts.pas:1183-1200: when
SelectSpellTarget succeeds with `combatAddr^.target` nil, SelectCombatTargets
builds `BuildTargetList(targetX, targetY, (area and $F) shr 4, 255, 1, arena)`
at the aimed cell and sets multiTarget 1.

How it is reached: only by the player. The computer's SelectSpellTarget
succeeds only with an AcquireTarget creature (cbtacts.pas:1075-1101). In
CombatAimMenu `ground` is always True (lines 1816, 1825, 1831), so Target is
offered for any in-range aim cell. Leaving the manual cursor with Exit sets
`currentTarget` nil and the aim cell back to where the cursor started
(lines 1834-1857); Target then confirms the cell with no creature
(lines 1858-1871), and line 1073 stores nil in `combatAddr^.target`. The manual
cursor itself cannot confirm a bare cell, because with `ground` 0 it offers
only Exit, and MenuHorizontal returns only a listed hotkey
(menucore.pas:399-410).

**Decision (user, 2026-12-21), CoK and DKK:** Silence follows DKK.

- The fallback radius is 1 (DKK cbtacts.pas:1137, `targeting shr 4`),
  replacing CoK's radius 0 (cbtacts.pas:1190).
- A silenced creature with a pending spell loses it at turn start ("lost a
  spell", spell expended, turn over; DKK effhndlr.pas:846-863), replacing
  CoK, where the spell was still cast (effhndlr.pas:916-922).

Port:

- `CombatSpellCommand.BeginAtPosition` accepts area type 15 and builds the
  radius `(area and $F) shr 4` list at the cell (`CollectSpellTargets`).
- CoK SOURCE DEFECT, replaced by the decision above: the mask comes before
  the shift (cbtacts.pas:1190), so CoK's radius is always 0. The port reads
  `area shr 4`, so an empty cell lists the creatures within 1 cell.
- The dispatcher passes multiTarget 1 for that cast (cbtacts.pas:1196). For
  Silence this is not observable: Mirror Image checks it only at condition 6,
  which a no-damage spell skips in the source, and area 31 above 14 always
  reflects.
- `CombatScreenSession`: for a type-15 spell, Exit from the manual cursor
  leaves the aim empty on the starting cell ("No target.", Manual
  highlighted). Next or Prev selects a creature again, and Target casts at the
  cell.
- PORT DEFECT (unchanged for other spells): Exit from the manual cursor still
  shows the starting target again for weapon aims and for other spells. In
  the source, Target would then confirm nil.

Tests: `SilenceNoCreatureFallbackTests` (an empty cell silences only the
creatures within 1 cell, a silenced creature loses its pending spell, a spell
with neither path is refused) and
`CombatScreenSessionTests.SilenceAimLeftEmptyByTheManualCursorCastsAtTheCell`,
`NextAfterAnEmptySilenceAimShowsATargetAgain`.

## Dust of Disappearance (63)

Closed 2026-12-15 (static source reading and focused tests, no runtime
comparison). The group C pick loop (`CombatSpellTargetSelection`) already
gave 63 its (7 and 3) + 1 = 4 separate picks (cbtacts.pas:1217-1247) for the
player and the AI; the pending item had not been updated.

- magic.pas:1984-1987: `ResolveSpell(currentSpell, 0, False, 0, 0,
  'is invisible')`, applied in pick order (magic.pas:853). The caster may be
  picked; a repeat prints "Already been targeted", or "Cannot target
  yourself" when the repeat is the caster (line 1233).
- spellTbl[63] (gdconsts.pas:792-794): castClass 4, cast time 0, range 0
  (1 cell for an item, magic.pas:801-803), no save, effect 71.
- Duration is 2d10 * 10 per target in combat (magic.pas:820-823). Strength
  is 12 for a user with a cleric or mage level and 6 otherwise
  (charhlp.pas:1463-1467, 1514-1518).
- SOURCE DEFECT: effect 71 is `EffReflectSpell` (effhndlr.pas:2192,
  1579-1597), not invisibility (25). The targets print "is invisible" but
  reflect spells instead. Kept as in the source.

Tests: `DustOfDisappearanceSpellTests` (profile, item range, four picks in
order with effect, duration, strength and messages, strength 6 for a
non-caster, leaving the aim menu after two picks) and
`CombatScreenSessionTests.ItemSpellCastsOnEverySeparatePickInOrder`.

## Cure Blindness (37)

Done 2026-12-15 (static source reading and focused tests, no runtime
comparison).

- magic.pas:1560-1564 SpellCureBlindness: `if RemoveEffectWithMessage(
  spellTargets[1], BLIND) then PrintNameStringAnim(spellTargets[1], 1,
  'can see')`. No ResolveSpell, so no Minor Globe, save, magic resistance
  or reflection.
- fxengine.pas:706-716 RemoveEffectWithMessage: on the first Blind effect
  only, `PrintCreatureMessage(cr, 'is Cured', 10, True)` (paused, then
  cleared), then RemoveEffect. A second Blind effect stays.
- spellTbl[37] (gdconsts.pas:715-716): cast time 10 (initiative delay 3),
  range base 0, area 4 (one pick, cbtacts.pas:1214-1216), combatOk 2,
  aiPriority 0 (the AI never picks it).
- Port: a `CombatSpellTargetMode.CureBlindness` profile and
  `CombatSpellEffectDispatcher.DispatchCureBlindness`. The stream records
  `CombatCreatureMessageEvent("is Cured", Pause)` then
  `CombatEffectMessageEvent("can see")` (the effect flash,
  charhlp.pas:1257-1287). A target that is not blind records nothing; the
  spell is still spent.
- Camp fix: `CampSpellHandlerDispatcher.CastCureBlindness` now shows
  "is Cured" before "can see"; it showed only "can see". Outside combat
  PrintNameStringAnim is a paused PrintCreatureMessage (charhlp.pas:1288).

Tests: `CombatSpellEventStreamTests.CureBlindnessCuresFirstBlindEffectThenCanSee`,
`CureBlindnessOnSightedTargetRecordsNothing`,
`CampCastCommandTests.CureBlindnessRemovesFirstBlindEffectAndConsumesSpell`.

## Remove Curse (43, 89, 104)

Done 2026-12-15 (static source reading and focused tests, no runtime
comparison).

- magic.pas:1707-1733 SpellRemoveCurse on spellTargets[1]; spellDispatch
  43, 89 and 104 (magic.pas:2671, 2717, 2732). No ResolveSpell, so no
  Minor Globe, save, magic resistance or reflection.
- Line 1713: RemoveEffectWithMessage(target, CURSED) prints
  `PrintCreatureMessage(cr, 'is Cured', 10, True)` (fxengine.pas:712) and
  removes the first Cursed effect only; line 1714 then
  `PrintNameStringAnim(target, 1, 'is un-cursed')`.
- Otherwise lines 1716-1729 walk the whole item list, equipped or not, for
  the first item with `cursed <> 0`, clear `equipped`, and for
  `special > $7F` run its effect handler with removed = True and
  RecalcAbility 0..5; line 1731 flashes 'has an item un-cursed'. The source
  does not rerun CalcEquipped, so the cached equipped slots
  (`Runtime.Equipped`) are left as they are.
- spellTbl[43], [89], [104] (gdconsts.pas:733-734, 871-872, 916-917): cast
  time 6, 4 and 6; range base 0; area 4 (one pick); combatOk 2;
  aiPriority 0 (the AI never picks them). spellTbl[104] has effect 2,
  which the handler never reads.
- Port: a `CombatSpellTargetMode.RemoveCurse` profile for all three IDs
  and `CombatSpellEffectDispatcher.DispatchRemoveCurse`, sharing
  `RemoveCurseService` with camp and temple. The stream records
  `CombatCreatureMessageEvent("is Cured", Pause)` then
  `CombatEffectMessageEvent("is un-cursed")`, or only
  `CombatEffectMessageEvent("has an item un-cursed")`. A target with
  neither records nothing; the spell is still spent.
- Camp fix: `CampSpellHandlerDispatcher.CastRemoveCurse` now shows
  "is Cured" before "is un-cursed"; it showed only "is un-cursed".
- The two `CombatScreenSessionTests` that used 43 as a combatOk 2 spell
  without a profile now use Dispel Magic (41), whose area 9 opens the
  ground aim instead of the one-pick list.

Tests: `CombatSpellEventStreamTests.RemoveCurseCuresFirstCurseEffectThenUnCursed`
(43, 89, 104), `RemoveCurseUnequipsFirstCursedItemThenHasAnItemUnCursed`,
`RemoveCurseOnUncursedTargetRecordsNothing`,
`CampCastCommandTests.RemoveCursePrefersActiveCurseEffectOverCursedItem`.

## Haste (48) and Slow (55)

Done 2026-12-15 (static source reading and focused tests, no runtime
comparison).

- magic.pas:1771-1791 HasteSlowLogic, through SpellHaste (lines
  1793-1796: SLOWED, `curChar^.hostile`, 'is Hasted') and SpellSlow
  (lines 1924-1927: HASTED, `EnemyTeam(curChar)`, 'is Slowed');
  spellDispatch 48 and 55 (magic.pas:2676, 2683).
- spellTbl[48] and [55] (gdconsts.pas:747-749, 768-770): cast time 3,
  range base 6 and 9 (Slow + 1 a level), area 10 (ground aim, radius 2
  target list), no save, effect 39 and 42, combatOk 2 and 1.
- Lines 1780-1786, in list order: a target whose `Byte(hostile)` is the
  team, while the caster-level budget is above 0, spends one.
  RemoveEffectWithMessage then cures its first opposing node with
  'is Cured' (pause) and drops it. Every other target is dropped.
- Line 1787: ResolveSpell(currentSpell, 0, False, 0, 0, msg) on the kept
  targets: the effect at caster-level strength, onRemove 0, with the
  spell's message, or 'is Unaffected' through condition 9.
- Lines 1788-1790: condition 18 on each kept target (fxengine.pas:459-461).
  EffHasted marks the first Hasted node's strength with $10 when it lacks
  it, prints 'ages' (pause) and adds a year. The multiplier changes of
  EffHasted and EffSlow are scratch values reloaded before every use, so
  nothing else lasts.
- Port: `CombatSpellTargetMode.HasteSlow` and
  `CombatSpellEffectDispatcher.DispatchHasteSlow`, using
  `ResolveSpellService` with the dropped entries as nulls.
- Test moves: the two `CombatScreenSessionTests` "no profile" tests now
  use Fire Shield (85, area 0, so the cast is tried at once and refused
  with the profile message). The two `CombatEncounterCoordinatorTests` AI
  tests keep Slow but run against an empty catalog.

Tests: `CombatHasteSlowTests` (profiles, own-side budget and cure, the
caster-level cap, Slow on either side's enemies, an untimed aged Haste
copy that stops the second 'ages').

Camp Haste (`CampSpellHandlerDispatcher.CastHaste`) was brought in line
the same day. It used to store strength 0, print no 'is Cured', check
only Minor Globe, draw one duration for all targets and skip condition
18. It now follows the same steps. Condition 9 runs through
`CombatEffectApplicationConditionService.Apply(Character, Character, ...)`,
a character-level overload that the combat path now calls too. The camp
result count is still the Haste effects added, not the cures. Tests:
`CampCastCommandTests.HasteFollowsHasteSlowLogicAndAges`,
`HasteConditionNineLeavesTargetUnaffected` (Minor Globe and magic
resistance).

## Fire Shield (85)

Done 2026-12-15 (static source reading and focused tests, no runtime
comparison).

- magic.pas:2171-2202 SpellFireShield, spellDispatch 85 (magic.pas:2713).
  spellTbl[85] (gdconsts.pas:858-860): cast time 4 (one initiative of
  delay), range 0, area 0, duration 2 plus 1 a level, no save, effect 0,
  combatOk 2.
- Area 0: SelectCombatTargets makes curChar the only target
  (cbtacts.pas:1131-1135). `CombatSpellCommand.Begin` now aims every
  area-0 spell at the caster, whatever creature the caller passes. The AI
  passes its locked enemy, so before this a range-0 cast such as 85 was
  refused as out of range. A delayed area-0 cast no longer overwrites the
  caster's combat target (line 1291 keeps only `spellCast`), and
  `Complete` resolves it on the caster.
- Lines 2179-2180: a caster with `quickfight` set rolls 1d10; above 5 is
  Hot. Otherwise MenuHorizontal('flame type: ', 'Hot Cold'); any other key
  (Escape) asks 'Abort spell? ' Yes No. Y ends the handler with no effect
  (the spell was already removed, magic.pas:969). Anything else repeats
  the flame menu (lines 2197-2201).
- Lines 2184-2196: Hot adds effect 50 with 'is protected', then 112; Cold
  adds 54, then 112, with no message. Each AddEffectWithMessage draws its
  own CalcSpellDuration(85) before its own condition 9, at strength 0 and
  onRemove 0, and runs no add handler.
- Port: `CombatSpellTargetMode.FireShield`,
  `CombatSpellEffectDispatcher.DispatchFireShield`,
  `CombatSpellEffectApplicationService.ApplyFireShield` (its
  AddEffectWithMessage takes a named effect, since spellTbl's effect is 0),
  and `FireShieldChoice` (Hot, Cold, Abort) on
  `CombatSpellCastOutcome`.
- Player path: when a manual party member's queued 85 comes back,
  `CombatScreenSession` stops in `CombatScreenMode.FireShieldFlame`
  (query 'flame type: ') and `FireShieldAbort` ('Abort spell? '). The
  answer goes to `CombatEncounterCoordinator.CompleteQueuedPlayerSpell`,
  which completes and dispatches the cast as ManualControl does
  (combat.pas:238-242). The highlight carries between the two menus, as
  the shared `horizontalChoice` does.
- AI path fix (affects every delayed computer cast): the coordinator ran
  `FinishAiTurn` after a turn that began a delayed cast. Its guard or
  `EndActions` cleared the queued spell, so the spell was never resolved
  and the AI began it again next round. The source ends that turn with
  `actionComplete := True` and no FinishRound (combatai.pas:101-102), and
  resolves `spellCast` when the turn comes back (lines 95-98). The port
  now skips `FinishAiTurn` while a spell is queued.
- Test moves: the two `CombatScreenSessionTests` "no profile" tests now
  use Giant Strength (59, combatOk 2, area 0, still without a profile).
  (Superseded: 59 got its profile the same day; see Giant Strength.)

PORT DEFECTs kept: the flame menu starts on Hot, not on the last
`horizontalChoice`. A quick-fight-0 caster that reaches the handler with
no answer (only the all-computer demo shell does) flips the coin instead
of seeing the menu.

Tests: `CombatFireShieldTests` (profile; Hot and Cold effects, durations
and message; abort; the quick-fight coin at 6 and 5; timed copies
replaced; an area-0 cast aimed at an enemy resolving on the caster with
the enemy lock kept), `CombatScreenSessionTests.QueuedFireShieldAsksFlameTypeWhenItResolves`,
`FireShieldAbortLosesTheSpellWithNoEffect`,
`CombatEncounterCoordinatorTests.AiCastsFireShieldOnItselfAndFlipsTheCoin`.

## Dispel Magic (41, 46)

Done 2026-12-15 (static source reading and focused tests, no runtime
comparison).

- magic.pas:1602-1698 SpellDispelMagic; spellDispatch 41 and 46
  (magic.pas:2669, 2674). No ResolveSpell, so no Minor Globe, save or
  magic resistance.
- spellTbl[41] and [46] (gdconsts.pas:726-728, 741-743): cast time 4 and 3,
  range base 6 and 12, area 9 (ground aim, radius 1 target list,
  cbtacts.pas:1201-1210), combatOk 2, aiPriority 1, offensive 1, aiRadius 1.
- Lines 1635-1657: once per entry of spellTargets, each effect of
  spellTargets[1] with strength below 255 is removed (RemoveEffect, handler
  included) on d100 <= 50 + 5 per caster level above `strength and $0F`,
  or 50 - 2 per level below (`DispelMagicRules.Chance`, Byte). A pass that
  removed any flashes 'is affected'. SOURCE DEFECT kept: every pass reads
  spellTargets[1], so the first target is dispelled once per target and
  the others keep their effects.
- Lines 1658-1697: for the aimed cell, then N, NE, E, SE, S, SW, W, NW,
  when the terrain is a stinking cloud (30), every cloud node with any of
  its four cells (live or not) there and `spent = 0` rolls the same formula
  against its owner's magic-user level (CloudDispelled, lines 1618-1630).
  Dispelled: the owner's first effect 40 with `strength div 16` equal to
  the node's number is removed, and its handler clears the cloud with
  'The air clears a little...' (effhndlr.pas:1159); with no such effect
  nothing happens and the node stays unspent. Resisting: `spent := 1`,
  so the node draws no more rolls on its other cells or in later dispels
  (`CombatStinkingCloudNode.Spent`).
- SOURCE DEFECT kept (lines 1620-1622): the owner's earlier-class mage
  levels count when the caster's EarlierClassActive is true, not the
  owner's.
- SOURCE DEFECT, C# required: EffClearStinkingCloud frees the node the
  walk holds, and `node := node^.next` then reads freed memory. The port
  goes on with the node that followed it. Likewise an effect already
  removed by an earlier removal's handler is skipped.
- Port: `CombatSpellTargetMode.DispelMagic` and
  `CombatSpellEffectDispatcher.DispatchDispelMagic`. The stream records
  `CombatEffectMessageEvent("is affected")` per pass and
  `CombatBottomLineEvent("The air clears a little...")` per cloud cleared.
  `CombatSession.ClearStinkingCloud` now records that bottom line for
  expiry too. Line 1695's ScrollView is not modelled.
- The two `CombatScreenSessionTests` that used 41 as a combatOk 2 spell
  without a profile now use Haste (48), also a ground aim (area 10).

Tests: `CombatDispelMagicTests` (profiles, target-effect odds and
skips, first target every pass, the 3x3 reach, spent clouds, missing
effect 40, the caster-dual-class owner level, the target's own effect 40).

## "Message only" catalog entries (5, 6, 7, 8, 11, 16, 17, 52, 53, 69, 101, 103)

Checked spell by spell 2026-12-15 (static source reading and focused tests,
no runtime comparison). Each is dispatched to a one-line handler that calls
`ResolveSpell(currentSpell, 0, False, 0, 0, msg)`:

| Spells | Handler | Message | spellTbl effect |
|---|---|---|---|
| 5, 11, 103 Detect Magic | `SpellDetection` (magic.pas:1217-1220) | "is affected" | 5 |
| 6, 16 Protection From Evil | `SpellProtection` (magic.pas:1222-1225) | "is protected" | 8 |
| 7, 17 Protection From Good | `SpellProtection` | "is protected" | 9 |
| 52, 69, 101 Protection From Evil, 10' Radius | `SpellProtection` | "is protected" | 45 |
| 53 Protection From Good, 10' Radius | `SpellProtection` | "is protected" | 46 |
| 8 Resist Cold | `SpellResistCold` (magic.pas:1227-1230) | "is cold-resistant" | 10 |

What was checked against the source for each:

- Dispatch (magic.pas:2633-2731), cast time and range base against spellTbl
  (gdconsts.pas:618-629, 636-638, 651-656, 759-764, 810-812, 906-914); the
  `KnownSpellDefinitions` rows match every field.
- Targeting: area 0 (5, 11, 103) takes the caster with no pick
  (cbtacts.pas:1132-1136, `CombatScreenSession.TargetsCaster`); area 4 is one
  pick within `CalcSpellRange` (magic.pas:794-805), which turns range 0 into 1.
- Strength is `GetCasterLevel` (magic.pas:851), 6 for an item cast
  (charhlp.pas:1517-1518); duration is durBase + durPerLevel * level
  (magic.pas:829); onRemove 0; no save and no attack roll.
- AddEffectWithMessage (fxengine.pas:1035-1056): condition 9 (Minor Globe,
  magic resistance) can print "is Unaffected"; a positive-duration copy is
  replaced; the message goes through the effect flash.
- The port runs the effect handler on add (`AddEffectWithLifecycle`), which
  source `AddEffect` does not (fxengine.pas:637-656). For effects 5, 8, 9, 10,
  45 and 46 the port's add path changes no state, so nothing differs.
- Effects 45 and 46 use the same handlers as 8 and 9 (effhndlr.pas:2166-2167).
  The "10' Radius" spells protect only the one target; that is source
  behavior.

Port fix found by this check (affects every ResolveSpell spell):
`ResolveSpellService` removed the first copy of the effect with a positive
duration. Source `HasEffect` returns the first copy with the id
(charhlp.pas:1293-1306), and AddEffectWithMessage removes it only when that
copy's duration is positive (fxengine.pas:1046-1048). A timed copy behind a
duration-0 copy is now kept, as in the source.

Follow-up, also 2026-12-15: every other port of that replacement step now
uses the same rule through `Character.RemoveFirstCopyIfTimed`. Each site was
traced to AddEffectWithMessage in the source:

| C# site | Source caller |
|---|---|
| `ResolveSpellService` | ResolveSpell (magic.pas:868-871) |
| `CombatSpellEffectApplicationService` | ApplyEffectToTargets (magic.pas:1164-1167) |
| `CombatTerrainEffectService` | ConsiderTerrainEffects, cough and nausea (fxengine.pas:527, 537) |
| `AbilityEffectSpellService.ApplyFriends` | SpellFriends through ResolveSpell (magic.pas:1303) |
| `CampSpellHandlerDispatcher`: Bless, Detection, Resist Cold, Mirror Image, Spiritual Hammer | CastOneSide (magic.pas:1186) or the handler's ResolveSpell |
| `CampSpellHandlerDispatcher.ApplyTimedEffect` (Protection, Prayer, Invisibility 10' Radius, Haste, Fire Shield) | ResolveSpell, HasteSlowLogic (magic.pas:1787) and SpellFireShield (magic.pas:2186-2193) |

Not changed: the yell taunt (`YellTauntService`, fxengine.pas:240) adds
effect 91 with duration 0, and that is the only way effect 91 is added, so
the replacement step can never remove a copy there. Enlarge uses plain
AddEffect (magic.pas:1277), which has no replacement step.

Tests: `CharacterEffectLifecycleTests` (the helper),
`CombatSpellEffectApplicationServiceTests.KeepsATimedCopyBehindAZeroDurationCopy`,
`SpellProtectionTests.CampProtectionKeepsATimedCopyBehindAZeroDurationCopy`.

Tests: `CombatResolveSpellProfileTests` (profile rows for all twelve,
`MessageOnlyHandlersAddTheirSpellTableEffect`,
`ProtectionTenFootRadiusKeepsAZeroDurationCopy`,
`ProtectionKeepsATimedCopyBehindAZeroDurationCopy`), plus the existing
`SpellProtectionTests` and `SpellResistColdTests`.

Not checked here: the AI's use of these spells (aiPriority 0 for 5, 8 and
11, so the AI never casts them), and the effects' later behavior (condition
11 armor class, 12 saving throw and 6 cold damage), which belong to the
effect rows.

## Dimension Door

Ported 2026-12-14 (static source reading, focused tests, no runtime
comparison). The profile (cast time 1, range base 0, `TeleportsCaster`)
routes through
`CombatSession.TryRestoreToArena(combatant, position, moving: false)` at the
ground cell, then emits "<name> teleports" whatever the result. The player's
manual aim rejects a cell with a creature or downed body, because
cbtacts.pas:1070 passes attackGate 0 for spell 83 (ManualAimCursor lines
1662-1664). A computer caster aims at its chosen creature's cell
(cbtacts.pas:1094-1107), so its cast always fails the probe.

Open points are in [pending work](../pending/combat-spells.md#dimension-door-leftovers).

## Sleep

Ported 2026-12-15 (static source reading, focused tests, no runtime
comparison). `SourceCombatSpellCatalog.SleepProfile`: cast time 1, range
base 3, ResolvedSingle with "falls asleep" and
`CombatSpellTargetFilter.SleepHitDice`.

- Targeting, area 9 (cbtacts.pas:1201-1210): the radius-1 target list at
  the aimed cell. The player aims with the ground cursor
  (`BeginAtPosition`). A computer caster aims at its chosen creature's
  cell (lines 1094-1107); `CombatSpellCommand.Begin` now builds that list
  for every area 8-14 spell cast at a creature. Before, the AI's
  Invisibility 10' Radius, Lightning Bolt and Ice Storm casts hit only the
  chosen creature.
- Budget (magic.pas:1332-1347,
  `CombatSpellEffectDispatcher.ApplySleepBudget`): 4d4, rolled even with
  no target. Costs by levelHighest: 0-1 = 1, 2 = 2, 3 = 4, 4 = 6,
  5 = 10 for a monster and 20 otherwise, anything else 20. An animated
  target, one already under effect 53, or one costing more than what is
  left is skipped without spending.
- ResolveSpell adds effect 53 for 5 rounds a level at caster-level
  strength, with no save.
- multiTarget (cbtacts.pas:1209, magic.pas:1331): area 8-14 resolves now
  pass it to `ResolveSpellService`, so Mirror Image does not absorb them
  (effhndlr.pas:1006-1007). The Mirror Image die is now rolled before the
  multiTarget test, as in the source; the port used to skip the roll.

Tests: `SleepSpellTests`. The step 0 AI tests that used Sleep as the
example spell without a profile now use Charm Person (10).

Open points are in [pending work](../pending/combat-spells.md#sleep-leftovers).

## Hold Person and Hold Monsters

Ported 2026-12-15 (static source reading, focused tests, no runtime
comparison). `SourceCombatSpellCatalog.HoldProfiles`: one shared handler,
SpellHold (magic.pas:1352-1362), for 23 Hold Person (cast time 5, range
base 6, area 6), 49 Hold Person (cast time 3, range base 12, area 7) and 94
Hold Monsters (cast time 5, range base 0 plus 1 a level, area 7). All three
use the new `CombatSpellTargetMode.EffectToTargets` with "is held" and
`CombatSpellSaveModifier.HoldByTargetCount`.

- Targeting: SelectCombatTargets' separate picks
  (cbtacts.pas:1216-1244), already ported in `CombatSpellTargetSelection`:
  (area and 3) + 1 = 3 picks for 23 and 4 for 49 and 94. 23 and 49 refuse
  the caster.
- Save modifier (lines 1356-1360,
  `CombatSpellEffectDispatcher.HoldSaveModifier`): one target -2 for 23 and
  -3 for 49 and 94, two targets -1, three or four 0.
- `ApplyEffectToTargets` (magic.pas:1137-1168,
  `CombatSpellEffectApplicationService`): effect 52 for the spellTbl
  duration at caster-level strength with onRemove 0, last target first, with
  a bolt to every target but the last picked. A monster always saves against
  23 and 49, but not against 94. No multiTarget, so Mirror Image takes no
  part.
- Fixed in the shared service: condition 9 (magic resistance, reflection,
  immunities, Minor Globe) now runs before the saved test, as in
  AddEffectWithMessage (fxengine.pas:1042-1044). A saved target therefore
  still draws its magic-resistance d100. The duration is computed before
  condition 9 (argument order). Each bolt and message is now recorded in the
  session's ordered events, as ResolveSpell does.
- SOURCE DEFECT, kept: the Byte saveRoll (gdvars.pas:392,
  fxengine.pas:607) wraps, so one target of 49 or 94 (smod -3) saves on a
  d20 of 2.
- SOURCE DEFECT: smod has no else branch, so any other target count leaves
  it uninitialized. SelectCombatTargets never produces one; the port uses 0.

Tests: `HoldSpellTests`.

Open points are in [pending work](../pending/combat-spells.md#hold-leftovers).

## Charm Person

Ported 2026-12-15 (static source reading, focused tests, no runtime
comparison). `SourceCombatSpellCatalog.CharmPersonProfiles`: SpellCharmPerson
(magic.pas:1237-1251) for 10 and 106, both cast time 1, range base 12 and
area 4 (one pick). They use the new `CombatSpellTargetMode.CharmPerson`
(`CombatSpellEffectDispatcher.DispatchCharmPerson`).

- Type and size check (lines 1243-1244): a target with charType above 1 or
  iconDimensions above 1 gets "is unaffected" (lower case, paused
  PrintCreatureMessage). No save is rolled and nothing else happens.
- ResolveSpell (lines 1245-1247) with the new
  `CombatSpellStrengthMode.CasterSideTimes128PlusLevel`. The strength is the
  caster's hostile byte times 128 plus the caster level, as a Byte. It also
  passes onRemove True and "is charmed". Save type 4 negates. Condition 9
  (Minor Globe, resistances, effect 96 immunity) applies as usual.
- Duration: 10 lasts 60 plus 60 a level. 106 has durBase and durPerLevel 0,
  so its Charm effect has duration 0. AddEffectWithMessage
  (fxengine.pas:1046-1048) keeps such a node when the target is charmed
  again.
- After ResolveSpell, EffCharm (effhndlr.pas:835-856) runs on the target's
  first Charm node with removed False, whether or not the save stopped the
  new one.
- Combat adapter for EffCharm's first call (lines 842-851): the combatant's
  `Target` is cleared and its `Side` follows the new hostile byte. The
  session's team counts are counted live, which matches CountTeams.
- EffCharm now sets morale 100 on every non-removal call (line 854).
  Before, it did so only on the first call.
- Fixed with Charm Monsters: `ResolveSpellService` now adds the node
  without running EffCharm (`callHandlerOnAdd: false`), as AddEffect
  (fxengine.pas:637-655) does. Before, the new node was marked even when
  the target already held a kept duration-0 Charm. The source leaves it
  unmarked.

Tests: `CharmPersonSpellTests`. The step 0 AI tests that used Charm Person
as the example spell without a profile now use Charm Monsters (81) for the
cast and Fireball (47) for the device. A device effect above 56 is
priority-checked as effect - 23 (combatai.pas:236-240).

Open points are in [pending work](../pending/combat-spells.md#charm-leftovers-charm-person-and-charm-monsters).

## Charm Monsters

Ported 2026-12-15 (static source reading, focused tests, no runtime
comparison). `SourceCombatSpellCatalog.CharmMonstersProfile`:
SpellCharmMonsters (magic.pas:2094-2107) for 81, cast time 4, range base
6, area 5 (the 2d4 weighted picks, already ported in
`CombatSpellTargetSelection`). It uses `CombatSpellTargetMode.EffectToTargets`
with "is charmed" and the new profile flag `RunsCharmHandler`.

- ApplyEffectToTargets(0, 'is charmed') (magic.pas:1137-1168): effect 11
  at caster-level strength, onRemove 0, last target first, with a bolt to
  every target but the last listed. The last listed target is forced to
  save and rolls nothing (lines 1155-1157). Duration 0 (spellTbl durBase
  and durPerLevel 0).
- Then EffCharm runs on each picked creature's first Charm node, in pick
  order (lines 2104-2106). `CombatSpellEffectDispatcher.RunCharmHandler` is
  shared with Charm Person. On a first call it clears the combatant's
  `Target` and moves its `Side` to the new hostile byte.
- `CombatSpellEffectApplicationService.Apply` and `ResolveSpellService.Resolve`
  take `callHandlerOnAdd`. Both charm spells pass false, because AddEffect
  runs no handler and the spell runs it afterwards. Other callers keep the
  old behaviour.
- DECIDED (user, 2026-12-24, MG-6): DKK's strength (magic.pas:1279-1281,
  DKK), the caster's side times 128 plus the level, so the charmed creature
  joins the caster's side. CoK (magic.pas:1165) passes the level alone, which
  sends every charmed creature to the party side. Done 2026-12-25.
- SOURCE DEFECT, kept: onRemove 0, so removing the charm never restores
  side or NPC value.
- Source bug fixed (user, 2026-12-25): the forced save was meant to drop the
  pick that took the total over the budget (cbtacts.pas:1170-1171), but it
  dropped the last pick however the picks ended. It now drops only a pick past
  the budget, for Faerie Fire too.

Tests: `CharmMonstersSpellTests`. The step 0 AI cast test that used Charm
Monsters as the example spell without a profile used Confusion (82),
then Fear (84); it now uses Fumble (86).

Open points are in [pending work](../pending/combat-spells.md#charm-leftovers-charm-person-and-charm-monsters).

## Confusion

Ported 2026-12-15 (static source reading, focused tests, no runtime
comparison). `SourceCombatSpellCatalog.ConfusionProfile`: SpellConfusion
(magic.pas:2109-2126) for 82, cast time 4, range base 12, area 11. Area 11
makes SelectCombatTargets (cbtacts.pas:1201-1210) build a radius-3 target
list around the aimed cell; that path was already ported. It uses the new
`CombatSpellTargetMode.Confusion` (`CombatSpellEffectDispatcher.DispatchConfusion`).

- RollDice(2, 8) is drawn first, even with no targets (line 2118), and
  cuts the list to its first that many targets (line 2119). The roll is
  reported as `AmountRolled`.
- Each kept target, first to last, rolls RollSavingThrow(tgt, 4, 0), then
  AddEffectWithMessage adds effect 35 for CalcSpellDuration(82)
  (2 plus 1 a level) at strength 0, onRemove 0, save negating, with
  "is confused" (lines 2120-2125). No bolt is drawn and no save is forced,
  unlike ApplyEffectToTargets.
- The new `CombatSpellEffectApplicationService.ApplyInPickOrder` ports
  that loop. It shares a private AddEffectWithMessage port with `Apply`
  (condition 9, positive-duration replacement, "is Unaffected"). AddEffect
  runs no handler, so effect 35's d100 is not drawn at cast.
- Condition 9's magic resistance uses the caster level
  (CheckSpellResistance, fxengine.pas:348-365), not the strength 0 the
  effect is stored at.

Tests: `ConfusionSpellTests`.

Open points are in [pending work](../pending/combat-spells.md#confusion-leftovers).

## Fear

Ported 2026-12-15 (static source reading, focused tests, no runtime
comparison). `SourceCombatSpellCatalog.FearProfile`: SpellFear
(magic.pas:2147-2169) for 84, cast time 4, range base 6, area 8. It uses
the new `CombatSpellTargetMode.Fear` (`CombatSpellEffectDispatcher.DispatchFear`).

- Area 8 only sets the aimed cell (cbtacts.pas:1201-1210): the ground
  pick (`cast.TargetPosition`), or else the chosen creature's cell.
  Lines 2155-2156 then replace the target list with CollectConeTargets
  from the caster's cell toward that cell, 3 rays and reach 6, through the
  ported `CombatSpellConeTargetCollector`. The cone is collected when the
  spell resolves, as in the source. The radius-0 area list built when the
  cast began is not used. The cone leaves out only the caster.
- Each target, first to last, rolls RollSavingThrow(tgt, 4, 0) (line 2159).
  On a failed save, AddEffectWithMessage adds effect 111 for
  CalcSpellDuration(84) (1 a level) at strength 0, onRemove 1, with
  "runs in terror" (line 2161). AddEffect runs no handler. Then the target
  is turned, set to quick fight, given NPC 0xB3 when its npc byte is 0x7F
  or less, and loses its target (lines 2162-2165).
- On a save, PrintCreatureMessage prints "is unaffected" in lower case
  (line 2167), and no duration is drawn.
- `CombatSpellEffectApplicationService.ApplyFear` ports the loop. The shared
  AddEffectWithMessage port now takes onRemove.
- DECIDED (user, 2026-12-24, MG-3): DKK's rule (magic.pas:2395-2401, DKK):
  the fear state is set only when the target has effect 111. CoK
  (magic.pas:2160-2166) sets it even when condition 9 kept the effect off.
  Done 2026-12-25.

Tests: `FearSpellTests`. The step 0 AI test that needs a spell without a
profile then used Fumble (86); it now uses Slow (55).

Open points are in [pending work](../pending/combat-spells.md#fear-leftovers).

## Fumble

Ported 2026-12-15 (static source reading, focused tests, no runtime
comparison). `SourceCombatSpellCatalog.FumbleProfile`: SpellFumble
(magic.pas:2204-2221) for 86, cast time 4, range base 0 plus 1 a level,
area 4. It uses the new `CombatSpellTargetMode.Fumble`
(`CombatSpellEffectDispatcher.DispatchFumble`).

- Area 4 is one pick ((4 and 3) + 1, cbtacts.pas:1214). The handler reads
  only spellTargets[1].
- Line 2211: RollSavingThrow(tgt, 4, 0). On a failure, AddEffectWithMessage
  adds effect 27 for CalcSpellDuration(86) (1 a level) at strength 0,
  onRemove 0, with "is clumsy". If the creature then has any effect 27 (an
  earlier node counts), EffHelpless ends its actions (lines 2212-2214).
  `CombatEffectLifecycleService.ApplyAddition` is the combat adapter.
- On a save, effect 42 (Slowed) is added the same way, with "is slowed"
  (lines 2216-2218). EffSlow only halves the scratch `moveAttackMultiplier`,
  which is reloaded before every use, so nothing lasting runs.
- Line 2210 sets elementMask to $40. No reader in this build tests that
  bit, so the port passes no element.
- Line 2220: ResolveSpell(86, 0, True, 0, 0, 'is clumsy') on the same
  target, through `ResolveSpellService`. It rolls a second type-4 save
  and adds effect 27 at caster-level strength with onRemove 1, replacing a
  node with duration above 0. Its AddEffect runs no handler.
- `CombatSpellEffectApplicationService.ApplyFumble` ports lines 2208-2219.
- SOURCE DEFECT kept: the second save means a target that saved the
  first roll (slowed) can still become clumsy, and one that failed the
  first but saves the second keeps the first node and also prints
  "is Unaffected".

Tests: `FumbleSpellTests`. The step 0 AI test that needs a spell without a
profile now uses Slow (55).

Open points are in [pending work](../pending/combat-spells.md#fumble-leftovers).

## Snake Charm

Ported 2026-12-15 (static source reading, focused tests, no runtime
comparison). `SourceCombatSpellCatalog.SnakeCharmProfile`: SpellSnakeCharm
(magic.pas:1390-1407) for 27, cast time 5, range base 3. It uses the new
`CombatSpellTargetMode.SnakeCharm`
(`CombatSpellEffectDispatcher.DispatchSnakeCharm`).

- Area 240 has low nibble 0, so SelectCombatTargets takes the caster with
  no pick (cbtacts.pas:1131-1136) and leaves multiTarget 0. The handler
  replaces that list, so the cast's own target is not read. The port
  passes `multiTarget: false` to ResolveSpell, so Mirror Image
  (effhndlr.pas:1007) treats it as a single-target spell.
- Line 1395: the budget (spellTemp1, a Byte) is the caster's hpCur.
  Lines 1397-1405 walk every creature from partyHead (`session.Combatants`)
  and take each one with charType bit $10, inPlay set, no effect 51 and
  hpCur no more than what is left; the budget then loses that hpCur. A
  snake too big for what is left is skipped and the walk goes on.
- The walk checks no side, range or line of sight: friendly snakes, and
  the caster itself if it is a snake, count.
- Line 1406: ResolveSpell(27, 0, False, 0, 0, 'is charmed'). spellTbl[27]
  has saveEffect 0, so no save is rolled; effect 51
  (`KnownEffectIds.SnakeCharmed`) is added for 0 + 0 a level at caster
  level, onRemove 0. AddEffect runs no handler. With no snake taken,
  ResolveSpell exits at once (magic.pas:851).

Tests: `SnakeCharmSpellTests`.

Decision (2026-12-21), Champions of Krynn and Death Knights of Krynn: both
games use the CoK spell described above. It replaces DKK's empty
`SpellSnakeCharm` (death-knights-of-krynn `magic.pas:1596-1598`), where the
spell does nothing. This is an exception to the newer behavior overriding the
older one. No DKK code exists yet; when it does, the rule belongs in a shared
project and is a `// PORT DEFECT:` for DKK.

Open points are in [pending work](../pending/combat-spells.md#snake-charm-leftovers).

## Sticks to Snakes

Ported 2026-12-15 (static source reading, focused tests, no runtime
comparison). `SourceCombatSpellCatalog.SticksToSnakesProfile`:
SpellSticksToSnakes (magic.pas:2040-2049) for 70, cast time 7, range
base 3, area 4 (one pick). It uses the new
`CombatSpellTargetMode.SticksToSnakes`
(`CombatSpellEffectDispatcher.DispatchSticksToSnakes`).

- Line 2044: only spellTargets[1] is read. levelHighest is a ShortInt,
  so the test is signed (`Progression.HighestLevel`, sbyte).
- Below 6: ResolveSpell(70, GetCasterLevel(70), False, 0, 8, '').
  spellTbl[70] has saveEffect 0, so no save is rolled; effect 3
  (`KnownEffectIds.SticksToSnakes`) is added for 0 + 2 a level at caster
  level, onRemove 0. Damage 0 clears elementMask, so the 8 is unused. The
  message is empty, so nothing is printed unless the target is
  unaffected.
- Lines 2045-2046: if the target then has effect 3, EffSticksToSnakes
  (effhndlr.pas:767-781) runs at once on the first node
  (`CombatSession.RunSticksToSnakesHandler`): the target's phase-one plus
  phase-two attacks (a Byte sum) come off the strength, and the effect is
  removed when the strength is not above them; 'is fighting with snakes'
  (`CombatEffectMessageEvent`); then EndActions. The turn-start path
  (condition 7) runs the same handler.
- Level 6 or more: PrintCreatureMessage(target, 'smashes them flat', 10,
  True) (`CombatCreatureMessageEvent`, Pause) and nothing else.

Tests: `SticksToSnakesSpellTests`.

Leftovers, 2026-12-16 (static source reading, focused tests, no runtime
comparison):

- Later turns: CombatMain (combat.pas:115-132) runs BeginRound for every
  creature, orders them, then CreatureAction for each. BeginRound
  (cbtacts.pas:206-239) has no effect-3 trigger; CreatureAction fires
  condition 7 (combat.pas:200), whose list ends 31, 3, 27
  (fxengine.pas:404-407). Fix: the port ran the handler in
  `CombatSession.ResetForRound`, before ordering, with no message, so the
  creature lost its rolled initiative before the order was built (and
  the order's tie draws changed). It now runs from
  `CombatEffectConditionService` at condition 7 in `PrepareTurn`, through
  `CombatSession.RunSticksToSnakesHandler`, with 'is fighting with
  snakes'. The penalty reads the attacks left at the turn start.
- Fix (shared with every ResolveSpell caller): ResolveSpell calls
  InflictNonWeaponDamage, and so condition 6, only when damage is above 0
  (magic.pas:866-867). `ResolveSpellService` ran condition 6 with damage
  0 too, so a magic-resistant target of an effect-only spell drew an
  extra d100 and could be resisted twice, and effects 71 (reflection d10)
  and 28 (Mirror Image d4) rolled. It now skips condition 6 when damage
  is 0, including after a missed range-255 attack roll (line 864). This
  affects Sticks to Snakes, Fumble, Snake Charm, Poison, Sleep and every
  other effect-only ResolveSpell. Only condition 9 now rolls magic
  resistance for 70.
- AI choice: DecideCastSpell (combatai.pas:171-191) accepts 70 at a
  minimum priority of 4 or less (aiPriority 4) when CountTargets finds an
  enemy within CalcSpellRange 3 (rangeBase 3, rangePerLevel 0,
  magic.pas:799; 3 from an item too, line 801). aiRadius 0 skips the area
  save check. The port's decision matched.
- AI aim: castTime 7 delays the cast, so SelectSpellTarget's computer
  branch (cbtacts.pas:1084-1098) takes AcquireTarget at range 3 when it
  resolves. Effect 3 is not in helplessFx (gdconsts.pas:561-562), so a
  helpless enemy is kept. With no enemy within 3, the cast is aborted and
  the spell lost (magic.pas:983-988). The port matched.

Tests: `SticksToSnakesSpellTests.AMagicResistantTargetRollsResistanceOnce`,
`CombatSessionTests.SticksToSnakesConsumesRoundAttacksAndEndsActions`,
`CombatEffectConditionServiceTests.ConditionSevenPreservesSourceOrderAndRunsSticksToSnakes`,
`CombatAiSpellDecisionServiceTests.SticksToSnakesNeedsAnEnemyWithinThreeAtPriorityFour`,
`CombatAiTurnTests.DelayedSticksToSnakes*`, and the updated
`SleepSpellTests.MirrorImageDoesNotTakePartInSleep` and
`PoisonSpellTests.AReflectedSpellStillPoisonsTheCombatTarget`.

The remaining caveat is in [pending work](../pending/combat-spells.md#sticks-to-snakes-leftovers).

## Cause Serious Wounds

Ported 2026-12-15 (static source reading, focused tests, no runtime
comparison). `SourceCombatSpellCatalog.CauseSeriousWoundsProfile`:
SpellCauseSeriousWounds (magic.pas:1994-2002) for 66, cast time 7, range
base 0, area 4 (one pick). It is a ResolvedSingle profile with the new
`CombatSpellDamageMode.DeityFourBonus`.

- Lines 1998-2001: the bonus is 3 when Byte(curChar^.deity) = 4, else 1.
  No draw is made for it.
- Line 2002: ResolveSpell(66, 0, False, RollDamageDice(2, 8) + bonus, 8,
  ''). The Byte damage is at most 19, so it cannot wrap. spellTbl[66]
  (gdconsts.pas:801-803) has saveEffect 0 and effect 0, so there is no
  save and no effect. rangeBase is 0, not 255, so there is no attack roll.
  Damage is above 0, so InflictNonWeaponDamage runs with condition 6
  (magic resistance, reflection, effect 59) and element mask 8, as in the
  source.
- Both resolved paths, the direct target and the area pick list, now roll
  their damage through one helper,
  `CombatSpellEffectDispatcher.RollResolvedDamage`.

Tests: `CauseSeriousWoundsSpellTests`.

Leftovers, 2026-12-16 (static source reading, focused tests, no runtime
comparison):

- AI choice: DecideCastSpell (combatai.pas:171-191) accepts 66 at a
  minimum priority of 3 or less (aiPriority 3) when CountTargets finds an
  enemy within CalcSpellRange; range base 0 with area 4 gives range 1
  (magic.pas:802). aiRadius 0 skips the area save check.
- Fix: `CombatAiSpellDecisionService.Decide` built the CountTargets list
  with icon size 1. CountTargets passes GetIconSize(character)
  (charhlp.pas:1389-1390), so a wide or 2x2 caster measures from every
  cell of its icon (iconDelta, gdconsts.pas:555-559). This applies to
  every offensive spell the AI weighs, not only 66.
- AI aim: castTime 7 delays the cast, so the pick is made when it
  resolves: SelectSpellTarget's computer branch (cbtacts.pas:1084-1098)
  takes AcquireTarget at range 1. Effect 0 is not in helplessFx, so a
  helpless enemy is kept. With no enemy beside the caster, the cast prints
  'Spell Aborted' and the spell is lost (magic.pas:983-988).
- Presentation: CastSpell turns the caster toward the target cell and
  flies picture 18 there (magic.pas:950-964); a target one cell away is
  three third-cell steps, which CombatAnimateMovingIcon draws
  (charhlp.pas:1110-1111). The hit prints 'takes N points of damage from
  Magic' (fxengine.pas:990-1003, elementMask 8). Both use the shared
  presentation path; nothing in it is specific to 66.

Tests: `CauseSeriousWoundsSpellTests.TheCastFacesAndFliesToTheTargetAndNamesTheDamageMagic`;
`CombatAiSpellDecisionServiceTests.CauseSeriousWoundsNeedsAnAdjacentEnemyAtPriorityThree`
and `CountTargetsMeasuresFromTheWholeCasterIcon`;
`CombatAiTurnTests.DelayedCauseSeriousWoundsStrikesTheEnemyBesideTheCaster`
and `DelayedCauseSeriousWoundsWithNoEnemyBesideIsAborted`.

The runtime caveat is in [pending work](../pending/combat-spells.md#cause-serious-wounds-leftovers).

## Poison

Ported 2026-12-15 (static source reading, focused tests, no runtime
comparison). `SourceCombatSpellCatalog.PoisonProfile`: SpellPoison
(magic.pas:2027-2038) for 68, cast time 7, range base 0 (touch), area 4
(one pick). It uses the new `CombatSpellTargetMode.Poison` and
`CombatSpellEffectDispatcher.DispatchPoison`.

- Line 2032: ResolveSpell(68, 0, False, 0, 8, ''). spellTbl[68]
  (gdconsts.pas:807-809) has saveEffect 1, save type 0 and effect 0, and
  the damage is 0. So each target rolls a save that decides nothing; no
  damage, no effect and no message follow.
- Lines 2033-2036: p is the caster's combat target, not spellTargets[1].
  currentEffectId is set to 64 and condition 9 runs on p (magic
  resistance, Cancel Damage, the immunities and so on). The handler runs
  only if 64 is still pending.
- Line 2037: EffPoisonAttack runs on the caster, so PoisonTarget(caster, 0)
  (effhndlr.pas:1412-1428) reads the caster's combat target again. Poison
  Resistance (effect 116) adds its strength to the save modifier (a
  negative modifier would become 0). A failed type-0 save prints
  "is Poisoned" with no pause, then PauseOnly. It then adds effect 55 for
  0 minutes at strength 255 with onRemove False and runs
  KillCreature(Dead, 'is killed').
- PoisonTarget is one shared port, `CombatPoisonTarget`, since
  2026-12-16. The spell (`CombatSpellEffectDispatcher.PoisonTarget`) and
  the weapon effects 64, 65, 86 and 87
  (shared engine `KrynnEffectEngine.PoisonTarget` since 2026-12-25) follow the same rule. MakeAttack sets
  the attacker's combat target to the defender (cbtacts.pas:913) and
  curChar to the attacker (cbtacts.pas:922-923), so the weapon path passes
  the defender as the target and the attacker as the opposing creature for
  the save. This removed the weapon path's old differences from the
  source:
  - It no longer skips a target that already has effect 55. A target kept
    alive by Slow Poison is killed on a failed save.
  - It no longer ends the target's actions. CreatureDowned
    (cbtmap.pas:569-572) still clears them when the target goes down.
  - It adds effect 55 at strength 255, not 1.
  - It wraps the ShortInt saveMod.
  - It passes the attacker as the opposing creature to the save.
- `KnownEffectIds.StrongPoisonAttack` and `SlightPoisonAttack` had swapped
  ids: effect 86 ran the +1 save and 87 the -2. effectHandlers[86] is
  EffStrongPoisonAttack and [87] EffSlightPoisonAttack
  (effhndlr.pas:2203-2204), so 86 is now Strong (-2) and 87 Slight (+1).

Tests: `PoisonSpellTests`; for the weapon path, the `CombatAttackCommandTests`
poison cases.

Open points are in [pending work](../pending/combat-spells.md#poison-leftovers).

## Fireball

Ported 2026-12-15 (static source reading, focused tests, no runtime
comparison). `SourceCombatSpellCatalog.FireballProfiles`: SpellFireball
(magic.pas:1745-1762) is dispatched for 47 and for 64, the item fireball
(magic.pas:2675, 2692). 47 has cast time 3 and range base 10
(gdconsts.pas:744-746); 64 has cast time 0 and range base 7
(gdconsts.pas:795-797). Both have area 11, saveEffect 2 (half) with save
type 4, and no effect. They use the new `CombatSpellTargetMode.Fireball`,
`CombatSpellDamageMode.ItemFireballDice` (64) and
`CombatSpellEffectDispatcher.DispatchFireball`.

- Lines 1749-1752: the dice count is RollDice(1, 3) * 2 + 1 (3, 5 or 7)
  for 64, else the caster level.
- Lines 1753-1758: when zone0^.view3dFlag is 0, the target list is
  replaced by BuildTargetList(targetX, targetY, 2, 255, 1, arena): every
  creature within 2 cells of the aimed cell, nearest first. On a 3D map
  the radius-3 list built by SelectCombatTargets for area 11
  (cbtacts.pas:1201-1210) is kept. The flag is the new
  `CombatSession.View3D`; `EclCombatEventHandler` reads it from zone0
  offset $1CC. Other sessions default to 0.
- Line 1760: ResolveSpell(spell, 0, False, RollDamageDice(range, 6), 9,
  ''). The dice are drawn even when no target is left. Each target saves
  (type 4) for half damage (fxengine.pas:982-986). RollDamageDice sets
  diceCount to range, which Ring of Fire Resistance reads
  (effhndlr.pas:1383-1392), so the dispatcher passes the rolled count.
- The per-target loop that `DispatchAreaResolved` already had is now
  `CombatSpellEffectDispatcher.ResolveAreaTargets`, which both paths use.

Tests: `FireballSpellTests`. `CombatEncounterCoordinatorTests`' guard for
an item spell with no combat profile now uses 34 Stinking Cloud instead of
47.

**Effect 78 EffThrowFireball** (2026-12-16; magic.pas:2374-2394,
`CombatAiSpecialEffectService.ApplyFireball`). Condition 14 runs it for a
creature that has the effect. It no longer uses the condition-14 cone
list, skips the caster's side, or rolls its own saves:

- Line 2382: castTargetMenu(47, True) is SelectCombatTargets (combat.pas:
  104). Area 11 takes AcquireTarget(curChar, CalcSpellRange(47), 0, 1)
  (cbtacts.pas:1087), which also sets the creature's combat target, then
  every creature within 3 cells of the pick, of either side
  (cbtacts.pas:1201-1210). There is no 2D radius-2 rebuild here.
- Line 2383: with no pick the handler exits and effect 78 stays.
- Line 2387: 'throws a fireball' with a pause. Line 2392:
  ResolveSpell(47, 0, False, RollDamageDice(15, 6), 9, '') through
  `ResolveSpellService`: save type 4 for half, diceCount 15. Line 2393
  removes effect 78. Actions are not ended.

Tests: `CombatEffectConditionServiceTests` (ThrowFireball cases).

Open points are in [pending work](../pending/combat-spells.md#fireball-leftovers).

## Stinking Cloud

Ported 2026-12-15 (static source reading, focused tests, no runtime
comparison). `SourceCombatSpellCatalog.StinkingCloudProfile`: spell 34,
cast time 2, range base 3, area 9 (ground pick, cbtacts.pas:1201-1210)
(gdconsts.pas:705-707). `CombatSpellTargetMode.StinkingCloud` runs
`CombatSpellEffectDispatcher.DispatchStinkingCloud` (magic.pas:1440-1513):

- Lines 1454-1468: the caster's clouds already in the list are counted and
  effect 40 is added to the caster: AddEffect(curChar, 40, lvl,
  lvl + ownCnt * 16, True). SOURCE DEFECT kept: the count skips the list's
  last node, so a caster's second cloud is numbered 0 again; the strength
  also gives back the number only while the caster level is below 16.
- Lines 1469-1503: the node is set at the aimed cell (or the picked
  creature's cell) by the new `CombatSession.CreateStinkingCloud`. Only
  live cells get the cloud: on the arena, with a movement cost below 255.
  `CombatTerrainState` now keeps only live cells in a node, clears only
  those, and takes a covered cell's saved terrain from the last matching
  cloud, as the source scan does.
- Lines 1504-1507: "Creates a noxious cloud" on the caster, PauseOnly,
  ClearMessageWindow.
- Lines 1508-1512: each creature on the four cells is kept once and takes
  ConsiderTerrainEffects(creature, 1) in cell order. The results are in
  `CombatSpellEffectResult.TerrainEffects`; the node is in
  `CombatSpellEffectResult.StinkingCloud`.
- `CombatTerrainEffectService` now records AddEffectWithMessage's "starts to
  cough" / "chokes and gags from nausea" and EffCoughing's paused "is
  coughing" (effhndlr.pas:1021-1024), in source order before the handler.

Tests: `StinkingCloudSpellTests`. `CombatEncounterCoordinatorTests`' guard for
an item spell with no combat profile now uses 55 Slow instead of 34.

**Superseded 2026-12-25** (MG-5, CM-5): a cloud is now DKK's record
(`CombatCloudNode`), counted down each round; effect 40, the cloud numbers, the
saved terrain per cell and the saved cloud under a body described above and
below are gone. Cloud Kill (spell 91) lays the same cloud on nine cells (MG-1).
Dispel Magic still rolls and marks `Spent` as CoK did; a dispelled cloud is
removed directly.

**Leftovers** (2026-12-16, static source reading and unit tests only):

- Corpse cells (magic.pas:1493-1498). `CombatTerrainState.CreateStinkingCloud`
  now reads each cell's terrain with its overlays, as GetArenaContents
  does. A corpse cell saves the terrain of the last body entry on it
  (`CombatDownedBody.UnderlyingTerrain`, cbtmap.pas:557), or the corpse
  when no entry lies there. A cloud that clears after the body has gone
  no longer puts the corpse back (effhndlr.pas:1165-1173). Before, any
  cell with a body saved Corpse, even one under another cloud.
- AddEffectWithMessage in ConsiderTerrainEffects (fxengine.pas:527, 537,
  1035-1055). Condition 9 now runs through
  `CombatEffectApplicationConditionService` with the cloud's owner as
  curChar. Stopped effects print a paused "is Unaffected"; a reflected
  effect goes to the owner, and the creature then runs no handler
  (fxengine.pas:529-540). A cough the creature already had still runs its
  handler. `currentSpell` is the cast spell for SpellStinkingCloud's own
  call (magic.pas:971-972, 1512), so a Minor Globe stops it (level 2). It
  is 0 after moving or at turn start (magic.pas:973), where a Minor Globe
  stops nothing (effhndlr.pas:1404, now guarded in the shared service).
  SOURCE DEFECT: with currentSpell 0, Reflect Spell and GetCasterLevel read
  spellTbl[0], outside spellTbl[1..107]; C# needs a defined value, so the
  port reads a zeroed record (area 0, so a d10 of 1 reflects).
- EffCoughing's armor class (effhndlr.pas:1026-1031). acCur[1] drops by 2
  above 52, else becomes 50, and acCur[0] takes it. In the port's decoded
  armor class: below 8 it rises by 2, else it becomes 10. Before, the port
  set the decoded value to 50 (armor class 50), and the dispatcher's
  AddEffect table had its own copy of that. RecalcStats runs first through
  `CombatantState.StatsRecalculation`, which a session with an item
  catalog sets (equipment part only), so a repeated cough (conditions 11
  and 15) does not stack.

Source defect kept: a body under a cloud disappears. A party member downed
inside a cloud keeps the cloud terrain (cbtmap.pas:558-559), and a cloud cast
over a corpse writes the cloud over it (magic.pas:1500-1502). ManualAimCursor
(cbtacts.pas:1648-1653) and FindCureTarget (cbtacts.pas:1030-1037) find bodies
only on corpse terrain, so the body cannot be aimed at or picked for a cure
until the cloud clears and EffClearStinkingCloud writes the corpse
(effhndlr.pas:1165-1171). Marked in `CombatTerrainState.MarkCorpse`,
`CombatSession.FindDownedBodyAt` and `CombatAiSpellDecisionService`.

Tests: `CombatTerrainStateTests`, `CombatTerrainEffectServiceTests`,
`CombatEffectConditionServiceTests.RepeatedCoughStartsFromRecalculatedArmorClass`,
`CombatSpellEffectDispatcherTests.CoughingDisablesActionsAndLowersArmorClass`,
`CombatSessionTests.EndRoundCoughingExpiryCompletesActionAndArmorAdapter`.

Open points are in [pending work](../pending/combat-spells.md#stinking-cloud-leftovers).

## Magic Missile

Finished 2026-12-15 (static source reading, focused tests, no runtime
comparison). SpellMagicMissile (magic.pas:1305-1310) is
`cl := GetCasterLevel + 1` (Byte), then one
`ResolveSpell(spell, 0, False, cl div 2 + RollDamageDice(cl div 2, 4), 8, '')`.

- The pending item "per-missile sequencing" has no source behavior behind
  it: every missile is summed into one damage value, resolved once against
  the one target (area 4 picks one creature), with one CastSpell moving
  icon (magic.pas:950-964). The port already did this.
- `CombatSpellEffectDispatcher.RollMagicMissiles` now keeps the source's
  Byte arithmetic (the `cl` increment, the RollDice total and the handler's
  sum wrap rather than throw). Neither wrap is reachable at ordinary levels.
- RollDamageDice sets `diceCount` to the missile count
  (fxengine.pas:631-635); the dispatcher now passes it to
  `ResolveSpellService`. Only Ring of Fire Resistance reads it, and only for
  element bit $01, so with element 8 it has no visible effect.
- Shared items stay on their own rows: the four-frame moving-icon facings
  (`BuildIconFacings`) and the stale `currentEffectId` resistance gate
  (`CheckSpellResistance`; decided 2026-12-25, EH-10: DKK's rule).

Tests: `CombatSpellEffectDispatcherTests.MagicMissileRollsCasterLevelPlusOneHalvedMissiles`,
`MagicMissileIgnoresTheFireResistanceRing`, and the existing
`SourceDirectDamageProfilesUsePascalFormulas` row for 15.

## Shocking Grasp

Finished 2026-12-15 (static source reading, focused tests, no runtime
comparison). SpellShockingGrasp (magic.pas:1319-1323) is one
`ResolveSpell(spell, 0, False, RollDamageDice(1, 8) + GetCasterLevel, 12, '')`.
Spell 20 has range base 255, so ResolveSpell (magic.pas:857-864) runs
RecalcStats and condition 11 on the target, then
`AttackRoll(curChar, target, acCur[0])` (fxengine.pas:562-587); a miss sets
damage to 0.

- The d8 is drawn in the handler before the d20. The damage is a Byte sum;
  `CombatSpellDamageMode.CasterLevelBonus` now wraps instead of throwing.
- `CombatAttackCommand.RollSpellHit` was changed to follow AttackRoll as
  ResolveSpell calls it:
  - Front armor class only (acCur[0]). The port used to pick the rear
    armor class for a flanked target, as a melee attack does.
  - Condition 11's gAttackRoll changes (Blind -4, protection from
    evil/good -2) are dropped: line 568 overwrites gAttackRoll with the
    d20. Blind's acCur[0] - 4 still counts, on the stored armor class.
  - Condition 10 runs before condition 16
    (both change the one `gAttackRoll` on the shared effect engine), and the miss test is `gAttackRoll >= 0` on the
    adjusted ShortInt roll, after a natural 1 misses.
- The same method serves every range-255 ResolveSpell, so spells that use
  that path get the same corrections.
- Left on the `AttackRoll` row: zone1 `modPartyThac0`/`modMonThac0`
  (Unimplemented, taken as 0) and effect 7's condition-10 handler, which
  draws RollDamageDice and measures to the creature's combat target
  (PORT DEFECT). Not yet checked: whether the melee path's condition-11
  roll changes (cbtacts.pas:817) are also overwritten.

Tests: `ShockingGraspSpellTests`; the existing
`SourceDirectDamageProfilesUsePascalFormulas` row for 20.

## Lightning Bolt

Finished 2026-12-15 (static source reading, focused tests, no runtime
comparison). SpellLightningBolt (magic.pas:1913-1922) draws
`RollDice(GetCasterLevel, 6)` (a wrapping Byte), sets elementMask $0C,
runs LightningAttackAt on the aimed cell, then `LightningPath(7, dmg, 4,
True)`. It ignores the spellTargets list; the aimed cell is the ground cell
picked, or the chosen creature's cell.

- Profile 51 now has element mask $0C (it had 4) and its own target mode,
  `CombatSpellTargetMode.LightningBolt`, instead of going through
  ResolveSpell. Damage text is "from Electricity".
- `LightningAttackService` (magic.pas:1807-1826) now runs
  InflictNonWeaponDamage in full: condition 6 (magic resistance, mirror
  image with multiTarget 1, the element defenses), then half on a save or
  condition 20. It reuses `CombatIncomingDamageEffectService` and passes
  the caster as condition 13's attacker.
- `LightningPathService` (magic.pas:1835-1911) was rewritten from the
  source on a new stepwise `GridPathStepper` (PathFind/NextPathStep).
  Changes from the old port:
  - The first-bounce cost now spends 8 more of the budget
    (`Inc(req.distance, 8)`). The old port added 8 to the budget.
  - Walls after the first one turn the bolt again. The old port bounced
    once.
  - The bolt stops, and attacks, at terrain costing more than 1 and at
    every budget stop, not only at creatures and walls.
  - prevCr is the creature at the last stop, so one creature can be struck
    again on the way back from a wall.
- DECIDED (user, 2026-12-24, MG-12): DKK's path (magic.pas:2003-2015, DKK).
  A stop costs at least 2, so the bolt keeps going after a bounce, and the
  first bounce within 8 of the caster doubles the pass's distance instead of
  adding 8. CoK (magic.pas:1902-1907) wraps a Byte after a bounce, which ends
  the bolt at its first stop on the way back. This replaces the two cost notes
  above. Done 2026-12-25.
- Shared fix: EffReflectSpell's d10 is the leftmost operand
  (effhndlr.pas:1582-1583), so it is drawn whatever the spell's area. The
  port drew it only for area below 8. Area 8 never reflects, but the die
  is still spent.
- PORT DEFECT (shared with Fireball): the aimed creature is chosen when the
  cast begins, not after the cast delay (magic.pas:946).
- The uninitialised `blocked` that line 1920 passes has no effect: the
  result is discarded. Sound and icon flights are presentation only.

Tests: `LightningBoltSpellTests`, `LightningAttackServiceTests`,
`LightningPathServiceTests`, `GridPathStepperTests`.

## Javelin of Lightning

Finished 2026-12-15 (static source reading, focused tests, no runtime
comparison). SpellJavelinOfLightning (magic.pas:1964-1971) sets elementMask
$04, strikes the chosen creature's cell with `RollDice(1, 6) + 20`, then
runs `LightningPath(3, 20, 4, False)`. It shares the Lightning Bolt code
(`CombatSpellEffectDispatcher.DispatchLightning`).

- Profile 60 had been going through ResolveSpell: one target, no path. It
  now has its own target mode, `CombatSpellTargetMode.JavelinOfLightning`.
  The direct-damage theory row for 60 moved to `JavelinOfLightningSpellTests`.
- The path deals a flat 20, not the first strike's roll. With bounce False
  the first wall costs nothing extra, so near the caster the bolt can come
  back through the target and the caster.
- Area 4 leaves multiTarget 0 (cbtacts.pas:1128). Mirror Image can absorb
  the first strike. On the path multiTarget is 1, so the image die is drawn
  but nothing is absorbed. `LightningAttackService` now takes multiTarget
  from its caller.
- Area 4 can be reflected (d10 = 1, effhndlr.pas:1582-1583). The caster
  takes the first strike, halved by the target's own save. targetX/targetY
  move to the caster's cell (lines 1585-1586), so LightningPath exits at
  magic.pas:1861 and nobody else is struck. A reflection during the path
  changes nothing: a pass reads targetX/targetY only after a block, which
  overwrites them.
- Unimplemented (shared with every condition-6 caller): the 'reflects the
  spell' message and icon flight (effhndlr.pas:1584, 1590-1594).

Tests: `JavelinOfLightningSpellTests`.

## Wand of Magic Missiles

Finished 2026-12-15 (static source reading, focused tests, no runtime
comparison). SpellWandOfMagicMissiles (magic.pas:1989-1992) is one
`ResolveSpell(currentSpell, 0, False, RollDamageDice(2, 4) + 2, 8, '')`.
The existing ResolvedSingle profile already matched the source, so this
slice is an audit with new tests and no code change:

- The two d4 are drawn before ResolveSpell. saveEffect 0 means no save, and
  range base 12 means no attack roll. The damage reads "from Magic".
- castClass 4 (gdconsts.pas:798-800): GetCasterLevel gives 12 to a cleric
  or mage, with no item override for castClass 4, and 6 to a non-caster
  (charhlp.pas:1463-1518). Magic resistance's Byte chance is therefore
  resist - 5 or resist + 25. A resistance below 5 wraps to about 250, so
  the target almost always resists.
- Area 4 leaves multiTarget 0, so Mirror Image can absorb the missiles.
  Level 6 is above the Minor Globe. A d10 of 1 reflects them onto the
  caster.
- Shared gaps stay on their rows: CheckSpellResistance's stale
  currentEffectId gate (PORT DEFECT) and the CastSpell moving icon.
- The mapping row's line citation was wrong (1985-1988); the handler is at
  1989-1992.

Tests: `WandOfMagicMissilesSpellTests`.

## Ice Storm

Finished 2026-12-15 (static source reading, focused tests, no runtime
comparison). SpellIceStorm (magic.pas:2223-2226) is one
`ResolveSpell(currentSpell, 0, False, RollDamageDice(3, 10), 10, '')`.
spellTbl[87] (gdconsts.pas:864-866): level 4, range base 0 plus 1 a level,
area 10, saveEffect 0, no effect, cast time 4 (initiative delay 1).

- Area 10 takes SelectCombatTargets' 8-14 branch (cbtacts.pas:1201-1210):
  a ground pick, then the radius (10 and 7) = 2 list from the aimed cell
  over every side, the caster's allies too, with multiTarget 1. The
  handler keeps that list, unlike Fireball.
- Fixed: the profile passed element mask 2. The source passes 10 ($0A):
  cold and magical. Bit $08 lets magic resistance cancel the damage
  (fxengine.pas:356-359); "from Cold" is unchanged. The profile's range
  fallback is now the range base 0, not 1.
- Fixed: a ResolvedSingle area cast with an empty list returned without
  rolling. The source evaluates RollDamageDice(3, 10) before ResolveSpell
  exits (magic.pas:849-850), so the three d10 are now drawn. Sleep's
  damage is 0 and draws nothing, so it is unchanged.
- No save and no attack roll (range base 0). Resist Cold halves, Immune
  Cold cancels and Cold Vulnerability doubles the damage. Mirror Image
  draws its die but cannot absorb a multi-target spell. Reflection draws
  its d10 but never turns an area-10 spell. Level 4 is not stopped by the
  Minor Globe.
- Shared gaps stay on their rows: the target list is built when the cast
  begins, from the in-play combatants (PORT DEFECT, as for Fireball);
  CheckSpellResistance's stale currentEffectId gate (decided, EH-10); the
  CastSpell moving icon.

Tests: `IceStormSpellTests`.

## Giant Strength

2026-12-15. magic.pas:1952-1962 SpellGiantStrength (spellDispatch 59,
magic.pas:2687), the item spell.

- Profile 59 (`SourceCombatSpellCatalog.GiantStrengthProfile`,
  `CombatSpellTargetMode.GiantStrength`): spellTbl[59]
  (gdconsts.pas:780-782) cast time 0, range 0, area 0, so the user is
  the target (cbtacts.pas:1131-1135). The table's effect 38 is never
  read; the handler adds 113.
- Lines 1957-1958: AdjustForNewStrength(target, 21, 0, effStrength)
  (fxengine.pas:746-763) is True only when 21 is above the target's
  *base* Strength; then PrintCreatureMessage 'is stronger' with the
  pause.
- Line 1959: effect 113 for RollDice(1, 4) * 10 + 40 at strength 121
  (StrengthModifier(21, 0)), onRemove 1, through the plain AddEffect
  (fxengine.pas:636-655), whatever the answer: no handler, no condition
  9, and a second dose appends a second node. Line 1960 recalculates
  Strength.
- Camp and combat share `AbilityEffectSpellService.ApplyGiantStrength`.
  Camp fix: the camp printed 'is stronger' even for a target already at
  base Strength 21 or more; it now follows line 1957.
- SOURCE DEFECT (C# requires a defined value): for a target already at
  base Strength 21+ the source stores the uninitialized local effStrength
  (magic.pas:1954, 1959); the port stores 121.
- Test moves: the two `CombatScreenSessionTests` "no profile" tests
  became `GiantStrengthScrollCastsOnTheReaderAtOnce` and
  `GiantStrengthItemCastsOnTheUserAtOnce`. No combat-legal source spell is
  left without a profile, so the "Combat spell profile N is unavailable."
  refusal is no longer covered.

Tests: `CombatGiantStrengthTests` (profile; message and effect for a
weaker user; duration bounds 50 and 80; silent effect at base 21; base
not current Strength compared; a second dose appends),
`CampCastCommandTests` (message; silent branch), `CombatScreenSessionTests`
(scroll and item use).

## Cast-delay aim timing (every delayed spell)

Done 2026-12-16 (static source reading, focused tests, no runtime
comparison). A spell with a cast delay (castTime div 3 above 0,
cbtacts.pas:1284) is now aimed when it resolves, as in the source.
Before, the port picked the creature, made the picks, and built the
area or ground list when the cast began, and kept them through the
delay. This was the shared PORT DEFECT listed under Dispel Magic, Haste
and Slow, Hold, Confusion, Fumble, Poison, Stinking Cloud, Fireball and
Sleep.

When the cast begins (cbtacts.pas:1288-1300,
`CombatSpellCommand.BeginDelayed`, also reached through `Begin` and
`BeginAtPosition` for a delayed spell):

- 'Begins Casting', spellCast and the initiative delay only. There is no
  aim, no target list, no effect-74 miscast roll and no invisibility
  removal, and the combat target is left as it was.
- `CombatantState.QueuedSpellTargetPosition` and `QueuedSpellAreaTargets`
  are gone; a queued spell keeps only its spell and source.
- The player's spell choice begins the cast at once, with no aim menu
  (`CombatScreenSession.BeginDelayedCast`). The computer makes no picks
  (`CombatEncounterCoordinator.ExecuteSpell`, `ExecuteItem`).

When it resolves, CastSpell (magic.pas:907-990):

- Lines 935-941: the effect-74 miscast comes first
  (`CombatSpellCommand.ResumeQueued`). A miscast keeps the spell
  memorized and ends the turn.
- Line 946: SelectCombatTargets picks now, then RemoveInvisibility and
  RemoveSpell (`Complete`, `CompleteAtPosition`). The aim leaves the pick
  in the caster's combat target (cbtacts.pas:1072, 1087), which
  SpellPoison reads; an area of 0 leaves it alone.
- Player (combat.pas:238-242): the turn opens the aim menu, or the ground
  cursor, or Fire Shield's flame menu, or casts at once on the caster
  for an area of 0 (`CombatScreenSession.OpenQueuedSpellAim`). It no
  longer goes through the computer turn's opening and SelectItemToUse
  (`RunCurrentTurn`). Leaving the aim asks 'Abort Spell? ' (lines
  982-988, `CombatScreenMode.QueuedSpellAbort`, No highlighted). Yes
  prints 'Spell Aborted' and loses the spell; No aims again.
- Computer (combatai.pas:95-98,
  `CombatEncounterCoordinator.ResumeComputerSpell`): SelectSpellTarget's
  computer branch (cbtacts.pas:1074-1101) picks: the caster for an area
  of 0 or a non-offensive spell, FindCureTarget for 3, else
  AcquireTarget(range, 0, 1). Then the further picks for a spell that
  takes several. With no pick (b nonzero) it prints 'Spell Aborted' and
  loses the spell.

Tests: `CombatSpellCommandTests` (`DelayedCastRollsTheMiscastWhenItResolves`,
`AbortedQueuedCastLosesTheSpell`, `DelayedAreaListIsBuiltWhenTheSpellResolves`,
`DelayedCastTakesItsPicksWhenItResolves`, `DelayedGroundCastIsAimedWhenItResolves`,
`AcceptedCombatCastRemovesEveryInvisibilityCopy`),
`CombatAiTurnTests` (`DelayedComputerCastPicksItsTargetWhenItResolves`,
`DelayedComputerCastWithNoTargetInRangeIsAborted`) and
`CombatScreenSessionTests` (`HoldPersonWithNoPickAsksToAbortTheSpell`,
`DelayedGroundSpellOpensThePositionCursorWhenItResolves`; the aim-menu
tests for delayed spells now aim on the resumed turn through
`CastDelayedAndResume`). The other spell tests that complete a delayed
cast now pass the aim to `Complete`.

Open points are in
[pending work](../pending/combat-spells.md#cast-delay-aim-leftovers).

## Computer target pick for an immediate cast (2026-12-21)

A computer cast with no delay now picks its own first target as CastSpell
does (magic.pas:946, cbtacts.pas:1074-1101): within the spell's range, not the
AI's locked target, which can be out of reach and crashed the game. With no
pick it prints 'Spell Aborted', loses the spell and ends the turn
(magic.pas:983-988). Test:
`CombatEncounterCoordinatorTests.AiImmediateSpellIgnoresALockedTargetOutOfRange`.

Items used by the computer pick the same way (viewchar.pas:795-806), taking a
random enemy in range instead of the first one. An aborted item cast still
uses up the charge (viewchar.pas:807-815). Test:
`CombatEncounterCoordinatorTests.AiItemSpellTakesARandomTargetInRange`; the
abort path has no test.
