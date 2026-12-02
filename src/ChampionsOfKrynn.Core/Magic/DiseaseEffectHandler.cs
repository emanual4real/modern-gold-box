using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

internal static class DiseaseEffectHandler
{
    public static bool Remove(Character character, EffectId id, bool effectLocked)
    {
        var effect = character.Effects.FirstOrDefault(effect => effect.Id == id);
        if (effect is null)
            return false;

        if (effect.OnRemove != 0 && IsDiseaseEffect(id))
            Apply(character, id, effect.Strength, effectLocked);
        return character.RemoveEffect(id);
    }

    public static int Apply(Character character, EffectId id, byte strength, bool effectLocked)
    {
        if (!IsDiseaseEffect(id))
            throw new ArgumentOutOfRangeException(nameof(id), id, "Not a disease effect.");
        if (effectLocked)
            return 0;

        if (id == KnownEffectIds.Diseased || id == KnownEffectIds.DiseaseStrength)
        {
            character.AddEffect(new(KnownEffectIds.DiseaseStrength, 60, strength, 1));
            var ability = character.Abilities[Ability.Strength];
            if (ability.Current > 3)
                character.Abilities[Ability.Strength] = ability with { Current = (byte)(ability.Current - 1) };
            else
                AddHelpless(character);
        }

        if (id == KnownEffectIds.Diseased || id == KnownEffectIds.DiseaseHitPoints)
        {
            character.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, strength, 1));
            if (character.CurrentHitPoints <= 1)
                AddHelpless(character);
            else if (!character.HasEffect(KnownEffectIds.CancelDamage) && character.InPlay)
            {
                if (character.Status is CreatureStatus.Okay or CreatureStatus.Animated)
                    character.CurrentHitPoints--;
                else
                {
                    character.CurrentHitPoints = 0;
                    character.InPlay = false;
                }
                return 1;
            }
        }

        return 0;
    }

    private static bool IsDiseaseEffect(EffectId id) =>
        id == KnownEffectIds.Diseased ||
        id == KnownEffectIds.DiseaseStrength ||
        id == KnownEffectIds.DiseaseHitPoints;

    private static void AddHelpless(Character character)
    {
        if (!character.HasEffect(KnownEffectIds.Helpless))
            character.AddEffect(new(KnownEffectIds.Helpless, 0, 255, 0));
    }
}
