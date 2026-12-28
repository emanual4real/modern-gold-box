using Krynn.Core.Magic;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class SpellActivityPolicyTests
{
    [Theory]
    [InlineData(SpellActivity.Cast, "cast any spells")]
    [InlineData(SpellActivity.Memorize, "memorize spells")]
    [InlineData(SpellActivity.Scribe, "scribe any scrolls")]
    public void AnimatedCharacterCannotPerformSpellActivity(SpellActivity activity, string message)
    {
        var character = CreateCharacter();
        character.Status = CreatureStatus.Animated;

        var result = SpellActivityPolicy.Check(character, activity);

        Assert.False(result.Allowed);
        Assert.Contains(message, result.FailureReason);
    }

    [Fact]
    public void AntiMagicOnlyBlocksCasting()
    {
        var character = CreateCharacter();

        Assert.False(SpellActivityPolicy.Check(character, SpellActivity.Cast, antiMagicArea: true).Allowed);
        Assert.True(SpellActivityPolicy.Check(character, SpellActivity.Memorize, antiMagicArea: true).Allowed);
        Assert.True(SpellActivityPolicy.Check(character, SpellActivity.Scribe, antiMagicArea: true).Allowed);
    }

    [Fact]
    public void OutOfPlayCharacterCannotPerformSpellActivity()
    {
        var character = CreateCharacter();
        character.InPlay = false;

        Assert.False(SpellActivityPolicy.Check(character, SpellActivity.Cast).Allowed);
    }

    private static Character CreateCharacter() =>
        new(
            new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
