using Krynn.Core.Characters;
namespace DeathKnightsOfKrynn.Core.Characters;

/// <summary>
/// The rules DKK applies to a Champions of Krynn character it loads
/// (saveload.pas, DKK, lines 440-520).
/// </summary>
public static class ChampionsImportRules
{
    // saveload.pas (DKK), line 513.
    private static readonly byte[] DroppedItemTypes = [42, 47, 58, 60, 63, 69, 72];

    public static bool KeepsItem(byte itemType) => !DroppedItemTypes.Contains(itemType);

    // saveload.pas (DKK), lines 461-463: these three classes get no spell block.
    public static bool KeepsSpells(CharacterClass characterClass) =>
        characterClass is not (CharacterClass.Fighter or
            CharacterClass.Thief or CharacterClass.FighterThief);

    // saveload.pas (DKK), lines 473-484. A kender over 199 becomes 70, not 199.
    public static ushort ImportedAge(Race race, ushort age) => race switch
    {
        Race.QualinestiElf or Race.SilvanestiElf => Math.Min(age, (ushort)1200),
        Race.HalfElf => Math.Min(age, (ushort)200),
        Race.MountainDwarf or Race.HillDwarf => Math.Min(age, (ushort)300),
        Race.Kender => age > 199 ? (ushort)70 : age,
        Race.Human => Math.Min(age, (ushort)50),
        _ => age,
    };
}
