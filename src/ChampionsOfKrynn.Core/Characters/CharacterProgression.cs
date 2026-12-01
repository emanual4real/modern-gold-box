namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterProgression
{
    private readonly sbyte[] classLevels = new sbyte[8];
    private readonly sbyte[] earlierClassLevels = new sbyte[8];

    public byte ExceptionalStrength { get; set; }
    public byte BaseExceptionalStrength { get; init; }
    public byte LevelBucket { get; set; }
    public byte BaseThac0 { get; init; }
    public sbyte HighestLevel { get; init; }
    public sbyte DualClassThreshold { get; init; }
    public byte DrainedLevels { get; init; }
    public byte DrainedHitPoints { get; init; }
    public byte MovementBase { get; init; }
    public byte BaseArmorClass { get; init; }
    public bool UsesStrength { get; init; }
    public byte RolledHitPoints { get; init; }
    public int Experience { get; set; }
    public ushort ExperienceAward { get; init; }
    public byte ExperienceBonusPerHitPoint { get; init; }

    public IReadOnlyList<sbyte> ClassLevels => classLevels;
    public IReadOnlyList<sbyte> EarlierClassLevels => earlierClassLevels;

    public bool EarlierClassActive =>
        CurrentDualClassLevel > DualClassThreshold;

    public sbyte CurrentDualClassLevel =>
        classLevels.FirstOrDefault(level => level > 0);

    public int ClassCount =>
        classLevels.Count(level => level > 0);

    public void SetClassLevel(int index, sbyte value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= classLevels.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        classLevels[index] = value;
    }

    public void SetEarlierClassLevel(int index, sbyte value)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= earlierClassLevels.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        earlierClassLevels[index] = value;
    }

    public sbyte EffectiveLevel(int index)
    {
        var current = GetLevel(classLevels, index);
        var earlier = GetLevel(earlierClassLevels, index);
        return checked((sbyte)(
            current +
            earlier * (EarlierClassActive ? 1 : 0)));
    }

    private static sbyte GetLevel(IReadOnlyList<sbyte> levels, int index)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(index);
        if (index >= levels.Count)
        {
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        return levels[index];
    }
}
