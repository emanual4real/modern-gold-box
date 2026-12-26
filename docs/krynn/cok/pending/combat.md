# Combat: pending work

Related: [completed](../completed/combat.md), [notes](../reference/combat-notes.md), [spells](./combat-spells.md), [effects](./effects.md).

Reconciled with the shared combat code on 2026-12-26. CoK fights run on
`ModernGoldBox.Core.Combat` and `Krynn.Core.Combat`, with CoK's adapters in
`ChampionsOfKrynn.Core/Combat/Shared` and `/Effects` and the shared screen
`ModernGoldBox.Presentation.CombatControl`. The earlier text described the
removed CoK combat classes; git history holds it.

Each `- [ ]` box is one open item. This is not a fresh line-by-line comparison
with the Pascal: it holds the old open items that survive in the new code and
the gaps the code itself marks.

## Rules

- [ ] Overland fights always build wilderness terrain class 15; the source
      picks it from the zone (`ChampionsEncounter.Create`).
- [ ] The turning table's column offset (`zone0^.columnOffset`) is not passed to
      the fight (`ChampionsEncounter.cs`).
- [ ] Every creature icon counts as in view (`CbtMap.CombatIconVisible`,
      `ChampionsFight.cs`).
- [ ] A party member with no free square stays at its provisional cell; compare
      combatst.pas:805-807 (`ChampionsEncounter.Create`).
- [ ] PORT DEFECT: a new `CombatantState` seeds movement although the source has
      no calculation there (`CombatantState.cs`).
- [ ] Remove `EffectModifierService.ModifyDamage`, which nothing calls and which
      walks every effect node.

## Screen and messages

- [ ] Knights' leadership announcement, and detect magic's mark on item names
      (`ChampionsCombatControl.cs`).
- [ ] A reflected spell's flight is not shown (`MonoGameFight.cs`); its end is
      the caster, not `spellTargets[1]` (`ChampionsEffectEngine.cs`).
- [ ] No scroll back to the middle of the arena at round end
      (`ChampionsFightServices.cs`).
- [ ] No view centring on a revived or gated-in creature, or after the victory
      cheat (`ChampionsStatusEffects.cs`, `GateInDeadAlliesRules.cs`).
- [ ] Turning undead shows its results afterwards, without the per-target
      scroll or info panel; "Nothing happens" is missing
      (`CombatSpecialActions.cs`, `ManualActions.cs`).
- [ ] Yell's "wants to kill" messages show after the effects, not with each.
- [ ] Keys pressed while the computer plays, other than the space bar and Alt-M.
- [ ] Ctrl-P and Ctrl-^ on the player's turn (`CombatControl.cs`).
- [ ] The pause after confusion messages; the coughing creature's info redraw
      (`StatusEffects.cs`).
- [ ] The moving icon between aim targets (`AimTargetList.cs`).

## After the fight

- [ ] PORT DEFECT: the "OverLoaded" lines show over the first post-combat screen,
      not before the results (`PostCombatScreenSession.cs`).
- [ ] PORT DEFECT: no treasure item is drawn as a label (`Item` has no inUse
      byte); mouse row picks are not ported.
- [ ] PORT DEFECT: noncombat item removals that end actions still report
      `HandlerIncomplete` (`SideEffectRemovalHandler`).

## Checks in play (acceptance testing)

- Computer casts, pacing and key capture; post-combat screens against the
  original. See `User Acceptance.md`.

## Not rechecked

These old items have no matching marker in the new code and were not compared
with the Pascal again:

- the computer's choice of a ground cell for area spells;
- the computer's use of scrolls (thief failure chance);
- the guard attack restoring the attacker's target (cbtacts.pas:385-386);
- post-combat effect cleanup by callers outside combat.

## Stale code comments

`SpellCaster.cs` (messages, missiles, sounds) and `CombatSpellActions.cs`
("Camp Only Spell", "Begins Casting") still list as unimplemented some things the
shared screen now does.

## Future upgrades

- **Clearer "unaffected" messages** (noted by the user, 2026-12-21; wording not
  decided). "is unaffected" and "is Unaffected" differ only in a capital letter
  and give no reason: a target the spell can't work on (`magic.pas:1244-1245`,
  `magic.pas:2167`) against a save or cancelling effect
  (`fxengine.pas:1044-1045`).
- **Outline party icons** (CoK). Built before the rewrite and switched off (user,
  2026-12-21). `MonoGameCombat` is gone, so it would have to be rebuilt on the
  shared combat view.
- **Layer the acid pool over the terrain** (CoK; not decided for DKK). As in the
  original, the pool tile replaces the whole cell (`cbtmap.pas`
  `BuildViewBuffer`; `effhndlr.pas:1572`). Corpses and stinking clouds do the
  same; whether to include them is open.
