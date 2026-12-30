using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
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
public static class PoolTempleRules
{
    // OVL04.PAS:25-36 and POOLVARS.PAS:697-745.
    private const byte AnimateDead = (byte)EffectKind.AnimateDeadTransformation, Blind = (byte)EffectKind.Blind,
        Poisoned = (byte)EffectKind.Poisoned, SlowPoison = (byte)EffectKind.SlowPoisonEnd,
        SlowPoisonDamage = (byte)EffectKind.SlowPoisonHit, BestowCurse = (byte)EffectKind.Cursed,
        MummyDisease = (byte)EffectKind.MummyDiseaseNoHealing;

    // OVL04.PAS:DiseaseAffects.
    private static readonly byte[] Diseases =
    [
        (byte)EffectKind.Helpless, (byte)EffectKind.Disease, (byte)EffectKind.DiseaseStrengthLoss,
        (byte)EffectKind.DiseaseHitPointLoss, MummyDisease, (byte)EffectKind.MummyRot,
    ];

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
            PoolCure.RaiseDead => RevivalRules.IsDead(character) ? null : "is not dead.",
            PoolCure.Curse => Has(BestowCurse) || character.Items.Any(item => item.Cursed) ? null : "is not cursed.",
            PoolCure.StoneToFlesh => RevivalRules.IsStoned(character) ? null : "is not stoned.",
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
                CureBlindness(character);
                break;
            case PoolCure.Disease:
                CureDisease(character);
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
            case PoolCure.Curse:
                return RemoveCurse(character);
            case PoolCure.RaiseDead:
                Raise(character);
                break;
            case PoolCure.StoneToFlesh:
                RevivalRules.StoneToFlesh(character);
                break;
        }
        return null;
    }

    /// <summary>Takes the blindness off.</summary>
    public static void CureDisease(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        character.Effects.RemoveAll(effect => Diseases.Contains(effect.Id));
    }

    public static void CureBlindness(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        character.Effects.RemoveAll(effect => effect.Id == Blind);
    }

    /// <summary>OVL22.PAS:1461, CastRemoveCurse: the curse, or without one the first cursed item. What it says, or null.</summary>
    public static string? RemoveCurse(PoolCharacter character)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (character.Effects.RemoveAll(effect => effect.Id == BestowCurse) > 0)
        {
            return "is un-cursed";
        }
        if (character.Items.FirstOrDefault(item => item.Cursed) is { } cursed)
        {
            cursed.Cursed = false;
            return "'s item is un-cursed";
        }
        return null;
    }

    // OVL04.PAS:236-300, RaiseDead: one hit point, a point of Constitution less, and from Constitution 14 a share of the
    // hit points above those rolled.
    private static void Raise(PoolCharacter character)
    {
        if (!RevivalRules.IsDead(character))
        {
            return;
        }
        character.Effects.RemoveAll(effect => effect.Id is AnimateDead or Poisoned);
        character.CurrentHitPoints = 1;
        character.Status = CreatureStatus.Okay;
        var constitution = character.Score(Ability.Constitution);
        if (constitution > 0)
        {
            character.Abilities[(int)Ability.Constitution] = --constitution;
        }
        var loss = Math.Max(0, character.MaximumHitPoints - character.RolledHitPoints);
        if (constitution < 14)
        {
            return;
        }
        // The levels share the hit points: a fighter level counts the Constitution over 14, another one 1, or 2 above 15.
        var fighter = character.Level(CharacterClass.Fighter);
        var shares = unchecked((byte)Enumerable.Range(0, character.ClassLevels.Length).Sum(index =>
            character.ClassLevels[index] * (index == (int)CharacterClass.Fighter ? constitution - 14
                : constitution > 15 ? 2 : 1)));
        if (shares > 0)
        {
            loss /= shares;
        }
        if (constitution < 17 || fighter > 0)
        {
            character.MaximumHitPoints = unchecked((byte)(character.MaximumHitPoints - loss));
        }
    }

    // OVL24.PAS:739, HealCharacter: one with mummy rot is not healed.
    private static void Heal(PoolCharacter character, int amount)
    {
        if (character.Effects.All(effect => effect.Id != MummyDisease))
        {
            PoolDamageRules.Heal(character, amount);
        }
    }
}
