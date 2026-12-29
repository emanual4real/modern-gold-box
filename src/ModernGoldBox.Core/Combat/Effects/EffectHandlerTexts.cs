namespace ModernGoldBox.Core.Combat.Effects;

/// <summary>The texts the shared handlers print. The games word and capitalize some of them differently.</summary>
public sealed record EffectHandlerTexts
{
    public required string Unaffected { get; init; }

    public required string LostSpell { get; init; }

    public required string FullyHealed { get; init; }

    public required string PartiallyHealed { get; init; }

    public required string Silenced { get; init; }

    public required string Coughing { get; init; }

    public required string FightingSnakes { get; init; }

    public required string GainsItem { get; init; }

    public required string LostImage { get; init; }

    public required string AvoidsIt { get; init; }

    public required string ReflectsSpell { get; init; }

    public required string RunsAway { get; init; }

    public required string Confused { get; init; }

    public required string Berserk { get; init; }

    public required string Enraged { get; init; }

    public required string Ages { get; init; }

    public required string Terrified { get; init; }

    public required string EvilStench { get; init; }

    /// <summary>What the target of an evil stench is said to be.</summary>
    public required string AffectedByStench { get; init; }

    public required string Paralyzed { get; init; }

    public required string Poisoned { get; init; }

    public required string Zapped { get; init; }

    public required string PoisonCollapse { get; init; }

    /// <summary>Said of an evil creature Dispel Evil sends away; DKK's words, which CoK takes with the spell.</summary>
    public string Dispelled { get; init; } = "is dispelled";

    public string ResistsDispelEvil { get; init; } = "resists dispel evil";

    /// <summary>Said of a creature that burns those around it; null for a game that prints nothing.</summary>
    public string? Immolates { get; init; }
}
