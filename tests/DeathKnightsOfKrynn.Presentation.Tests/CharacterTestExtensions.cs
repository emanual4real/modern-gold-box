using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Presentation.Tests;

internal static class CharacterTestExtensions
{
    /// <summary>A copy of the character with the edit applied, for a test that needs the original left as it was.</summary>
    public static DeathKnightsCharacter With(this DeathKnightsCharacter character, Action<DeathKnightsCharacter> edit)
    {
        var copy = character.Clone();
        edit(copy);
        return copy;
    }
}
