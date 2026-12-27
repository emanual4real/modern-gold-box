using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using Krynn.Core.Combat.Effects;

namespace Krynn.Core.Combat;

/// <summary>
/// cbtacts.pas (DKK line numbers): turning undead (CombatTurnUndead 681, FindTurnUndeadTarget 747) and the sweep attack on level-0
/// enemies (SweepAttack 611). A game derives from it to answer what they ask of its characters and attacks.
/// </summary>
/// <param name="finder">Finds the creatures in range.</param>
/// <param name="random">The random numbers.</param>
// Unimplemented: the messages ("Nothing happens") and the map centering.
public abstract class CombatSpecialActions<TCreature>(TargetFinder<TCreature> finder, IRandom random)
    where TCreature : CombatCreature, IKrynnEffectSubject
{
    private readonly TargetFinder<TCreature> finder = finder;

    // What the game answers.

    /// <summary>The turning table's column for the cleric or paladin.</summary>
    protected abstract int TurnColumn(TCreature creature);

    protected abstract int UndeadLevel(TCreature creature);

    /// <summary>The turning table.</summary>
    protected virtual TurnUndeadTable Table => TurnUndeadTable.Default;

    /// <summary>A destroyed creature is out of play.</summary>
    protected abstract void TakeOutOfPlay(TCreature creature);

    /// <summary>One melee attack; true when the turn is over.</summary>
    protected abstract bool MakeAttack(TCreature attacker, TCreature target);

    private readonly DiceRoller dice = new(random);

    /// <summary>zone0^.columnOffset: columns the zone takes off the turning table's column.</summary>
    public byte ColumnOffset { get; set; }

    /// <summary>FxEngine.PutOutOfPlayWithStatus: takes a turned creature out of the fight (it runs).</summary>
    public Action<TCreature, CreatureStatus>? PutOutOfPlay { get; set; }

    /// <summary>CbtMap.CreatureDowned: a destroyed creature falls.</summary>
    public Action<TCreature>? CreatureDowned { get; set; }

    /// <summary>CharHlp.PrintCreatureMessage (creature and text, with the pause after it) or, with no creature, PrintBottomLine.</summary>
    public Action<TCreature?, string, bool>? Message { get; set; }

    /// <summary>CharHlp.CountTeams.</summary>
    public Action? CountTeams { get; set; }

    /// <summary>GDVars.attackDone: whether the last attack ended the turn (set by the sweep's attacks and by turning undead).</summary>
    public bool AttackDone { get; private set; }

    /// <summary>cbtacts.pas:FindTurnUndeadTarget (<see cref="TurnUndeadRules.FindTarget"/>).</summary>
    public TCreature? FindTurnUndeadTarget(TCreature creature, ref int levelCap) =>
        TurnUndeadRules.FindTarget(new TurnHost(this, creature), ref levelCap);

    /// <summary>
    /// cbtacts.pas:CombatTurnUndead: turns the undead in sight (<see cref="TurnUndeadRules"/>) and ends the creature's turn.
    /// </summary>
    /// <returns>Whether any undead was turned or destroyed.</returns>
    public bool CombatTurnUndead(TCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        // cbtacts.pas:693-695: "turns undead..." and the text delay.
        Message?.Invoke(creature, "turns undead...", true);
        creature.TurnAttempts++;
        var column = TurnColumn(creature);
        var (_, any) = TurnUndeadRules.Resolve(column, Table, dice, new TurnHost(this, creature));
        if (!any)
        {
            Message?.Invoke(null, "nothing happens", false);
        }
        CountTeams?.Invoke();
        AttackDone = CombatAi<TCreature>.EndActions(creature);
        return any;
    }

    private sealed class TurnHost(CombatSpecialActions<TCreature> actions, TCreature creature) : ITurnUndeadHost<TCreature>
    {
        public IReadOnlyList<TCreature> EnemiesInSight()
        {
            actions.finder.CountTargets(creature, 255, false);
            return [.. actions.finder.TargetIndices.OfType<TCreature>()];
        }

        public int UndeadLevel(TCreature candidate) => actions.UndeadLevel(candidate);

        public void Turn(TCreature target)
        {
            // fxengine.pas:710: PutOutOfPlayWithStatus prints the message and pauses.
            if (target.Character.InPlay)
            {
                actions.Message?.Invoke(target, "is turned", true);
            }
            actions.PutOutOfPlay?.Invoke(target, CreatureStatus.Running);
        }

        public void Destroy(TCreature target)
        {
            actions.Message?.Invoke(target, "is destroyed", false);
            actions.CreatureDowned?.Invoke(target);
            target.Character.Status = CreatureStatus.Gone;
            actions.TakeOutOfPlay(target);
        }
    }

    /// <summary>
    /// cbtacts.pas:SweepAttack: against an adjacent level-0 enemy, when the attacker's sweep budget exceeds its attacks left and more
    /// level-0 enemies stand next to it than it has attacks left, it makes one attack on each of up to its budget of them, the chosen foe first.
    /// </summary>
    // DECIDED (user, 2026-12-23, Fix; CH-D2): cbtacts.pas:620 compares the attacks left with a sweep budget that DKK's source never sets above 0; the budget is
    // now set at the start of the turn as in CoK (see TCreature.SweepTargets).
    public bool SweepAttack(TCreature character, TCreature foe)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(foe);
        if (character.AttacksLeft1 >= character.SweepTargets || foe.HighestLevel != 0
            || finder.Distance(character, foe) != 1)
        {
            return false;
        }

        var count = finder.CountTargets(character, 1, false);
        var list = finder.TargetIndices.ToList();
        var sourceIndex = 0;
        var available = 0;
        for (var index = 0; index < count; index++)
        {
            if (ReferenceEquals(list[index], foe))
            {
                sourceIndex = index;
            }

            if (list[index]!.HighestLevel == 0)
            {
                available++;
            }
        }

        if (available <= character.AttacksLeft1)
        {
            return false;
        }

        available = Math.Min(available, character.SweepTargets);
        Message?.Invoke(character, "sweeps", true); // cbtacts.pas:633 GDConsts.sweepsText
        if (!ReferenceEquals(list[0], foe))
        {
            list[sourceIndex] = list[0];
            list[0] = foe;
        }

        for (var index = 0; index < count; index++)
        {
            if (available > 0 && list[index]!.HighestLevel == 0)
            {
                var target = list[index]!;
                AttackFacing.Note(character, target);
                character.AttacksLeft1 = 1;
                AttackDone = MakeAttack(character, target);
                available--;
            }
        }

        return true;
    }
}
