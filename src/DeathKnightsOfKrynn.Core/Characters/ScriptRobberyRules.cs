namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>eclmenu.pas (DKK): the script commands that take a character's money and items, and two small menu helpers.</summary>
public static class ScriptRobberyRules
{
    /// <summary>eclmenu.pas:RobMoney (852): keeps a fraction of the steel, gems and jewelry, truncated.</summary>
    public static DeathKnightsCharacter RobMoney(DeathKnightsCharacter character, double fraction) => character with
    {
        Money = new(
            (ushort)Math.Truncate(character.Money.Steel * fraction),
            (ushort)Math.Truncate(character.Money.Gems * fraction),
            (ushort)Math.Truncate(character.Money.Jewelry * fraction)),
    };

    /// <summary>
    /// eclmenu.pas:RobItems (859): takes each item with a chance in percent, unreadying an equipped one first. An item heavier than 255
    /// lowers the chance by 90 and one heavier than 24 by 50, to no less than 0.
    /// </summary>
    /// <param name="roll">FxEngine.RollDice(1, 100).</param>
    /// <param name="unready">ViewChar.ToggleReadyItem; returns the character with the item unreadied.</param>
    // SOURCE DEFECT: eclmenu.pas:867-873 lower `chance` itself, so the reduction carries over to every item after a heavy one.
    // PORT DEFECT: CharHlp.RemoveItem (charhlp.pas:957-977) only unlinks the item; the item count and the weight are left as the source
    // leaves them, so the caller's RecalcStats settles them.
    public static DeathKnightsCharacter RobItems(DeathKnightsCharacter character, byte chance, Func<int> roll, Func<DeathKnightsCharacter, Item, DeathKnightsCharacter> unready)
    {
        var position = 0;
        var remaining = character.Items.Count;
        for (var n = 0; n < remaining; n++)
        {
            var item = character.Items[position];
            if (item.Weight > 255)
            {
                chance = chance > 90 ? (byte)(chance - 90) : (byte)0;
            }
            else if (item.Weight > 24)
            {
                chance = chance > 50 ? (byte)(chance - 50) : (byte)0;
            }
            if (roll() <= chance)
            {
                if (item.Equipped)
                {
                    character = unready(character, item);
                }
                var items = character.Items.ToList();
                items.RemoveAt(position);
                character = character with { Items = items };
            }
            else
            {
                position++;
            }
        }
        return character;
    }

    /// <summary>eclmenu.pas:PartyIndexOf (393): the position in the party list, or the party's length when absent.</summary>
    public static byte PartyIndexOf<T>(IReadOnlyList<T> party, T member) where T : class
    {
        for (var i = 0; i < party.Count; i++)
        {
            if (ReferenceEquals(party[i], member))
            {
                return (byte)i;
            }
        }
        return (byte)party.Count;
    }

    /// <summary>
    /// eclmenu.pas:MenuToOptions (744): lower-cases the digits and capitals of a menu, and for each '~' removes it and capitalises the next
    /// letter, which becomes a shortcut.
    /// </summary>
    // SOURCE DEFECT: eclmenu.pas:750-751 add 32 to a digit as well as a capital, so a digit becomes another character (5 becomes U).
    // SOURCE DEFECT (C# requirement): eclmenu.pas:748-757 loop to the original length while deleting characters, and a trailing '~' then
    // reads past the string; here a trailing '~' is only removed.
    public static (string Menu, string Options, byte ShortcutCount) MenuToOptions(string menu)
    {
        var chars = new List<char>(menu);
        var options = new System.Text.StringBuilder();
        byte count = 0;
        for (var i = 0; i < chars.Count; i++)
        {
            if (chars[i] is >= '0' and <= '9' or >= 'A' and <= 'Z')
            {
                chars[i] = (char)(chars[i] + 32);
            }
            if (chars[i] == '~')
            {
                chars.RemoveAt(i);
                if (i < chars.Count)
                {
                    chars[i] = char.ToUpperInvariant(chars[i]);
                    options.Append(chars[i]);
                    count++;
                }
            }
        }
        return (new string(chars.ToArray()), options.ToString(), count);
    }
}
