using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class EffectCureService
{
    public EffectCureResult Cure(
        Character character,
        EffectId effect)
    {
        ArgumentNullException.ThrowIfNull(character);
        var removed =
            character.RemoveEffect(effect);
        return removed
            ? new(
                true,
                $"{character.Identity.Name} is cured")
            : new(false, null);
    }
}
