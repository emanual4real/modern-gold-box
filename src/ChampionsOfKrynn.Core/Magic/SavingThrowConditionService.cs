using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class SavingThrowConditionService
{
    public static IReadOnlyList<EffectId> EffectIds { get; } =
    [
        new(EffectKind.ConstitutionSaveBonus),
        new(EffectKind.ProtectionFromEvil),
        new(EffectKind.ProtectionFromGood),
        KnownEffectIds.ResistCold,
        KnownEffectIds.Shield,
        new(EffectKind.ResistFire),
        KnownEffectIds.Blind,
        KnownEffectIds.Cursed,
        new(EffectKind.ProtectionFromEvilRadius),
        new(EffectKind.ProtectionFromGoodRadius),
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
        return ApplyEffects(
            character,
            unchecked((byte)(roll + character.SavingThrows.Bonus + modifier)),
            saveType,
            opposingCharacter,
            element);
    }

    /// <summary>The condition 12 effects over a total already made of the roll, the save bonus and the modifier.</summary>
    public int ApplyEffects(
        Character character,
        int total,
        int saveType,
        Character? opposingCharacter = null,
        DamageElement element = DamageElement.None)
    {
        ArgumentNullException.ThrowIfNull(character);
        var adjusted = total;
        var effects = new EffectModifierService();
        foreach (var effectId in EffectIds)
        {
            // fxengine.pas:309-342 TriggerEffect: the first own node, or for
            // 45, 46 and 49 an aura carrier's (Character.AuraScope).
            var node = character.FindTriggerNode(effectId);
            if (node is null)
            {
                continue;
            }

            if (effectId == KnownEffectIds.ImmuneParalysisPoison &&
                saveType == 0)
            {
                adjusted = 100;
                continue;
            }

            if (effectId == KnownEffectIds.Shield)
            {
                // effhndlr.pas:892-896 EffShield: a stored acCur[0] below
                // 57 becomes 57 each time condition 12 triggers it. The
                // port keeps the decoded armor class (60 - acCur[0]), so
                // an armor class above 3 becomes 3, as on application
                // (EffectHandlerDispatcher).
                // effhndlr.pas:896 also zeroes GDVars.currentDamage when
                // GDVars.currentSpell is 15. The port omits it because it
                // changes no behavior: currentSpell is 15 only inside the
                // Magic Missile handler (magic.pas:971-973), whose own
                // ResolveSpell rolls no save (saveEffect 0, magic.pas:855),
                // so only a nested handler save (e.g. effhndlr.pas:1373 on
                // removal) can reach here, and every later read of
                // currentDamage is preceded by an assignment
                // (fxengine.pas:980, cbtacts.pas:274-282, 793). Magic
                // Missile's own Shield cancellation is ported in
                // CombatIncomingDamageEffectService.
                character.Runtime.FrontArmorClass = Math.Min(
                    character.Runtime.FrontArmorClass ??
                        character.Progression.BaseArmorClass,
                    60 - 57);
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
                    opposingCharacter,
                    node)));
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

        if (effectId == new EffectId(EffectKind.ResistFire) ||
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
