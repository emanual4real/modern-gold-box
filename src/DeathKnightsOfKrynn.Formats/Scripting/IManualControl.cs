using DeathKnightsOfKrynn.Core.Combat;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// The player at a party member's turn (combat.pas:ManualControl, 285-415): the screen shows the combat menu and carries out the commands
/// through <see cref="ManualActions"/>. The turn is a sequence of steps; it yields while it waits for the player's keys.
/// </summary>
public interface IManualControl
{
    /// <summary>One turn of <paramref name="creature"/>, over when the sequence ends.</summary>
    IEnumerable<bool> Turn(RoundCreature creature, ManualActions actions);

    /// <summary>combat.pas:446-448: "continue battle? " once the party has won; the answer is true for yes. The default says no.</summary>
    IEnumerable<bool> ContinueBattle(Action<bool> answer)
    {
        answer(false);
        yield break;
    }
}

/// <summary>Where a fight finds the player's control and the actions that control uses; the host sets <see cref="Control"/>.</summary>
public sealed class ManualHook
{
    public IManualControl? Control { get; set; }

    public ManualActions? Actions { get; set; }

    /// <summary>The knights who led an NPC back to the player's control as the fight began (cbtacts.pas:UseLeadership), first announced.</summary>
    public IReadOnlyList<(RoundCreature Leader, RoundCreature Led)> Leadership { get; set; } = [];
}
