namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterProgression
{
    private readonly sbyte[] classLevels = new sbyte[8];

    public byte BaseExceptionalStrength { get; init; }
    public byte BaseThac0 { get; init; }
    public sbyte HighestLevel { get; init; }
    public sbyte DualClassThreshold { get; init; }
    public byte DrainedLevels { get; init; }
    public byte DrainedHitPoints { get; init; }
    public byte MovementBase { get; init; }
    public byte BaseArmorClass { get; init; }
    public bool UsesStrength { get; init; }
    public byte RolledHitPoints { get; init; }
    public int Experience { get; init; }
    public ushort ExperienceAward { get; init; }
    public byte ExperienceBonusPerHitPoint { get; init; }

    public IReadOnlyList<sbyte> ClassLevels => classLevels;

    public void SetClassLevel(int index, sbyte value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= classLevels.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        classLevels[index] = value;
    }
}
