using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>combatai.pas:PickCastableSpell (148-217): which memorized spell the computer tries first.</summary>
public static class SpellPicker
{
    /// <summary>
    /// Sorts the creature's memorized combat spells by AI priority, highest first, and returns the first one, repeats skipped, that
    /// <paramref name="rated"/> says is worth casting; 0 when none is.
    /// </summary>
    // SOURCE DEFECT: combatai.pas:166 starts the sort at memorized slot 1, so the spell in slot 0 is never picked.
    // A spell of equal priority goes ahead of those already sorted (combatai.pas:174-186), so among equals the later slot comes first.
    public static byte Pick(SpellBlock spells, Func<byte, bool> rated)
    {
        var slots = new byte[SpellBlock.MemorizedSlotCount];
        foreach (var memorized in spells.Memorized)
        {
            slots[memorized.Slot] = (byte)(memorized.Spell | (memorized.Pending ? 0x80 : 0));
        }

        var buffer = new List<byte>();
        for (var slot = 1; slot < slots.Length; slot++)
        {
            var value = slots[slot];
            if (value is > 0 and < 0x80 && (SpellTable.Get(value) ?? default).CombatOk != 0)
            {
                var at = 0;
                while (at < buffer.Count && Priority(buffer[at]) > Priority(value))
                {
                    at++;
                }
                buffer.Insert(at, value);
            }
        }

        byte last = 0;
        foreach (var spell in buffer)
        {
            if (spell == last)
            {
                continue;
            }
            last = spell;
            if (rated(spell))
            {
                return spell;
            }
        }
        return 0;
    }

    private static byte Priority(byte spell) => (SpellTable.Get(spell) ?? default).AiPriority;
}
