using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Treasure;
using ModernGoldBox.Core;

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


    /// <summary>The coins of a type (0 steel, 1 gems, 2 jewelry; the source's 4, 5 and 6 less 4).</summary>
    public static ushort CoinsOf(DeathKnightsCharacter character, int type) => type switch
    {
        Steel => character.Money.Steel,
        Gems => character.Money.Gems,
        _ => character.Money.Jewelry,
    };

    public static DeathKnightsCharacter WithCoins(DeathKnightsCharacter character, int type, ushort count)
    {
        var copy = character.Clone();
        copy.Money = type switch
        {
            Steel => character.Money.With(_w => { _w.Steel = count; }),
            Gems => character.Money.With(_w => { _w.Gems = count; }),
            _ => character.Money.With(_w => { _w.Jewelry = count; }),
        };
        return copy;
    }

    /// <summary>money.pas:CarryingCapacity (78): the weight allowance plus 1500.</summary>
    public static ushort CarryingCapacity(DeathKnightsCharacter character) =>
        unchecked((ushort)(CharacterMovement.WeightAllowance(character) + 1500));

    /// <summary>
    /// Sets the coins of a type in place.
    /// </summary>
    public static void SetCoins(DeathKnightsCharacter character, int type, ushort count)
    {
        switch (type)
        {
            case Steel:
                character.Money.Steel = count;
                break;
            case Gems:
                character.Money.Gems = count;
                break;
            default:
                character.Money.Jewelry = count;
                break;
        }
    }

    /// <summary>The shared money rules (<see cref="PartyMoneyRules"/>) over a DKK character, changed in place.</summary>
    private sealed class Holder(DeathKnightsCharacter character) : IMoneyHolder
    {
        public byte Npc => character.Identity.Npc;

        public long CarryingCapacity => MoneyRules.CarryingCapacity(character);

        public long Encumbrance
        {
            get => character.Encumbrance;
            set => character.Encumbrance = unchecked((ushort)value);
        }

        public long Coins(int type) => CoinsOf(character, type);

        public void SetCoins(int type, long count) => MoneyRules.SetCoins(character, type, unchecked((ushort)count));
    }

    private static readonly int[] Types = [Steel, Gems, Jewelry];

    /// <summary>money.pas:CheckOverload (99-): true when the weight would overload; <paramref name="takable"/> is what fits then.</summary>
    public static bool CheckOverload(DeathKnightsCharacter character, ushort weight, out ushort takable)
    {
        var overloaded = PartyMoneyRules.CheckOverload(new Holder(character), weight, out var fits);
        takable = (ushort)fits;
        return overloaded;
    }

    /// <summary>money.pas:GiveSteel (118-): steel for a character; what it cannot carry goes into the pool. True when some did.</summary>
    // The overload message, the pause and the key flush are the screen's when this returns true (CampMoneyMenu, CampLootTake).
    public static bool GiveSteel(DeathKnightsCharacter character, MoneyPool pool, ushort amount)
    {
        return PartyMoneyRules.GiveSteel(new Holder(character), pool.Coins, Steel, amount);
    }

    /// <summary>money.pas:TradeMoney (183-): coins and their weight from one character to another if the receiver can carry them; false (overloaded) if not.</summary>
    // The "Overloaded" message, the pause and the key flush are the screen's when this returns false (CampMoneyMenu, CampLootTake).
    public static bool TradeMoney(DeathKnightsCharacter giver, DeathKnightsCharacter receiver, ushort amount, int type)
    {
        return PartyMoneyRules.Trade(new Holder(giver), new Holder(receiver), type, amount);
    }

    /// <summary>money.pas:PoolMoney (197-): the party's money (and the animated's) goes into the pool, its weight off.</summary>
    public static void PoolMoney(IList<DeathKnightsCharacter> party, MoneyPool pool)
    {
        pool.TreasureActive = true;
        PartyMoneyRules.Pool(party.Select(c => new Holder(c)), pool.Coins, Types);
    }

    /// <summary>money.pas:CountPoolers (220-): party members and animated creatures (NPC 0 or $B3).</summary>
    public static byte CountPoolers(IEnumerable<DeathKnightsCharacter> party) => (byte)PartyMoneyRules.CountPoolers(party.Select(c => new Holder(c)));

    /// <summary>money.pas:ShareMoney (235-): divides the pool, a share each and a coin of the remainder while they fit, then the rest in list order.</summary>
    // PORT DEFECT (fix): money.pas:235-304 divide by CountPoolers, which counts animated members ($B3) the first pass skips; the divisor is
    // the members paid (NPC below $80). The second pass (284-296) read capacity - encumbrance as a Word, which wrapped for a character over
    // capacity; such a character takes nothing. User decision 2026-12-23; see PartyMoneyRules.Share.
    // SOURCE DEFECT (C# requirement): money.pas:255-258 divide by zero when nobody is paid; the pool is then left as it is.
    public static void ShareMoney(IList<DeathKnightsCharacter> party, MoneyPool pool)
    {
        pool.TreasureActive = PartyMoneyRules.Share([.. party.Select(c => new Holder(c))], pool.Coins, Types);
    }

    /// <summary>money.pas:DropMoney (306-): coins off a character; in the loot screen, a shop or temple and the vault they go into the pool, elsewhere they are lost.</summary>
    public static void DropMoney(DeathKnightsCharacter character, MoneyPool pool, ushort amount, int type, bool intoPool)
    {
        PartyMoneyRules.Drop(new Holder(character), pool.Coins, type, amount, intoPool);
    }

    /// <summary>money.pas:TakeMoney (321-): pool money to a character, at most what the pool holds; false (overloaded) when that would overload it.</summary>
    // The "Overloaded" message, the pause and the key flush are the screen's when this returns false (CampMoneyMenu, CampLootTake).
    // PORT DEFECT (fix): money.pas:324-333 test the overload with the amount asked for, before it is cut down to what the pool holds, and
    // read only the low word of the pool; the amount is cut first and the pool is read whole. User decision 2026-12-23.
    public static bool TakeMoney(DeathKnightsCharacter character, MoneyPool pool, ushort amount, int type)
    {
        return PartyMoneyRules.Take(new Holder(character), pool.Coins, type, amount, out _);
    }

    /// <summary>The loop at the end of money.pas:TakeMoneyMenu (359-): treasureActive from what the pool still holds; true when the menu is done.</summary>
    // The take menu itself (the coin types and the "how many" prompt) is CampTownMenu's screen over NumberInput.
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
    public static void TakeAppraisedCoin(DeathKnightsCharacter character, bool gem) =>
        character.Money = gem ? character.Money.With(_w => { _w.Gems = (ushort)(character.Money.Gems - 1); })
            : character.Money.With(_w => { _w.Jewelry = (ushort)(character.Money.Jewelry - 1); });

    /// <summary>Whether the Keep choice is offered: the character can carry one more and has fewer than 16 items.</summary>
    public static bool MayKeepAppraised(DeathKnightsCharacter character) =>
        !CheckOverload(character, 1, out _) && character.ItemCount < 16;

    /// <summary>
    /// money.pas:AppraiseMenu (438-): the appraised stone is kept as an item (type 47, weight 1, name 122 for a gem, 123 for a jewel) when
    /// <paramref name="keep"/> and the character may keep it, else sold for its value in steel (GiveSteel). True when steel overflowed to the pool.
    /// </summary>
    // SOURCE DEFECT: money.pas:517-536 and 566-585 link a kept stone to the end of the item list without counting it (ItemCount) or adding
    // its weight; ported as it is.
    // PORT DEFECT (fix): the same lines lose the stone when the character has no items (the source assigns the local `item`); the stone is
    // kept. User decision 2026-12-23. The full-pool check (M-D5) is MayKeepAppraised.
    // The Sell or Keep menu and the screen text are CampAppraise's. Unimplemented: CharHlp.RecalcStats afterwards.
    public static bool ResolveAppraised(DeathKnightsCharacter character, MoneyPool pool, bool gem, ushort value, bool keep)
    {
        if (keep && MayKeepAppraised(character))
        {
            var stone = new Item("", 47, [0, 0, (byte)(gem ? 122 : 123)], 0, 0, false, 0, false, 1, 0, value, 0, 0, 0, null);
            character.Items = [.. character.Items, stone];

            return false;
        }

        return GiveSteel(character, pool, value);
    }
}
