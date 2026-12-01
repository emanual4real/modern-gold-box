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

    [Fact]
    public void WritesEncounterActionLog()
    {
        var writer = new StringWriter();
        var presentation = new ConsoleCombatPresentation(writer);
        var encounter = new CombatEncounterResult(
            new(
                CombatOutcome.PlayerVictory,
                1,
                1,
                0,
                new Dictionary<CharacterId, IReadOnlyList<Magic.EffectId>>()),
            [
                new(
                    1,
                    new(1),
                    new(CombatAiIntent.Move, new(2))),
            ],
            [new(CombatOutcome.PlayerVictory, 1, 1, 0, [])]);

        presentation.WriteEncounter(encounter);

        Assert.Contains("AI intent: Move targeting 2", writer.ToString());
        Assert.Contains("Round 1", writer.ToString());
        Assert.Contains("Combat ended: PlayerVictory", writer.ToString());
    }
}
