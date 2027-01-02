using ModernGoldBox.Core.Characters;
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

        var sheet = new CharacterSheetBuilder().Build(character);

        Assert.Equal(
            "Paladine Fighter/Red Mage of the Rose",
            sheet.CharacterClass);
        Assert.Equal(6, sheet.Money.Count);
        Assert.DoesNotContain(
            sheet.Money,
            row => row.Type == CoinType.Silver);
        Assert.Contains(
            sheet.Money,
            row => row.Type == CoinType.Copper && row.Amount == 12);
        Assert.Equal(40, sheet.Thac0);
        Assert.Equal(8, sheet.Movement);
        Assert.Equal("3d8+4", sheet.Damage);
        var strength = sheet.Abilities[
            (int)Ability.Strength];
        Assert.Equal("00", strength.ExceptionalStrengthText);
        Assert.True(strength.ModifiedExceptionalStrength);
        Assert.Equal("  42", CharacterSheetBuilder.RightAlign("42", 4));
    }

    // viewchar.pas:350-382 and 1116-1152: words appear from the current inventory, spells and money; Spells lists the memorized spells.
    [Fact]
    public void SheetOptionsAndSpellViewUseMemorizedSpells()
    {
        var character = CreateCharacter(1, "Tika");
        character.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        character.Abilities[Ability.Intelligence] = new(12, 12);
        character.Progression.SetClassLevel((int)CharacterClass.Mage, 1);
        character.AddItem(CreateItem(1, "Knife", 1));
        character.Money = character.Money with { Copper = 25 };
        var session = new CharacterViewSession(new Party([character]), character);

        Assert.Equal("ITEMS SPELLS TRADE DROP EXIT", session.Row(24));

        session.Press("S");

        Assert.Equal(CharacterViewLayer.Spells, session.Layer);
        // magic.pas:GenerateSpellList(0) heads each level (levelNameTable) and AddSpellToList indents a spell two spaces.
        // MenuVertical's command row offers only Exit (addExit).
        Assert.EndsWith("SPELLS IN MEMORY", session.Row(1));
        Assert.Contains("1ST LEVEL", session.Row(5));
        Assert.Contains("  MAGIC MISSILE", session.Row(6));
        Assert.Equal("EXIT", session.Row(24).Trim());

        session.Press("E");

        Assert.Equal(CharacterViewLayer.Sheet, session.Layer);
        Assert.Equal("ITEMS SPELLS TRADE DROP EXIT", session.Row(24));
    }

    // magic.pas:AddSpellToList (lines 594-670): a repeated spell is listed once with " (n)", spells are kept in level order with a heading
    // per level, and only castable, finished memorizations are shown (GenerateSpellList menu type 0, lines 732-736).
    [Fact]
    public void SpellListCountsRepeatsAndListsLevelsInOrder()
    {
        var character = CreateCharacter(1, "Raistlin");
        character.Abilities[Ability.Intelligence] = new(18, 18);
        character.Progression.SetClassLevel((int)CharacterClass.Mage, 3);
        character.Spells.SetMemorized(0, new(SpellKind.MirrorImage));
        character.Spells.SetMemorized(1, new(SpellKind.MagicMissile));
        character.Spells.SetMemorized(2, new(SpellKind.MagicMissile));
        character.Spells.SetMemorized(3, new(SpellKind.MagicMissile), pending: true);
        var session = new CharacterViewSession(new Party([character]), character);

        session.Press("S");

        Assert.Equal(
            ["1ST LEVEL", "  MAGIC MISSILE (2)", "2ND LEVEL", "  " + KnownSpellNames.Get(new(SpellKind.MirrorImage)).ToUpperInvariant()],
            Enumerable.Range(5, 4).Select(row => session.Row(row)[1..]));
    }

    // viewchar.pas:ViewCharMenu lines 355-358 and UseItemMenu lines 490-492: Trade needs an interface other than IN_COMBAT.
    [Fact]
    public void CombatViewOmitsTradeFromSheetAndItemMenus()
    {
        var character = CreateCharacter(1, "Tika");
        character.AddItem(CreateItem(1, "Knife", 1));
        character.Money = character.Money with { Copper = 25 };
        var session = new CharacterViewSession(new Party([character]), character, inCombat: true);

        Assert.Equal("ITEMS DROP EXIT", session.Row(24));
        session.Press("I");
        Assert.Equal("READY DROP HALVE JOIN EXIT", session.Row(24));
    }

    // viewchar.pas:UseItemMenu lines 485-489: ' Use' follows Ready when the character is in play and the interface allows it.
    [Fact]
    public void UseIsOfferedOnlyWhereTheHostAllowsItForAnInPlayCharacter()
    {
        var character = CreateCharacter(1, "Tika");
        character.AddItem(CreateItem(1, "Knife", 1));
        var party = new Party([character]);
        string Words(bool allowed, bool inCombat)
        {
            var view = new CharacterViewSession(
                party, character, inCombat: inCombat, itemUseAllowed: allowed, itemMenuOnly: true);
            return view.Row(24);
        }

        Assert.Equal("READY TRADE DROP HALVE JOIN EXIT", Words(false, false));
        Assert.Equal("READY USE TRADE DROP HALVE JOIN EXIT", Words(true, false));
        Assert.Equal("READY USE DROP HALVE JOIN EXIT", Words(true, true));
        character.InPlay = false;
        Assert.Equal("READY TRADE DROP HALVE JOIN EXIT", Words(true, false));
    }

    // viewchar.pas:UseItemMenu line 485: ' Use' needs zone 0's ANTI_MAGIC word to be zero, in combat and out of it; the other actions are
    // unaffected.
    [Fact]
    public void UseIsWithheldInAnAntiMagicZone()
    {
        var character = CreateCharacter(1, "Tika");
        character.AddItem(Wand(equipped: true));
        var party = new Party([character]);

        var camp = new CharacterViewSession(party, character, itemUseAllowed: true, itemMenuOnly: true, antiMagic: true);
        Assert.Equal("READY TRADE DROP HALVE JOIN EXIT", camp.Row(24));
        var combat = new CharacterViewSession(
            party, character, inCombat: true, itemUseAllowed: true, itemMenuOnly: true, antiMagic: true);
        Assert.Equal("READY DROP HALVE JOIN EXIT", combat.Row(24));

        // MenuVertical only returns keys in its option string, so 'U' cannot reach the Use handler (lines 520-528).
        Assert.Equal(CharacterViewResult.Continue, combat.Press("U"));
        Assert.Null(combat.ItemUseRequest);
    }

    // viewchar.pas:ViewCharMenu, lines 340 and 366: the loop ends on 'E', typed or highlighted; Escape ends it too.
    [Theory]
    [InlineData("e")]
    [InlineData("\r")]
    [InlineData("\u001b")]
    public void ExitAndEscapeLeaveTheSheet(string key)
    {
        var character = CreateCharacter(1, "Tika");
        var session = new CharacterViewSession(new Party([character]), character);

        Assert.Equal(CharacterViewResult.Continue, session.Press("Q"));
        Assert.Equal(CharacterViewResult.Exit, session.Press(key.ToUpperInvariant()));
    }

    // viewchar.pas:UseItemMenu, lines 520-528: Use of a readied item with an effect hands it to UseItem; the item menu then returns (lines
    // 525-526). The result is given once, so a host that asks every frame does not use the item twice.
    [Fact]
    public void UseReturnsTheItemUntilTheHostCompletesIt()
    {
        var character = CreateCharacter(1, "Tika");
        var wand = Wand(equipped: true);
        character.AddItem(wand);
        var session = new CharacterViewSession(new Party([character]), character, itemUseAllowed: true);

        var result = session.Press("IU");

        Assert.Equal(CharacterViewResultKind.UseItem, result.Kind);
        Assert.Same(wand, result.Item);
        Assert.Equal(CharacterViewResult.Continue, session.Press("E"));
        Assert.Equal(CharacterViewResult.Continue, session.Advance(60_000));

        session.CompleteItemUse();
        Assert.Null(session.ItemUseRequest);
        session.Press("E");
        Assert.Equal(CharacterViewLayer.Sheet, session.Layer);
    }

    // viewchar.pas:UseItemMenu lines 520-528.
    [Fact]
    public void UseNeedsAReadiedItemWithAnEffectOrAReadableScroll()
    {
        var character = CreateCharacter(1, "Tika");
        var wand = Wand(equipped: false);
        var plain = CreateItem(2, "Knife", 1);
        plain.Equipped = true;
        var special = new Item(new(3), "Ring", new(51), new StandardItemData(0, 11, 0x80)) { Equipped = true };
        character.AddItem(wand);
        character.AddItem(plain);
        character.AddItem(special);
        var session = new CharacterViewSession(new Party([character]), character, itemUseAllowed: true);

        session.Press("IU");
        // DECIDED (user, 2026-12-27, VC-15): DKK's wording.
        Assert.Equal("MUST BE READIED", session.Row(24).Trim());
        Assert.Null(session.ItemUseRequest);
        session.Wait();

        wand.Equipped = true;
        session.Press("U");
        Assert.Same(wand, session.ItemUseRequest);
        session.CompleteItemUse("Done.");
        Assert.Null(session.ItemUseRequest);
        Assert.Equal("DONE.", session.Row(24).Trim());
        Assert.Equal("Done.", session.Status);
        session.Wait();
        Assert.Equal("READY USE TRADE DROP HALVE JOIN EXIT", session.Row(24));

        session.Down();
        session.Press("U");
        Assert.Null(session.ItemUseRequest);
        session.Down();
        session.Press("U");
        Assert.Null(session.ItemUseRequest);
    }

    // effhndlr.pas:879-888: the handler ignores the removed flag, so taking the item off adds a fresh effect 15 and inflicts 1 point of
    // damage (viewchar.pas:598-602).
    [Fact]
    public void UnreadyingASlowPoisonItemOutsideCombatRunsItsHandler()
    {
        var first = CreateCharacter(1, "Tanis");
        first.Runtime.ClassMask = 0x08;
        first.CurrentHitPoints = 10;
        var ring = new Item(
            new(1), " Yes  4 Ring", new(4), new StandardItemData(0, KnownEffectIds.PoisonDamage.ChampionsNumber, 0x80))
        {
            Quantity = 1,
            Weight = 1,
        };
        first.AddItem(ring);
        var session = new CharacterViewSession(
            new Party([first]), first, CreateCatalog((4, Definition(slot: 0, hands: 1, classMask: 0x08))), inCombat: false);

        session.Press("IR");
        session.Wait();
        Assert.True(ring.Equipped);
        first.CurrentHitPoints = 10;
        session.Press("R");

        Assert.False(ring.Equipped);
        Assert.True(first.HasEffect(KnownEffectIds.PoisonDamage));
        Assert.Equal(9, first.CurrentHitPoints);
        Assert.StartsWith("TANIS TAKES 1 POINT OF DAMAGE FROM MAG", session.Row(24));
    }

    // viewchar.pas:460-574, 615-694, 696-757, 392-412.
    [Fact]
    public void ItemActionsReadyHalveJoinAndTradeUseSourceServices()
    {
        var first = CreateCharacter(1, "Tanis");
        var second = CreateCharacter(2, "Goldmoon");
        first.Runtime.ClassMask = 0x08;
        var arrow = CreateItem(1, " Yes  4 Arrow", 4, quantity: 4);
        first.AddItem(arrow);
        var catalog = CreateCatalog((4, Definition(slot: 0, hands: 1, classMask: 0x08)));
        var session = new CharacterViewSession(new Party([first, second]), first, catalog);

        session.Press("I");
        Assert.Contains(" NO   4 ARROW", session.Row(5));
        Assert.Equal("READY TRADE DROP HALVE JOIN EXIT", session.Row(24));
        session.Press("R");
        Assert.True(arrow.Equipped);
        Assert.Contains(" YES  4 ARROW", session.Row(5));

        session.Press("H");
        Assert.Equal(2, first.Inventory.Count);
        Assert.True(first.Inventory[0].Equipped);
        Assert.False(first.Inventory[1].Equipped);

        session.Press("J");
        var joined = Assert.Single(first.Inventory);
        Assert.Equal(4, joined.Quantity);

        session.Press("RT");
        Assert.False(joined.Equipped);
        Assert.Equal(CharacterViewLayer.Party, session.Layer);
        Assert.StartsWith("TRADE WITH WHOM?", session.Row(24));
        session.Down();
        session.Press("S");

        Assert.Empty(first.Inventory);
        Assert.Single(second.Inventory);
        // UseItemMenu ends when no items are left (viewchar.pas:478): the sheet again.
        Assert.Equal(CharacterViewLayer.Sheet, session.Layer);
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
        second.AddItem(CreateItem(3, " No   1 Sling", 4, quantity: 1));
        var catalog = CreateCatalog((4, Definition(slot: 0, hands: 1, classMask: 0x08)));
        var session = new CharacterViewSession(new Party([first, second, third]), second, catalog);

        // Select without moving gives the item to the viewed character, who keeps it.
        session.Press("ITS");
        Assert.Equal(3, second.Inventory.Count);

        session.Press("T");
        session.Down();
        session.Press("S");
        Assert.Single(third.Inventory);

        session.Press("TS");
        Assert.Equal(2, third.Inventory.Count);
    }

    // DECIDED (user, 2026-12-24): a Paladin's Heal (DKK viewchar.pas:1200-1218) on CoK's sheet.
    [Fact]
    public void APaladinCanLayOnHandsFromTheSheet()
    {
        var paladin = new Character(new(new(1), "Tiba", Race.Human, CharacterClass.Paladin, 0, 0), new(), new());
        paladin.Progression.SetClassLevel(3, 4);
        paladin.MaximumHitPoints = 40;
        paladin.CurrentHitPoints = 10;
        var session = new CharacterViewSession(new Party([paladin]), paladin);

        Assert.Equal("HEAL CURE EXIT", session.Row(24));
        session.Press("H");
        Assert.StartsWith("HEAL WHOM?", session.Row(24));
        session.Press("S");

        Assert.Equal(18, paladin.CurrentHitPoints);
        Assert.Equal("TIBA FEELS BETTER", session.Row(24).Trim());
        session.Wait();
        Assert.Equal("CURE EXIT", session.Row(24));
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

        session.Press("DS");

        Assert.Equal("HOW MUCH GEMS WILL YOU DROP?", session.Row(24));
    }

    // viewchar.pas:392-412 and 513-528.
    [Fact]
    public void EquippedItemMustBeUnreadiedBeforeDrop()
    {
        var character = CreateCharacter(1, "Raistlin");
        var item = CreateItem(1, "Staff", 1);
        item.Equipped = true;
        character.AddItem(item);
        var session = new CharacterViewSession(
            new Party([character]), character, CreateCatalog((1, Definition(slot: 0, hands: 1))));

        session.Press("ID");

        Assert.Equal("MUST BE UNREADIED", session.Row(24).Trim());
        Assert.Single(character.Inventory);
    }

    // viewchar.pas:ToggleReadyItem prints 'already using ' and the name, as PrintItemString gives it outside the inventory view
    // (lines 665-671).
    [Fact]
    public void OccupiedSlotWarningUsesCleanItemName()
    {
        var character = CreateCharacter(1, "Caramon");
        var equipped = CreateItem(1, " No   1 Longsword", 1);
        equipped.Equipped = true;
        character.AddItem(equipped);
        character.AddItem(CreateItem(2, "Sword", 2));
        var session = new CharacterViewSession(
            new Party([character]),
            character,
            CreateCatalog((1, Definition(slot: 0, hands: 1)), (2, Definition(slot: 0, hands: 1))));

        session.Press("I");
        session.Down();
        session.Press("R");

        Assert.Equal("ALREADY USING 1 LONGSWORD", session.Row(24).Trim());
    }

    // viewchar.pas:401-411, 517-528: the scribing warning, then the drop's own question. Both default to No (VC-15's "Lose it? ").
    [Fact]
    public void PendingScribingRequiresLossThenDropConfirmation()
    {
        var character = CreateCharacter(1, "Dalamar");
        var scroll = new Item(
            new(1),
            "Scroll",
            new(39),
            new ScrollData(new(new(SpellKind.CureLightWounds), true), new(new(0), false), new(new(0), false)));
        character.AddItem(scroll);
        var session = new CharacterViewSession(
            new Party([character]), character, CreateCatalog((39, Definition(slot: 8, hands: 0))));

        session.Press("ID");

        Assert.Equal(" DALAMAR  WAS GOING TO SCRIBE FROM", session.Row(21));
        Assert.Equal(" THAT SCROLL", session.Row(22));
        Assert.StartsWith("LOSE IT?", session.Row(24));
        session.Press("Y");
        Assert.Contains("WILL BE GONE FOREVER", session.Row(21) + session.Row(22));
        Assert.StartsWith("LOSE IT?", session.Row(24));
        session.Press("Y");

        Assert.Empty(character.Inventory);
    }

    // charhlp.pas:1008-1014: out of play is light red; an enemy (hostile = C_Side.ENEMY) in combat is yellow; else light cyan.
    [Theory]
    [InlineData(true, 0, false, 11)]
    [InlineData(true, 1, false, 11)]
    [InlineData(true, 1, true, 14)]
    [InlineData(true, 0, true, 11)]
    [InlineData(false, 1, true, 12)]
    [InlineData(false, 0, false, 12)]
    public void CreatureNameColorFollowsDisplayCreatureName(bool inPlay, sbyte hostile, bool inCombat, byte color)
    {
        var character = CreateCharacter(1, "Dalamar");
        character.InPlay = inPlay;
        character.Runtime.Hostile = hostile;
        var session = new CharacterViewSession(new Party([character]), character, inCombat: inCombat);

        // The name starts at cell (1, 1); its 'D' lights pixel 5 of the glyph.
        var canvas = session.Canvas();
        Assert.Equal(color, canvas.Pixels[8 * canvas.Width + 8 + 5]);
    }

    // viewchar.pas:517-528, 536-540: the list redraw keeps the current index.
    [Fact]
    public void DropPreservesInventorySelectionAndRemovesSelectedItem()
    {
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

        session.Press("I");
        session.Down();
        session.Press("DY");

        Assert.Equal([first, last], character.Inventory);
        // The highlight stays on the second row, which the helm now holds.
        session.Press("DY");
        Assert.Equal([first], character.Inventory);
    }

    // viewchar.pas:916-1075: types 1..6, the target before the trade amount, and discard rather than pool for DropMoneyMenu.
    [Fact]
    public void MoneyTradeAndDropUseCoinSlotsAndBoundedInput()
    {
        var first = CreateCharacter(1, "Caramon");
        var second = CreateCharacter(2, "Tasslehoff");
        first.Money = new(100, 20, 0, 0, 0, 0, 0);
        first.Runtime.Encumbrance = 120;
        var session = new CharacterViewSession(new Party([first, second]), first);

        session.Press("T");
        Assert.StartsWith("TRADE TO?", session.Row(24));
        session.Down();
        session.Press("S");
        // viewchar.pas:TradeTreasureMenu, lines 964-968: the name is padded to 14 columns before the amount. Silver is type 0, not listed.
        Assert.Equal("COPPER        20", session.Row(9)[20..]);
        Assert.DoesNotContain("SILVER", session.Row(10));
        session.Press("S99");
        // money.pas:InputNumberMax: a number above what is held becomes it.
        Assert.EndsWith("TRADE? 20", session.Row(24));
        session.Press("\b\b7\r");

        Assert.Equal(13, first.Money.Copper);
        Assert.Equal(7, second.Money.Copper);

        // Escape leaves the coins, then the member.
        session.Press("\u001b");
        session.Press("\u001b");
        session.Press("D");
        // viewchar.pas:DropMoneyMenu, lines 1038-1042: the amount is right-aligned in 18 columns.
        Assert.Equal("COPPER          13", session.Row(9)[20..]);
        session.Press("S3\r");

        Assert.Equal(10, first.Money.Copper);
        Assert.Equal(100, first.Money.Silver);
    }

    // money.pas:387-393 DropMoney: in SHOP_TEMPLE the dropped coins are added to treasureMoney.
    [Fact]
    public void ShopDropAddsMoneyToThePool()
    {
        var hero = CreateCharacter(1, "Tanis");
        hero.Money = new(0, 20, 0, 0, 0, 0, 0);
        hero.Runtime.Encumbrance = 20;
        var catalog = CreateCatalog((4, Definition(slot: 0, hands: 1)));
        var party = new Party([hero]);
        var shop = new ShopSession(party, catalog);
        var session = new CharacterViewSession(party, hero, catalog, shop);

        session.Press("DS5\r");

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
            new Party([hero]), hero, moneyDropped: (type, amount) => dropped.Add((type, amount)));

        session.Press("DS7\r");

        Assert.Equal(13, hero.Money.Copper);
        Assert.Equal([(CoinType.Copper, 7L)], dropped);
    }

    // viewchar.pas:ItemMenu, lines 498-501: in SHOP_TEMPLE, Sell for a tradeable character and Id always.
    [Fact]
    public void ShopViewAddsSellAndIdBeforeExit()
    {
        var hero = CreateCharacter(1, "Tanis");
        hero.AddItem(CreateItem(1, "Hoopak", 4));
        var (session, _) = Shop(hero);

        session.Press("I");

        Assert.Equal("READY TRADE DROP HALVE JOIN SELL ID EXIT", session.Row(24));
    }

    // viewchar.pas:SellItem, lines 830-866.
    [Fact]
    public void ShopSellQuotesHalfTheValueAndPaysSteelOnADeal()
    {
        var hero = CreateCharacter(1, "Tanis");
        hero.AddItem(new Item(new(1), "Hoopak", new(4), new StandardItemData(0, 0, 0)) { Value = 100, Weight = 1 });
        hero.Runtime.Encumbrance = 1;
        var (session, _) = Shop(hero);

        session.Press("IS");

        Assert.Equal(" I'LL GIVE YOU 50 STEEL PIECES FOR", session.Row(21));
        Assert.Contains("HOOPAK", session.Row(22));
        Assert.StartsWith("IS IT A DEAL?", session.Row(24));

        // DECIDED (user, 2026-12-27, VC-16): the question defaults to Yes.
        session.Press("\r");
        Assert.Equal("SOLD!", session.Row(24).Trim());
        session.Wait();

        Assert.Empty(hero.Inventory);
        Assert.Equal(50, hero.Money.Steel);
    }

    // viewchar.pas:CheckItemAvail, lines 395-396.
    [Fact]
    public void ShopSellRefusesAReadiedItemAndDeclineKeepsIt()
    {
        var hero = CreateCharacter(1, "Tanis");
        var readied = CreateItem(1, "Hoopak", 4);
        readied.Equipped = true;
        hero.AddItem(readied);
        hero.AddItem(CreateItem(2, "Sling", 4));
        var (session, _) = Shop(hero);

        session.Press("IS");
        Assert.Equal("MUST BE UNREADIED", session.Row(24).Trim());
        session.Wait();

        session.Down();
        session.Press("SN");

        Assert.Equal(2, hero.Inventory.Count);
        Assert.StartsWith("READY", session.Row(24));
    }

    // viewchar.pas:IdentifyItem, lines 870-911.
    [Fact]
    public void ShopIdChargesOneHundredSteelAndRevealsTheItem()
    {
        var hero = CreateCharacter(1, "Tanis");
        var unknown = new Item(new(1), "Long Sword", new(4), new StandardItemData(0, 0, 0))
        {
            Weight = 1,
            UnidentifiedMask = 0x01,
        };
        hero.AddItem(unknown);
        var (session, _) = Shop(hero);

        session.Press("II");
        Assert.StartsWith(" FOR 100 STEEL PIECES I'LL", session.Row(21));
        session.Press("Y");
        Assert.Equal("NOT ENOUGH MONEY.", session.Row(24).Trim());
        session.Wait();
        Assert.Equal(0x01, unknown.UnidentifiedMask);

        MoneyRules.SetCharacterMoney(hero, Money.Empty with { Steel = 150 });
        session.Press("IY");

        Assert.Equal(0, unknown.UnidentifiedMask);
        Assert.Equal(50, MoneyRules.CoinValueInSteel(hero.Money));
        Assert.StartsWith(" IT LOOKS LIKE SOME SORT OF", session.Row(21));
        session.Wait();
        Assert.StartsWith("READY", session.Row(24));
    }

    // viewchar.pas:208-209 prints equipped[0] through charhlp.pas:PrintItemString, which rebuilds the stored name.
    [Fact]
    public void SheetNamesAReadiedItemFromItsNameParts()
    {
        var first = CreateCharacter(1, "Sturm");
        var weapon = new Item(new(1), string.Empty, new(4), new StandardItemData(0, 0, 0), firstNameId: 1) { Equipped = true };
        first.AddItem(weapon);

        var sheet = new CharacterSheetBuilder().Build(first, CreateCatalog((4, Definition(slot: 0, hands: 1))), detectMagic: false);

        Assert.Equal(ItemDisplayNameService.Format(weapon), sheet.WeaponName);
        Assert.NotEmpty(sheet.WeaponName!);
    }

    private static Item Wand(bool equipped) =>
        new(new(1), "Wand", new(50), new StandardItemData(3, 11, 0)) { Equipped = equipped };

    private static (CharacterViewSession View, ShopSession Shop) Shop(Character hero)
    {
        var catalog = CreateCatalog((4, Definition(slot: 0, hands: 1)));
        var party = new Party([hero]);
        var shop = new ShopSession(party, catalog);
        return (new CharacterViewSession(party, hero, catalog, shop), shop);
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
