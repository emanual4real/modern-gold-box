# Combat spells: casting path and empty source handlers

Related: [pending](../pending/combat-spells.md), [completed](../completed/combat-spells.md).

Survey date: 2026-12-13. Scope: *Champions of Krynn* source
(`origin source/champions-of-krynn/src`), combat casting only. Camp casting
is not covered here. (Since 2026-12-26 both run on the shared `SpellCaster`; the port notes below describe the code at the survey.)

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

Reproduce the missing-profile tables in [pending work](../pending/combat-spells.md)
and [completed work](../completed/combat-spells.md):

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

The port no longer leaves all of these empty. Decided 2026-12-25 (MG-1): 71,
74, 76, 78, 79, 80, 92 and 93 (and Raise Dead, 75, in camp) run DKK's handlers.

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
