using ModernGoldBox.Core;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Treasure;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Items;

namespace PoolOfRadiance.Core.Town;

public enum PoolBuyResult
{
    Bought,
    Overloaded,
    NotEnoughMoney,
}

/// <summary>The shop (OVL06.PAS) and the appraiser (OVL21.PAS:762, AppraiseGems).</summary>
public static class PoolShopRules
{
    // OVL21.PAS:830-1000: a kept stone's type and the word that names it.
    private const byte StoneType = 0x46, GemName = 0x65, JewelName = 0xD6;
    private const int MaximumItems = 16;

    /// <summary>OVL19.PAS:882-945, IdentifyItem, in gold pieces.</summary>
    public const int IdentificationFee = 200;

    /// <summary>
    /// OVL19.PAS:818-880, SellItem: the offer is paid in platinum and gold. True when some did not fit and went to the pool.
    /// </summary>
    // DECIDED (user, 2026-12-27): the Krynn games' money rules, so gold that does not fit goes to the pool too;
    // OVL19.PAS:861-872 gives the gold to the seller anyway.
    public static bool Sell(PoolCharacter character, PoolTreasure pool, ushort offer)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(pool);
        var (platinum, gold) = PoolCoins.Fewest(offer);
        var holder = new PoolMoneyHolder(character);
        var overPlatinum = PartyMoneyRules.Give(holder, pool.Money, (int)CoinKind.Platinum, platinum);
        var overGold = PartyMoneyRules.Give(holder, pool.Money, (int)CoinKind.Gold, gold);
        return overPlatinum || overGold;
    }

    /// <summary>OVL06.PAS:28-72, ChooseShopItem: an item of no value costs a gold piece.</summary>
    public static int Price(Item item)
    {
        ArgumentNullException.ThrowIfNull(item);
        return Math.Max(1, (int)item.Value);
    }

    /// <summary>
    /// Takes a price in gold pieces from the character, and what they are short of from the pool. False, with nothing
    /// taken, when the two together are short.
    /// </summary>
    // DECIDED (user, 2026-12-28): the Krynn games' payment. OVL06.PAS:121-182 (BuyItems) and OVL04.PAS:96-135
    // (ChargeForCure) take the whole price from the character or else the whole price from the pool.
    // SOURCE DEFECT: OVL06.PAS:143 and OVL04.PAS:110 keep the character's gold value in a word, and OVL06.PAS:172 and
    // OVL04.PAS:121 write the pool's low word only.
    public static bool Pay(PoolCharacter character, PoolTreasure pool, int price)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(pool);
        long funds = (ushort)PoolCoins.GoldValue(character);
        var pooled = PoolCoins.GoldValue(pool.Money);
        if (!ShopPaymentRules.TryPay(price, funds, pooled, out var left, out var pooledLeft))
        {
            return false;
        }

        // Only the coins paid from are changed into platinum and gold.
        if (left != funds)
        {
            var (platinum, gold) = PoolCoins.Fewest(left);
            Array.Clear(character.Coins, 0, (int)CoinKind.Gems);
            character.Coins[(int)CoinKind.Platinum] = (ushort)platinum;
            character.Coins[(int)CoinKind.Gold] = (ushort)gold;
        }
        if (pooledLeft != pooled)
        {
            var (platinum, gold) = PoolCoins.Fewest((ushort)pooledLeft);
            Array.Clear(pool.Money, 0, (int)CoinKind.Gems);
            pool.Money[(int)CoinKind.Platinum] = platinum;
            pool.Money[(int)CoinKind.Gold] = gold;
        }
        return true;
    }

    /// <summary>OVL06.PAS:121-182, BuyItems: the character gets a copy of the item, and the stock stays.</summary>
    // DECIDED (user, 2026-12-28): a stack joins a matching one, as in the Krynn games; OVL06.PAS:74-119 adds a line.
    public static PoolBuyResult Buy(PoolCharacter character, PoolTreasure pool, Item item)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(pool);
        var price = Price(item);
        if ((ushort)PoolCoins.GoldValue(character) + PoolCoins.GoldValue(pool.Money) < price)
        {
            return PoolBuyResult.NotEnoughMoney;
        }
        if (PoolInventory.CannotCarry(character, item))
        {
            return PoolBuyResult.Overloaded;
        }
        Pay(character, pool, price);
        var copy = item.Clone();
        character.Items.Add(copy);
        if (copy.Quantity > 0)
        {
            PoolInventory.Join(character, copy);
        }
        return PoolBuyResult.Bought;
    }

    /// <summary>A gem or a piece of jewelry leaves the character; what it is worth in gold pieces.</summary>
    public static ushort Appraise(PoolCharacter character, bool gem, IRandom random)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);
        character.Coins[(int)(gem ? CoinKind.Gems : CoinKind.Jewelry)]--;
        var roll = random.Next(1, 100);
        return gem ? AppraisalValues.Gem(roll, 2) : AppraisalValues.Jewel(roll, random, 2);
    }

    public static bool MayKeep(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return !PartyMoneyRules.CheckOverload(new PoolMoneyHolder(character), 1, out _)
            && character.Items.Count < MaximumItems;
    }

    /// <summary>
    /// Keeps the stone as an item, or sells it for platinum (the odd gold pieces are lost). True when the character
    /// could not carry the coins and some went to the pool.
    /// </summary>
    public static bool Resolve(PoolCharacter character, PoolTreasure pool, bool gem, ushort value, bool keep)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(pool);
        if (keep && MayKeep(character))
        {
            character.Items.Add(new Item(
                "", StoneType, [0, 0, gem ? GemName : JewelName], 0, 0, false, 0, false, 1, 0, value, 0, 0, 0, null));
            return false;
        }
        return PartyMoneyRules.Give(
            new PoolMoneyHolder(character), pool.Money, (int)CoinKind.Platinum, PoolCoins.Fewest(value).Platinum);
    }
}
