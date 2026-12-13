# Combat spell coverage

Survey date: 2026-12-13. Scope: *Champions of Krynn* source
(`origin source/champions-of-krynn/src`), combat casting only. Camp casting
goes through `CampSpellHandlerDispatcher` and is not covered here.

## Summary

| Group | Spells | Notes |
|---|---|---|
| Original does nothing | Cause Critical Wounds, Dispel Evil, Flame Strike, Slay Living, Entangle, Faerie Fire, Invisibility to Animals, Cloudkill, Cone of Cold, Feeblemind, Animate Dead, Restoration, Cone blast (item) | Empty handlers in this release. Dimension Door just prints "teleports" and never moves the caster. These only need to be cast, spent, and marked as source defects. |
| A: one effect plus a message | Shield, Resist Fire, Invisibility (both), Mirror Image, Prayer, Protection From Normal Missiles, Minor Globe, Detect Invisibility, Detect Magic (77), Spiritual Hammer, Ray of Enfeeblement, Cause Blindness, Cause Disease, Bestow Curse, Blink, Silence, plus item spells | Most effect code already exists, mainly on the camp side. They just lack combat profiles. |
| B: cure and side-wide | Cure Blindness, Remove Curse, Dispel Magic, Haste, Slow, Fire Shield, Giant Strength | |
| C: several targets with special rules | Sleep, Hold Person, Hold Monsters, Charm Person, Charm Monsters, Confusion, Fear, Fumble, Snake Charm, Sticks to Snakes, Cause Serious Wounds, Poison | Each has its own target count or save rules. |
| D: area and cloud | Fireball, Stinking Cloud | |
| Have a profile but incomplete | Magic Missile, Shocking Grasp, Lightning Bolt, Javelin of Lightning, Wand of Magic Missiles, Ice Storm | |

Steps, smallest first:

0. **Plumbing:** show the failure on the bottom line, stop the AI from throwing,
   and give the do-nothing spells profiles that just spend the spell.
1. **Group A** buffs, then debuffs.
2. **Group B.**
3. **Group C,** one handler at a time.
4. **Group D.**
5. Item spells and finishing the incomplete profiles.

Details for each group, with source lines, follow below.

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
  has 32 profiles. **Every other spell cannot be cast in combat**, including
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
  loop. Not yet reproduced at runtime.
- Side effect found while surveying: the combat scroll-use check added on
  2026-12-13 (`CombatScreenSession.SelectScrollSpell`) reports
  "That is a camp-only spell." for **any** spell without a profile, so it is
  wrong for combat-legal spells that only lack a profile.

Reproduce the table below:

```sh
sed -n 2629,2735p "origin source/champions-of-krynn/src/magic.pas"
grep -o 'new(\s*new([0-9]*)' src/ChampionsOfKrynn.Core/Combat/SourceCombatSpellCatalog.cs
grep -n '^procedure Spell[A-Za-z]*; *begin *end;' "origin source/champions-of-krynn/src/magic.pas"
```

## Source handlers with empty bodies (this release)

These spells are cast and spent but do nothing in the original. Each needs a
`// SOURCE DEFECT:` profile that spends the spell, not an implementation:

| Spell | Handler | Source |
|---|---|---|
| 71 Cure Critical Wounds | `SpellCureCriticalWounds` | magic.pas:2052-2057 (already in catalog as a no-op) |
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

`SpellDimensionDoor` (83, magic.pas:2128-2145) computes a location and prints
"teleports" but never moves the caster: also a source defect.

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
| 83 Dimension Door | 1 | `SpellDimensionDoor` (source defect, message only) |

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
