namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterModificationService
{
    private static readonly int[] StartingExperience =
        [1251, 1500, 2000, 2001, 2251, 2500, 5000];

    private readonly CharacterDerivedStatCalculator derivedStats;

    public CharacterModificationService(
        CharacterDerivedStatCalculator? derivedStats = null)
    {
        this.derivedStats = derivedStats ?? new();
    }

    public bool CanModify(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        return character.Progression.DualClassThreshold == 0 &&
            StartingExperience.Contains(
                character.Progression.Experience);
    }

    public byte SetMaximumHitPoints(
        Character character,
        int requested)
    {
        ArgumentNullException.ThrowIfNull(character);
        var minimum = CharacterHitPointRules.Minimum(character);
        var maximum = CharacterHitPointRules.Maximum(character);
        var value = checked((byte)Math.Clamp(
            requested,
            minimum,
            maximum));
        character.MaximumHitPoints = value;
        character.CurrentHitPoints = value;
        return value;
    }

    public void Finalize(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (!CanModify(character))
        {
            throw new InvalidOperationException(
                "The character is no longer eligible for modification.");
        }

        derivedStats.Recalculate(character);
        CharacterHitPointRules.RecalculateRolledHitPoints(character);
        character.Abilities.CommitCurrentToBase();
        character.Progression.BaseExceptionalStrength =
            character.Progression.ExceptionalStrength;
    }
}
