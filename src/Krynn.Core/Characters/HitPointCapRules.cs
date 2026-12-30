using Krynn.Core.Deities;

namespace Krynn.Core.Characters;

/// <summary>The most hit points a character's classes and levels could give: DKK viewchar.pas:HitPointCap (1354-1401).</summary>
// DECIDED (user, 2026-12-27): DKK's rule for both games. CoK chargen.pas:HpMaximum (1560-1605) adds no Constitution bonus past the
// hit-dice limit, assigns that class's points over the running total instead of adding them (lines 1590-1599), keeps the total in
// a Byte and gives a Paladin no more than +2 for Constitution (lines 837-856).
public static class HitPointCapRules
{
    /// <summary>charhlp.pas:ClassConAdj (DKK): the Constitution adjustment; more than 2 only for the fighting classes.</summary>
    // SOURCE DEFECT (C# requirement): DKK charhlp.pas:319- leaves the adjustment unset for a Constitution outside 3..19; 0 here.
    public static sbyte ConstitutionAdjustment(byte constitution, int classIndex) => constitution switch
    {
        3 => -2,
        >= 4 and <= 6 => -1,
        >= 7 and <= 14 => 0,
        15 => 1,
        16 => 2,
        >= 17 and <= 19 => (CharacterClass)classIndex is
            CharacterClass.Fighter or CharacterClass.Ranger or CharacterClass.Paladin or CharacterClass.Knight
                ? (sbyte)(constitution - 14)
                : (sbyte)2,
        _ => 0,
    };

    /// <summary>The points of every class with a level, averaged over those classes; 0 with no class.</summary>
    public static byte Cap(IReadOnlyList<sbyte> levels, byte constitution, sbyte deity)
    {
        ArgumentNullException.ThrowIfNull(levels);
        var count = 0;
        ushort sum = 0;
        unchecked
        {
            for (var index = 0; index < 8; index++)
            {
                if (levels[index] <= 0)
                {
                    continue;
                }

                int level = levels[index];
                int modifier = ConstitutionAdjustment(constitution, index);
                var characterClass = (CharacterClass)index;
                count++;
                if (level < KrynnClassTables.FirstFixedHpLevel[index])
                {
                    sum = (ushort)(sum + characterClass switch
                    {
                        CharacterClass.Cleric => (modifier + 8) * (level + (DeityRules.FollowsGoodGod(deity) ? 1 : 0)),
                        CharacterClass.Fighter or CharacterClass.Paladin => (modifier + 10) * level,
                        CharacterClass.Knight => (modifier + 10) * (level + 1),
                        CharacterClass.Ranger => (modifier + 8) * (level + 1),
                        CharacterClass.Mage => (modifier + 4) * level,
                        CharacterClass.Thief => (modifier + 6) * level,
                        _ => (modifier + 8) * level,
                    });
                }
                else
                {
                    var excess = (byte)(level - KrynnClassTables.FirstFixedHpLevel[index] + 1);
                    sum = (ushort)(sum + characterClass switch
                    {
                        CharacterClass.Cleric => modifier * 9 + 72 + excess * 2,
                        CharacterClass.Fighter or CharacterClass.Paladin or CharacterClass.Knight => modifier * 9 + 90 + excess * 3,
                        CharacterClass.Ranger => modifier * 11 + 88 + excess * 2,
                        CharacterClass.Mage => modifier * 11 + 44 + excess,
                        CharacterClass.Thief => modifier * 10 + 60 + excess * 2,
                        _ => 112,
                    });
                }
            }

            return count > 0 ? (byte)(sum / count) : (byte)0;
        }
    }
}
