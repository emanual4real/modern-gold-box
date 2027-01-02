using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Knights;
namespace ChampionsOfKrynn.Core.Characters;

public sealed class KnightPromotionService
{
    // gdconsts.pas:1054 and 1057: the Sword and Rose nextLevelXp rows. The
    // source array starts at level 2 (types.pas:75).
    private static readonly int[][] OrderExperience =
    [
        [5000, 12000, 24000, 45000, 95000, 175000, 350000, -1, -1, -1, -1],
        [5000, 12000, 27000, 60000, 125000, 200000, 425000, -1, -1, -1, -1],
    ];
    private readonly CharacterDerivedStatCalculator recalculator;

    public KnightPromotionService(
        CharacterDerivedStatCalculator recalculator)
    {
        this.recalculator = recalculator ??
            throw new ArgumentNullException(nameof(recalculator));
    }

    public KnightPetition Eligibility(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        var baseScores = new int[6];
        for (var ability = 0; ability < 6; ability++)
        {
            baseScores[ability] = character.Abilities[(Ability)ability].Base;
        }

        return KnightPromotionRules.Petition(
            character.Progression.ClassLevels[7],
            character.Identity.KnightOrder,
            character.Progression.Experience,
            baseScores,
            ExperienceFor);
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

        // chargen.pas:1893 reads outside the table below level 2. The menu
        // requires level 3, so that case is rejected rather than reproduced.
        if (oldLevel is < 2 or > 12)
        {
            throw new ArgumentOutOfRangeException(
                nameof(character),
                oldLevel,
                "Knight level is outside the promotion table.");
        }

        var lostLevel = KnightPromotionRules.LosesLevel(
            oldLevel,
            character.Identity.KnightOrder,
            character.Progression.Experience,
            ExperienceFor);
        if (lostLevel)
        {
            character.Progression.SetClassLevel(
                7,
                checked((sbyte)(oldLevel - 1)));
            var (hpLoss, adjustment) = KnightPromotionRules.LostLevelHitPoints(
                oldLevel,
                character.Progression.RolledHitPoints,
                () => CharacterHitPointRules.ConstitutionBonus(character, 7));
            character.Progression.RolledHitPoints = checked(
                (byte)(character.Progression.RolledHitPoints - hpLoss));
            var maximumLoss = hpLoss + adjustment;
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

    // Rows 4 (Sword) and 5 (Rose) are the ones a petition reads.
    private static int ExperienceFor(int row, int level) =>
        OrderExperience[row - 4][level - 2];
}
