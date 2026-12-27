namespace ModernGoldBox.Core.Magic;

/// <summary>One character's spells being prepared, as <see cref="SpellFinishing"/> reads and finishes them.</summary>
public interface IPreparingCaster<TSpell, TScroll>
    where TScroll : class
{
    /// <summary>The memorized slots still being memorized, in slot order.</summary>
    IReadOnlyList<(int Slot, TSpell Spell)> PendingMemorized();

    /// <summary>Marks the slot's spell memorized and announces it.</summary>
    void Memorize(int slot);

    /// <summary>The scrolls that can be read (ItemReadable), in item order.</summary>
    IReadOnlyList<TScroll> ReadableScrolls();

    /// <summary>Whether entry 0..2 of the scroll holds a spell being scribed.</summary>
    bool TryGetScribing(TScroll scroll, int entry, out TSpell spell);

    /// <summary>Learns the spell, takes it off the scroll and announces it.</summary>
    /// <returns>The scroll as it now stands, or null when it is used up.</returns>
    TScroll? Scribe(TScroll scroll, TSpell spell);

    byte Level(TSpell spell);
}

/// <summary>gametime.pas: CheckMemorizeDone (CoK 364-384, DKK 334-359) and CheckScribeDone (CoK 392-426, DKK 366-402).</summary>
public static class SpellFinishing
{
    /// <summary>
    /// With <paramref name="done"/> false, finishes the first spell being memorized and sets it. With it true, or after
    /// finishing one, returns the level of the next; 0 when there is none.
    /// </summary>
    // DECIDED (user, 2026-12-27): DKK's rule for both games. Fix's rest finishes no spell (DKK gametime.pas:340-341,
    // campRestActive), and a disabled character memorizes none (DKK 344). CoK (gametime.pas:364-384) has neither check.
    public static byte Memorize<TSpell, TScroll>(
        IPreparingCaster<TSpell, TScroll> caster, bool fixRest, bool enabled, ref bool done)
        where TScroll : class
    {
        ArgumentNullException.ThrowIfNull(caster);
        if (fixRest || !enabled)
        {
            return 0;
        }

        foreach (var (slot, spell) in caster.PendingMemorized())
        {
            if (!done)
            {
                caster.Memorize(slot);
                done = true;
                continue;
            }

            var level = caster.Level(spell);
            if (level != 0)
            {
                return level;
            }
        }

        return 0;
    }

    /// <summary>The same for a scroll spell being scribed.</summary>
    // DECIDED (user, 2026-12-27): DKK's rule for both games. Fix's rest scribes nothing (DKK gametime.pas:374); CoK
    // (gametime.pas:392-426) has no such check.
    // SOURCE DEFECT: (DKK gametime.pas:374) the function exits without setting its result during Fix's rest; it is 0 here,
    // which C# requires.
    // SOURCE DEFECT (C# requirement): (CoK gametime.pas:404-417, DKK 385-396) the source goes on reading a scroll that
    // RemoveSpellFromScroll has freed; the rule moves on to the next scroll.
    public static byte Scribe<TSpell, TScroll>(IPreparingCaster<TSpell, TScroll> caster, bool fixRest, ref bool done)
        where TScroll : class
    {
        ArgumentNullException.ThrowIfNull(caster);
        if (fixRest)
        {
            return 0;
        }

        foreach (var readable in caster.ReadableScrolls())
        {
            var scroll = readable;
            for (var entry = 0; entry < 3 && scroll is not null; entry++)
            {
                if (!caster.TryGetScribing(scroll, entry, out var spell))
                {
                    continue;
                }

                if (!done)
                {
                    scroll = caster.Scribe(scroll, spell);
                    done = true;
                    continue;
                }

                var level = caster.Level(spell);
                if (level != 0)
                {
                    return level;
                }
            }
        }

        return 0;
    }
}
