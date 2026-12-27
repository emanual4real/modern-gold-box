using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Tests;

// CoK and DKK chargen.pas:CreateCharacterMenu, PoR OVL16.PAS:740-826.
public sealed class AbilityAgeRulesTests
{
    private static readonly AgeBrackets Human = new(20, 40, 60, 90);

    [Theory]
    [InlineData(20, new[] { 12, 12, 11, 12, 12, 12 })]
    [InlineData(21, new[] { 13, 12, 12, 12, 12, 12 })]
    [InlineData(41, new[] { 12, 13, 13, 12, 11, 12 })]
    [InlineData(61, new[] { 10, 13, 14, 10, 10, 12 })]
    [InlineData(91, new[] { 9, 14, 15, 9, 9, 12 })]
    public void AScoreChangesAboveEachBracket(int age, int[] scores) =>
        Assert.Equal(scores, Enumerable.Range(0, 6).Select(ability => AbilityAgeRules.Adjust(ability, 12, age, Human)));

    [Theory]
    [InlineData(5, "05")]
    [InlineData(76, "76")]
    [InlineData(100, "00")]
    public void ExceptionalStrengthShowsAsTwoDigits(int percentile, string text) =>
        Assert.Equal(text, CharacterWords.ExceptionalStrength(percentile));
}
