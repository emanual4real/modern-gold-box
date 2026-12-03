namespace ChampionsOfKrynn.Core.Magic;

public sealed class SpellbookState
{
    private readonly MemorizedSpell?[] memorized = new MemorizedSpell?[58];
    private readonly bool[] known = new bool[107];

    public IReadOnlyList<MemorizedSpell?> Memorized => memorized;
    public IReadOnlyList<bool> Known => known;
    public short SpellPreparation { get; set; }
    public int SpellPreparationElapsedMinutes { get; internal set; }

    public void SetMemorized(int slot, SpellId? spell, bool pending = false)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(slot);
        if (slot >= memorized.Length)
        {
            throw new ArgumentOutOfRangeException(nameof(slot));
        }

        if (pending && spell is null)
        {
            throw new ArgumentException("A pending slot must contain a spell.", nameof(pending));
        }

        memorized[slot] = spell is null ? null : new MemorizedSpell(spell.Value, pending);
    }

    public void ClearMemorized()
    {
        for (var slot = 0; slot < memorized.Length; slot++)
        {
            memorized[slot] = null;
        }
    }

    public void SetKnown(SpellId spell, bool value)
    {
        if (spell.Value is < 1 or > 107)
        {
            throw new ArgumentOutOfRangeException(nameof(spell));
        }

        known[spell.Value - 1] = value;
    }

    public void SetPreparationElapsedMinutes(int minutes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        SpellPreparationElapsedMinutes = minutes;
    }

    public bool RemoveMemorized(SpellId spell)
    {
        for (var index = 0; index < memorized.Length; index++)
        {
            if (memorized[index] is not { Pending: false } current ||
                current.Spell != spell)
            {
                continue;
            }

            memorized[index] = null;
            SortMemorized();
            return true;
        }

        return false;
    }

    public bool RemoveFirstMemorized(SpellId spell)
    {
        for (var index = 0; index < memorized.Length; index++)
        {
            if (memorized[index]?.Spell != spell)
            {
                continue;
            }

            memorized[index] = null;
            return true;
        }

        return false;
    }

    public void SortMemorized()
    {
        for (var left = 0; left < memorized.Length - 1; left++)
        {
            for (var right = left; right < memorized.Length; right++)
            {
                if ((memorized[left]?.Spell.Value ?? 0) >
                    (memorized[right]?.Spell.Value ?? 0))
                {
                    (memorized[left], memorized[right]) = (memorized[right], memorized[left]);
                }
            }
        }
    }
}
