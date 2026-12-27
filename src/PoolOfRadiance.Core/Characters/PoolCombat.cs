using ModernGoldBox.Core.Characters;

namespace PoolOfRadiance.Core.Characters;

/// <summary>A Pool of Radiance character's values with its items and abilities counted (+$110..+$11C).</summary>
public sealed class PoolCombat : ICharacterPart<PoolCombat>
{
    /// <summary>60 less the THAC0 (+$110).</summary>
    public byte ToHit { get; set; }

    /// <summary>60 less the armor class (+$111).</summary>
    public byte ArmorClass { get; set; }

    /// <summary>60 less the armor class from behind (+$112).</summary>
    public byte RearArmorClass { get; set; }

    public byte DamageRolls { get; set; }

    public byte DamageSides { get; set; }

    public sbyte DamageModifier { get; set; }

    public sbyte SaveBonus { get; set; }

    public byte Movement { get; set; }

    public PoolCombat Clone() => (PoolCombat)MemberwiseClone();
}
