using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core.Treasure;

namespace ChampionsOfKrynn.Core.Items;

public sealed class PartyMoneyService
{
    private readonly Func<Character, long> carryingCapacity;

    public PartyMoneyService(
        Func<Character, long>? carryingCapacity = null)
    {
        this.carryingCapacity = carryingCapacity ??
            MoneyRules.CarryingCapacity;
    }

    private static readonly int[] AllTypes = [0, 1, 2, 3, 4, 5, 6];

    /// <summary>The shared money rules (<see cref="PartyMoneyRules"/>) over a CoK character.</summary>
    private sealed class Holder(Character character, long capacity) : IMoneyHolder
    {
        public byte Npc => character.Identity.Npc;

        public long CarryingCapacity => capacity;

        public long Encumbrance
        {
            get => character.Runtime.Encumbrance;
            // The encumbrance is a 16-bit field as in the source; a total that would not fit throws.
            set => character.Runtime.Encumbrance = checked((ushort)value);
        }

        public long Coins(int type) => character.Money[(CoinType)type];

        public void SetCoins(int type, long count) =>
            character.Money = character.Money.With((CoinType)type, count);
    }

    private Holder Hold(Character character)
    {
        var capacity = carryingCapacity(character);
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        return new Holder(character, capacity);
    }

    private static long[] ToArray(Money money) =>
        [.. AllTypes.Select(type => money[(CoinType)type])];

    private static Money ToMoney(long[] pool) =>
        new(pool[0], pool[1], pool[2], pool[3], pool[4], pool[5], pool[6]);

    public static byte CountPoolers(Party party)
    {
        ArgumentNullException.ThrowIfNull(party);
        return checked((byte)party.Members.Count(
            member => member.Identity.Npc is 0 or PartyMoneyRules.AnimatedPlayer));
    }

    public Money Pool(Party party, Money pool)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(pool);
        var coins = ToArray(pool);
        PartyMoneyRules.Pool(party.Members.Select(Hold), coins, AllTypes);
        return ToMoney(coins);
    }

    public Money Share(Party party, Money pool)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(pool);
        var coins = ToArray(pool);
        PartyMoneyRules.Share([.. party.Members.Select(Hold)], coins, AllTypes);
        return ToMoney(coins);
    }

    public bool Trade(
        Character giver,
        Character receiver,
        CoinType type,
        long amount)
    {
        ArgumentNullException.ThrowIfNull(giver);
        ArgumentNullException.ThrowIfNull(receiver);
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        return giver.Money[type] >= amount &&
            PartyMoneyRules.Trade(Hold(giver), Hold(receiver), (int)type, amount);
    }

    public MoneyTransferResult Drop(
        Character character,
        CoinType type,
        long amount,
        Money pool,
        bool retainInPool)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        if (character.Money[type] < amount)
        {
            return new(false, 0, pool);
        }

        var coins = ToArray(pool);
        PartyMoneyRules.Drop(Hold(character), coins, (int)type, amount, retainInPool);
        return new(true, amount, ToMoney(coins));
    }

    public MoneyTransferResult Take(
        Character character,
        CoinType type,
        long requested,
        Money pool)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentOutOfRangeException.ThrowIfNegative(requested);
        var coins = ToArray(pool);
        return PartyMoneyRules.Take(Hold(character), coins, (int)type, requested, out var taken)
            ? new(true, taken, ToMoney(coins))
            : new(false, 0, pool);
    }

    public MoneyTransferResult GiveSteel(
        Character character,
        long amount,
        Money pool)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(pool);
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
        var coins = ToArray(pool);
        var holder = Hold(character);
        var before = holder.Coins((int)CoinType.Steel);
        PartyMoneyRules.Give(holder, coins, (int)CoinType.Steel, amount);
        return new(true, holder.Coins((int)CoinType.Steel) - before, ToMoney(coins));
    }
}
