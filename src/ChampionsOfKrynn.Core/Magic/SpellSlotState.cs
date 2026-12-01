namespace ChampionsOfKrynn.Core.Magic;

public sealed class SpellSlotState
{
    private readonly byte[,] slots = new byte[4, 5];

    public byte Get(byte spellClass, byte spellLevel)
    {
        EnsureRange(spellClass, spellLevel);
        return slots[spellClass, spellLevel - 1];
    }

    public void Set(byte spellClass, byte spellLevel, byte value)
    {
        EnsureRange(spellClass, spellLevel);
        slots[spellClass, spellLevel - 1] = value;
    }

    private static void EnsureRange(byte spellClass, byte spellLevel)
    {
        if (spellClass >= 4)
        {
            throw new ArgumentOutOfRangeException(nameof(spellClass));
        }

        if (spellLevel is < 1 or > 5)
        {
            throw new ArgumentOutOfRangeException(nameof(spellLevel));
        }
    }
}
