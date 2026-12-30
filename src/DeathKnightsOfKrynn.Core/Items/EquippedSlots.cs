using ModernGoldBox.Core.Items;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Core.Items;

/// <summary>The shared <see cref="EquippedSlots"/> of a DKK character (charhlp.pas:709-745).</summary>
public static class DeathKnightsSlots
{
    private const byte ArrowsType = 30;
    private const byte QuarrelsType = 12;

    public static EquippedSlots Of(DeathKnightsCharacter character, BaseItemTable table)
    {
        ArgumentNullException.ThrowIfNull(character);
        return EquippedSlots.Of(character.Items, table, ArrowsType, QuarrelsType);
    }
}
