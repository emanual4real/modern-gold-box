# Character, items and stats: pending work

Related: [completed](../completed/character-items.md), [effect handlers](../pending/effects.md).

Scope: `chargen.pas`, `classcal.pas`, `viewchar.pas`, `charhlp.pas`,
`money.pas` and the ability recalculation in `fxengine.pas`. Shops and temples
have their own documents ([shop](../shop.md), [temple](../temple.md)).

Statuses come from the [routine mapping](../pascal-routine-mapping.csv), which
holds the full notes, tests and source lines. They were not re-audited against
the C# code when this list was written. The C# owner shown is the first one in
the mapping. No row is **Verified**.

Each `- [ ]` box is one open item; for a routine, the text after "Open:" is
what remains. `- [x]` marks a finished item kept until it moves to the
completed doc.

## Summary

| Area | Implemented | Partial | Not started |
|---|---|---|---|
| Character creation and party management | 1 | 12 | 4 |
| Classes, progression and training | 17 | 1 | 1 |
| Ability scores and derived statistics | 15 | 1 | 0 |
| Items and equipment | 9 | 9 | 1 |
| Money and treasure | 19 | 5 | 0 |
| Character sheet, spells and paladin abilities | 7 | 4 | 0 |
| Shared combat and roster helpers (charhlp.pas) | 7 | 6 | 0 |
| Shared display helpers (charhlp.pas) | 1 | 12 | 6 |
| **Total** | 76 | 50 | 12 |

## Gameplay gaps to take first

These affect rules or what a player can do, not only how a screen looks:

- [x] Special item effects (`viewchar.ToggleItemEffect`): every special kind
      now follows the source and no item is refused, and the removal of every
      special effect in the shipped ITEM1-3.DAX is covered. Every removal
      handler runs in combat (effects 3, 13, 15, 18, 28, 71, 76, 79, 80, 81,
      82, 86, 87, 88, 95, 112 and 117 through
      `CombatSession.ApplyItemRemovalOuterLayer`, when the combat AI or the
      player's combat item menu unreadies the item); the 27 scratch-only
      ones (26, 29, 33, 37, 42, 57, 73, 45-47, 49, 50, 54, 59, 61, 63, 75,
      93, 94, 96-101, 103, 105) need no code. Effect 89's stale
      `gAttackRoll` of -1 is unobservable (documented, no code needed).
      Outside combat the character views (camp, post-combat, main menu,
      shop) run `NoncombatItemRemoval` on
      `EffectRemovalResult.NoncombatHandlerIncomplete` (done 2026-12-19,
      reversing the 2026-12-17 decision): effect 3's removal of another
      effect 3 and its message, effect 13's revive, effect 15's fresh
      poison node and 1 damage, and the dice and messages of 18, 28, 71
      and 95. The analysis of every other flagged effect outside combat is
      in `EffectHandlerDispatcher`: they read nil or stale combat state
      (SOURCE DEFECT, nothing to port); effect 80 and 82 do nothing there.
      Tests: `NoncombatItemRemovalTests`,
      `CharacterViewSessionTests.UnreadyingASlowPoisonItemOutsideCombatRunsItsHandler`.
- [ ] PORT DEFECT: the noncombat item-removal messages above are one status
      line, not a creature message window with a pause each.
- [x] Give camp-only scroll spells used in combat the source behavior
      (`viewchar.UseItem`). Done 2026-12-17: UseItem never reads combatOk,
      so a scroll's camp-only spell (14, 18, 22, 26, 31, 35, 39, 67, 75) is
      cast at once through the combat targeting and its source handler
      (`SourceCombatSpellCatalog.CampOnlyProfiles`, new
      `CombatSpellEffectDispatcher` modes for 26, 35, 39 and 67). The
      scroll spell is spent and the turn ends, but EndActions is skipped
      (viewchar.pas:807-809), so the caster keeps its initiative and
      movement for the round (`CombatSpellCommand.Finish`). An effect-74
      miscast spends nothing and shows the item menu again
      (`CombatScreenSession.EndCampOnlyItemCast`). Tests:
      `CombatCampOnlySpellTests`,
      `CombatScreenSessionTests.CampOnlyScrollSpellIsCastAndEndsTheTurn`
      and `MiscastCampOnlyScrollSpellReturnsToTheItemMenu`.
- [x] Camp-only spells of non-scroll effect items in combat
      (`viewchar.UseItem`). Done 2026-12-17: the player's Use offers them
      (`CombatScreenSession.ItemUseEntries`) and a miscast returns to the
      item menu. The AI reaches one only through item effect 67 or 75,
      whose priority check reads spell 44 or 52 (the existing SOURCE
      DEFECT, effect less 23); it casts and then ends its actions
      (combatai.pas:95-96; `CombatEncounterCoordinator.HasItemProfile`
      and `ExecuteItem`). Test:
      `CombatScreenSessionTests.CampOnlyItemSpellIsCastAndEndsTheTurn`.
- [ ] Test the AI path for camp-only spells of non-scroll effect items
      (item effects 67 and 75).
- [x] Use the source take-money flow on the loot screen (`money.TakeMoneyMenu`).
      Done 2026-12-17: `PostCombatScreenSession` lists coins Jewelry first,
      prompts "How Many/How much <type> will you take?" with bounded entry,
      shows Overloaded, and repeats until the pool is empty, as the shop does.

Most other rows are presentation, mouse or joystick work, or await acceptance
against the DOS runtime.

## Character creation and party management

- [ ] `chargen.MainMenu`: main menu (Partial, `GameLoopSession`). Open: exact
      assets, mouse, runtime acceptance.
- [ ] `chargen.CreateCharacterMenu`: character creation (Partial,
      `CharacterCreationSession` / `StartupMenuSession`). Open: icon animation
      and palette, original spell-choice screen.
- [ ] `chargen.ModifyCharacterMenu`: modify character (Partial,
      `CharacterModificationService` / `StartupMenuSession`). Open: mouse
      field selection, name-cursor edge cases.
- [ ] `chargen.AddCharacterMenu`: add saved character (Partial,
      `SavedCharacterAdditionService` / `StartupMenuSession`). Open: list
      filtering, mouse, acceptance.
- [ ] `chargen.DropCharacterMenu`: drop character (Partial,
      `CreatedCharacterSaveService` / `StartupMenuSession`). Open: farewell
      text, mouse, some imported-state behavior.
- [ ] `chargen.RemoveCreature`: unlink a party member (Partial,
      `Party.RemoveCurrentCreature`). Open: animation release, party-size
      counter.
- [ ] `chargen.FreeCreature`: free a character (Partial,
      `Party.RemoveCurrentCreature`). Open: nothing observable, since managed
      memory replaces it; confirm and mark Not applicable.
- [ ] `chargen.CustomizeIcon`: icon editor (Partial,
      `CharacterAppearanceSession`). Open: two-frame animation, CGA and
      palette modes.
- [ ] `chargen.ShowIconFrames`: icon preview (Partial, `MonoGameMainMenu`).
      Open: ready/action animation, cursor backdrops.
- [ ] `chargen.CopyIconPics`: build icon pictures (Partial,
      `CombatSpriteCompositor`). Open: native icon slots and frame cache.
- [ ] `chargen.DisplayModifyField`: highlight the modified field (Not
      started). Open: the field highlight that ModifyCharacterMenu notes.
- [ ] `chargen.InitMouseJoystick`: mouse and joystick setup (Not started).
      Open: not ported.
- [ ] `chargen.CalibrateJoystickInWindow`: joystick calibration (Not started).
      Open: not ported.
- [ ] `chargen.PrimeCharGen`: overlay priming (Not started). Open: no .NET
      equivalent; confirm and mark Not applicable.
- [ ] `viewchar.PickCharacter`: pick a party member (Partial,
      `StartupMenuSession` / `MonoGameMainMenu`). Open: mouse.
- [ ] `viewchar.SelectPrevNextChar`: previous/next member (Partial,
      `Party.SelectPrevious`). Open: mouse, original roster presentation.

## Classes, progression and training

- [ ] `chargen.KnightPromotionMenu`: knight order menu (Partial,
      `KnightPromotionService.Eligibility`). Open: screen layout,
      unqualified-knight menu.
- [ ] `classcal.PrimeClassCal`: overlay priming (Not started). Open: no .NET
      equivalent; confirm and mark Not applicable.

## Ability scores and derived statistics

- [ ] `charhlp.GetCasterLevel`: caster level (Partial, `CasterLevelRules`).
      Open: the mage robe zone modifier is injected, not owned.

## Items and equipment

- [ ] `viewchar.UseItemMenu`: item menu (Partial, `CharacterViewSession`).
      Open: debug view, mouse, full recalculation.
- [ ] `viewchar.ToggleReadyItem`: ready/unready (Partial, `EquipmentCommand`).
      Open: messages differ; full recalculation.
- [ ] `viewchar.ToggleItemEffect`: special item effects (Partial,
      `EquipmentItemEffect`). Open: removal handlers for effects no shipped
      item grants; combat parts of 89 and 117.
- [ ] `viewchar.UseItem`: use an item (Partial, `CombatSpellCommand`). Open:
      action-state behavior.
- [ ] `viewchar.ItemTradeMenu`: trade an item (Partial,
      `ItemInventoryService`). Open: mouse, acceptance.
- [ ] `viewchar.CheckItemAvail`: can the item be given up (Partial,
      `ItemInventoryService` / `CharacterViewSession` / `MonoGameMainMenu`).
      Open: a repeated 'Must be unreadied' is not shown again (status toast);
      DOS acceptance. Source message and layout done 2026-12-19.
- [ ] `viewchar.SellItem`: sell (Partial, `ItemSaleService`). Open: acceptance
      (the mapping note names no rule gap).
- [ ] `viewchar.IdentifyItem`: identify (Partial,
      `ItemIdentificationService`). Open: acceptance (the mapping note names
      no rule gap).
- [ ] `viewchar.ViewItemDetail`: debug item details (Not started). Open: not
      ported.
- [ ] `charhlp.PrintItemString`: item name (Partial,
      `ItemDisplayNameService`). Open: dynamic presentation outside loot.

## Money and treasure

- [ ] `money.TakeMoneyMenu`: take menu (Partial, `PartyMoneyService.Take`;
      `ShopScreenSession`; `PostCombatScreenSession`). Open: mouse,
      acceptance.
- [ ] `money.InputNumberMax`: amount entry (Partial, `BoundedNumberInput`).
      Open: prompt drawing and keyboard presentation.
- [ ] `money.AppraiseMenu`: appraise gems and jewelry (Partial,
      `ItemAppraisalService`). Open: exact text placement.
- [ ] `viewchar.TradeTreasureMenu`: trade coins screen (Partial,
      `PartyMoneyService`). Open: mouse, acceptance.
- [ ] `viewchar.DropMoneyMenu`: drop coins screen (Partial,
      `PartyMoneyService`). Open: select/Exit, mouse, acceptance.

## Character sheet, spells and paladin abilities

- [ ] `viewchar.DisplayChar`: character sheet (Partial,
      `CharacterSheetBuilder`). Open: full derived stats, acceptance.
- [ ] `viewchar.PrintCombatStats`: combat statistics (Partial,
      `CharacterSheetBuilder`). Open: full effect recalculation, acceptance.
- [ ] `viewchar.ViewCharMenu`: sheet menu (Partial, `CharacterViewSession`).
      Open: acceptance.
- [ ] `viewchar.SpellMenu`: spell lists (Partial, `CharacterViewSession`).
      Open: remembered page position (`firstVisibleIndex`) between menus;
      mouse.

## Shared combat and roster helpers (charhlp.pas)

- [ ] `charhlp.InflictDamage`: apply damage (Partial, `CombatDamageService`).
      Open: noncombat status handling.
- [ ] `charhlp.CountTargets`: target list (Partial, `CombatTargetListRules`).
      Open: the combat path traversal in the mapping notes.
- [ ] `charhlp.CalcDistance`: distance (Partial,
      `CombatTargetListRules.DistanceTo`). Open: combat-session wiring.
- [ ] `charhlp.Guard`: guard (Partial, `CombatantState.Guard`). Open:
      announcement.
- [ ] `charhlp.BandageDying`: bandage (Partial, `BandageDyingService`). Open:
      announcement.
- [ ] `charhlp.SelectChar`: pick a spell target (Partial, `CampScreenSession
      (CastTarget)`). Open: callers other than camp, mouse.

## Shared display helpers (charhlp.pas)

- [ ] `charhlp.DisplayParty`: party roster (Partial,
      `MonoGamePresentationHelpers.DrawPartyRoster`). Open: overland guards,
      main-menu columns, 3D and ECL screens.
- [ ] `charhlp.PrintHitPoints`: hP text (Partial,
      `CombatCreatureInfoLayout.HitPointColor`). Open: magenta color and
      "/max" suffix.
- [ ] `charhlp.DisplayCreatureName`: name text (Partial,
      `CombatMessagePanel.NameColor`). Open: possessive form, noncombat
      callers.
- [ ] `charhlp.CombatPrintCreatureInfo`: combat info panel (Partial,
      `CombatCreatureInfoSnapshot`). Open: turn-undead target, weapon name
      timing.
- [ ] `charhlp.PrintCreatureMessage`: creature message (Partial,
      `CombatMessagePanel.PrintCreatureMessage`). Open: spell/effect messages,
      noncombat branch.
- [ ] `charhlp.ClearMessageWindow`: clear messages (Partial,
      `CombatMessagePanel.Clear`). Open: noncombat rows.
- [ ] `charhlp.PrintBottomLine`: bottom line (Partial,
      `CombatScreenSession.TakeBottomLine`). Open: remaining combat and all
      noncombat callers.
- [ ] `charhlp.PrintNameStringAnim`: message with flash (Partial,
      `CombatActionMessageBuilder`). Open: noncombat branch, timing.
- [ ] `charhlp.PrintPositionAndTime`: position and time (Partial,
      `PositionAndTimeLine`). Open: 3D and other call sites, redraw on clock
      change.
- [ ] `charhlp.CopyIconFacing`: icon facing (Partial,
      `MonoGameCombat.DrawEffectFlash`). Open: missile callers.
- [ ] `charhlp.BuildIconFacings`: icon facings (Partial,
      `MonoGameCombat.DrawEffectFlash`). Open: the moving-icon animation uses
      two frames.
- [ ] `charhlp.CombatAnimateMovingIcon`: moving icon (Partial,
      `CombatMovingIconAnimation`). Open: reference timing.
- [ ] `charhlp.DisplayNoncombatInterface`: noncombat frame (Not started).
      Open: map it.
- [ ] `charhlp.DisplayCombatInterface`: combat frame (Not started). Open: map
      it.
- [ ] `charhlp.Int32Str`: number to text (Not started). Open: likely covered
      by .NET formatting; confirm and mark Not applicable.
- [ ] `charhlp.Uint16Str`: number to text (Not started). Open: likely covered
      by .NET formatting; confirm and mark Not applicable.
- [ ] `charhlp.Uint8Str`: number to text (Not started). Open: likely covered
      by .NET formatting; confirm and mark Not applicable.
- [ ] `charhlp.PrimeCharHlp`: overlay priming (Not started). Open: no .NET
      equivalent; confirm and mark Not applicable.
