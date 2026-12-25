namespace ModernGoldBox.Core.Combat;

/// <summary>
/// The conditions effects are fired under (c_cond.pas and fxengine.pas TriggerEffectsWithCondition). The numbers and their meanings
/// are the same in CoK and DKK; which effects answer to each is a game's own list (<see cref="EffectTables.Conditions"/>).
/// </summary>
public static class EffectCondition
{
    public const byte AttackerVeto = 0;
    public const byte TargetVeto = 1;
    public const byte FirstFormHit = 2;
    public const byte SecondFormHit = 3;
    public const byte WeaponDamageAttacker = 4;
    public const byte WeaponDamageDefender = 5;
    public const byte DamageTaken = 6;
    public const byte TurnStart = 7;
    public const byte CombatStart = 8;
    public const byte EffectAdded = 9;
    public const byte AttackRollAttacker = 10;
    public const byte DefenderArmorClass = 11;
    public const byte SavingThrow = 12;
    public const byte HitPointsZero = 13;
    public const byte MonsterSpecial = 14;
    public const byte ActionStart = 15;
    public const byte AttackRollDefender = 16;
    public const byte MoraleCheck = 17;
    public const byte MoveAttackRate = 18;
    public const byte RoundEnd = 19;
    public const byte DamageNotSaved = 20;
}

/// <summary>What a game's effects are, for the shared <see cref="EffectEngine{TCreature}"/>. Every id is a unified number.</summary>
public sealed record EffectTables
{
    /// <summary>The effects each condition fires, in order. A condition that is not listed fires none.</summary>
    public required IReadOnlyDictionary<byte, byte[]> Conditions { get; init; }

    /// <summary>The effects that end, one copy each, when a creature goes to 0 hit points.</summary>
    public required IReadOnlyList<byte> EndAtZeroHitPoints { get; init; }

    /// <summary>The effects a party member lends to the creatures around it, with their range in cells.</summary>
    public required IReadOnlyDictionary<byte, byte> AuraRanges { get; init; }

    /// <summary>The effects spell resistance does not stop; it still takes the damage away.</summary>
    public required IReadOnlyList<byte> NotStoppedByResistance { get; init; }

    /// <summary>The ability (0 Strength to 5 Charisma) worked out again when an effect is taken away.</summary>
    public required IReadOnlyDictionary<byte, int[]> AbilityAfterRemoval { get; init; }

    public required EffectTexts Texts { get; init; }
}

/// <summary>The texts the engine prints. The games word and capitalize them differently.</summary>
public sealed record EffectTexts
{
    public required string Unaffected { get; init; }

    public required string Cured { get; init; }

    public required string Killed { get; init; }

    public required string LostSpell { get; init; }

    public required string GoesDown { get; init; }

    public required string DyingSuffix { get; init; }

    /// <summary>What stands before the number of points.</summary>
    public required string TakesPrefix { get; init; }

    /// <summary>What stands after a number of points other than 1.</summary>
    public required string PointsOfDamage { get; init; }

    public required string OnePointOfDamage { get; init; }

    public required string FromFire { get; init; }

    public required string FromCold { get; init; }

    public required string FromElectricity { get; init; }

    public required string FromAcid { get; init; }

    public required string FromMagic { get; init; }

    /// <summary>
    /// fxengine.pas InflictNonWeaponDamage (CoK 996-1008, DKK 1020-1034): the points taken, then the element: fire, cold,
    /// electricity or acid by the mask without its magic bit, and magic when the mask has no other bit.
    /// </summary>
    public string DamageMessage(byte damage, byte elementMask)
    {
        var message = damage != 1 ? TakesPrefix + damage + PointsOfDamage : OnePointOfDamage;
        message += (elementMask & 0xF7) switch
        {
            0x01 => FromFire,
            0x02 => FromCold,
            0x04 => FromElectricity,
            0x10 => FromAcid,
            _ => string.Empty,
        };
        return (elementMask & 0x08) == elementMask ? message + FromMagic : message;
    }
}
