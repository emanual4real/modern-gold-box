using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Core;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// cbtacts.pas (DKK): turning undead (CombatTurnUndead 681, FindTurnUndeadTarget 747), the sweep attack on level-0 enemies (SweepAttack
/// 611) and knights' leadership (UseLeadership, LeadershipRoll 2188).
/// </summary>
/// <param name="finder">Finds the creatures in range.</param>
/// <param name="attacks">Makes the sweep's attacks.</param>
/// <param name="random">The random numbers.</param>
// Unimplemented: the messages ("Nothing happens"), the map centering and the leadership
// window (Border.DrawWindowFrame, TextRend.DisplayMessageWindow); the second is returned to the caller to show.
public sealed class CombatSpecialActions(TargetFinder finder, AttackResolver attacks, IRandom random)
{
    private readonly TargetFinder finder = finder;

    private readonly DiceRoller dice = new(random);

    /// <summary>zone0^.columnOffset: columns the zone takes off the turning table's column.</summary>
    public byte ColumnOffset { get; set; }

    /// <summary>FxEngine.PutOutOfPlayWithStatus: takes a turned creature out of the fight (it runs).</summary>
    public Action<RoundCreature, CreatureStatus>? PutOutOfPlay { get; set; }

    /// <summary>CbtMap.CreatureDowned: a destroyed creature falls.</summary>
    public Action<RoundCreature>? CreatureDowned { get; set; }

    /// <summary>CharHlp.PrintCreatureMessage (creature and text, with the pause after it) or, with no creature, PrintBottomLine.</summary>
    public Action<RoundCreature?, string, bool>? Message { get; set; }

    /// <summary>CharHlp.CountTeams.</summary>
    public Action? CountTeams { get; set; }

    /// <summary>GDVars.attackDone: whether the last attack ended the turn (set by the sweep's attacks and by turning undead).</summary>
    public bool AttackDone { get; private set; }

    /// <summary>cbtacts.pas:FindTurnUndeadTarget (<see cref="TurnUndeadRules.FindTarget"/>).</summary>
    public RoundCreature? FindTurnUndeadTarget(RoundCreature creature, ref int levelCap) =>
        TurnUndeadRules.FindTarget(new TurnHost(this, creature), ref levelCap);

    /// <summary>
    /// cbtacts.pas:CombatTurnUndead: turns the undead in sight (<see cref="TurnUndeadRules"/>) and ends the creature's turn.
    /// </summary>
    /// <returns>Whether any undead was turned or destroyed.</returns>
    public bool CombatTurnUndead(RoundCreature creature)
    {
        ArgumentNullException.ThrowIfNull(creature);
        // cbtacts.pas:693-695: "turns undead..." and the text delay.
        Message?.Invoke(creature, "turns undead...", true);
        creature.TurnAttempts++;
        var column = TurnUndeadRules.Column(creature.Character, creature.Character.Identity.Deity, ColumnOffset);
        var (_, any) = TurnUndeadRules.Resolve(column, TurnUndeadTable.Default, dice, new TurnHost(this, creature));
        if (!any)
        {
            Message?.Invoke(null, "nothing happens", false);
        }
        CountTeams?.Invoke();
        AttackDone = CombatAi.EndActions(creature);
        return any;
    }

    private sealed class TurnHost(CombatSpecialActions actions, RoundCreature creature) : ITurnUndeadHost<RoundCreature>
    {
        public IReadOnlyList<RoundCreature> EnemiesInSight()
        {
            actions.finder.CountTargets(creature, 255, false);
            return [.. actions.finder.TargetIndices.OfType<RoundCreature>()];
        }

        public int UndeadLevel(RoundCreature candidate) => candidate.Character.Combat.LevelUndead;

        public void Turn(RoundCreature target)
        {
            // fxengine.pas:710: PutOutOfPlayWithStatus prints the message and pauses.
            if (target.Character.Enabled)
            {
                actions.Message?.Invoke(target, "is turned", true);
            }
            actions.PutOutOfPlay?.Invoke(target, CreatureStatus.Running);
        }

        public void Destroy(RoundCreature target)
        {
            actions.Message?.Invoke(target, "is destroyed", false);
            actions.CreatureDowned?.Invoke(target);
            target.Character.Status = CreatureStatus.Gone;
            target.Character.Enabled = false;
        }
    }

    /// <summary>
    /// cbtacts.pas:SweepAttack: against an adjacent level-0 enemy, when the attacker's sweep budget exceeds its attacks left and more
    /// level-0 enemies stand next to it than it has attacks left, it makes one attack on each of up to its budget of them, the chosen foe first.
    /// </summary>
    // DECIDED (user, 2026-12-23, Fix; CH-D2): cbtacts.pas:620 compares the attacks left with a sweep budget that DKK's source never sets above 0; the budget is
    // now set at the start of the turn as in CoK (see RoundCreature.SweepTargets).
    public bool SweepAttack(RoundCreature character, RoundCreature foe)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(foe);
        if (character.AttacksLeft1 >= character.SweepTargets || foe.Character.Progression.HighestLevel != 0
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

            if (list[index]!.Character.Progression.HighestLevel == 0)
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
            if (available > 0 && list[index]!.Character.Progression.HighestLevel == 0)
            {
                var target = list[index]!;
                AttackFacing.Note(character, target);
                character.AttacksLeft1 = 1;
                AttackDone = attacks.MakeAttack(character, target, false, null);
                available--;
            }
        }

        return true;
    }

    /// <summary>cbtacts.pas:UseLeadership (<see cref="KnightLeadership"/>): the pairs, the first of which the screen announces.</summary>
    public IReadOnlyList<(RoundCreature Leader, RoundCreature Led)> UseLeadership(IReadOnlyList<RoundCreature> creatures) =>
        KnightLeadership.Use(creatures, dice);
}
