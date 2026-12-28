using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Town;

public enum PoolCure
{
    Blindness,
    Disease,
    LightWounds,
    SeriousWounds,
    CriticalWounds,
    Poison,
    RaiseDead,
    Curse,
    StoneToFlesh,
}

/// <summary>A temple service: its name in the list and its price in gold pieces.</summary>
public sealed record PoolService(PoolCure Cure, string Name, int Price);

/// <summary>The temple's services (OVL04.PAS).</summary>
// Unimplemented: the dead, animated and petrified, whom characters cannot be yet, so Raise Dead and Stone to Flesh take
// the money and change nothing, as the source does for one who is not.
public static class PoolTempleRules
{
    // OVL04.PAS:25-36 and POOLVARS.PAS:697-745.
    private const byte Blind = 0x21, Poisoned = 0x37, SlowPoison = 0x16, SlowPoisonDamage = 0x0F,
        BestowCurse = 0x24, MummyDisease = 0x32;

    // OVL04.PAS:DiseaseAffects.
    private static readonly byte[] Diseases = [0x1F, 0x22, 0x2B, 0x2C, MummyDisease, 0x39];

    public static IReadOnlyList<PoolService> Services { get; } =
    [
        new(PoolCure.Blindness, "Cure Blindness", 1000),
        new(PoolCure.Disease, "Cure Disease", 1000),
        new(PoolCure.LightWounds, "Cure Light Wounds", 100),
        new(PoolCure.SeriousWounds, "Cure Serious Wounds", 350),
        new(PoolCure.CriticalWounds, "Cure Critical Wounds", 600),
        new(PoolCure.Poison, "Neutralize Poison", 1000),
        new(PoolCure.RaiseDead, "Raise Dead", 5500),
        new(PoolCure.Curse, "Remove Curse", 3500),
        new(PoolCure.StoneToFlesh, "Stone to Flesh", 2000),
    ];

    /// <summary>Why the character does not need the service, which is asked about before the price; null when they do.</summary>
    public static string? NotNeeded(PoolCharacter character, PoolCure cure)
    {
        ArgumentNullException.ThrowIfNull(character);
        bool Has(params byte[] effects) => character.Effects.Any(effect => effects.Contains(effect.Id));
        return cure switch
        {
            PoolCure.Blindness => Has(Blind) ? null : "is not blind.",
            PoolCure.Disease => Has(Diseases) ? null : "is not Diseased.",
            PoolCure.Poison => Has(Poisoned) ? null : "is not poisoned.",
            PoolCure.RaiseDead => "is not dead.",
            PoolCure.Curse => Has(BestowCurse) || character.Items.Any(item => item.Cursed) ? null : "is not cursed.",
            PoolCure.StoneToFlesh => "is not stoned.",
            _ => null,
        };
    }

    /// <summary>Does the service. The message Remove Curse adds to "is cured.", else null.</summary>
    public static string? Apply(PoolCharacter character, PoolCure cure, IRandom random)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(random);
        void Remove(params byte[] effects) => character.Effects.RemoveAll(effect => effects.Contains(effect.Id));
        var dice = new DiceRoller(random);
        int roll(byte count, byte sides) => dice.Roll(count, sides);
        switch (cure)
        {
            case PoolCure.Blindness:
                Remove(Blind);
                break;
            case PoolCure.Disease:
                Remove(Diseases);
                break;
            case PoolCure.LightWounds:
                Heal(character, WoundCureRules.Amount(1, roll));
                break;
            case PoolCure.SeriousWounds:
                Heal(character, WoundCureRules.Amount(2, roll));
                break;
            case PoolCure.CriticalWounds:
                Heal(character, WoundCureRules.Amount(3, roll));
                break;
            case PoolCure.Poison:
                Remove(Poisoned, SlowPoison, SlowPoisonDamage);
                break;
            // OVL22.PAS:1461, CastRemoveCurse: the curse, or without one the first cursed item.
            case PoolCure.Curse:
                if (character.Effects.RemoveAll(effect => effect.Id == BestowCurse) > 0)
                {
                    return "is un-cursed";
                }
                if (character.Items.FirstOrDefault(item => item.Cursed) is { } cursed)
                {
                    cursed.Cursed = false;
                    return "'s item is un-cursed";
                }
                break;
        }
        return null;
    }

    // OVL24.PAS:739, HealCharacter: one with mummy rot is not healed.
    private static void Heal(PoolCharacter character, int amount)
    {
        if (character.Effects.All(effect => effect.Id != MummyDisease))
        {
            character.CurrentHitPoints =
                (byte)Math.Min(character.MaximumHitPoints, character.CurrentHitPoints + amount);
        }
    }
}
