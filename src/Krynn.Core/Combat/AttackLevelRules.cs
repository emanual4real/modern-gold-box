using Krynn.Core.Characters;

namespace Krynn.Core.Combat;

/// <summary>charhlp.pas RecalcStats (CoK 750-765): the level that sets how many weak enemies a sweep may strike.</summary>
// DECIDED (user, 2026-12-23, Fix; CH-D2, and CH-5, 2026-12-24): both games use CoK's formula; the user added Paladin, which CoK's source
// does not name. CoK's earlier-class test is not carried over (dual classing is removed).
public static class AttackLevelRules
{
    /// <summary>The highest Fighter, Paladin, Knight or Ranger level of a character who is not a monster, else 1.</summary>
    public static byte Calculate(IReadOnlyList<sbyte> classLevels, Race race)
    {
        ArgumentNullException.ThrowIfNull(classLevels);
        if (race >= Race.Monster)
        {
            return 1;
        }
        var level = Math.Max(
            Math.Max(classLevels[(int)CharacterClass.Fighter], classLevels[(int)CharacterClass.Paladin]),
            Math.Max(classLevels[(int)CharacterClass.Knight], classLevels[(int)CharacterClass.Ranger]));
        return level > 0 ? (byte)level : (byte)1;
    }
}
