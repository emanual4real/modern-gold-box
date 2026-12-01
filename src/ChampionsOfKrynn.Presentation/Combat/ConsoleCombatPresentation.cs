using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Presentation.Combat;

public sealed class ConsoleCombatPresentation
{
    private readonly TextWriter output;

    public ConsoleCombatPresentation(TextWriter output)
    {
        this.output = output ?? throw new ArgumentNullException(nameof(output));
    }

    public void WriteRound(CombatRoundResult result)
    {
        output.WriteLine(
            $"Round {result.Round}: {result.PlayerSurvivors} player, " +
            $"{result.EnemySurvivors} enemy survivors.");
        foreach (var effect in result.ExpiredEffects)
        {
            output.WriteLine($"Effect {effect.Id.Value} expired.");
        }
    }

    public void WriteAttack(CombatAttackResult result)
    {
        output.WriteLine(
            result.Hit
                ? $"Attack hit for {result.DamageApplied} damage ({result.AttackRoll})."
                : $"Attack missed ({result.AttackRoll}).");
    }

    public void WriteDecision(CombatAiDecision decision)
    {
        output.WriteLine(
            decision.Target is { } target
                ? $"AI intent: {decision.Intent} targeting {target.Value}."
                : $"AI intent: {decision.Intent}.");
    }

    public void WriteEnd(CombatEndResult result)
    {
        output.WriteLine(
            $"Combat ended: {result.Outcome} after {result.Round} round(s).");
    }
}
