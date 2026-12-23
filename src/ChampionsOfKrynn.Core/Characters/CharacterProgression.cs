namespace ChampionsOfKrynn.Core.Characters;

public sealed class CharacterProgression
{
    private readonly sbyte[] classLevels = new sbyte[8];

    public byte ExceptionalStrength { get; set; }
    public byte BaseExceptionalStrength { get; set; }
    public byte LevelBucket { get; set; }
    public byte BaseThac0 { get; set; }
    public sbyte HighestLevel { get; set; }
    public byte DrainedLevels { get; set; }
    public byte DrainedHitPoints { get; set; }
    public byte MovementBase { get; set; }
    public int BaseArmorClass { get; init; }
    public bool UsesStrength { get; set; }
    public byte RolledHitPoints { get; set; }
    public int Experience { get; set; }
    public ushort ExperienceAward { get; set; }
    public byte ExperienceBonusPerHitPoint { get; set; }

    public IReadOnlyList<sbyte> ClassLevels => classLevels;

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
}
