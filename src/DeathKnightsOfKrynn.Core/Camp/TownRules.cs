using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Camp;

/// <summary>What buying did (ShopBuyMenu).</summary>
public enum BuyResult
{
    /// <summary>Paid from the buyer's steel.</summary>
    Bought,

    /// <summary>Paid from the buyer's steel and the pool.</summary>
    BoughtWithPool,

    /// <summary>The character cannot carry it: "Overloaded".</summary>
    Overloaded,

    /// <summary>"not enough money."</summary>
    NotEnoughMoney,
}

/// <summary>shop.pas (DKK): the store's prices and buying, and the menu's enabled choices.</summary>
public static class ShopRules
{
    public const string BuysText = " buys ";
    public const string BuysAText = " buys a ";
    public const string NotEnoughMoneyText = "not enough money.";
    public const string GoldLabel = "Personal funds:";
    public const string PoolLabel = "Pooled Funds:  ";
    public const string LeftMoney1 = "as you leave a man says, \"excuse me but you have left some money here.\" ";
    public const string LeftMoney2 = "do you want to go back and get your money?";

    /// <summary>
    /// shop.pas:ShopBuyItemSelection (42-) and ShopBuyMenu (108-): the price of an item at the zone's price level. Level 1, 2, 4 or 8 divides the value
    /// by 16, 8, 4 or 2; $20, $40 or $80 multiplies it by 2, 4 or 8; $10 is the value. A stack costs its quantity times as much and nothing
    /// costs less than 1. The list shows a value of 0 as 1.
    /// </summary>
    // DECIDED (user, 2026-12-23, Keep; the source's unset or out-of-range read gets a defined result in C#): shop.pas:121-129 (ShopBuyMenu) leave the price unset for a price level other than the eight it lists, where
    // the list (shop.pas:56-66) shows the item's plain value; the plain value is the price here.
    // DECIDED (user, 2026-12-23, Fix; SH-D3): shop.pas:66 and 138 multiply the price and the quantity in 16 bits, so a dear stack wraps to a low
    // price (and a value times 8 does too); the port works the price out in 32 bits and charges it whole.
    public static int Price(ushort itemValue, byte quantity, byte priceLevel)
    {
        int value = itemValue == 0 ? 1 : itemValue;
        var price = priceLevel switch
        {
            1 => value / 16,
            2 => value / 8,
            4 => value / 4,
            8 => value / 2,
            0x20 => value * 2,
            0x40 => value * 4,
            0x80 => value * 8,
            _ => value,
        };
        if (quantity > 1)
        {
            price *= quantity;
        }

        return price == 0 ? 1 : price;
    }

    /// <summary>
    /// shop.pas:GiveItemCopyToCreature (20-): a copy of the item goes at the end of the character's items, joins a stackable item into matching
    /// stacks and recalculates the stats; a character who cannot carry it is "Overloaded" (failed).
    /// </summary>
    // DECIDED (user, 2026-12-23, Keep; the source's unset or out-of-range read gets a defined result in C#): shop.pas:81-90 join the stack through a pointer that was never set when the character had no items; no join then.
    public static bool GiveItemCopy(
        DeathKnightsCharacter character, Item item, BaseItemTable table, byte partyMoveModifier)
    {
        if (ItemRules.CannotCarryItem(character, true, item, table, partyMoveModifier))
        {
            return true;
        }

        var hadItems = character.Items.Count > 0;
        var copy = item.With(_w => {; });
        character.Items = [.. character.Items, copy];
        if (item.Quantity > 0 && hadItems)
        {
            ItemRules.JoinItem(character, copy);
        }

        CharacterStats.Recalculate(character, table, partyMoveModifier);
        return false;
    }

    /// <summary>
    /// shop.pas:ShopBuyMenu (108-): buys the item, from the buyer's steel, or from all of it and the rest from the pool.
    /// </summary>
    /// <returns>What happened; the character and the pool are changed when it was bought.</returns>
    // The message "<name> buys a <item>" (BuysText when the item has a quantity) is CampShopBuy's.
    public static BuyResult Buy(
        DeathKnightsCharacter character, MoneyPool pool, Item item, byte priceLevel, BaseItemTable table, byte partyMoveModifier)
    {
        var price = Price(item.Value, item.Quantity, priceLevel);
        var gold = character.Money.Steel;
        var pooled = pool.Coins[MoneyRules.Steel];
        if (price <= gold)
        {
            if (GiveItemCopy(character, item, table, partyMoveModifier))
            {
                return BuyResult.Overloaded;
            }

            MoneyRules.SetCoins(character, MoneyRules.Steel, unchecked((ushort)(gold - price)));
            return BuyResult.Bought;
        }

        if (price <= gold + pooled)
        {
            if (GiveItemCopy(character, item, table, partyMoveModifier))
            {
                return BuyResult.Overloaded;
            }

            MoneyRules.SetCoins(character, MoneyRules.Steel, 0);
            pool.Coins[MoneyRules.Steel] -= price - gold;
            return BuyResult.BoughtWithPool;
        }

        return BuyResult.NotEnoughMoney;
    }

    private static readonly byte[] StockStart = [1, 16, 23, 29, 31, 34, 37, 40];
    private static readonly byte[] StockCount = [15, 7, 6, 2, 3, 3, 3, 30];

    // gdconsts.pas:15-26 shopStockItems, the stock lists end to end.
    private static readonly byte[] StockItems =
    [
        1, 4, 9, 14, 17, 22, 24, 26, 28, 31, 32, 34, 36, 38, 41, 1, 24, 26, 28, 31, 32, 34, 9,
        17, 36, 38, 44, 48, 3,
        29, 57, 58, 61, 54, 55, 64, 60, 63, 73, 3, 7, 13, 20, 21, 35, 52, 53, 54, 55, 56, 57, 58,
        59, 60, 61, 62,
    ];

    /// <summary>
    /// eclvm.pas:EclShop (1582-1620) and gdconsts.pas:shopStockStart, shopStockCount and shopStockItems: the template ids of a stock list, 1 to 8
    /// (anything else is list 1), in the order the source reads them.
    /// </summary>
    // DECIDED (user, 2026-12-23, Keep; the source's unset or out-of-range read gets a defined result in C#): gdconsts.pas:16-26 list 8 runs 30 entries from position 40 of a 56-entry table, 13 past its end
    // (shop.md, SH-D8); the entries past the end are left out here, as the port cannot read past an array.
    public static IEnumerable<byte> StockIds(int list)
    {
        if (list is > 8 or < 1)
        {
            list = 1;
        }
        var first = StockStart[list - 1];
        for (var index = first; index < first + StockCount[list - 1] && index <= StockItems.Length; index++)
        {
            yield return StockItems[index - 1];
        }
    }

    /// <summary>shop.pas:ShopMainMenu (150-) and temple.pas:TempleMainMenu: Take (2) and Share (4) are offered only while the pool holds money.</summary>
    public static List<int> MenuChoices(bool poolHasMoney) =>
        Enumerable.Range(0, 7).Where(i => poolHasMoney || (i != 2 && i != 4)).ToList();

    /// <summary>The leave question: leaving with money in the pool asks whether to go back for it.</summary>
    public static bool LeaveNeedsQuestion(MoneyPool pool) => pool.Coins.Any(c => c != 0);
}

/// <summary>What the temple's services ask and call.</summary>
public interface ITempleHost
{
    /// <summary>Temple.ConfirmCureAnyway(message): the report and the question "cast cure anyway?" (No is the default).</summary>
    bool ConfirmCureAnyway(RoundCreature creature, string message);

    /// <summary>The spell handler of Raise Dead (75) on the creature.</summary>
    void RaiseDeadSpell(RoundCreature creature);

    /// <summary>The spell handler of Restoration (17) on the creature.</summary>
    void RestorationSpell(RoundCreature creature);

    /// <summary>Magic.SpellRemoveCurse on the creature.</summary>
    void RemoveCurseSpell(RoundCreature creature);
}

/// <summary>temple.pas (DKK): the eleven services; each asks before working on a character who does not need it, and none takes payment.</summary>
public sealed class TempleServices(EffectEngine engine, ITempleHost host)
{
    public const string NotBlind = "is not blind.";
    public const string CannotRaise = "cannot be raised.";
    public const string NotDead = "is not dead.";
    public const string NotPoisoned = "is not poisoned.";
    public const string NotCursed = "is not cursed.";
    public const string NotStoned = "is not stoned.";
    public const string NoLostLevels = "has no lost levels.";
    // DECIDED (user, 2026-12-23, Fix; T-D3): gdconsts.pas:703 declares howCanWeHelp as String[20], which cuts the greeting to ", how can we help yo";
    // the port shows the whole greeting, as Champions of Krynn does (temple.pas:384 there).
    public const string HowCanWeHelp = ", how can we help you?";

    /// <summary>gdconsts.pas:templeMenuSpells (131): the spell whose name each service shows.</summary>
    public static readonly byte[] MenuSpells = [37, 39, 3, 58, 71, 53, 67, 75, 43, 66, 17];

    private const byte Blind = 33;
    private const byte Poisoned = 55;
    private const byte SlowPoisonHit = 15;
    private const byte SlowPoisonEnd = 22;
    // DECIDED (user, 2026-12-23, Fix; CA-D4): temple.pas:155 looks for C_Effect.CURSED (36); the port had 43, so it never found the curse.
    private const byte Cursed = 36;
    private const int Intelligence = 1;
    private const int Wisdom = 2;

    /// <summary>The names of the eleven menu entries (the spell names), then Exit is the twelfth choice.</summary>
    public static IEnumerable<string> ServiceNames() => MenuSpells.Select(SpellNames.Get);

    private static bool Has(RoundCreature creature, byte effect) => CharacterRules.HasEffect(creature.Character, effect) is not null;

    /// <summary>temple.pas:CureBlindness (26-): removes the blindness, asking first when the character is not blind.</summary>
    public void CureBlindness(RoundCreature creature)
    {
        if (Has(creature, Blind) || host.ConfirmCureAnyway(creature, NotBlind))
        {
            engine.RemoveEffect(creature, Blind);
        }
    }

    /// <summary>temple.pas:CureDisease (40-): does nothing.</summary>
    public void CureDisease(RoundCreature creature)
    {
    }

    /// <summary>
    /// temple.pas:CureWounds (47-): kind 1 restores 1d8 hit points, 2 restores 2d8 + 1, 3 restores 3d8 + 3; 4, Heal, restores all but 1d4 (nothing when that
    /// would pass the maximum), removes blindness and works intelligence and wisdom out again.
    /// </summary>
    public void CureWounds(RoundCreature creature, int kind)
    {
        switch (kind)
        {
            case 1:
                engine.RestoreHitPoints(creature, engine.Roll(1, 8), false);
                break;
            case 2:
                engine.RestoreHitPoints(creature, (byte)(engine.Roll(2, 8) + 1), false);
                break;
            case 3:
                engine.RestoreHitPoints(creature, (byte)(engine.Roll(3, 8) + 3), false);
                break;
            case 4:
                var roll = engine.Roll(1, 4);
                var hp = creature.Character.HitPoints;
                var restore = hp.Current + roll > hp.Maximum ? (byte)0 : (byte)(hp.Maximum - hp.Current - roll);
                engine.RestoreHitPoints(creature, restore, false);
                engine.RemoveEffect(creature, Blind);
                engine.RecalcAbility(creature, Intelligence);
                engine.RecalcAbility(creature, Wisdom);
                break;
        }
    }

    /// <summary>
    /// temple.pas:RaiseDead (84-): raises a dead or animated character through Raise Dead, unless it is a Silvanesti or Qualinesti elf; asks first
    /// otherwise, and only a dead, raisable character is raised.
    /// </summary>
    public void RaiseDead(RoundCreature creature)
    {
        var wasDead = creature.Character.Status is CreatureStatus.Dead or CreatureStatus.Animated;
        var cannotRaise = (int)creature.Character.Identity.Race < (int)Race.HalfElf;
        var yes = true;
        if (!wasDead || cannotRaise)
        {
            yes = host.ConfirmCureAnyway(creature, cannotRaise ? CannotRaise : NotDead);
        }

        if (yes && wasDead && !cannotRaise)
        {
            host.RaiseDeadSpell(creature);
        }
    }

    /// <summary>
    /// temple.pas:NeutralizePoison (117-): clears the poison effects of a poisoned character and brings it back into play with at least one hit
    /// point, asking first when it is not poisoned (a Yes then changes nothing).
    /// </summary>
    public void NeutralizePoison(RoundCreature creature)
    {
        var found = Has(creature, Poisoned);
        var yes = found || host.ConfirmCureAnyway(creature, NotPoisoned);
        if (!yes || !found)
        {
            return;
        }

        if (creature.Character.HitPoints.Current == 0)
        {
            creature.Character.HitPoints.Current = 1;
        }

        engine.State.EffectLock = 1;
        engine.RemoveEffect(creature, Poisoned);
        engine.RemoveEffect(creature, SlowPoisonEnd);
        engine.RemoveEffect(creature, SlowPoisonHit);
        engine.State.EffectLock = 0;
        creature.Character.Enabled = true;
        creature.Character.Status = CreatureStatus.Okay;
    }

    /// <summary>temple.pas:RemoveCurse (140-): Remove Curse on the character, asking first when it has no cursed item and no curse effect.</summary>
    public void RemoveCurse(RoundCreature creature)
    {
        var cursed = creature.Character.Items.Any(item => item.Cursed) || Has(creature, Cursed);
        if (cursed || host.ConfirmCureAnyway(creature, NotCursed))
        {
            host.RemoveCurseSpell(creature);
        }
    }

    /// <summary>temple.pas:StoneToFlesh (164-): returns a petrified character to play with one hit point, asking first when it is not petrified (a Yes then changes nothing).</summary>
    public void StoneToFlesh(RoundCreature creature)
    {
        var stoned = creature.Character.Status == CreatureStatus.Stoned;
        if ((stoned || host.ConfirmCureAnyway(creature, NotStoned)) && stoned)
        {
            creature.Character.Status = CreatureStatus.Okay;
            creature.Character.Enabled = true;
            creature.Character.HitPoints.Current = 1;
        }
    }

    /// <summary>temple.pas:Restoration (181-): casts Restoration, first asking to confirm when none of the class levels is below its old peak.</summary>
    public void Restoration(RoundCreature creature)
    {
        var levels = creature.Character.Progression.ClassLevels;
        var old = creature.Character.Progression.OldClassLevels;
        var lower = Enumerable.Range(0, 8).Any(i => levels[i] < old[i]);
        if (lower || host.ConfirmCureAnyway(creature, NoLostLevels))
        {
            host.RestorationSpell(creature);
        }
    }

    /// <summary>temple.pas:HealMenu (203-): the service chosen from the list (0..10); 11 is Exit. True when the menu is done.</summary>
    // The menu drawing and the character's hit-point line are CampTempleHeal's.
    public bool Choose(RoundCreature creature, int index)
    {
        switch (index)
        {
            case 0: CureBlindness(creature); break;
            case 1: CureDisease(creature); break;
            case 2: CureWounds(creature, 1); break;
            case 3: CureWounds(creature, 2); break;
            case 4: CureWounds(creature, 3); break;
            case 5: CureWounds(creature, 4); break;
            case 6: NeutralizePoison(creature); break;
            case 7: RaiseDead(creature); break;
            case 8: RemoveCurse(creature); break;
            case 9: StoneToFlesh(creature); break;
            case 10: Restoration(creature); break;
            case 11: return true;
        }

        return false;
    }
}

/// <summary>vault.pas (DKK).</summary>
public static class VaultRules
{
    /// <summary>
    /// vault.pas:PoolVault (11-): the choices the vault menu offers: 0 View, 1 Take (only while the vault holds money or items), 2 Pool, 3 Drop money
    /// (while the character has any coins), 4 Items (while it has items), 5 Exit.
    /// </summary>
    // The menu loop is CampTownMenu's. Unimplemented: the vault's load and write to disk (SaveRules.VaultFromFunds is its no-file case).
    public static List<int> MenuChoices(DeathKnightsCharacter current, bool hasMoney, bool hasItems)
    {
        var choices = new List<int> { 0 };
        if (hasMoney || hasItems)
        {
            choices.Add(1);
        }

        choices.Add(2);
        if (current.Money.Steel > 0 || current.Money.Gems > 0 || current.Money.Jewelry > 0)
        {
            choices.Add(3);
        }

        if (current.Items.Count > 0)
        {
            choices.Add(4);
        }

        choices.Add(5);
        return choices;
    }
}
