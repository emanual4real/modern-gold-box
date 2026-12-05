using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Console;
using ChampionsOfKrynn.Presentation.Combat;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Console.Combat;

public sealed class ConsoleCombatPresentation : ICombatPresentation
{
    private readonly ITextOutput output;

    public ConsoleCombatPresentation(TextWriter output)
        : this(new TextWriterOutput(output))
    {
    }

    public ConsoleCombatPresentation(ITextOutput output)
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

    public void WriteSpellEvents(
        IReadOnlyList<SpellPresentationEvent>? events)
    {
        if (events is null)
        {
            return;
        }

        foreach (var presentationEvent in events.Where(presentationEvent =>
                     presentationEvent.Kind == SpellPresentationEventKind.CastMessage ||
                     presentationEvent.Kind == SpellPresentationEventKind.TargetMessage))
        {
            if (presentationEvent.Text is not null)
            {
                output.WriteLine(presentationEvent.Text);
            }
        }
    }

    public void WriteDecision(CombatAiDecision decision)
    {
        output.WriteLine(
            decision.Target is { } target
                ? $"AI intent: {decision.Intent} targeting {target.Value}."
                : $"AI intent: {decision.Intent}.");
    }

    public void WriteEncounter(CombatEncounterResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        foreach (var action in result.Actions)
        {
            WriteDecision(action.Decision);
            if (action.Attack is not null)
            {
                WriteAttack(action.Attack);
            }

            if (action.Sweep is { } sweep)
            {
                foreach (var attack in sweep.Attacks)
                {
                    output.Write(
                        $"Sweep attack against " +
                        $"{attack.Target.Character.Identity.Id.Value}: ");
                    WriteAttack(attack.Result);
                }
            }

            if (action.Movement is { Moved: true } movement)
            {
                foreach (var triggered in movement.Attacks)
                {
                    output.WriteLine(
                        $"{triggered.Kind} attack by {triggered.Attacker.Value}: " +
                        (triggered.Result.Hit ? "hit" : "missed") + ".");
                }
            }

            if (action.Ranged is not null)
            {
                output.WriteLine(
                    $"Ranged attack consumed {action.Ranged.AmmunitionConsumed} ammunition.");
            }

            WriteSpellEvents(action.Spell?.PresentationEvents);
        }

        foreach (var round in result.Rounds)
        {
            WriteRound(round);
        }

        WriteEnd(result.Outcome);
    }

    public void WriteEnd(CombatEndResult result)
    {
        output.WriteLine(
            $"Combat ended: {result.Outcome} after {result.Round} round(s).");
    }
}
