using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Formats.Items;
using ModernGoldBox.Presentation;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Items.Shop;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Presentation.Characters;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CharacterViewSessionTests
{
    [Fact]
    public void SheetUsesSourceLabelsStatsAndOneBasedMoneySlots()
    {
        // viewchar.pas:148-246,249-320: class decoration, six abilities,
        // one-based coin slots, THAC0, movement effects, and damage.
        var character = CreateCharacter(
            1,
            "Flint",
            robeOrder: 2,
            knightOrder: 3);
        character.Identity.Age = 47;
        character.Identity.Deity = 1;
        character.Progression.SetClassLevel(0, 2);
        character.Progression.SetClassLevel(2, 3);
        character.Progression.SetClassLevel(5, 4);
        character.Progression.SetClassLevel(7, 1);
        character.Progression.Experience = 125_000;
        character.Progression.ExceptionalStrength = 100;
        character.Progression.BaseExceptionalStrength = 80;
        character.Abilities[Ability.Strength] = new(18, 18);
        character.Money = new(11, 12, 13, 14, 15, 16, 17);
        character.Progression.BaseThac0 = 18;
        character.Progression.MovementBase = 9;
        character.CurrentHitPoints = 31;
        character.MaximumHitPoints = 40;
        character.Runtime.FrontArmorClass = 3;
        character.Runtime.AdjustedThac0 = 20;
        character.Runtime.CurrentMovement = 8;
        character.Runtime.Encumbrance = 456;
        character.Runtime.SetCurrentProfile(0, 2, 3, 8, 4);
        character.AddEffect(new(
            KnownEffectIds.Hasted,
            1,
            1,
            0));
        character.AddEffect(new(
            KnownEffectIds.Slowed,
            1,
            1,
            0));

        var session = new CharacterViewSession(
            new Party([character]),
            character);

        Assert.Equal(
            "Paladine Fighter/Red Mage of the Rose",
            session.Sheet.CharacterClass);
        Assert.Equal(6, session.Sheet.Money.Count);
        Assert.DoesNotContain(
            session.Sheet.Money,
            row => row.Type == CoinType.Silver);
        Assert.Contains(
            session.Sheet.Money,
            row => row.Type == CoinType.Copper && row.Amount == 12);
        Assert.Equal(40, session.Sheet.Thac0);
        Assert.Equal(8, session.Sheet.Movement);
        Assert.Equal("3d8+4", session.Sheet.Damage);
        var strength = session.Sheet.Abilities[
            (int)Ability.Strength];
        Assert.Equal("00", strength.ExceptionalStrengthText);
        Assert.True(strength.ModifiedExceptionalStrength);
        Assert.Equal("  42", CharacterSheetBuilder.RightAlign("42", 4));
    }

    [Fact]
    public void SheetOptionsAndSpellViewUseMemorizedSpells()
    {
        // viewchar.pas:350-382 and 1116-1152: actions appear from current
        // inventory/spells/money, and menu type zero shows memorized spells.
        var character = CreateCharacter(1, "Tika");
        character.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        character.Abilities[Ability.Intelligence] = new(12, 12);
        character.AddItem(CreateItem(1, "Knife", 1));
        character.Money = character.Money with { Copper = 25 };
        var session = new CharacterViewSession(
            new Party([character]),
            character);

        Assert.Equal(
            ["Items", "Spells", "Trade", "Drop", "Exit"],
            session.Options.Where(option => option is
                "Items" or "Spells" or "Trade" or "Drop" or "Exit"));

        Select(session, "Spells");
        session.Activate();

        Assert.Equal(
            CharacterViewMode.Spells,
            session.Mode);
        // magic.pas:GenerateSpellList(0) heads each level
        // (levelNameTable) and AddSpellToList indents a spell two spaces.
        // MenuVertical's command row offers only Exit (addExit).
        Assert.Equal(
            ["1st Level", "  Magic Missile"],
            session.SpellMenu!.Members.Select(member => member.Text));
        Assert.True(session.SpellMenu.Members[0].IsLabel);
        Assert.Equal(" Exit", session.SpellCommands!.Text);
        Assert.Equal(["Exit"], session.Options);
        Assert.Equal("Spells in Memory", session.Title);

        session.Type('E');
        Assert.Equal(CharacterViewMode.Sheet, session.Mode);
        Assert.Equal(0, session.Selection);
    }

    [Fact]
    public void SpellListCountsRepeatsAndListsLevelsInOrder()
    {
        // magic.pas:AddSpellToList (lines 594-670): a repeated spell is
        // listed once with " (n)", spells are kept in level order with a
        // heading per level, and only castable, finished memorizations
        // are shown (GenerateSpellList menu type 0, lines 732-736).
        var character = CreateCharacter(1, "Raistlin");
        character.Abilities[Ability.Intelligence] = new(18, 18);
        character.Spells.SetMemorized(0, new(SpellKind.MirrorImage));
        character.Spells.SetMemorized(1, new(SpellKind.MagicMissile));
        character.Spells.SetMemorized(2, new(SpellKind.MagicMissile));
        character.Spells.SetMemorized(3, new(SpellKind.MagicMissile), pending: true);
        var session = new CharacterViewSession(
            new Party([character]),
            character);

        Select(session, "Spells");
        session.Activate();

        Assert.Equal(
            [
                "1st Level",
                "  Magic Missile (2)",
                "2nd Level",
                "  " + KnownSpellNames.Get(new(SpellKind.MirrorImage)),
            ],
            session.SpellMenu!.Members.Select(member => member.Text));
        // SOURCE DEFECT (menucore.pas:668-669): opens on the last line.
        Assert.Equal(3, session.SpellMenu.Selection);
        session.MoveSelection(1);
        Assert.Equal(1, session.SpellMenu.Selection);
        session.Activate();
        Assert.Equal(CharacterViewMode.Sheet, session.Mode);
    }

    [Fact]
    public void CombatViewOmitsTradeFromSheetAndItemMenus()
    {
        // viewchar.pas:ViewCharMenu lines 355-358 and UseItemMenu lines
        // 490-492: Trade needs an interface other than IN_COMBAT.
        var character = CreateCharacter(1, "Tika");
        character.AddItem(CreateItem(1, "Knife", 1));
        character.Money = character.Money with { Copper = 25 };
        var session = new CharacterViewSession(
            new Party([character]),
            character,
            inCombat: true);

        Assert.Equal(["Items", "Drop", "Exit"], session.Options);
        Assert.Equal(
            ["Ready", "Drop", "Halve", "Join", "Exit"],
            session.ItemActionOptions);
    }

    [Fact]
    public void UseIsOfferedOnlyWhereTheHostAllowsItForAnInPlayCharacter()
    {
        // viewchar.pas:UseItemMenu lines 485-489: ' Use' follows Ready
        // when the character is in play and the interface allows it.
        var character = CreateCharacter(1, "Tika");
        character.AddItem(CreateItem(1, "Knife", 1));
        var party = new Party([character]);

        Assert.DoesNotContain(
            "Use",
            new CharacterViewSession(party, character)
                .ItemActionOptions);
        Assert.Equal(
            ["Ready", "Use", "Trade", "Drop", "Halve", "Join", "Exit"],
            new CharacterViewSession(
                party,
                character,
                itemUseAllowed: true).ItemActionOptions);
        Assert.Equal(
            ["Ready", "Use", "Drop", "Halve", "Join", "Exit"],
            new CharacterViewSession(
                party,
                character,
                inCombat: true,
                itemUseAllowed: true).ItemActionOptions);

        character.InPlay = false;
        Assert.DoesNotContain(
            "Use",
            new CharacterViewSession(
                party,
                character,
                itemUseAllowed: true).ItemActionOptions);
    }

    [Fact]
    public void UseIsWithheldInAnAntiMagicZone()
    {
        // viewchar.pas:UseItemMenu line 485: ' Use' needs zone 0's
        // ANTI_MAGIC word to be zero, in combat and out of it; the other
        // actions are unaffected.
        var character = CreateCharacter(1, "Tika");
        character.AddItem(new Item(
            new(1),
            "Wand",
            new(50),
            new StandardItemData(3, 11, 0))
        {
            Equipped = true,
        });
        var party = new Party([character]);

        Assert.Equal(
            ["Ready", "Trade", "Drop", "Halve", "Join", "Exit"],
            new CharacterViewSession(
                party,
                character,
                itemUseAllowed: true,
                antiMagic: true).ItemActionOptions);
        var combat = new CharacterViewSession(
            party,
            character,
            inCombat: true,
            itemUseAllowed: true,
            itemMenuOnly: true,
            antiMagic: true);
        Assert.Equal(
            ["Ready", "Drop", "Halve", "Join", "Exit"],
            combat.ItemActionOptions);

        // MenuVertical only returns keys in its option string, so 'U'
        // cannot reach the Use handler (lines 520-528).
        Assert.Equal(CharacterViewResult.Continue, combat.Type('U'));
        Assert.Null(combat.ItemUseRequest);
    }

    [Fact]
    public void EnterAndHotkeyReturnTheSameExitResult()
    {
        // viewchar.pas:ViewCharMenu, lines 340 and 366: MenuHorizontal
        // returns the highlighted hotkey on Enter or a typed hotkey, and
        // the loop ends on 'E' either way.
        var character = CreateCharacter(1, "Tika");

        var typed = new CharacterViewSession(
            new Party([character]),
            character);
        Assert.Equal(CharacterViewResult.Continue, typed.Type('Q'));
        Assert.Equal(CharacterViewResult.Exit, typed.Type('e'));

        var entered = new CharacterViewSession(
            new Party([character]),
            character);
        Select(entered, "Exit");
        Assert.Equal(CharacterViewResult.Exit, entered.Activate());
    }

    [Fact]
    public void UseReturnsTheItemUntilTheHostCompletesIt()
    {
        // viewchar.pas:UseItemMenu, lines 520-528: Use of a readied item
        // with an effect hands it to UseItem; the item menu then returns
        // (lines 525-526).
        var character = CreateCharacter(1, "Tika");
        var wand = new Item(
            new(1),
            "Wand",
            new(50),
            new StandardItemData(3, 11, 0))
        {
            Equipped = true,
        };
        character.AddItem(wand);
        var session = new CharacterViewSession(
            new Party([character]),
            character,
            itemUseAllowed: true);

        Assert.Equal(CharacterViewResult.Continue, session.Type('I'));
        var result = session.Type('U');
        Assert.Equal(CharacterViewResultKind.UseItem, result.Kind);
        Assert.Same(wand, result.Item);

        session.CompleteItemUse();
        Assert.Equal(CharacterViewResult.Continue, session.Type('Q'));
    }

    [Fact]
    public void UseNeedsAReadiedItemWithAnEffectOrAReadableScroll()
    {
        // viewchar.pas:UseItemMenu lines 520-528.
        var character = CreateCharacter(1, "Tika");
        var wand = new Item(
            new(1),
            "Wand",
            new(50),
            new StandardItemData(3, 11, 0));
        var plain = CreateItem(2, "Knife", 1);
        plain.Equipped = true;
        var special = new Item(
            new(3),
            "Ring",
            new(51),
            new StandardItemData(0, 11, 0x80))
        {
            Equipped = true,
        };
        character.AddItem(wand);
        character.AddItem(plain);
        character.AddItem(special);
        var session = new CharacterViewSession(
            new Party([character]),
            character,
            itemUseAllowed: true);
        session.Type('I');

        session.Type('U');
        Assert.Equal("Must be Readied", session.Status);
        Assert.Null(session.ItemUseRequest);

        wand.Equipped = true;
        session.Type('U');
        Assert.Same(wand, session.ItemUseRequest);
        session.CompleteItemUse("Done.");
        Assert.Null(session.ItemUseRequest);
        Assert.Equal(CharacterViewMode.Items, session.Mode);
        Assert.Equal("Done.", session.Status);

        session.MoveSelection(1);
        session.Type('U');
        Assert.Null(session.ItemUseRequest);
        session.MoveSelection(1);
        session.Type('U');
        Assert.Null(session.ItemUseRequest);
    }

    [Fact]
    public void UnreadyingADisruptionItemPassesItsIncompleteRemovalToTheHost()
    {
        // viewchar.pas:598-602, fxengine.pas:286-287: the removal handler
        // runs inside the toggle; effect 117's combat part is the host's.
        var first = CreateCharacter(1, "Tanis");
        first.Runtime.ClassMask = 0x08;
        var mace = new Item(
            new(1),
            " Yes  4 Mace",
            new(4),
            new StandardItemData(0, KnownEffectIds.Disruption.ChampionsNumber, 0x80))
        {
            Quantity = 1,
            Weight = 1,
        };
        first.AddItem(mace);
        var removals = new List<EffectRemovalResult>();
        var session = new CharacterViewSession(
            new Party([first]),
            first,
            CreateCatalog((4, Definition(slot: 0, hands: 1, classMask: 0x08))),
            inCombat: true,
            itemEffectRemoved: removals.Add);

        session.Type('I');
        session.Type('R');
        Assert.True(mace.Equipped);
        Assert.Empty(removals);

        session.Type('R');
        Assert.False(mace.Equipped);
        var removal = Assert.Single(removals);
        Assert.Equal(KnownEffectIds.Disruption, removal.Effect!.Id);
        Assert.True(removal.HandlerIncomplete);
    }

    [Fact]
    public void UnreadyingADisruptionItemOutsideCombatPassesNothingToTheHost()
    {
        // effhndlr.pas:2086-2097: outside combat EffDisruption has no target
        // to test, so the removal is complete and the host gets nothing.
        var first = CreateCharacter(1, "Tanis");
        first.Runtime.ClassMask = 0x08;
        var mace = new Item(
            new(1),
            " Yes  4 Mace",
            new(4),
            new StandardItemData(0, KnownEffectIds.Disruption.ChampionsNumber, 0x80))
        {
            Quantity = 1,
            Weight = 1,
        };
        first.AddItem(mace);
        var removals = new List<EffectRemovalResult>();
        var session = new CharacterViewSession(
            new Party([first]),
            first,
            CreateCatalog((4, Definition(slot: 0, hands: 1, classMask: 0x08))),
            inCombat: false,
            itemEffectRemoved: removals.Add);

        session.Type('I');
        session.Type('R');
        Assert.True(mace.Equipped);
        Assert.Empty(removals);

        session.Type('R');
        Assert.False(mace.Equipped);
        Assert.Empty(removals);
    }

    [Fact]
    public void UnreadyingASlowPoisonItemOutsideCombatRunsItsHandler()
    {
        // effhndlr.pas:879-888: the handler ignores the removed flag, so
        // taking the item off adds a fresh effect 15 and inflicts 1 point
        // of damage (viewchar.pas:598-602).
        var first = CreateCharacter(1, "Tanis");
        first.Runtime.ClassMask = 0x08;
        first.CurrentHitPoints = 10;
        var ring = new Item(
            new(1),
            " Yes  4 Ring",
            new(4),
            new StandardItemData(0, KnownEffectIds.PoisonDamage.ChampionsNumber, 0x80))
        {
            Quantity = 1,
            Weight = 1,
        };
        first.AddItem(ring);
        var session = new CharacterViewSession(
            new Party([first]),
            first,
            CreateCatalog((4, Definition(slot: 0, hands: 1, classMask: 0x08))),
            inCombat: false);

        session.Type('I');
        session.Type('R');
        Assert.True(ring.Equipped);
        first.CurrentHitPoints = 10;
        session.Type('R');

        Assert.False(ring.Equipped);
        Assert.True(first.HasEffect(KnownEffectIds.PoisonDamage));
        Assert.Equal(9, first.CurrentHitPoints);
        Assert.Equal(
            "Tanis takes 1 point of damage from Magic",
            session.Status);
    }

    [Fact]
    public void ItemActionsReadyHalveJoinTradeAndDropUseSourceServices()
    {
        // viewchar.pas:460-574,615-694,696-757,392-412.
        var first = CreateCharacter(1, "Tanis");
        var second = CreateCharacter(2, "Goldmoon");
        first.Runtime.ClassMask = 0x08;
        var arrow = CreateItem(
            1,
            " Yes  4 Arrow",
            4,
            quantity: 4);
        first.AddItem(arrow);
        var catalog = CreateCatalog(
            (4, Definition(slot: 0, hands: 1, classMask: 0x08)));
        var session = new CharacterViewSession(
            new Party([first, second]),
            first,
            catalog);

        session.Type('I');
        Assert.Equal(CharacterViewMode.Items, session.Mode);
        Assert.Equal([" No   4 Arrow"], session.Options);
        Assert.Equal(
            ["Ready", "Trade", "Drop", "Halve", "Join", "Exit"],
            session.ItemActionOptions);
        session.Type('R');
        Assert.True(arrow.Equipped);
        Assert.Equal([" Yes  4 Arrow"], session.Options);
        Assert.Empty(session.Status);
        Assert.Equal(CharacterViewMode.Items, session.Mode);

        SelectItemAction(session, "Halve");
        session.Activate();
        Assert.Equal(2, first.Inventory.Count);
        Assert.True(first.Inventory[0].Equipped);
        Assert.False(first.Inventory[1].Equipped);

        SelectItemAction(session, "Join");
        session.Activate();
        Assert.Single(first.Inventory);
        var joined = Assert.Single(first.Inventory);
        Assert.Equal(4, joined.Quantity);

        SelectItemAction(session, "Ready");
        session.Activate();
        Assert.False(joined.Equipped);
        SelectItemAction(session, "Trade");
        session.Activate();
        Assert.Equal(
            ["Tanis", "Goldmoon"],
            session.Options);
        session.MoveSelection(1);
        session.Activate();
        Assert.Empty(first.Inventory);
        Assert.Single(second.Inventory);
    }

    // DECIDED (user, 2026-12-24, compare/viewchar.md VC-10): "Trade with Whom?" opens on the last trade target, else on this character.
    [Fact]
    public void TheTradeListOpensOnTheViewedCharacterThenOnTheLastTarget()
    {
        var first = CreateCharacter(1, "Tanis");
        var second = CreateCharacter(2, "Goldmoon");
        var third = CreateCharacter(3, "Riverwind");
        second.AddItem(CreateItem(1, " No   4 Arrow", 4, quantity: 4));
        second.AddItem(CreateItem(2, " No   5 Dagger", 4, quantity: 1));
        var catalog = CreateCatalog((4, Definition(slot: 0, hands: 1, classMask: 0x08)));
        var session = new CharacterViewSession(new Party([first, second, third]), second, catalog);

        session.Type('I');
        SelectItemAction(session, "Trade");
        session.Activate();

        Assert.Equal(CharacterViewMode.ItemTarget, session.Mode);
        Assert.Equal(1, session.Selection);

        session.MoveSelection(1);
        session.Activate();
        session.Type('I');
        SelectItemAction(session, "Trade");
        session.Activate();

        Assert.Equal(2, session.Selection);
    }

    // DECIDED (user, 2026-12-24): a Paladin's Heal (DKK viewchar.pas:1200-1218) on CoK's sheet.
    [Fact]
    public void APaladinCanLayOnHandsFromTheSheet()
    {
        var paladin = new Character(
            new(new(1), "Tiba", Race.Human, CharacterClass.Paladin, 0, 0),
            new(),
            new());
        paladin.Progression.SetClassLevel(3, 4);
        paladin.MaximumHitPoints = 40;
        paladin.CurrentHitPoints = 10;
        var session = new CharacterViewSession(new Party([paladin]), paladin);

        Assert.Contains("Heal", session.Options);
        while (session.Options[session.Selection] != "Heal")
        {
            session.MoveSelection(1);
        }
        session.Activate();
        Assert.Equal(CharacterViewMode.HealTarget, session.Mode);
        session.Activate();

        Assert.Equal(CharacterViewMode.Sheet, session.Mode);
        Assert.Equal(18, paladin.CurrentHitPoints);
        Assert.Equal("Tiba feels better", session.Status);
        Assert.DoesNotContain("Heal", session.Options);
    }

    // The shared sheet's contents come from CoK's sheet model: ability labels, the exceptional strength of an 18, the star for a change.
    [Fact]
    public void TheSharedSheetContentsFollowTheCharacterSheet()
    {
        var character = CreateCharacter(1, "Flint");
        character.Abilities[Ability.Strength] = new(17, 18);
        character.Progression.ExceptionalStrength = 100;
        character.Progression.BaseExceptionalStrength = 100;
        var sheet = new CharacterSheetBuilder().Build(character);

        var contents = CharacterSheetContentsBuilder.Build(character, sheet);

        Assert.Equal("Flint", contents.Member.Name);
        Assert.Equal("STR ", contents.Abilities[0].Name);
        Assert.Equal(18, contents.Abilities[0].Current);
        Assert.Equal("00", contents.Abilities[0].ExceptionalText);
        Assert.True(contents.Abilities[0].Changed);
        Assert.Equal(sheet.Levels, contents.Levels);
        Assert.Empty(CharacterSheetContentsBuilder.Build(character, sheet, includeMoney: false).Money);
    }

    // viewchar.pas:1055 'How much ' + typeName + 'will you drop? ', and ParseMoneyType's typeName ends in one space (money.pas:418-):
    // the prompt has a single space before "will".
    [Fact]
    public void TheDropAmountPromptHasOneSpaceBeforeWill()
    {
        var character = CreateCharacter(1, "Flint");
        character.Money = new(0, 0, 0, 0, 0, 5, 0);
        var session = new CharacterViewSession(new Party([character]), character);
        while (session.Options[session.Selection] != "Drop")
        {
            session.MoveSelection(1);
        }
        session.Activate();
        session.Activate();

        Assert.Equal("How much Gems will you drop? ", session.MoneyAmountPrompt);
    }

    [Fact]
    public void EquippedItemMustBeUnreadiedBeforeDrop()
    {
        // viewchar.pas:392-412 and 513-528.
        var character = CreateCharacter(1, "Raistlin");
        var item = CreateItem(1, "Staff", 1);
        item.Equipped = true;
        character.AddItem(item);
        var session = new CharacterViewSession(
            new Party([character]),
            character,
            CreateCatalog((1, Definition(slot: 0, hands: 1))));

        Select(session, "Items");
        session.Activate();
        SelectItemAction(session, "Drop");
        session.Activate();

        Assert.Equal("Must be unreadied", session.Status);
        Assert.Equal(CharacterViewMode.Items, session.Mode);
        Assert.Single(character.Inventory);
    }

    [Fact]
    public void OccupiedSlotWarningUsesCleanItemName()
    {
        // viewchar.pas:665-671 calls PrintItemString outside inventory view.
        var character = CreateCharacter(1, "Caramon");
        var equipped = CreateItem(
            1,
            " No   1 Longsword",
            1);
        equipped.Equipped = true;
        var candidate = CreateItem(2, "Sword", 2);
        character.AddItem(equipped);
        character.AddItem(candidate);
        var session = new CharacterViewSession(
            new Party([character]),
            character,
            CreateCatalog(
                (1, Definition(slot: 0, hands: 1)),
                (2, Definition(slot: 0, hands: 1))));

        Select(session, "Items");
        session.Activate();
        session.MoveSelection(1);
        session.Activate();

        Assert.Equal(
            "Already using 1 Longsword",
            session.Status);
    }

    [Fact]
    public void PendingScribingRequiresLossThenDropConfirmation()
    {
        // viewchar.pas:401-411,517-528.
        var character = CreateCharacter(1, "Dalamar");
        var scroll = new Item(
            new(1),
            "Scroll",
            new(39),
            new ScrollData(
                new(new(SpellKind.CureLightWounds), true),
                new(new(0), false),
                new(new(0), false)));
        character.AddItem(scroll);
        var session = new CharacterViewSession(
            new Party([character]),
            character,
            CreateCatalog((39, Definition(slot: 8, hands: 0))));

        Select(session, "Items");
        session.Activate();
        SelectItemAction(session, "Drop");
        session.Activate();

        Assert.Equal(
            "LOSE PENDING SCRIBE?",
            session.Title);
        Assert.Equal(["Yes", "No"], session.Options);
        Assert.Equal([" No   1 Spell"], session.ItemRows);
        Assert.Equal(1, session.Selection);
        Assert.Equal(
            "is it Okay to lose it? ",
            session.ConfirmationPrompt);
        Assert.True(session.ConfirmsLostScribing);
        Assert.Equal(
            "Dalamar was going to scribe from that scroll",
            session.ConfirmationMessage);
        session.Type('Y');
        Assert.False(session.ConfirmsLostScribing);
        Assert.Equal("DROP ITEM FOREVER?", session.Title);
        Assert.Equal(1, session.Selection);
        Assert.Equal("Drop It? ", session.ConfirmationPrompt);
        Assert.Contains(
            "will be gone forever",
            session.ConfirmationMessage);
        session.Type('Y');

        Assert.Empty(character.Inventory);
    }

    [Theory]
    [InlineData(true, 0, false, 11)]
    [InlineData(true, 1, false, 11)]
    [InlineData(true, 1, true, 14)]
    [InlineData(true, 0, true, 11)]
    [InlineData(false, 1, true, 12)]
    [InlineData(false, 0, false, 12)]
    public void CreatureNameColorFollowsDisplayCreatureName(
        bool inPlay,
        sbyte hostile,
        bool inCombat,
        byte color)
    {
        // charhlp.pas:1008-1014: out of play is light red; an enemy
        // (hostile = C_Side.ENEMY) in combat is yellow; else light cyan.
        var character = CreateCharacter(1, "Dalamar");
        character.InPlay = inPlay;
        character.Runtime.Hostile = hostile;
        var session = new CharacterViewSession(
            new Party([character]),
            character,
            inCombat: inCombat);

        Assert.Equal(color, session.CreatureNameColor);
    }

    [Fact]
    public void PendingScribeWarningFlowsAfterTheName()
    {
        // viewchar.pas:400-404: the name at column 1, row 21, the cursor
        // at Length(name) + 2, then DisplayMessageWindow(1, 21, 38, 22)
        // prints ' was going to scribe from that scroll' word by word.
        // 'that ' would end at column 39, so it wraps to row 22
        // (textrend.pas:386-391).
        var cursor = new TextWindowCursor
        {
            Column = "Dalamar".Length + 2,
            Row = 21,
        };

        var runs = TextWindowFlow.Flow(
            CharacterViewSession.PendingScribeWarning,
            1,
            21,
            38,
            22,
            clearFirst: false,
            cursor);

        Assert.Equal(
            [
                new TextWindowRun(9, 21, " was going to scribe from "),
                new TextWindowRun(1, 22, "that scroll"),
            ],
            runs);
    }

    [Fact]
    public void DropPreservesInventorySelectionAndRemovesSelectedItem()
    {
        // viewchar.pas:517-528,536-540: the list redraw keeps the current
        // index and clamps it only when the former last item is removed.
        var character = CreateCharacter(1, "Sturm");
        var first = CreateItem(1, "Dagger", 1);
        var selected = CreateItem(2, "Shield", 2);
        var last = CreateItem(3, "Helm", 3);
        character.AddItem(first);
        character.AddItem(selected);
        character.AddItem(last);
        var session = new CharacterViewSession(
            new Party([character]),
            character,
            CreateCatalog(
                (1, Definition(slot: 1, hands: 1)),
                (2, Definition(slot: 2, hands: 0)),
                (3, Definition(slot: 3, hands: 0))));

        Select(session, "Items");
        session.Activate();
        session.MoveSelection(1);
        SelectItemAction(session, "Drop");
        session.Activate();

        Assert.Same(selected, session.SelectedItem);
        Assert.Equal(1, session.ItemSelection);
        Assert.Equal(3, session.ItemRows.Count);
        session.MoveSelection(-1);
        session.Activate();

        Assert.Equal(2, character.Inventory.Count);
        Assert.Contains(first, character.Inventory);
        Assert.Contains(last, character.Inventory);
        Assert.DoesNotContain(selected, character.Inventory);
        Assert.Equal(1, session.Selection);
        Assert.Equal(" No   1 Helm", session.ItemRows[1]);
    }

    [Fact]
    public void MoneyTradeAndDropUseCoinSlotsAndBoundedInput()
    {
        // viewchar.pas:916-1075: types 1..6, target before trade amount,
        // and discard rather than pool for DropMoneyMenu.
        var first = CreateCharacter(1, "Caramon");
        var second = CreateCharacter(2, "Tasslehoff");
        first.Money = new(100, 20, 0, 0, 0, 0, 0);
        first.Runtime.Encumbrance = 120;
        var session = new CharacterViewSession(
            new Party([first, second]),
            first);

        Select(session, "Trade");
        session.Activate();
        Assert.Equal(
            ["Caramon", "Tasslehoff"],
            session.Options);
        session.MoveSelection(1);
        session.Activate();
        Assert.Equal(CharacterViewMode.MoneyTypes, session.Mode);
        // viewchar.pas:TradeTreasureMenu, lines 964-968: the name is
        // padded to 14 columns before the amount.
        Assert.Equal(["Copper        20"], session.Options);
        Assert.DoesNotContain(
            session.Options,
            option => option.Contains("Silver", StringComparison.Ordinal));
        session.Activate();
        Assert.Empty(session.Status);
        session.Type('9');
        session.Type('9');
        Assert.Equal("20", session.TextInput);
        session.Backspace();
        session.Backspace();
        foreach (var value in "7")
        {
            session.Type(value);
        }
        session.Activate();

        Assert.Equal(13, first.Money.Copper);
        Assert.Equal(7, second.Money.Copper);

        session.Cancel();
        session.Cancel();
        Select(session, "Drop");
        session.Activate();
        // viewchar.pas:DropMoneyMenu, lines 1038-1042: the amount is
        // right-aligned in 18 columns.
        Assert.Equal(
            "Copper          13",
            session.Options[0]);
        session.Activate();
        foreach (var value in "3")
        {
            session.Type(value);
        }
        session.Activate();

        Assert.Equal(10, first.Money.Copper);
        Assert.Equal(100, first.Money.Silver);
    }

    [Fact]
    public void ShopDropAddsMoneyToThePool()
    {
        // money.pas:387-393 DropMoney: in SHOP_TEMPLE the dropped coins
        // are added to treasureMoney.
        var hero = CreateCharacter(1, "Tanis");
        hero.Money = new(0, 20, 0, 0, 0, 0, 0);
        hero.Runtime.Encumbrance = 20;
        var catalog = CreateCatalog((4, Definition(slot: 0, hands: 1)));
        var party = new Party([hero]);
        var shop = new ShopSession(party, catalog);
        var session = new CharacterViewSession(party, hero, catalog, shop);

        DropCopper(session, "5");

        Assert.Equal(15, hero.Money.Copper);
        Assert.Equal(5, shop.Pool.Copper);
    }

    [Fact]
    public void DropReportsMoneyToTheGivenPool()
    {
        var hero = CreateCharacter(1, "Tanis");
        hero.Money = new(0, 20, 0, 0, 0, 0, 0);
        hero.Runtime.Encumbrance = 20;
        var dropped = new List<(CoinType, long)>();
        var session = new CharacterViewSession(
            new Party([hero]),
            hero,
            moneyDropped: (type, amount) => dropped.Add((type, amount)));

        DropCopper(session, "7");

        Assert.Equal(13, hero.Money.Copper);
        Assert.Equal([(CoinType.Copper, 7L)], dropped);
    }

    private static void DropCopper(
        CharacterViewSession session,
        string amount)
    {
        Select(session, "Drop");
        session.Activate();
        session.Activate();
        foreach (var value in amount)
        {
            session.Type(value);
        }
        session.Activate();
    }

    [Fact]
    public void ShopViewAddsSellAndIdBeforeExit()
    {
        // viewchar.pas:ItemMenu, lines 498-501: in SHOP_TEMPLE, Sell for
        // a tradeable character and Id always.
        var hero = CreateCharacter(1, "Tanis");
        hero.AddItem(CreateItem(1, "Hoopak", 4));
        var catalog = CreateCatalog((4, Definition(slot: 0, hands: 1)));
        var party = new Party([hero]);
        var session = new CharacterViewSession(
            party,
            hero,
            catalog,
            new ShopSession(party, catalog));

        session.Type('I');

        Assert.Equal(
            ["Ready", "Trade", "Drop", "Halve", "Join", "Sell", "Id", "Exit"],
            session.ItemActionOptions);
    }

    [Fact]
    public void ShopSellQuotesHalfTheValueAndPaysSteelOnADeal()
    {
        // viewchar.pas:SellItem, lines 830-866.
        var hero = CreateCharacter(1, "Tanis");
        var hoopak = new Item(
            new(1),
            "Hoopak",
            new(4),
            new StandardItemData(0, 0, 0))
        {
            Value = 100,
            Weight = 1,
        };
        hero.AddItem(hoopak);
        hero.Runtime.Encumbrance = 1;
        var catalog = CreateCatalog((4, Definition(slot: 0, hands: 1)));
        var party = new Party([hero]);
        var session = new CharacterViewSession(
            party,
            hero,
            catalog,
            new ShopSession(party, catalog));
        session.Type('I');

        session.Type('S');

        Assert.Equal(CharacterViewMode.Confirmation, session.Mode);
        Assert.Equal("Is It a Deal? ", session.ConfirmationPrompt);
        Assert.StartsWith(
            "I'll give you 50 steel pieces for your ",
            session.ConfirmationMessage);

        session.MoveSelection(-1);
        session.Activate();

        Assert.Empty(hero.Inventory);
        Assert.Equal(50, hero.Money.Steel);
        Assert.Equal("Sold!", session.Status);
    }

    [Fact]
    public void ShopSellRefusesAReadiedItemAndDeclineKeepsIt()
    {
        // viewchar.pas:CheckItemAvail, lines 395-396.
        var hero = CreateCharacter(1, "Tanis");
        var readied = CreateItem(1, "Hoopak", 4);
        readied.Equipped = true;
        hero.AddItem(readied);
        hero.AddItem(CreateItem(2, "Sling", 4));
        var catalog = CreateCatalog((4, Definition(slot: 0, hands: 1)));
        var party = new Party([hero]);
        var session = new CharacterViewSession(
            party,
            hero,
            catalog,
            new ShopSession(party, catalog));
        session.Type('I');

        session.Type('S');
        Assert.Equal("Must be unreadied", session.Status);
        Assert.Equal(CharacterViewMode.Items, session.Mode);

        session.MoveSelection(1);
        session.Type('S');
        session.Activate();

        Assert.Equal(2, hero.Inventory.Count);
        Assert.Equal(CharacterViewMode.Items, session.Mode);
    }

    [Fact]
    public void ShopIdChargesOneHundredSteelAndRevealsTheItem()
    {
        // viewchar.pas:IdentifyItem, lines 870-911.
        var hero = CreateCharacter(1, "Tanis");
        var unknown = new Item(
            new(1),
            "Long Sword",
            new(4),
            new StandardItemData(0, 0, 0))
        {
            Weight = 1,
            UnidentifiedMask = 0x01,
        };
        hero.AddItem(unknown);
        var catalog = CreateCatalog((4, Definition(slot: 0, hands: 1)));
        var party = new Party([hero]);
        var session = new CharacterViewSession(
            party,
            hero,
            catalog,
            new ShopSession(party, catalog));
        session.Type('I');

        session.Type('I');
        Assert.StartsWith(
            "For 100 steel pieces I'll identify your ",
            session.ConfirmationMessage);
        session.MoveSelection(-1);
        session.Activate();
        Assert.Equal("Not Enough Money", session.Status);
        Assert.Equal(0x01, unknown.UnidentifiedMask);

        MoneyRules.SetCharacterMoney(
            hero,
            Money.Empty with { Steel = 150 });
        session.Type('I');
        session.MoveSelection(-1);
        session.Activate();

        Assert.Equal(0, unknown.UnidentifiedMask);
        Assert.Equal(50, MoneyRules.CoinValueInSteel(hero.Money));
        Assert.StartsWith("It looks like some sort of ", session.Status);
        Assert.Equal(CharacterViewMode.Items, session.Mode);
    }

    private static void Select(
        CharacterViewSession session,
        string option)
    {
        var index = session.Options
            .Select((value, position) => (value, position))
            .First(pair => pair.value.StartsWith(
                option,
                StringComparison.Ordinal))
            .position;
        session.MoveSelection(index - session.Selection);
    }

    private static void SelectItemAction(
        CharacterViewSession session,
        string option)
    {
        var index = session.ItemActionOptions
            .Select((value, position) => (value, position))
            .First(pair => pair.value.StartsWith(
                option,
                StringComparison.Ordinal))
            .position;
        session.MoveItemActionSelection(
            index - session.ItemActionSelection);
    }

    [Fact]
    public void SheetNamesAReadiedItemFromItsNameParts()
    {
        // viewchar.pas:208-209 prints equipped[0] through
        // charhlp.pas:PrintItemString, which rebuilds the stored name.
        var first = CreateCharacter(1, "Sturm");
        var weapon = new Item(
            new(1),
            string.Empty,
            new(4),
            new StandardItemData(0, 0, 0),
            firstNameId: 1)
        {
            Equipped = true,
        };
        first.AddItem(weapon);

        var session = new CharacterViewSession(
            new Party([first]),
            first,
            CreateCatalog((4, Definition(slot: 0, hands: 1))));

        Assert.Equal(
            ItemDisplayNameService.Format(weapon),
            session.Sheet.WeaponName);
        Assert.NotEmpty(session.Sheet.WeaponName!);
    }

    private static Character CreateCharacter(
        int id,
        string name,
        byte robeOrder = 0,
        byte knightOrder = 0)
    {
        var character = new Character(
            new(
                new(id),
                name,
                Race.Human,
                CharacterClass.FighterMage,
                0,
                0)
            {
                RobeOrder = robeOrder,
                KnightOrder = knightOrder,
            },
            new(),
            new SpellbookState());
        character.Progression.MovementBase = 12;
        character.Progression.BaseThac0 = 40;
        character.Runtime.CurrentMovement = 12;
        character.Runtime.ClassMask = 0x08;
        character.CurrentHitPoints = 10;
        character.MaximumHitPoints = 10;
        return character;
    }

    private static Item CreateItem(
        int id,
        string name,
        int type,
        byte quantity = 1) =>
        new(
            new(id),
            name,
            new((byte)type),
            new StandardItemData(0, 0, 0))
        {
            Quantity = quantity,
            Weight = 1,
        };

    private static BaseItemCatalog CreateCatalog(
        params (int Type, BaseItemDefinition Definition)[] items) =>
        new(items.Select(item =>
            new KeyValuePair<ItemTypeId, BaseItemDefinition>(
                new((byte)item.Type),
                item.Definition)));

    private static BaseItemDefinition Definition(
        byte slot,
        byte hands,
        byte classMask = 0x08) =>
        new(
            slot,
            hands,
            1,
            1,
            0,
            0,
            0,
            0,
            0,
            1,
            1,
            0,
            0,
            classMask,
            0);
}
