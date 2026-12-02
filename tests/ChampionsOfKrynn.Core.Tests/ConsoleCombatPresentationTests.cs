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
        var target = new CombatantState(
            new Character(
                new CharacterIdentity(
                    new(3),
                    "C3",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new()),
            CombatSide.Enemy,
            new(3, 2),
            isPartyMember: false);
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
                    new(CombatAiIntent.MeleeAttack, new(3)),
                    Sweep: new(
                    [
                        (target, new(
                            true,
                            20,
                            4,
                            4,
                            CreatureStatus.Okay,
                            0)),
                    ])),
            ],
            [new(CombatOutcome.PlayerVictory, 1, 1, 0, [])]);

        presentation.WriteEncounter(encounter);

        Assert.Contains("AI intent: MeleeAttack targeting 3", writer.ToString());
        Assert.Contains("Sweep attack against 3: Attack hit for 4 damage", writer.ToString());
        Assert.Contains("Round 1", writer.ToString());
        Assert.Contains("Combat ended: PlayerVictory", writer.ToString());
    }
}
