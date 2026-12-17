# Character, items and stats: pending work

Related: [completed](../completed/character-items.md), [effect handlers](../effects.md).

Scope: `chargen.pas`, `classcal.pas`, `viewchar.pas`, `charhlp.pas`,
`money.pas` and the ability recalculation in `fxengine.pas`. Shops and temples
have their own documents ([shop](../shop.md), [temple](../temple.md)).

Statuses come from the [routine mapping](../pascal-routine-mapping.csv), which
holds the full notes, tests and source lines. They were not re-audited against
the C# code when this list was written. The C# owner shown is the first one in
the mapping. No row is **Verified**.

## Summary

| Area | Implemented | Partial | Not started |
|---|---|---|---|
| Character creation and party management | 1 | 12 | 4 |
| Classes, progression and training | 16 | 2 | 1 |
| Ability scores and derived statistics | 14 | 2 | 0 |
| Items and equipment | 9 | 9 | 1 |
| Money and treasure | 19 | 5 | 0 |
| Character sheet, spells and paladin abilities | 7 | 4 | 0 |
| Shared combat and roster helpers (charhlp.pas) | 7 | 6 | 0 |
| Shared display helpers (charhlp.pas) | 1 | 12 | 6 |
| **Total** | 74 | 52 | 12 |

## Gameplay gaps to take first

These affect rules or what a player can do, not only how a screen looks:

- [ ] Special item effects (`viewchar.ToggleItemEffect`): every special kind
      now follows the source and no item is refused, and the removal of every
      special effect in the shipped ITEM1-3.DAX is covered. Left: removal
      handlers for effects no shipped item grants, and in combat effect 117's
      undead kill and effect 89's stale `gAttackRoll`. No host acts on
      `EffectRemovalResult.HandlerIncomplete` yet.
- [ ] Close the `charhlp.RecalcStats` caller gaps found on 2026-12-17.
      Post-combat, ECL ADD NPC and DESTROY ITEMS, turn start
      (`combat.pas:208`), Modify Character, Add Character and the character
      sheet (`viewchar.pas:251`, `565`) match. Gaps:
  - `combatai.pas:860-893`: AI weapon swaps set `Equipped` directly rather
    than through `ToggleReadyItem`, so special-item effects are not
    toggled; the over-handed branch unreadies the wrong item.
  - `cbtacts.pas:816`, `magic.pas:858`: the defender is not recalculated,
    and coughing's condition-11 handler does not run at attack time.
  - `effhndlr.pas:982`: Spiritual Hammer runs the ability recalculation,
    not `RecalcStats`.
  - `saveload.pas:511`: loading a saved game never recalculates.
  - Every call site skips the recalculation without an item catalog.
- [ ] Finish spell slots and known spells for every caster
      (`classcal.RecalcSpellSlots`).
- [ ] Apply the anti-magic zone test to item use (`viewchar.UseItemMenu`).
- [ ] Give camp-only scroll spells used in combat the source behavior
      (`viewchar.UseItem`).
- [ ] Use the source take-money flow on the loot screen (`money.TakeMoneyMenu`).

Most other rows are presentation, mouse or joystick work, or await acceptance
against the DOS runtime.

## Character creation and party management

| Routine | What it does | Status | C# owner | Missing |
|---|---|---|---|---|
| `chargen.MainMenu` | Main menu | Partial | `GameLoopSession` | Exact assets, mouse, runtime acceptance |
| `chargen.CreateCharacterMenu` | Character creation | Partial | `CharacterCreationSession` / `StartupMenuSession` | Icon animation and palette, original spell-choice screen |
| `chargen.ModifyCharacterMenu` | Modify character | Partial | `CharacterModificationService` / `StartupMenuSession` | Mouse field selection, name-cursor edge cases |
| `chargen.AddCharacterMenu` | Add saved character | Partial | `SavedCharacterAdditionService` / `StartupMenuSession` | List filtering, mouse, acceptance |
| `chargen.DropCharacterMenu` | Drop character | Partial | `CreatedCharacterSaveService` / `StartupMenuSession` | Farewell text, mouse, some imported-state behavior |
| `chargen.RemoveCreature` | Unlink a party member | Partial | `Party.RemoveCurrentCreature` | Animation release, party-size counter |
| `chargen.FreeCreature` | Free a character | Partial | `Party.RemoveCurrentCreature` | Nothing observable; managed memory replaces it |
| `chargen.CustomizeIcon` | Icon editor | Partial | `CharacterAppearanceSession` | Two-frame animation, CGA and palette modes |
| `chargen.ShowIconFrames` | Icon preview | Partial | `MonoGameMainMenu` | Ready/action animation, cursor backdrops |
| `chargen.CopyIconPics` | Build icon pictures | Partial | `CombatSpriteCompositor` | Native icon slots and frame cache |
| `chargen.DisplayModifyField` | Highlight the modified field | Not started | – | Mapped Not started; ModifyCharacterMenu notes a highlight |
| `chargen.InitMouseJoystick` | Mouse and joystick setup | Not started | – | No port |
| `chargen.CalibrateJoystickInWindow` | Joystick calibration | Not started | – | No port |
| `chargen.PrimeCharGen` | Overlay priming | Not started | – | No .NET equivalent |
| `viewchar.PickCharacter` | Pick a party member | Partial | `StartupMenuSession` / `MonoGameMainMenu` | Mouse |
| `viewchar.SelectPrevNextChar` | Previous/next member | Partial | `Party.SelectPrevious` | Mouse, original roster presentation |

## Classes, progression and training

| Routine | What it does | Status | C# owner | Missing |
|---|---|---|---|---|
| `chargen.KnightPromotionMenu` | Knight order menu | Partial | `KnightPromotionService.Eligibility` | Screen layout, unqualified-knight menu |
| `classcal.RecalcSpellSlots` | Spell slots and known spells | Partial | `CharacterDerivedStatCalculator` | Known-spell handling for every caster, item semantics |
| `classcal.PrimeClassCal` | Overlay priming | Not started | – | No .NET equivalent |

## Ability scores and derived statistics

| Routine | What it does | Status | C# owner | Missing |
|---|---|---|---|---|
| `charhlp.RecalcStats` | Recalculate from equipment | Partial | `EquipmentRecalculationService` | AI swaps, defender in attacks, Spiritual Hammer, saved-game loading (see gaps above) |
| `charhlp.GetCasterLevel` | Caster level | Partial | `CasterLevelRules` | Mage robe zone modifier is injected |

## Items and equipment

| Routine | What it does | Status | C# owner | Missing |
|---|---|---|---|---|
| `viewchar.UseItemMenu` | Item menu | Partial | `CharacterViewSession` | Debug view, anti-magic zone test, mouse, full recalculation |
| `viewchar.ToggleReadyItem` | Ready/unready | Partial | `EquipmentCommand` | Messages differ; full recalculation |
| `viewchar.ToggleItemEffect` | Special item effects | Partial | `EquipmentItemEffect` | Removal handlers for effects no shipped item grants; combat parts of 89 and 117 |
| `viewchar.UseItem` | Use an item | Partial | `CombatSpellCommand` | Action-state behavior; camp-only scroll spells in combat |
| `viewchar.ItemTradeMenu` | Trade an item | Partial | `ItemInventoryService` | Mouse, acceptance |
| `viewchar.CheckItemAvail` | Can the item be given up | Partial | `ItemInventoryService` | Exact message and layout |
| `viewchar.SellItem` | Sell | Partial | `ItemSaleService` | Mapping note names no rule gap; acceptance |
| `viewchar.IdentifyItem` | Identify | Partial | `ItemIdentificationService` | Mapping note names no rule gap; acceptance |
| `viewchar.ViewItemDetail` | Debug item details | Not started | – | No port |
| `charhlp.PrintItemString` | Item name | Partial | `ItemDisplayNameService` | Dynamic presentation outside loot |

## Money and treasure

| Routine | What it does | Status | C# owner | Missing |
|---|---|---|---|---|
| `money.TakeMoneyMenu` | Take menu | Partial | `PartyMoneyService.Take` | Loot screen uses a simplified flow |
| `money.InputNumberMax` | Amount entry | Partial | `BoundedNumberInput` | Prompt drawing and keyboard presentation |
| `money.AppraiseMenu` | Appraise gems and jewelry | Partial | `ItemAppraisalService` | Exact text placement |
| `viewchar.TradeTreasureMenu` | Trade coins screen | Partial | `PartyMoneyService` | Mouse, acceptance |
| `viewchar.DropMoneyMenu` | Drop coins screen | Partial | `PartyMoneyService` | Select/Exit, mouse, acceptance |

## Character sheet, spells and paladin abilities

| Routine | What it does | Status | C# owner | Missing |
|---|---|---|---|---|
| `viewchar.DisplayChar` | Character sheet | Partial | `CharacterSheetBuilder` | Full derived stats, acceptance |
| `viewchar.PrintCombatStats` | Combat statistics | Partial | `CharacterSheetBuilder` | Full effect recalculation, acceptance |
| `viewchar.ViewCharMenu` | Sheet menu | Partial | `CharacterViewSession` | Acceptance |
| `viewchar.SpellMenu` | Spell lists | Partial | `CharacterViewSession` | Creation "to Choose" title, remembered scroll position |

## Shared combat and roster helpers (charhlp.pas)

| Routine | What it does | Status | C# owner | Missing |
|---|---|---|---|---|
| `charhlp.InflictDamage` | Apply damage | Partial | `CombatDamageService` | Noncombat status handling |
| `charhlp.CountTargets` | Target list | Partial | `CombatTargetListRules` | Combat path traversal notes |
| `charhlp.CalcDistance` | Distance | Partial | `CombatTargetListRules.DistanceTo` | Combat-session wiring |
| `charhlp.Guard` | Guard | Partial | `CombatantState.Guard` | Announcement |
| `charhlp.BandageDying` | Bandage | Partial | `BandageDyingService` | Announcement |
| `charhlp.SelectChar` | Pick a spell target | Partial | `CampScreenSession (CastTarget)` | Callers other than camp, mouse |

## Shared display helpers (charhlp.pas)

| Routine | What it does | Status | C# owner | Missing |
|---|---|---|---|---|
| `charhlp.DisplayParty` | Party roster | Partial | `MonoGamePresentationHelpers.DrawPartyRoster` | Overland guards, main-menu columns, 3D and ECL screens |
| `charhlp.PrintHitPoints` | HP text | Partial | `CombatCreatureInfoLayout.HitPointColor` | Magenta color and "/max" suffix |
| `charhlp.DisplayCreatureName` | Name text | Partial | `CombatMessagePanel.NameColor` | Possessive form, noncombat callers |
| `charhlp.CombatPrintCreatureInfo` | Combat info panel | Partial | `CombatCreatureInfoSnapshot` | Turn-undead target, weapon name timing |
| `charhlp.PrintCreatureMessage` | Creature message | Partial | `CombatMessagePanel.PrintCreatureMessage` | Spell/effect messages, noncombat branch |
| `charhlp.ClearMessageWindow` | Clear messages | Partial | `CombatMessagePanel.Clear` | Noncombat rows |
| `charhlp.PrintBottomLine` | Bottom line | Partial | `CombatScreenSession.TakeBottomLine` | Remaining combat and all noncombat callers |
| `charhlp.PrintNameStringAnim` | Message with flash | Partial | `CombatActionMessageBuilder` | Noncombat branch, timing |
| `charhlp.PrintPositionAndTime` | Position and time | Partial | `PositionAndTimeLine` | 3D and other call sites, redraw on clock change |
| `charhlp.CopyIconFacing` | Icon facing | Partial | `MonoGameCombat.DrawEffectFlash` | Missile callers |
| `charhlp.BuildIconFacings` | Icon facings | Partial | `MonoGameCombat.DrawEffectFlash` | Moving-icon animation uses two frames |
| `charhlp.CombatAnimateMovingIcon` | Moving icon | Partial | `CombatMovingIconAnimation` | Reference timing |
| `charhlp.DisplayNoncombatInterface` | Noncombat frame | Not started | – | Not mapped |
| `charhlp.DisplayCombatInterface` | Combat frame | Not started | – | Not mapped |
| `charhlp.Int32Str` | Number to text | Not started | – | Likely covered by .NET formatting |
| `charhlp.Uint16Str` | Number to text | Not started | – | Likely covered by .NET formatting |
| `charhlp.Uint8Str` | Number to text | Not started | – | Likely covered by .NET formatting |
| `charhlp.PrimeCharHlp` | Overlay priming | Not started | – | No .NET equivalent |
