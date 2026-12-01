using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ConsoleCombatPresentationTests
{
    [Fact]
    public void WritesAttackRoundDecisionAndEndMessages()
    {
        var writer = new StringWriter();
        var presentation = new ConsoleCombatPresentation(writer);

        presentation.WriteAttack(new(
            true,
            15,
            6,
            4,
            CreatureStatus.Okay,
            0));
        presentation.WriteRound(new(
            CombatOutcome.Continuing,
            2,
            1,
            2,
            []));
        presentation.WriteDecision(new(
            CombatAiIntent.Move,
            new(4)));
        presentation.WriteEnd(new(
            CombatOutcome.PlayerVictory,
            3,
            1,
            0,
            new Dictionary<CharacterId, IReadOnlyList<Magic.EffectId>>()));

        var text = writer.ToString();
        Assert.Contains("hit for 4 damage", text);
        Assert.Contains("Round 2", text);
        Assert.Contains("targeting 4", text);
        Assert.Contains("PlayerVictory", text);
    }
}
