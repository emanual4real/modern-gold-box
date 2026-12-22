using DeathKnightsOfKrynn.Core.Items;

namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>daxio.pas (DKK): the cleaning of a name into a DOS file name.</summary>
public static class FileNames
{
    /// <summary>gdconsts.pas:invalidFileChars (351).</summary>
    public static readonly string[] InvalidChars = [" ", ".", "*", ",", "?", "/", "\\", ":", ";", "|"];

    /// <summary>
    /// daxio.pas:SanitizeString (80-): removes the occurrences of one string from another. The scan limit is computed once from the starting
    /// lengths and the scan moves on after each deletion.
    /// </summary>
    // SOURCE DEFECT: daxio.pas:80-92 compute the scan limit once, and move on after a deletion, so a match shifted into the current
    // position survives; and a substring longer than the string wraps the limit (a Byte) round to a large value, which here scans nothing
    // (a Copy past the end is then never equal). Ported as it is.
    public static string SanitizeString(string source, string remove)
    {
        var deleteLength = remove.Length;
        var limit = unchecked((byte)(source.Length - deleteLength + 1));
        for (var index = 1; index <= limit; index++)
        {
            if (index - 1 <= source.Length && Copy(source, index, deleteLength) == remove)
            {
                source = source.Remove(index - 1, deleteLength);
            }
        }

        return source;
    }

    private static string Copy(string text, int index, int count)
    {
        if (index < 1 || index > text.Length)
        {
            return "";
        }

        return text.Substring(index - 1, Math.Min(count, text.Length - index + 1));
    }

    /// <summary>daxio.pas:SanitizeFileName (86-): removes the characters a DOS file name cannot hold, keeps the first eight and uppercases them.</summary>
    public static string SanitizeFileName(string name)
    {
        foreach (var invalid in InvalidChars)
        {
            name = SanitizeString(name, invalid);
        }

        return name[..Math.Min(8, name.Length)].ToUpperInvariant();
    }
}

/// <summary>One saved character file the scan found.</summary>
public sealed record SavedCharacterFile(string FileName, long Size, string Name, byte Npc);

/// <summary>saveload.pas (DKK): the party, the character list and the vault.</summary>
public static class SaveRules
{
    public const int MaxOrderSlots = 8;
    public const string NameBlanks = "               ";
    private const int ItemRecordSize = 63;

    /// <summary>
    /// saveload.pas:ScanSaveFiles (94-): the files of the expected size whose character is not already in the party and is not an NPC (NPC byte above
    /// $7F). Names are compared as 15 characters padded with blanks.
    /// </summary>
    /// <returns>The (name, file name) rows in file order.</returns>
    public static List<(string Name, string FileName)> ScanSaveFiles(
        IEnumerable<SavedCharacterFile> files, long expectedSize, IEnumerable<DeathKnightsCharacter> party)
    {
        var inParty = party.Select(member => Pad(member.Identity.Name)).ToHashSet();
        var rows = new List<(string, string)>();
        foreach (var file in files)
        {
            if (file.Size != expectedSize)
            {
                continue;
            }

            var padded = Pad(file.Name);
            if (file.Npc > 0x7F || inParty.Contains(padded))
            {
                continue;
            }

            rows.Add((padded, file.FileName));
        }

        return rows;
    }

    private static string Pad(string name)
    {
        var fifteen = name.Length >= 15 ? name[..15] : name + NameBlanks[..(15 - name.Length)];
        return fifteen;
    }

    /// <summary>
    /// saveload.pas:AddCharToParty (648-): appends a character to the party, makes it current (the last), gives it the first free order slot and
    /// counts it in the party size; an NPC (value above $7F) also has its class values recalculated.
    /// </summary>
    /// <returns>The party size after.</returns>
    // SOURCE DEFECT: saveload.pas:662-673 leave the order slot at 8 when all eight are taken; ported as it is.
    public static int AddCharToParty(IList<DeathKnightsCharacter> party, DeathKnightsCharacter character, int partySize, BaseItemTable? table)
    {
        var used = new bool[MaxOrderSlots];
        foreach (var member in party)
        {
            if (member.Appearance.PartyOrder < MaxOrderSlots)
            {
                used[member.Appearance.PartyOrder] = true;
            }
        }

        byte order = 0;
        while (order < MaxOrderSlots && used[order])
        {
            order++;
        }

        character = character with { Appearance = character.Appearance with { PartyOrder = order } };
        if (character.Identity.Npc > 0x7F)
        {
            character = ClassCalculator.RecalcClassStats(character, table);
        }

        party.Add(character);
        return partySize + 1;
    }

    /// <summary>saveload.pas:AddCreatureToParty (632-): a monster joins the party unless it has 8 members; its creature id is the monster number.</summary>
    /// <returns>The new party size and the creature's order slot (null when the party was full).</returns>
    // Unimplemented: the combat icon from CPIC (MapTiles.LoadIconAnim), which a screen loads for the order slot.
    public static (int PartySize, int? OrderSlot) AddCreatureToParty(
        IList<DeathKnightsCharacter> party, byte id, int partySize, Func<byte, DeathKnightsCharacter> loadCreature, BaseItemTable? table)
    {
        if (partySize > 7)
        {
            return (partySize, null);
        }

        var creature = loadCreature(id);
        creature = creature with { Identity = creature.Identity with { CreatureId = id } };
        var size = AddCharToParty(party, creature, partySize, table);
        return (size, party[^1].Appearance.PartyOrder);
    }

    /// <summary>
    /// saveload.pas:SaveSize (855-): the bytes the party's character, spell, item and effect files take: 216 a character, 220 for a spell block,
    /// 63 an item and 9 an effect.
    /// </summary>
    public static ushort SaveSize(IEnumerable<DeathKnightsCharacter> party)
    {
        ushort total = 0;
        foreach (var member in party)
        {
            total = unchecked((ushort)(total + 216));
            if (member.Spells is not null)
            {
                total = unchecked((ushort)(total + 220));
            }

            total = unchecked((ushort)(total + ItemRecordSize * member.Items.Count + 9 * member.Effects.Count));
        }

        return total;
    }

    /// <summary>saveload.pas:WriteVaultFile (83-): the bytes a vault file needs: 12 for the money and 63 an item.</summary>
    public static int VaultFileSize(int items) => 12 + ItemRecordSize * items;

    /// <summary>
    /// saveload.pas:LoadVault (78-), with no vault file yet: the steel the game's vaultFunds word carries times 100.
    /// </summary>
    /// <returns>Whether the vault holds money.</returns>
    // Unimplemented: the vault file itself (tmpVault.dat or vaultX.dat); the port's save format keeps the vault funds.
    public static bool VaultFromFunds(ushort vaultFunds, MoneyPool pool)
    {
        Array.Clear(pool.Coins);
        if (vaultFunds > 0)
        {
            pool.Coins[MoneyRules.Steel] = (long)vaultFunds * 100;
            return true;
        }

        return false;
    }

    /// <summary>saveload.pas:MergeIcon (229-): ORs one icon's pixels into another and ANDs its transparency mask into the other's.</summary>
    public static void MergeIcon(byte[] sourceData, byte[] sourceTransparency, byte[] destinationData, byte[] destinationTransparency, int size)
    {
        for (var index = 0; index < size; index++)
        {
            destinationData[index] |= sourceData[index];
            destinationTransparency[index] &= sourceTransparency[index];
        }
    }
}
