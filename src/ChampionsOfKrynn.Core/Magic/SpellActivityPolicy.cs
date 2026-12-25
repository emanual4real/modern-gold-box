using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public static class SpellActivityPolicy
{
    public static SpellActivityResult Check(
        Character character,
        SpellActivity activity,
        bool antiMagicArea = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        if (activity == SpellActivity.Cast && antiMagicArea)
        {
            return new(false, "cannot cast spells in this area");
        }

        if (character.Status == CreatureStatus.Animated || !character.InPlay)
        {
            return new(false, activity switch
            {
                SpellActivity.Cast => "is in no condition to cast any spells",
                SpellActivity.Memorize => "is in no condition to memorize spells",
                SpellActivity.Scribe => "is in no condition to scribe any scrolls",
                _ => throw new ArgumentOutOfRangeException(nameof(activity)),
            });
        }

        return new(true);
    }
}
