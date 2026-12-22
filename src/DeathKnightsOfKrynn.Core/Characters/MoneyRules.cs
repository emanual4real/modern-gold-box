using ModernGoldBox.Engine;

namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>GDVars.pooledMoney[4..6] and GDVars.treasureActive: the coins on the ground, indexed 0 steel, 1 gems, 2 jewelry.</summary>
public sealed class MoneyPool
{
    public long[] Coins { get; } = new long[3];

    /// <summary>GDVars.treasureActive: the pool holds money.</summary>
    public bool TreasureActive { get; set; }
}

/// <summary>The data of a keyed number prompt (money.pas:InputNumberMax, 134-181); the screen echoes what <see cref="Text"/> holds.</summary>
public sealed class NumberInput(ushort maximum)
{
    private readonly string maxText = maximum.ToString();

    /// <summary>The digits shown so far.</summary>
    public string Text { get; private set; } = "";

    /// <summary>True once Enter or Escape ended the input.</summary>
    public bool Done { get; private set; }

    /// <summary>The number, or 0 on Escape.</summary>
    public ushort Result { get; private set; }

    /// <summary>One key: a digit adds (a number above the maximum becomes the maximum), backspace takes one off, Enter or Escape ends.</summary>
    // PORT DEFECT: money.pas:134-181 backspace blanks the column after the last digit, so the digit taken off stays on screen; the screen
    // redraws the text (the intent), as the player has no use for the stale digit.
    public void Press(char key)
    {
        if (Done)
        {
            return;
        }

        if (key is >= '0' and <= '9')
        {
            Text += key;
            if (long.Parse(Text.TrimStart('0').Length == 0 ? "0" : Text.TrimStart('0')) > maximum)
            {
                Text = maxText;
            }
        }
        else if (key == '\b')
        {
            if (Text.Length > 0)
            {
                Text = Text[..^1];
            }
        }
        else if (key is '\r' or '\n' or '\u001b')
        {
            Done = true;
            Result = key == '\u001b' || Text.Length == 0 ? (ushort)0 : ushort.Parse(Text.TrimStart('0').Length == 0 ? "0" : Text.TrimStart('0'));
        }
    }
}

/// <summary>money.pas (DKK): steel, gems and jewelry (coins 4, 5 and 6): carrying, the pool, trading, dropping and appraising. One coin weighs one unit.</summary>
public static class MoneyRules
{
    public const int Steel = 0;
    public const int Gems = 1;
    public const int Jewelry = 2;

    private const byte AnimatedPlayer = 0xB3;
    private const byte NonPlayer = 0x80;

    /// <summary>The coins of a type (0 steel, 1 gems, 2 jewelry; the source's 4, 5 and 6 less 4).</summary>
    public static ushort CoinsOf(DeathKnightsCharacter character, int type) => type switch
    {
        Steel => character.Money.Steel,
        Gems => character.Money.Gems,
        _ => character.Money.Jewelry,
    };

    public static DeathKnightsCharacter WithCoins(DeathKnightsCharacter character, int type, ushort count) => character with
    {
        Money = type switch
        {
            Steel => character.Money with { Steel = count },
            Gems => character.Money with { Gems = count },
            _ => character.Money with { Jewelry = count },
        },
    };

    /// <summary>money.pas:CarryingCapacity (78): the weight allowance plus 1500.</summary>
    public static ushort CarryingCapacity(DeathKnightsCharacter character) =>
        unchecked((ushort)(CharacterMovement.WeightAllowance(character) + 1500));

    private static DeathKnightsCharacter AddWeight(DeathKnightsCharacter character, int weight) =>
        character with { Encumbrance = unchecked((ushort)(character.Encumbrance + weight)) };

    private static DeathKnightsCharacter RemoveWeight(DeathKnightsCharacter character, int weight) =>
        character with { Encumbrance = unchecked((ushort)(character.Encumbrance - weight)) };

    /// <summary>money.pas:CheckOverload (99-): true when the weight would overload; <paramref name="takable"/> is what fits then.</summary>
    public static bool CheckOverload(DeathKnightsCharacter character, ushort weight, out ushort takable)
    {
        var capacity = CarryingCapacity(character);
        if (unchecked((ushort)(character.Encumbrance + weight)) > capacity)
        {
            takable = character.Encumbrance > capacity ? (ushort)0 : (ushort)(capacity - character.Encumbrance);
            return true;
        }

        takable = 0;
        return false;
    }

    /// <summary>money.pas:GiveSteel (118-): steel for a character; what it cannot carry goes into the pool. True when some did.</summary>
    // Unimplemented: the overload message, the pause and the key flush (a screen does them when this returns true).
    public static bool GiveSteel(ref DeathKnightsCharacter character, MoneyPool pool, ushort amount)
    {
        if (CheckOverload(character, amount, out var takable))
        {
            character = AddWeight(WithCoins(character, Steel, unchecked((ushort)(character.Money.Steel + takable))), takable);
            pool.Coins[Steel] = unchecked((ushort)(amount + pool.Coins[Steel] - takable));
            return true;
        }

        character = AddWeight(WithCoins(character, Steel, unchecked((ushort)(character.Money.Steel + amount))), amount);
        return false;
    }

    /// <summary>money.pas:TradeMoney (183-): coins and their weight from one character to another if the receiver can carry them; false (overloaded) if not.</summary>
    // Unimplemented: the "Overloaded" message, the pause and the key flush when this returns false.
    public static bool TradeMoney(ref DeathKnightsCharacter giver, ref DeathKnightsCharacter receiver, ushort amount, int type)
    {
        if (unchecked((ushort)(receiver.Encumbrance + amount)) > CarryingCapacity(receiver))
        {
            return false;
        }

        giver = RemoveWeight(WithCoins(giver, type, unchecked((ushort)(CoinsOf(giver, type) - amount))), amount);
        receiver = AddWeight(WithCoins(receiver, type, unchecked((ushort)(CoinsOf(receiver, type) + amount))), amount);
        return true;
    }

    private static bool Pools(DeathKnightsCharacter character) => character.Identity.Npc == 0 || character.Identity.Npc == AnimatedPlayer;

    /// <summary>money.pas:PoolMoney (197-): the party's money (and the animated's) goes into the pool, its weight off.</summary>
    public static void PoolMoney(IList<DeathKnightsCharacter> party, MoneyPool pool)
    {
        pool.TreasureActive = true;
        for (var i = 0; i < party.Count; i++)
        {
            var character = party[i];
            if (!Pools(character))
            {
                continue;
            }

            for (var type = Steel; type <= Jewelry; type++)
            {
                var coins = CoinsOf(character, type);
                pool.Coins[type] = unchecked((ushort)(coins + pool.Coins[type]));
                character = RemoveWeight(character, coins);
            }

            party[i] = character with { Money = new Money(0, 0, 0) };
        }
    }

    /// <summary>money.pas:CountPoolers (220-): party members and animated creatures (NPC 0 or $B3).</summary>
    public static byte CountPoolers(IEnumerable<DeathKnightsCharacter> party) => (byte)party.Count(Pools);

    /// <summary>money.pas:ShareMoney (235-): divides the pool, a share each and a coin of the remainder while they fit, then the rest in list order.</summary>
    // SOURCE DEFECT: money.pas:235-304 divide by CountPoolers, which counts animated members ($B3) the first pass skips, and not NPC
    // values 1 to $7F, which it pays; ported as it is.
    // SOURCE DEFECT: money.pas:284-296 the second pass reads capacity - encumbrance as a Word, which wraps to a huge number for a
    // character over capacity, so that character is given the whole remainder; ported as it is (Word arithmetic).
    // SOURCE DEFECT (C# requirement): money.pas:255-258 divide by CountPoolers, which is 0 when no member has NPC value 0 or $B3 (a run-time
    // error); here the shares are 0 and the pool is the remainder.
    public static void ShareMoney(IList<DeathKnightsCharacter> party, MoneyPool pool)
    {
        var poolers = CountPoolers(party);
        var share = new ushort[3];
        var remainder = new ushort[3];
        for (var type = Steel; type <= Jewelry; type++)
        {
            var held = (ushort)pool.Coins[type];
            if (held > 0)
            {
                share[type] = poolers == 0 ? (ushort)0 : (ushort)(held / poolers);
                remainder[type] = poolers == 0 ? held : (ushort)(held % poolers);
            }
        }

        for (var i = 0; i < party.Count; i++)
        {
            var character = party[i];
            if (character.Identity.Npc >= NonPlayer)
            {
                continue;
            }

            for (var type = Jewelry; type >= Steel; type--)
            {
                if (!CheckOverload(character, share[type], out var takable))
                {
                    character = AddWeight(WithCoins(character, type, unchecked((ushort)(share[type] + CoinsOf(character, type)))), share[type]);
                    if (remainder[type] > 0 && !CheckOverload(character, 1, out _))
                    {
                        character = AddWeight(WithCoins(character, type, unchecked((ushort)(CoinsOf(character, type) + 1))), 1);
                        remainder[type]--;
                    }
                }
                else
                {
                    character = AddWeight(WithCoins(character, type, unchecked((ushort)(CoinsOf(character, type) + takable))), takable);
                    remainder[type] = unchecked((ushort)(remainder[type] + share[type] - takable));
                }
            }

            party[i] = character;
        }

        for (var type = Jewelry; type >= Steel; type--)
        {
            if (remainder[type] == 0)
            {
                continue;
            }

            for (var i = 0; i < party.Count; i++)
            {
                var character = party[i];
                var takable = unchecked((ushort)(CarryingCapacity(character) - character.Encumbrance));
                if (takable > 0)
                {
                    var given = remainder[type] > takable ? takable : remainder[type];
                    character = AddWeight(WithCoins(character, type, unchecked((ushort)(CoinsOf(character, type) + given))), given);
                    remainder[type] = (ushort)(remainder[type] - given);
                    party[i] = character;
                }
            }
        }

        pool.TreasureActive = false;
        for (var type = Steel; type <= Jewelry; type++)
        {
            pool.Coins[type] = remainder[type];
            if (remainder[type] != 0)
            {
                pool.TreasureActive = true;
            }
        }
    }

    /// <summary>money.pas:DropMoney (306-): coins off a character; in the loot screen, a shop or temple and the vault they go into the pool, elsewhere they are lost.</summary>
    public static void DropMoney(ref DeathKnightsCharacter character, MoneyPool pool, ushort amount, int type, bool intoPool)
    {
        character = RemoveWeight(WithCoins(character, type, unchecked((ushort)(CoinsOf(character, type) - amount))), amount);
        if (intoPool)
        {
            pool.Coins[type] = unchecked((ushort)(pool.Coins[type] + amount));
        }
    }

    /// <summary>money.pas:TakeMoney (321-): pool money to a character, at most what the pool holds; false (overloaded) when the amount asked for would overload it.</summary>
    // Unimplemented: the "Overloaded" message, the pause and the key flush when this returns false.
    // SOURCE DEFECT: money.pas:324-333 test the overload with the amount asked for, before it is cut down to what the pool holds; ported as it is.
    public static bool TakeMoney(ref DeathKnightsCharacter character, MoneyPool pool, ushort amount, int type)
    {
        if (CheckOverload(character, amount, out _))
        {
            return false;
        }

        if (amount > pool.Coins[type])
        {
            amount = (ushort)pool.Coins[type];
        }

        pool.Coins[type] -= amount;
        character = AddWeight(WithCoins(character, type, unchecked((ushort)(CoinsOf(character, type) + amount))), amount);
        return true;
    }

    /// <summary>The loop at the end of money.pas:TakeMoneyMenu (359-): treasureActive from what the pool still holds; true when the menu is done.</summary>
    // Unimplemented: the take menu itself (list of coin types, the "how many" prompt) is a screen over NumberInput.
    public static bool RefreshTreasureActive(MoneyPool pool)
    {
        pool.TreasureActive = pool.Coins.Any(c => c > 0);
        return !pool.TreasureActive;
    }

    /// <summary>money.pas:ParseMoneyType (337-): G gems, S steel, J jewelry from the first letter after spaces; null for any other.</summary>
    // SOURCE DEFECT: money.pas:337-357 leave the result unset for any other letter; null here.
    public static int? ParseMoneyType(string source) => source.TrimStart(' ').FirstOrDefault() switch
    {
        'G' => Gems,
        'S' => Steel,
        'J' => Jewelry,
        _ => null,
    };

    /// <summary>money.pas:DetermineTreasure (426-): whether the pool holds coins, and whether there are treasure items.</summary>
    public static (bool Coins, bool Items) DetermineTreasure(MoneyPool pool, bool treasureItems) =>
        (pool.Coins.Any(c => c != 0), treasureItems);

    /// <summary>money.pas:AppraiseMenu (438-): a gem's value from a d100.</summary>
    public static ushort GemValue(int roll) => roll switch
    {
        <= 25 => 5,
        <= 50 => 25,
        <= 70 => 50,
        <= 90 => 250,
        <= 99 => 500,
        _ => 2500,
    };

    /// <summary>money.pas:AppraiseMenu (438-): a jewel's value from a d100 and Random(n).</summary>
    public static ushort JewelValue(int roll, IRandom random)
    {
        var (spread, bonus) = roll switch
        {
            <= 10 => (450, 50),
            <= 20 => (500, 100),
            <= 40 => (750, 150),
            <= 50 => (1250, 250),
            <= 70 => (2500, 500),
            <= 90 => (3000, 1000),
            _ => (5000, 1000),
        };
        return (ushort)(random.Next(0, spread - 1) + bonus);
    }

    /// <summary>The check at the top of the appraisal: nothing to appraise when no gem and no jewel is held (the "no gems" message).</summary>
    public static bool CanAppraise(DeathKnightsCharacter character) => character.Money.Gems != 0 || character.Money.Jewelry != 0;

    /// <summary>One coin comes out of the character's gems or jewelry (the source decrements it before the value is rolled).</summary>
    public static DeathKnightsCharacter TakeAppraisedCoin(DeathKnightsCharacter character, bool gem) =>
        gem ? character with { Money = character.Money with { Gems = (ushort)(character.Money.Gems - 1) } }
            : character with { Money = character.Money with { Jewelry = (ushort)(character.Money.Jewelry - 1) } };

    /// <summary>Whether the Keep choice is offered: the character can carry one more and has fewer than 16 items.</summary>
    public static bool MayKeepAppraised(DeathKnightsCharacter character) =>
        !CheckOverload(character, 1, out _) && character.ItemCount < 16;

    /// <summary>
    /// money.pas:AppraiseMenu (438-): the appraised stone is kept as an item (type 47, weight 1, name 122 for a gem, 123 for a jewel) when
    /// <paramref name="keep"/> and the character may keep it, else sold for its value in steel (GiveSteel). True when steel overflowed to the pool.
    /// </summary>
    // SOURCE DEFECT: money.pas:517-536 and 566-585 link a kept stone to the end of the item list without counting it (ItemCount) or adding
    // its weight; ported as it is. When the character has no items the stone is lost (the source assigns the local `item`).
    // Unimplemented: the menus (Sell or Keep, and Appraise's own), the screen text and CharHlp.RecalcStats afterwards.
    public static bool ResolveAppraised(ref DeathKnightsCharacter character, MoneyPool pool, bool gem, ushort value, bool keep)
    {
        if (keep && MayKeepAppraised(character))
        {
            if (character.Items.Count > 0)
            {
                var stone = new Item("", 47, [0, 0, (byte)(gem ? 122 : 123)], 0, 0, false, 0, false, 1, 0, value, 0, 0, 0, null);
                character = character with { Items = [.. character.Items, stone] };
            }

            return false;
        }

        return GiveSteel(ref character, pool, value);
    }
}
