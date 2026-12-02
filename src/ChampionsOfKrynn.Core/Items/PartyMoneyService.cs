using ChampionsOfKrynn.Core.Characters;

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

    public static byte CountPoolers(Party party)
    {
        ArgumentNullException.ThrowIfNull(party);
        return checked((byte)party.Members.Count(IsPooler));
    }

    public Money Pool(Party party, Money pool)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(pool);
        foreach (var member in party.Members.Where(IsPooler))
        {
            var weight = member.Money.Weight;
            pool = Add(pool, member.Money);
            member.Runtime.Encumbrance = RemoveWeight(
                member.Runtime.Encumbrance,
                weight);
            member.Money = Money.Empty;
        }

        return pool;
    }

    public Money Share(Party party, Money pool)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(pool);
        var poolers = CountPoolers(party);
        if (poolers == 0)
        {
            throw new InvalidOperationException(
                "Money requires at least one eligible party member.");
        }

        var result = pool;
        foreach (var type in Enum.GetValues<CoinType>())
        {
            var share = pool[type] / poolers;
            var remainder = pool[type] % poolers;
            foreach (var member in party.Members.Where(
                member => member.Identity.Npc < 0x80))
            {
                var amount = AddShare(member, type, share);
                remainder = checked(
                    remainder + share - amount);
                if (remainder > 0)
                {
                    remainder -= AddShare(member, type, 1);
                }
            }

            foreach (var member in party.Members)
            {
                if (remainder <= 0)
                {
                    break;
                }

                var taken = AddShare(member, type, remainder);
                remainder -= taken;
            }

            result = result.With(type, remainder);
        }

        return result;
    }

    public bool Trade(
        Character giver,
        Character receiver,
        CoinType type,
        long amount)
    {
        ArgumentNullException.ThrowIfNull(giver);
        ArgumentNullException.ThrowIfNull(receiver);
        ValidateAmount(amount);
        if (giver.Money[type] < amount)
        {
            return false;
        }

        if (FreeCapacity(receiver) < amount)
        {
            return false;
        }

        AddShare(receiver, type, amount);
        giver.Money = giver.Money.With(
            type,
            giver.Money[type] - amount);
        giver.Runtime.Encumbrance = RemoveWeight(
            giver.Runtime.Encumbrance,
            amount);
        return true;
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
        ValidateAmount(amount);
        if (character.Money[type] < amount)
        {
            return new(false, 0, pool);
        }

        character.Money = character.Money.With(
            type,
            character.Money[type] - amount);
        character.Runtime.Encumbrance = RemoveWeight(
            character.Runtime.Encumbrance,
            amount);
        if (retainInPool)
        {
            pool = pool.With(
                type,
                checked(pool[type] + amount));
        }

        return new(true, amount, pool);
    }

    public MoneyTransferResult Take(
        Character character,
        CoinType type,
        long requested,
        Money pool)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(pool);
        ValidateAmount(requested);
        if (FreeCapacity(character) < requested)
        {
            return new(false, 0, pool);
        }

        var amount = Math.Min(requested, pool[type]);
        character.Money = character.Money.With(
            type,
            checked(character.Money[type] + amount));
        character.Runtime.Encumbrance = checked(
            (ushort)(character.Runtime.Encumbrance + amount));
        return new(
            true,
            amount,
            pool.With(type, pool[type] - amount));
    }

    public MoneyTransferResult GiveSteel(
        Character character,
        long amount,
        Money pool)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(pool);
        ValidateAmount(amount);
        var freeCapacity = Math.Max(0, FreeCapacity(character));
        var takable = Math.Min(amount, freeCapacity);

        character.Money = character.Money.With(
            CoinType.Steel,
            checked(character.Money.Steel + takable));
        character.Runtime.Encumbrance = checked(
            (ushort)(character.Runtime.Encumbrance + takable));
        var overflow = amount - takable;
        return new(
            true,
            takable,
            overflow == 0
                ? pool
                : pool.With(
                    CoinType.Steel,
                    checked(pool.Steel + overflow)));
    }

    private long AddShare(
        Character member,
        CoinType type,
        long amount)
    {
        var taken = Math.Min(
            amount,
            Math.Max(0, FreeCapacity(member)));
        if (taken == 0)
        {
            return 0;
        }

        member.Money = member.Money.With(
            type,
            checked(member.Money[type] + taken));
        member.Runtime.Encumbrance = checked(
            (ushort)(member.Runtime.Encumbrance + taken));
        return taken;
    }

    private long FreeCapacity(Character member)
    {
        var capacity = carryingCapacity(member);
        ArgumentOutOfRangeException.ThrowIfNegative(capacity);
        return capacity - member.Runtime.Encumbrance;
    }

    private static bool IsPooler(Character character) =>
        character.Identity.Npc is 0 or 0xB3;

    private static ushort RemoveWeight(
        ushort current,
        long amount)
    {
        if (amount > current)
        {
            throw new InvalidOperationException(
                "Coin weight exceeds the character's encumbrance.");
        }

        return checked((ushort)(current - amount));
    }

    private static Money Add(Money left, Money right) =>
        new(
            checked(left.Silver + right.Silver),
            checked(left.Copper + right.Copper),
            checked(left.Bronze + right.Bronze),
            checked(left.Platinum + right.Platinum),
            checked(left.Steel + right.Steel),
            checked(left.Gems + right.Gems),
            checked(left.Jewelry + right.Jewelry));

    private static void ValidateAmount(long amount) =>
        ArgumentOutOfRangeException.ThrowIfNegative(amount);
}
