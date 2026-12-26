# CoK completion audit, 2026-12-26

What is left in *Champions of Krynn*, leaving out acceptance testing. Sources:
the routine mapping, the `Unimplemented:` and `PORT DEFECT:` comments, the
pending documents and `User Acceptance.md`, with the main gaps spot-checked in
the code. It is not a line-by-line comparison with the Pascal.

## State

- All unit test projects pass.
- Routine mapping (908): 350 Implemented, 416 Partial, 34 Not started,
  11 Intentionally deferred, 97 Not applicable, 0 Verified. Many Partial rows
  lack only a detail or a comparison, so the count overstates the work left.
- About 147 `PORT DEFECT` lines outside the DKK projects (shared code included).

## A. Missing features

- [ ] Mouse in exploration and the map menu, character creation and modify,
      and level-up spell choice. Shop, temple, post-combat, loot and the camp
      leftovers were built 2026-12-26 (not yet checked by eye).
- [ ] Initialize Mouse (on/off) in the party menu (user TODO, 2026-12-23).
- [ ] Window icon (A9).
- [ ] Confirm before closing the window (A9).
- [ ] Quick save and quick load (user TODO, 2026-12-23).
- [ ] Message window: the "Press any key" pause when the window fills
      (`TextWindowFlow.cs`).
- [ ] 3D view: script-selected floor and horizon colours
      (`GbvmMemory.cs`, `view3d.SetView3DColors`).
- [ ] Character creation: icon animation, original spell-choice screens,
      modified-field highlight, Knight menu layout.
- [ ] Portrait and menu animation (`pictureDrawn`), shop and temple portrait
      redraw in 3D areas.

Undecided whether these belong to "finished CoK":

- Paladin in CoK, with its Cure ability (mentioned as coming soon).
- Moving the remaining CoK screens to the shared screens (`PLAN.md`).
- Roland MT-32 music (A3: not at this time).

## B. Scripts and exploration

- [ ] VERTICAL MENU has no consumer (no production script uses it).
- [ ] String operands used as numbers; writing the character name through
      zone 1; wall-set words `$322..$326`.
- [ ] `EclInit` resets, `prevEcl`, redraw flags.
- [ ] Script arithmetic throws on overflow where Pascal wraps (possible crash).
- [ ] Off-map cell lookups throw in `GeoDungeonArenaSource` where the source
      returns 0 or wraps.
- [ ] PROGRAM 0 (return to the party menu) is adapted, not ported.
- [ ] Incomplete paths in TREASURE, ROB, DAMAGE, monster load (undead count,
      icon slots) and input prompt editing.
- [ ] Add NPC: combat icon load; "It's Cursed" line.

## C. Combat (shared loop)

Details are in [pending/combat.md](pending/combat.md) and
[pending/combat-spells.md](pending/combat-spells.md), reconciled 2026-12-26.

Behaviour:

- [ ] A computer creature's item cast that miscasts keeps the charge or scroll
      spell; the source spends it (`CombatSpellActions.UseItem`).
- [ ] 'casts a spell' prints after the targets are picked, not before, with no
      comment in the code (`SpellCaster.CastSpell`).
- [ ] Overland fights always use wilderness terrain class 15
      (`ChampionsEncounter.Create`).
- [ ] The turning table's column offset is never passed to the fight
      (`ChampionsEncounter.cs`).
- [ ] Every creature icon counts as in view.

Screen and messages:

- [ ] A reflected spell's flight is not shown.
- [ ] Knights' leadership announcement and detect magic's mark are missing.
- [ ] No view scroll at round end, or centring on revived creatures.
- [ ] Turning undead shows its results afterwards, without the per-target
      scroll or info panel.

Not rechecked against the Pascal: the computer's ground-cell aim and scroll
use, the guard attack restoring the attacker's target, and effect cleanup
outside combat.

## D. Reported defects still unchecked in `User Acceptance.md`

Not reproduced in this audit; some may already be fixed.

- [ ] Crashes: repeated Haste until none memorized; shop View.
- [ ] Spiritual Hammer cannot be readied and stays memorized; Detect
      Invisibility stays memorized.
- [ ] Raise Dead, Cure Critical Wounds, Haste targets, Protection from Evil
      10' radius behave wrongly.
- [ ] Several spells cannot be memorized (check against the source which of
      them a player should be able to).
- [ ] Memorized spells vanish after a console level-up; extra character in
      spell Display; "effects removed" message after each cast.
- [ ] Combat defects recorded before the combat rewrite (death animation,
      highlight, large creatures, Sleep, Bless) need a retest.

## E. Stale records

- The combat documents and both defect review lists were reconciled with the
  shared combat code on 2026-12-26. The removed defect review rows were mostly
  not rechecked, so a source quirk may still exist in the shared code.
- The `effhndlr.pas`, `cbtmap.pas` and `combatst.pas` rows of the routine mapping
  still need a comparison with the shared code.
- 16 routine mapping rows name an identifier that no longer exists.
- `SpellCaster.cs` and `CombatSpellActions.cs` carry outdated `Unimplemented`
  comments.
- Some older items are done but still open, for example the attract demo
  (built, not checked in play).
- "Not started" rows in `blit`, `maptiles`, `textrend`, `saveload`, `daxio`
  and `cbtmap` look mostly covered by C# equivalents; each needs mapping or
  marking Not applicable.

## Suggested order

1. Reproduce and fix D.
2. B and C.
3. A.
4. Refresh the routine mapping (E).
