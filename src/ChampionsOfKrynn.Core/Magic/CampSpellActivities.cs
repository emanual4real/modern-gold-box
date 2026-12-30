using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

using Krynn.Core.Magic;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Magic;

public static class CampSpellActivities
{
    public static void ResetMemorize(Character character) => SpellStorageRules.ResetMemorize(character);

    public static void ResetScribe(Character character) => SpellStorageRules.ResetScribe(character);

    public static void ResetParty(IEnumerable<Character> party)
    {
        ArgumentNullException.ThrowIfNull(party);
        foreach (var character in party)
        {
            // DECIDED: user override (CoK). Spells waiting to be
            // memorized are kept, as in DKK (camp.pas:192-200);
            // camp.pas:201-211 also clears them.
            character.Spells.SpellPreparation = 0;
            ResetScribe(character);
        }
    }
}
