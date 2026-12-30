namespace ModernGoldBox.Core.Treasure;

/// <summary>
/// One party member as the money rules see it: the NPC value, what it can carry, what it carries, and its coins. A game implements this over
/// its own character type. Coin types are indexes in the game's own order; the share loop runs from the last down to the first, as the
/// Pascal sources do (from jewelry down).
/// </summary>
public interface IMoneyHolder
{
    /// <summary>The NPC value (0 for a player character, $B3 for an animated one, $80 and up for non-player creatures).</summary>
    byte Npc { get; }

    /// <summary>money.pas:CarryingCapacity: the weight allowance plus 1500.</summary>
    long CarryingCapacity { get; }

    /// <summary>The encumbrance, coins included. One coin weighs one unit.</summary>
    long Encumbrance { get; set; }

    long Coins(int type);

    void SetCoins(int type, long count);
}

/// <summary>
/// The money rules every game shares (CoK and DKK <c>money.pas</c>: CheckOverload, GiveSteel, TradeMoney, PoolMoney, CountPoolers,
/// ShareMoney, DropMoney, TakeMoney; Pool of Radiance's OVL21.PAS:79-375, where it differs: see its holder). The pool is a <c>long[]</c> over the same coin type indexes as the holders.
/// </summary>
/// <remarks>
/// PORT DEFECT (fix): the source keeps pool money, shares and the take amount in 16-bit Words (and TakeMoney reads only the low word of the
/// pool). Counts here are 64-bit, so nothing wraps. User decision 2026-12-23 ("build the shared money rules without the defects").
/// </remarks>
public static class PartyMoneyRules
{
    public const byte AnimatedPlayer = 0xB3;
    public const byte NonPlayer = 0x80;

    /// <summary>NPC value 0 or $B3: the members whose money is pooled and who count in <see cref="CountPoolers"/>.</summary>
    public static bool Pools(IMoneyHolder who) => who.Npc == 0 || who.Npc == AnimatedPlayer;

    /// <summary>CheckOverload: true when the weight would overload; <paramref name="takable"/> is what fits then (0 when already over).</summary>
    public static bool CheckOverload(IMoneyHolder who, long weight, out long takable)
    {
        var capacity = who.CarryingCapacity;
        if (who.Encumbrance + weight > capacity)
        {
            takable = who.Encumbrance > capacity ? 0 : capacity - who.Encumbrance;
            return true;
        }

        takable = 0;
        return false;
    }

    private static void Add(IMoneyHolder who, int type, long count)
    {
        who.SetCoins(type, who.Coins(type) + count);
        who.Encumbrance += count;
    }

    /// <summary>GiveSteel (PoR GivePlatinum): coins for a character; what it cannot carry goes into the pool. True when some did.</summary>
    public static bool Give(IMoneyHolder who, long[] pool, int type, long amount)
    {
        if (CheckOverload(who, amount, out var takable))
        {
            Add(who, type, takable);
            pool[type] += amount - takable;
            return true;
        }

        Add(who, type, amount);
        return false;
    }

    /// <summary>TradeMoney: coins and their weight from one character to another if the receiver can carry them; false (overloaded) if not.</summary>
    public static bool Trade(IMoneyHolder giver, IMoneyHolder receiver, int type, long amount)
    {
        if (receiver.Encumbrance + amount > receiver.CarryingCapacity)
        {
            return false;
        }

        giver.SetCoins(type, giver.Coins(type) - amount);
        giver.Encumbrance -= amount;
        Add(receiver, type, amount);
        return true;
    }

    /// <summary>PoolMoney: every pooler's coins of the types in <paramref name="types"/> go into the pool and their weight comes off.</summary>
    public static void Pool(IEnumerable<IMoneyHolder> party, long[] pool, IReadOnlyList<int> types)
    {
        foreach (var who in party.Where(Pools))
        {
            foreach (var type in types)
            {
                var coins = who.Coins(type);
                pool[type] += coins;
                who.Encumbrance -= coins;
                who.SetCoins(type, 0);
            }
        }
    }

    /// <summary>CountPoolers: members and animated creatures (NPC 0 or $B3).</summary>
    public static int CountPoolers(IEnumerable<IMoneyHolder> party) => party.Count(Pools);

    /// <summary>
    /// ShareMoney: each member with an NPC value below $80 takes an equal share of every type if it fits (and one coin of the remainder),
    /// else what fits; then the remainder goes to members in list order as far as they can carry. What is left stays in the pool.
    /// </summary>
    /// <returns>True when money is left in the pool (<c>treasureActive</c>).</returns>
    // PORT DEFECT (fix): money.pas (CoK 316-385, DKK 235-304) divide by CountPoolers, which counts animated members ($B3) the first pass
    // skips (it pays NPC values below $80), so a party with an animated member left coins in the pool. The divisor here is the number of
    // members the first pass pays. User decision 2026-12-23.
    // PORT DEFECT (fix): the second pass reads capacity - encumbrance as a Word (CoK 346, DKK 284-296), which wraps for a character over
    // capacity, so that character was given the whole remainder; here an over-capacity character takes nothing.
    // SOURCE DEFECT (C# requirement): the source divides by zero when nobody is paid; here the whole pool is the remainder and goes to members in list order, as the old port did.
    public static bool Share(IReadOnlyList<IMoneyHolder> party, long[] pool, IReadOnlyList<int> types)
    {
        var payees = party.Count(who => who.Npc < NonPlayer);
        var share = new long[pool.Length];
        var remainder = new long[pool.Length];
        foreach (var type in types)
        {
            share[type] = payees == 0 ? 0 : pool[type] / payees;
            remainder[type] = payees == 0 ? pool[type] : pool[type] % payees;
        }

        var descending = types.OrderByDescending(type => type).ToList();
        foreach (var who in party.Where(who => who.Npc < NonPlayer))
        {
            foreach (var type in descending)
            {
                if (!CheckOverload(who, share[type], out var takable))
                {
                    Add(who, type, share[type]);
                    if (remainder[type] > 0 && !CheckOverload(who, 1, out _))
                    {
                        Add(who, type, 1);
                        remainder[type]--;
                    }
                }
                else
                {
                    Add(who, type, takable);
                    remainder[type] += share[type] - takable;
                }
            }
        }

        foreach (var type in descending)
        {
            foreach (var who in party)
            {
                if (remainder[type] == 0)
                {
                    break;
                }

                var takable = who.CarryingCapacity - who.Encumbrance;
                if (takable > 0)
                {
                    var given = Math.Min(remainder[type], takable);
                    Add(who, type, given);
                    remainder[type] -= given;
                }
            }
        }

        var left = false;
        foreach (var type in types)
        {
            pool[type] = remainder[type];
            left |= remainder[type] != 0;
        }

        return left;
    }

    /// <summary>DropMoney: coins off a character; into the pool when <paramref name="intoPool"/>, else lost.</summary>
    public static void Drop(IMoneyHolder who, long[] pool, int type, long amount, bool intoPool)
    {
        who.SetCoins(type, who.Coins(type) - amount);
        who.Encumbrance -= amount;
        if (intoPool)
        {
            pool[type] += amount;
        }
    }

    /// <summary>TakeMoney: pool money to a character, at most what the pool holds. False (overloaded) when that would overload it; the amount taken is returned.</summary>
    // PORT DEFECT (fix): money.pas:401-416 (CoK), 321-335 (DKK) test the overload with the amount asked for before cutting it down to what
    // the pool holds, so asking for more than the pool refused a take that would fit. The amount is cut first. User decision 2026-12-23.
    public static bool Take(IMoneyHolder who, long[] pool, int type, long requested, out long taken)
    {
        taken = Math.Min(requested, pool[type]);
        if (CheckOverload(who, taken, out _))
        {
            taken = 0;
            return false;
        }

        pool[type] -= taken;
        Add(who, type, taken);
        return true;
    }
}
