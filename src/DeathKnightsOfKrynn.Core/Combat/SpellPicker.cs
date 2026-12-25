using Krynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>combatai.pas:PickCastableSpell (148-217) over DKK's spell block and table (see <see cref="ComputerSpells.Pick"/>).</summary>
public static class SpellPicker
{
    public static byte Pick(SpellBlock spells, Func<byte, bool> rated)
    {
        ArgumentNullException.ThrowIfNull(spells);
        var slots = new byte[SpellBlock.MemorizedSlotCount];
        foreach (var memorized in spells.Memorized)
        {
            slots[memorized.Slot] = (byte)(memorized.Spell | (memorized.Pending ? 0x80 : 0));
        }

        return ComputerSpells.Pick(slots, Row, rated);
    }

    private static ComputerSpell Row(byte spell)
    {
        var row = SpellTable.Get(spell) ?? default;
        return new(row.Level, row.Targeting, row.EffectId, row.Hostile != 0, row.AiPriority, row.CombatOk != 0);
    }
}
