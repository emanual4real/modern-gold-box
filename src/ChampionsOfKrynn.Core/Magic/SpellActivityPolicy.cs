using Krynn.Core.Magic;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Magic;

public static class SpellActivityPolicy
{
    public static SpellActivityResult Check(
        Character character,
        SpellActivity activity,
        bool antiMagicArea = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        var refusal = SpellStudyRules.ActivityRefusal(
            activity, antiMagicArea, character.Status == CreatureStatus.Animated, character.InPlay);
        return refusal is null ? new(true) : new(false, refusal);
    }
}
