using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Treasure;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Items;

/// <summary>What found treasure gives a party (OVL05.PAS:74-186 and 603-650).</summary>
public static class PoolTreasureRewards
{
    private const int CopperPerPoint = 200, SilverPerPoint = 20, ElectrumPerPoint = 2;
    private const int PointsPerPlatinum = 5, PointsPerGem = 250, PointsPerJewel = 2200, PointsPerPlus = 400;
    private const byte ShareMask = 7;

    /// <summary>
    /// The experience each member gets (OVL05.PAS:75-145, ComputeBattleExperience): the treasure's and
    /// <paramref name="defeated"/>, the monsters' own, divided by <paramref name="partySize"/>.
    /// </summary>
    // Unimplemented: with no fight, the members out of play, who do not divide it (NoExperienceCount); none can be yet.
    public static long Experience(PoolTreasure treasure, int partySize, long defeated = 0)
    {
        ArgumentNullException.ThrowIfNull(treasure);
        ArgumentOutOfRangeException.ThrowIfLessThan(partySize, 1);
        long Coins(CoinKind kind) => treasure.Money[(int)kind];
        var total = defeated + (Coins(CoinKind.Copper) / CopperPerPoint) + (Coins(CoinKind.Silver) / SilverPerPoint) +
            (Coins(CoinKind.Electrum) / ElectrumPerPoint) + Coins(CoinKind.Gold) +
            (Coins(CoinKind.Platinum) * PointsPerPlatinum) + (Coins(CoinKind.Gems) * PointsPerGem) +
            (Coins(CoinKind.Jewelry) * PointsPerJewel) +
            treasure.Items.Where(item => item.Plus > 0).Sum(item => (long)item.Plus * PointsPerPlus);
        return total / partySize;
    }

    /// <summary>The member's share of experience for its class or classes.</summary>
    // DECIDED (user, 2026-12-28): the Krynn games' rule (ExperienceShareRules). OVL05.PAS:152-185 (AwardExperience) gives a
    // cleric the tenth from 16 Wisdom, not 15, and a paladin or ranger none.
    public static void Award(PoolCharacter character, long experience)
    {
        ArgumentNullException.ThrowIfNull(character);
        var which = character.Classes switch
        {
            ClassCombination.Cleric => ExperienceClass.Cleric,
            ClassCombination.Fighter => ExperienceClass.Fighter,
            ClassCombination.Paladin => ExperienceClass.Paladin,
            ClassCombination.Ranger => ExperienceClass.Ranger,
            ClassCombination.MagicUser => ExperienceClass.MagicUser,
            ClassCombination.Thief => ExperienceClass.Thief,
            ClassCombination.ClericFighterMagicUser or ClassCombination.FighterMagicUserThief => ExperienceClass.ThreeClasses,
            >= ClassCombination.ClericFighter => ExperienceClass.TwoClasses,
            _ => ExperienceClass.Other,
        };
        var gain = ExperienceShareRules.Gain(
            which, experience, character.Score(Ability.Strength), character.Score(Ability.Intelligence),
            character.Score(Ability.Wisdom), character.Score(Ability.Dexterity));
        character.Experience = (int)Math.Min(int.MaxValue, character.Experience + gain);
    }

    /// <summary>TakeHirelingShares: the names of the members that hid a share.</summary>
    public static IReadOnlyList<string> TakeShares(IReadOnlyList<PoolCharacter> party, PoolTreasure treasure)
    {
        ArgumentNullException.ThrowIfNull(party);
        ArgumentNullException.ThrowIfNull(treasure);
        // OVL05.PAS:614: only an okay companion hides a share.
        int?[] shares = [.. party.Select(member =>
            member.IsNonPlayer && member.Status == CreatureStatus.Okay ? member.HirelingShare & ShareMask : (int?)null)];
        return HirelingShareRules.Take(shares, treasure.Money)
            ? [.. party.Where((_, index) => shares[index] > 0).Select(member => member.Name)]
            : [];
    }
}
