using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class SavingThrowConditionService
{
    public static IReadOnlyList<EffectId> EffectIds { get; } =
    [
        new(94),
        new(8),
        new(9),
        KnownEffectIds.ResistCold,
        KnownEffectIds.Shield,
        new(20),
        KnownEffectIds.Blind,
        KnownEffectIds.Cursed,
        new(45),
        new(46),
        KnownEffectIds.Prayer,
        KnownEffectIds.RingFireRes,
        KnownEffectIds.ImmuneParalysisPoison,
        KnownEffectIds.FireVulnerable,
        KnownEffectIds.ColdVulnerable,
    ];

    public int Apply(
        Character character,
        int roll,
        int saveType,
        int modifier = 0,
        Character? opposingCharacter = null,
        DamageElement element = DamageElement.None)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentOutOfRangeException.ThrowIfNegative(roll);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(
            roll,
            byte.MaxValue);
        var adjusted = unchecked((byte)(
            roll +
            character.SavingThrows.Bonus +
            modifier +
            character.Runtime.SavingThrowScratchAdjustment));
        var effects = new EffectModifierService();
        foreach (var effectId in EffectIds)
        {
            if (!character.HasEffect(effectId))
            {
                continue;
            }

            if (effectId == KnownEffectIds.ImmuneParalysisPoison &&
                saveType == 0)
            {
                adjusted = 100;
                continue;
            }

            var kind = ElementalKind(effectId, element);
            if (kind is null)
            {
                continue;
            }

            adjusted = unchecked((byte)(
                adjusted +
                effects.GetEffectModifier(
                    character,
                    effectId,
                    kind.Value,
                    saveType,
                    opposingCharacter)));
        }

        return adjusted;
    }

    private static EffectModifierKind? ElementalKind(
        EffectId effectId,
        DamageElement element)
    {
        if (effectId == KnownEffectIds.ResistCold)
        {
            return element == DamageElement.Cold
                ? EffectModifierKind.ColdSave
                : null;
        }

        if (effectId == new EffectId(20) ||
            effectId == KnownEffectIds.RingFireRes)
        {
            return element == DamageElement.Fire
                ? EffectModifierKind.FireSave
                : null;
        }

        if (effectId == KnownEffectIds.FireVulnerable)
        {
            return element == DamageElement.Cold
                ? EffectModifierKind.ColdSave
                : null;
        }

        if (effectId == KnownEffectIds.ColdVulnerable)
        {
            return element == DamageElement.Fire
                ? EffectModifierKind.FireSave
                : null;
        }

        return EffectModifierKind.SavingThrow;
    }
}
