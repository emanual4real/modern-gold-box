using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Presentation.Tests;

// CoK temple.pas:ConfirmCureAnyway and ConfirmCureCost (36-79), and Pool of Radiance OVL04.PAS:80-135.
public sealed class TempleChargeTests
{
    private sealed class Member : IPartyMember
    {
        public string Name => "Tas";
        public bool InPlay => true;
        public bool ReadyToTrain => false;
        public bool IsOpponent => false;
        public int CurrentHitPoints => 1;
        public int MaximumHitPoints => 12;
        public int ArmorClass => 5;
    }

    // Runs a service, answering its questions in turn; what came out, and whether the cure was asked for.
    private static (List<string> Steps, bool Cured) Run(string? notNeeded, IReadOnlyList<string>? result, params bool[] answers)
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        var cured = false;
        var steps = new List<string>();
        var next = 0;
        foreach (var step in TempleCharge.Steps(
            text, new PartyRosterPanel(text), new Member(), notNeeded, "Cure Blindness", 500, "steel",
            () =>
            {
                cured = true;
                return result;
            }))
        {
            switch (step)
            {
                case TempleQuestion question:
                    steps.Add(question.Query);
                    question.Answer(answers[next++]);
                    break;
                case TempleRefusal refusal:
                    steps.Add(refusal.Message);
                    break;
                default:
                    steps.Add("notice");
                    break;
            }
        }
        return (steps, cured);
    }

    [Fact]
    public void ACureNotNeededIsAskedAboutBeforeThePrice()
    {
        var (steps, cured) = Run("is not blind.", ["is cured."], true, true);

        Assert.Equal([ShopTempleScreen.CastAnywayPrompt, TempleCharge.PayQuery, "notice"], steps);
        Assert.True(cured);
    }

    [Theory]
    [InlineData("is not blind.", ShopTempleScreen.CastAnywayPrompt)]
    [InlineData(null, TempleCharge.PayQuery)]
    public void ANoEndsTheServiceWithNothingDone(string? notNeeded, string asked)
    {
        var (steps, cured) = Run(notNeeded, ["is cured."], false);

        Assert.Equal([asked], steps);
        Assert.False(cured);
    }

    [Fact]
    public void APriceThatCannotBePaidIsRefused() =>
        Assert.Equal([TempleCharge.PayQuery, ShopTempleScreen.NotEnoughMoneyText], Run(null, null, true).Steps);
}
