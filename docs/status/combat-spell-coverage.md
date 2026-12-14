# Combat spell coverage

Survey date: 2026-12-13. Scope: *Champions of Krynn* source
(`origin source/champions-of-krynn/src`), combat casting only. Camp casting
goes through `CampSpellHandlerDispatcher` and is not covered here.

## Summary

| Group | Spells | Notes |
|---|---|---|
| Original does nothing (**source defects**, recorded 2026-12-13; **done** 2026-12-14) | Cure Critical Wounds, Cause Critical Wounds, Dispel Evil, Flame Strike, Slay Living, Entangle, Faerie Fire, Invisibility to Animals, Cloudkill, Cone of Cold, Feeblemind, Animate Dead, Restoration, Cone blast (item) | Empty handlers in this release, marked SOURCE DEFECT in `pascal-routine-mapping.csv`. No-op combat profiles cast and spend them. |
| A: one effect plus a message (**done** 2026-12-13) | Shield, Resist Fire, Invisibility (both), Mirror Image, Prayer, Protection From Normal Missiles, Minor Globe, Detect Invisibility, Detect Magic (77), Spiritual Hammer, Ray of Enfeeblement, Cause Blindness, Cause Disease, Bestow Curse, Blink, Silence, plus item spells | Production combat profiles added; see the group A section for what remains. |
| B: cure and side-wide | Cure Blindness, Remove Curse, Dispel Magic, Haste, Slow, Fire Shield, Giant Strength | |
| C: several targets with special rules | Sleep, Hold Person, Hold Monsters, Charm Person, Charm Monsters, Confusion, Fear, Fumble, Snake Charm, Sticks to Snakes, Cause Serious Wounds, Poison | Each has its own target count or save rules. |
| D: area and cloud | Fireball, Stinking Cloud | Dimension Door (also area 8) **done** 2026-12-14; see the note after the empty-handler table. |
| Have a profile but incomplete | Magic Missile, Shocking Grasp, Lightning Bolt, Javelin of Lightning, Wand of Magic Missiles, Ice Storm | |

## Spell profile checklist

Smallest first. This is the only list of spell-profile work;
`combat-update-plan.md` points here. Details and source lines for each group
follow in the sections below.

### Step 0: plumbing (do before more combat work)

The problems are described in "How a combat spell resolves" below.

- [x] Stop the AI casting a spell that has no profile. 2026-12-14:
      `CombatEncounterCoordinator.HasCombatProfile` is passed to
      `CombatAiPolicy.Decide` (memorized spells) and
      `CombatAiItemSelectionService.Select` (item spells, checked on the
      cast id, effect and $7F). A spell without a profile is declined as a
      failed pick, so the source's random draws are unchanged. Marked
      `// PORT DEFECT:` because the original AI would cast it; remove the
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
      79 Faerie Fire, 80 Invisibility to Animals, 91 Cloudkill,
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
- [x] Move the mapping rows above from Partial once combat can cast them.
      2026-12-14: Implemented (not Verified; no runtime comparison).

### Step 1: group A (one effect plus a message)

- [x] Buffs, then debuffs. Done 2026-12-13.
- [ ] Dust of Disappearance (63): up to 4 picks instead of 1 (needs the
      group C multi-pick loop).
- [ ] Silence: the no-creature fallback (cbtacts.pas:1180-1193).

### Before groups B-D

- [x] Combat Phase 2 (spell events in the ordered stream) and Phase 3
      (spell messages) in `combat-update-plan.md`. Done 2026-12-14: damage,
      "lost a spell", "Goes Down", CreatureDowned, "is Unaffected" and
      "is Cured" are ordered events on `CombatSpellEffectResult.Events`.
      New profiles should record their messages there (as
      `CombatCreatureMessageEvent`, or `CombatSpellPresentationEvent` for
      PrintNameStringAnim effect text) and deal damage through
      `CombatNonWeaponDamageService`.

### Step 2: group B (cure, remove, side-wide)

- [ ] 37 Cure Blindness
- [ ] 43, 89, 104 Remove Curse
- [ ] 41, 46 Dispel Magic (including the 3x3 cloud dispel)
- [ ] 48 Haste and 55 Slow (shared `HasteSlowLogic`)
- [ ] 85 Fire Shield (Hot/Cold menu, AI coin flip)
- [ ] 59 Giant Strength (item)

### Step 3: group C (several targets, special rules), one at a time

Sleep and Hold Person are the most common enemy casts; take them first,
or earlier if the step 0 AI stub hides problems in acceptance testing.

- [ ] 21 Sleep
- [ ] 23, 49 Hold Person and 94 Hold Monsters (shared `SpellHold`)
- [ ] 10, 106 Charm Person
- [ ] 81 Charm Monsters
- [ ] 82 Confusion
- [ ] 84 Fear
- [ ] 86 Fumble
- [ ] 27 Snake Charm
- [ ] 70 Sticks to Snakes
- [ ] 66 Cause Serious Wounds
- [ ] 68 Poison

### Step 4: group D (area, ground, cloud)

- [ ] 47 Fireball and 64 wand Fireball
- [ ] 34 Stinking Cloud
- [x] 83 Dimension Door, through
      `CombatSession.TryRestoreToArena(combatant, position, moving: false)`
      (moves the caster; see the note after the empty-handler table).
      2026-12-14: `SourceCombatSpellCatalog.DimensionDoorProfile`
      (`TeleportsCaster`), `CombatSpellEffectDispatcher.DispatchDimensionDoor`,
      and the attackGate 0 aim check in `CombatScreenSession`
      (`DimensionDoorSpellTests`,
      `DimensionDoorAimRejectsCreatureCellsAndMovesTheCaster`).

### Step 5: finish incomplete profiles

- [ ] 15 Magic Missile (per-missile sequencing)
- [ ] 20 Shocking Grasp
- [ ] 51 Lightning Bolt (bounce path)
- [ ] 60 Javelin of Lightning
- [ ] 65 Wand of Magic Missiles
- [ ] 87 Ice Storm
- [ ] Check the "message only" catalog entries (5, 6, 7, 8, 11, 16, 17,
      52, 53, 69, 101, 103) against the source, spell by spell.

## How a combat spell resolves

Source (static evidence):

1. `cbtacts.pas:CastSpellCombat` (1252-1312), or `viewchar.pas:UseItem`
   (760-817) for items, calls `magic.pas:CastSpell` (907-977).
2. `CastSpell` runs `GDVars.castTargetMenu`, which is `CbtActs.SelectCombatTargets`
   in combat (`combat.pas:104`), then `GDVars.spellDispatch[spell]` (line 972).
3. The dispatch table is filled in `magic.pas:2629-2735`: 107 spell IDs
   mapped onto about 80 `Spell*` handlers.

Port (static evidence):

- `CombatSpellCommand.Execute` calls `catalog.Get(spell)`
  (`CombatSpellCommand.cs:62`). `CombatSpellCatalog.Get` throws
  `Combat spell profile N is unavailable.` for any spell without a profile.
- The only production catalog is `SourceCombatSpellCatalog.Create()`, which
  had 32 profiles at the survey and has 56 after group A. **Every other spell cannot be cast in combat**, including
  ones whose effect primitives already exist in `CombatSpellEffectDispatcher`,
  `ResolveSpellService` or `CampSpellHandlerDispatcher`.
- `pascal-routine-mapping.csv` marks several of those handlers
  **Implemented** (for example `SpellShield`, `SpellPrayer`,
  `SpellMirrorImage`, `SpellSpiritualHammer`). Those owners are camp paths;
  the statuses do not show that combat can reach them.
- Player casts of such a spell fail inside `CombatScreenSession.CastTarget`,
  which catches the exception into `Status`. The MonoGame combat screen does
  not draw `Status`, so in play the spell is chosen, a target is picked and
  nothing visible happens.
- AI casts: `CombatAiSpellSelectionService.Select` (lines 25-29) picks from
  every memorized spell, and `CombatEncounterCoordinator.ExecuteSpell`
  (lines 442-470) does not catch the exception, so an AI or Auto caster with
  an unprofiled spell (e.g. Sleep, Hold Person) can throw out of the combat
  loop. Reproduced in unit tests on 2026-12-14, then fixed: the AI now skips
  such spells and items (step 0).
- Side effect found while surveying: the combat scroll-use check added on
  2026-12-13 (`CombatScreenSession.SelectScrollSpell`) reports
  "That is a camp-only spell." for **any** spell without a profile, so it is
  wrong for combat-legal spells that only lack a profile.

Reproduce the table below:

```sh
sed -n 2629,2735p "origin source/champions-of-krynn/src/magic.pas"
grep -oE 'new\(\s*new\([0-9]+\)|(Resolved|EmptyHandler)\([0-9]+' src/ChampionsOfKrynn.Core/Combat/SourceCombatSpellCatalog.cs
grep -n '^procedure Spell[A-Za-z]*; *begin *end;' "origin source/champions-of-krynn/src/magic.pas"
```

## Source handlers with empty bodies (this release): source defects

These spells are cast and spent but do nothing in the original. Each handler
row in `pascal-routine-mapping.csv` now carries a `SOURCE DEFECT:` note with
its body lines. What remains is a no-op combat profile with a
`// SOURCE DEFECT:` comment that spends the spell (step 0), not an
implementation. Done 2026-12-14 (`SourceCombatSpellCatalog.EmptyHandlerProfiles`);
the mapping rows are **Implemented**, camp and combat.

Evidence that the shipped game has these empty handlers (2026-12-13):

- The reconstruction claims byte-identical output
  (`origin source/champions-of-krynn/README.md`). Its local build in
  `origin source/champions-of-krynn/obj/` was compared with the installed
  game in `original content/Champions of Krynn/GAME/COK/` using `sha256sum`
  and `cmp -l`: `GAME.OVR` is identical (269,031 bytes, sha256 prefix
  `c3f448c391ea860f`). `START.EXE` (61,607 bytes) differs in exactly 1 byte,
  at offset 1047 (octal 164 vs 353), consistent with the README's note that
  sold copies have the copy-protection check patched out.
- `spellDispatch` is assigned only in `magic.pas:2629-2735` and read only at
  `magic.pas:972` and `effhndlr.pas:1634`. DAX files hold data and
  interpreted ECL scripts; nothing in the source loads handler code from them.
- Several empty handlers still declare locals (for example `SpellConeOfCold`,
  `SpellFeeblemind`, `SpellCloudkill`). Turbo Pascal reserves stack space for
  locals, so the reconstruction kept them to match SSI's frame size: the
  original routines had a frame but no body.
- *Death Knights of Krynn* (`origin source/death-knights-of-krynn/src/magic.pas`)
  implements the same handlers (e.g. `SpellFlameStrike` 2260,
  `SpellConeOfCold` 2479, `SpellFaerieFire` 2320), so the spells were
  finished in the sequel, not in this release.
- Not verified: runtime observation in the original game, and whether normal
  play can reach these spells at all (for example through level limits).

| Spell | Handler | Source |
|---|---|---|
| 71 Cure Critical Wounds | `SpellCureCriticalWounds` | magic.pas:2052-2057 |
| 72 Cause Critical Wounds | `SpellCauseCriticalWounds` | magic.pas:2059 |
| 73 Dispel Evil | `SpellDispelEvil` | magic.pas:2061 |
| 74 Flame Strike | `SpellFlameStrike` | magic.pas:2063 |
| 76 Slay Living | `SpellSlayLiving` | magic.pas:2072-2077 |
| 78 Entangle | `SpellEntangle` | magic.pas:2079-2088 |
| 79 Faerie Fire | `SpellFaerieFire` | magic.pas:2090 |
| 80 Invisibility to Animals | `SpellInvisibilityToAnimals` | magic.pas:2092 |
| 91 Cloudkill | `SpellCloudkill` | magic.pas:2233-2254 |
| 92 Cone of Cold | `SpellConeOfCold` | magic.pas:2256-2265 |
| 93 Feeblemind | `SpellFeeblemind` | magic.pas:2267-2276 |
| 98 Cone blast (item) | `SpellConeBlast` | magic.pas:2293-2304 |
| 36, 90 Animate Dead | `SpellAnimateDead` | magic.pas:1556-1558 |
| 56 Restoration | `SpellRestoration` | magic.pas:1929-1931 |

`SpellDimensionDoor` (83, magic.pas:2128-2145) is not a no-op. Line 2142
calls `IsValidCreatureLoc(caster, targetX, targetY, False)`, and
cbtmap.pas:590-591 write the target cell into the caster's position before
the check, so on success the caster moves (the grid is rebuilt at line 613).
SOURCE DEFECT: `locOk` is never checked. On failure the caster stays in play,
positioned at the rejected cell, with icon size 0; it drops off the creature
grid at the next rebuild, and "teleports" is printed anyway. Corrected
2026-12-14; an earlier note said the caster never moves.

Ported 2026-12-14 (static source reading, focused tests, no runtime
comparison). The profile (cast time 1, range base 0, `TeleportsCaster`)
routes through
`CombatSession.TryRestoreToArena(combatant, position, moving: false)` at the
ground cell, then emits "<name> teleports" whatever the result. The player's
manual aim rejects a cell with a creature or downed body, because
cbtacts.pas:1070 passes attackGate 0 for spell 83 (ManualAimCursor lines
1662-1664). A computer caster aims at its chosen creature's cell
(cbtacts.pas:1094-1107), so its cast always fails the probe. Remaining:
- PORT DEFECT: after a failure the port keeps the caster on the grid at
  the rejected cell, possibly sharing cells with the blocker; the source
  takes it off the grid at the next BuildArenaArrays.
- The source's target-list 'T' (AimTargetMenu ignores attackGate) can still
  aim spell 83 at a creature; the port offers only the manual cursor for
  ground spells, so that path is not reachable.
- Line 2141's old-cell redraw and line 2143's ScrollView are presentation
  only and are not modelled.

## Combat-legal spells with no combat profile (cannot be cast)

`combatOk` 1 = combat only, 2 = both. Grouped by what the source handler does.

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

Source defect preserved: `spellTbl[100]` (the second Bestow Curse) has effect 0
(gdconsts.pas:903-905), so the spell is cast and spent with no effect and no
message.

Remaining:

- Dust of Disappearance (63) has area 7, so the source takes up to
  (7 and 3) + 1 = 4 picks (cbtacts.pas:1205-1242). The port takes one. The
  multi-pick loop is group C work.
- Silence has area 31 (low nibble 15). With a creature picked, only it is
  targeted (cbtacts.pas:1180-1186). The no-creature fallback builds a target
  list of radius `(area and $F) shr 4`, which is always 0. That fallback is not
  ported, and whether a pick without a creature can reach it is unverified.
- Camp Spiritual Hammer was fixed on 2026-12-13. It now adds effect 23 at
  caster-level strength with onRemove 1, so the hammer goes when the effect
  expires. It also prints "is Unaffected" through a Minor Globe and
  "Gains an item" (`CampCastCommandTests`). Before, it used strength 0 and
  onRemove 0.
- The effect handlers' own behavior (for example 21 Silence, 29 Enfeeble, 37
  Blink) belongs to their effect-handler rows and is not re-verified here.
- Static source reading and unit tests only; no runtime comparison.

### B. Cure, remove and side-wide handlers

| Spell | combatOk | Handler |
|---|---|---|
| 37 Cure Blindness | 2 | `SpellCureBlindness` removes Blind, "can see" |
| 43, 89, 104 Remove Curse | 2 | `SpellRemoveCurse` (curse effect, then cursed items) |
| 41, 46 Dispel Magic | 2 | `SpellDispelMagic` (incl. 3x3 cloud dispel) |
| 48 Haste | 2 | `HasteSlowLogic(SLOWED, own side, "is Hasted")` |
| 55 Slow | 1 | `HasteSlowLogic(HASTED, enemy side, "is Slowed")` |
| 85 Fire Shield | 2 | `SpellFireShield` (Hot/Cold menu or AI coin flip) |
| 59 Giant Strength (item) | – | `SpellGiantStrength` |

### C. Multi-target with counts, saves or special rules

| Spell | combatOk | Handler |
|---|---|---|
| 21 Sleep | 1 | `SpellSleep` (4d4 HD budget by level) |
| 23, 49 Hold Person, 94 Hold Monsters | 1 | `SpellHold` (save modifier by target count) "is held" |
| 10, 106 Charm Person | 1 | `SpellCharmPerson` (size/type immunity) "is charmed" |
| 81 Charm Monsters | 1 | `SpellCharmMonsters` |
| 82 Confusion | 1 | `SpellConfusion` (2d8 targets cap) "is confused" |
| 84 Fear | 1 | `SpellFear` (cone 3x6) "runs in terror" |
| 86 Fumble | 1 | `SpellFumble` "is clumsy" |
| 27 Snake Charm | 1 | `SpellSnakeCharm` (HP budget) |
| 70 Sticks to Snakes | 1 | `SpellSticksToSnakes` |
| 66 Cause Serious Wounds | 1 | `SpellCauseSeriousWounds` (2d8 + 1/3) |
| 68 Poison | 1 | `SpellPoison` |

### D. Area, ground and cloud spells

| Spell | combatOk | Handler |
|---|---|---|
| 47 Fireball, 64 wand Fireball | 1 | `SpellFireball` (radius-2 target list, level d6 or (1d3*2+1) d6) |
| 34 Stinking Cloud | 1 | `SpellStinkingCloud` (cloud nodes) |

## In the catalog but still Partial

From `pascal-routine-mapping.csv`: 15 Magic Missile (per-missile sequencing),
20 Shocking Grasp, 51 Lightning Bolt (bounce path), 60 Javelin of Lightning,
65 Wand of Magic Missiles, 87 Ice Storm. Most "message only" catalog entries
(5, 6, 7, 8, 11, 16, 17, 52, 53, 69, 101, 103) rely on
`ResolveSpellService` for the definition's effect; this has not been checked
spell by spell against the source.

## Confidence and unknowns

- Static source reading only; no runtime comparison yet.
- Group membership is from the handler body; targeting (`SelectCombatTargets`
  with `spellTbl` area/targeting) still has to be checked per spell.
- The spell-definition IDs 57-65 and 95-99 (item spells) were not parsed by
  the survey script; their rows come from the dispatch table only.
