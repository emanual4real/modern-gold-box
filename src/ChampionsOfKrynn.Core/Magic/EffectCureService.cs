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
        // PORT DEFECT: fxengine.pas:712 prints 'is Cured' with a capital C.
        // No production caller uses this service; combat records the
        // message as a CombatCreatureMessageEvent instead.
        return removed
            ? new(
                true,
                $"{character.Identity.Name} is cured")
            : new(false, null);
    }
}
