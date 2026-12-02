namespace ChampionsOfKrynn.Core.Characters;

public sealed class KnightPromotionService
{
    private static readonly int[][] PromotionExperience =
    [
        [5000, 12000, 24000, 45000, 95000, 175000, 350000, -1],
        [5000, 12000, 27000, 60000, 125000, 200000, 425000, -1],
    ];
    private readonly CharacterDerivedStatCalculator recalculator;

    public KnightPromotionService(
        CharacterDerivedStatCalculator recalculator)
    {
        this.recalculator = recalculator ??
            throw new ArgumentNullException(nameof(recalculator));
    }

    public KnightPromotionEligibility Eligibility(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var level = character.Progression.ClassLevels[7];
        if (level <= 0 ||
            character.Identity.KnightOrder is not (1 or 2))
        {
            return KnightPromotionEligibility.Unavailable;
        }

        var order = character.Identity.KnightOrder - 1;
        var minimumLevel = order == 0 ? 3 : 4;
        var experience = PromotionExperience[order][minimumLevel];
        if (level < minimumLevel ||
            character.Progression.Experience < experience)
        {
            return KnightPromotionEligibility.Inexperienced;
        }

        ReadOnlySpan<byte> requirements = order == 0
            ? [12, 9, 13, 9, 10, 3]
            : [15, 10, 13, 12, 15, 3];
        for (var ability = 0; ability < 6; ability++)
        {
            if (character.Abilities[(Ability)ability].Base <
                requirements[ability])
            {
                return KnightPromotionEligibility.Unqualified;
            }
        }

        return KnightPromotionEligibility.Qualified;
    }

    public bool Advance(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var oldLevel = character.Progression.ClassLevels[7];
        if (oldLevel <= 0 ||
            character.Identity.KnightOrder is < 1 or > 2)
        {
            throw new InvalidOperationException(
                "Only a Knight in the Crown or Sword can advance.");
        }

        var table = PromotionExperience[
            character.Identity.KnightOrder - 1];
        if ((uint)oldLevel >= (uint)table.Length)
        {
            throw new ArgumentOutOfRangeException(
                nameof(character),
                oldLevel,
                "Knight level is outside the promotion table.");
        }

        var lostLevel = table[oldLevel] >
            character.Progression.Experience;
        if (lostLevel)
        {
            character.Progression.SetClassLevel(
                7,
                checked((sbyte)(oldLevel - 1)));
            var hpLoss = character.Progression.RolledHitPoints /
                (oldLevel + 1);
            character.Progression.RolledHitPoints = checked(
                (byte)(character.Progression.RolledHitPoints - hpLoss));
            var maximumLoss = hpLoss +
                CharacterHitPointRules.ConstitutionBonus(character, 7);
            character.MaximumHitPoints = checked(
                (byte)(character.MaximumHitPoints - maximumLoss));
            if (character.CurrentHitPoints > character.MaximumHitPoints)
            {
                character.CurrentHitPoints = character.MaximumHitPoints;
            }
        }

        character.Identity.AdvanceKnightOrder();
        recalculator.Recalculate(character);
        return lostLevel;
    }
}
