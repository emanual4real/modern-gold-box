using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Magic;

namespace DeathKnightsOfKrynn.Core.Combat;

/// <summary>
/// What the fight loop needs from the rest of the game, each the source's call named beside it. The port does not hold
/// these systems yet (effects, the clock, the view, the menus and the AI), so the host supplies them.
/// </summary>
// Audited 2026-12-23: FightAiServices and FightServices implement these services (effects, area and terrain upkeep, bandaging, aging
// deaths, leadership, the AI turn and the manual turn). What they leave out is display only: the turn display and scroll, the combat
// start screen and the yes-no menu of the end of the round (see their headers).
public interface ICombatLoopServices : IRoundStartServices<RoundCreature>
{
    /// <summary>CbtActs.UseLeadership and CombatSt.CombatStart (combat.pas:99-100).</summary>
    void PrepareFight();

    /// <summary>FxEngine.TriggerEffectsWithCondition(condition, creature); the creature's character may change.</summary>
    void TriggerEffects(RoundCreature creature, int condition);

    /// <summary>
    /// combat.pas:251-257: the creature becomes the current one, the view centers on it, CharHlp.RecalcStats runs and its
    /// statistics are shown. RecalcStats may change <see cref="RoundCreature.Character"/>.
    /// </summary>
    void BeginTurn(RoundCreature creature);

    /// <summary>combat.pas:239-266: a creature that has initiative acts: the AI when quick-fighting, else the player.</summary>
    void Act(RoundCreature creature);

    /// <summary>
    /// <see cref="Act"/> as steps: a service that must wait for the player yields <c>true</c> until the choice is made. The default does
    /// the whole turn at once.
    /// </summary>
    IEnumerable<bool> ActSteps(RoundCreature creature)
    {
        Act(creature);
        yield break;
    }

    /// <summary>GameTime.AdvanceTime(1, 1): one round passes.</summary>
    void AdvanceRound();

    /// <summary>FxEngine.CountDownAreaEffects(False).</summary>
    void CountDownAreaEffects();

    /// <summary>CbtActs.UpdateHostileHpPercent.</summary>
    void UpdateHostileHpPercent();

    /// <summary>FxEngine.ConsiderTerrainEffects(creature, 0).</summary>
    void ConsiderTerrainEffects(RoundCreature creature);

    /// <summary>CharHlp.BandageDying(False): true when someone was bandaged, which prints the dying-teammate line.</summary>
    bool BandageDying();

    /// <summary>CbtMap.ScrollView back to the middle of the arena.</summary>
    void CenterView();

    /// <summary>The "continue the battle" yes/no menu; true for yes.</summary>
    bool AskContinueBattle();

    /// <summary>
    /// The same question as steps, for a screen that waits on the player: it yields while it waits and reports the answer (true for yes). The default
    /// asks <see cref="AskContinueBattle"/> at once.
    /// </summary>
    IEnumerable<bool> ContinueBattleSteps(Action<bool> answer)
    {
        answer(AskContinueBattle());
        yield break;
    }

    /// <summary>FxEngine.RemoveEffectsHp0(creature).</summary>
    void RemoveEffectsAtZeroHitPoints(RoundCreature creature);

    /// <summary>The rest of combat.pas:CombatDoneCleanup: frees the clouds and the arena, the icon and the palette.</summary>
    void FinishCleanup();

    /// <summary>Combat.AgingDeaths, run after the fight when GDVars.agePassFlag is set.</summary>
    void AgingDeaths();

    /// <summary>
    /// The same as steps, for a screen that shows its messages: it yields while it waits. The default runs <see cref="AgingDeaths"/>.
    /// </summary>
    IEnumerable<bool> AgingDeathSteps()
    {
        AgingDeaths();
        yield break;
    }
}

/// <summary>
/// The fight loop of combat.pas (DKK): CombatMain (lines 98-136), CreatureAction (239-266), EndOfRound (417-449) and
/// CombatDoneCleanup (43-70), over <see cref="RoundCreature"/>s given in party-list order.
/// </summary>
public sealed class CombatLoop(
    IReadOnlyList<RoundCreature> creatures,
    CombatState state,
    ICombatLoopServices services,
    IRandom random,
    bool demoMode = false)
{
    private const int PlayerSide = 0;
    private const int EnemySide = 1;

    // c_cond.pas: the conditions the loop fires.
    private const int TurnStart = 7;
    private const int ActionStart = 15;
    private const int RoundEnd = 19;
    private const int NotCasting = 21;
    private const int FightStart = 24;

    private readonly DiceRoller dice = new(random);
    private readonly int[] teamCount = new int[2];

    /// <summary>GDVars.zone1^.surprise: bit 0 the party, bit 1 the monsters; cleared after the first round's setup.</summary>
    public byte SurpriseMask { get; set; }

    /// <summary>GDVars.agePassFlag.</summary>
    public bool AgePassPending { get; set; }

    /// <summary>GDVars.turnIndex, 1-based, of the creature acting.</summary>
    public int TurnIndex { get; private set; }

    private List<RoundCreature> order = [];

    /// <summary>
    /// cbtacts.pas:CastSpellCombat (1223-1235): a spell that takes time moves the caster later in this round's order: past each creature
    /// after it with a higher initiative, or an equal one on a coin flip, and the turn index steps back so the creature that moves up
    /// acts next.
    /// </summary>
    public void DelayTurn(RoundCreature current)
    {
        ArgumentNullException.ThrowIfNull(current);
        var position = TurnIndex - 1;
        while (position + 1 < order.Count
            && (order[position + 1].Initiative > current.Initiative
                || (order[position + 1].Initiative == current.Initiative && dice.Roll(1, 2) == 1)))
        {
            order[position] = order[position + 1];
            position++;
        }

        order[position] = current;
        TurnIndex--;
    }

    /// <summary>
    /// combat.pas:ManualControl, Delay (#7, 375-385): the creature's initiative becomes 1 and it goes to the end of this round's order; the
    /// turn index steps back so the creature that takes its place acts next.
    /// </summary>
    public void DelayToEnd(RoundCreature current)
    {
        ArgumentNullException.ThrowIfNull(current);
        current.Initiative = 1;
        order.RemoveAt(TurnIndex - 1);
        order.Add(current);
        TurnIndex--;
    }

    /// <summary>GDVars.teamCount of the party and the monsters.</summary>
    public (int Party, int Enemy) TeamCount => (teamCount[PlayerSide], teamCount[EnemySide]);

    /// <summary>charhlp.pas:1373-1384. Counts the enabled creatures of each side.</summary>
    public void CountTeams()
    {
        teamCount[PlayerSide] = 0;
        teamCount[EnemySide] = 0;
        foreach (var creature in creatures)
        {
            if (creature.Character.Enabled)
            {
                // The source indexes teamCount by side; the sides are 0 and 1.
                teamCount[creature.Character.Combat.Side]++;
            }
        }
    }

    /// <summary>combat.pas:CombatMain, lines 98-136, played to the end.</summary>
    public void Run()
    {
        foreach (var _ in Steps())
        {
        }
    }

    /// <summary>
    /// combat.pas:CombatMain, lines 98-136, a step at a time: the loop pauses (<c>yield return true</c>) after each creature's turn and
    /// wherever <see cref="ICombatLoopServices.ActSteps"/> waits, so a screen can show the fight or ask the player. Each step is
    /// where the source's loop would block.
    /// </summary>
    public IEnumerable<bool> Steps()
    {
        var finished = false;
        state.InCombat = true;
        services.PrepareFight();
        CountTeams();
        var done = teamCount[PlayerSide] == 0 || teamCount[EnemySide] == 0;
        foreach (var creature in creatures)
        {
            services.TriggerEffects(creature, FightStart);
        }

        while (!done)
        {
            CountTeams();
            foreach (var creature in creatures)
            {
                CombatRoundStart.BeginRound(creature, SurpriseMask, state.RoundNumber, dice, services);
            }

            SurpriseMask = 0;
            order = [.. CombatOrder.Order(creatures, c => c.Initiative, random)];
            TurnIndex = 1;
            while (TurnIndex - 1 < order.Count && !done)
            {
                foreach (var wait in CreatureAction(order[TurnIndex - 1]))
                {
                    yield return wait;
                }

                TurnIndex++;
                CountTeams();
                if ((teamCount[PlayerSide] == 0 || teamCount[EnemySide] == 0 || state.RoundNumber >= state.RoundLimit)
                    && !finished)
                {
                    done = true;
                    finished = true;
                }
            }

            EndOfRound(ref done);
            if (teamCount[PlayerSide] > 0 && teamCount[EnemySide] == 0 && !demoMode)
            {
                // combat.pas:446-448: the party has won; the player may go on fighting.
                var continued = false;
                foreach (var wait in services.ContinueBattleSteps(yes => continued = yes))
                {
                    yield return wait;
                }

                if (continued)
                {
                    done = false;
                }
            }
        }

        if (AgePassPending || creatures.Any(creature => creature.Character.AgedSinceFight))
        {
            foreach (var wait in services.AgingDeathSteps())
            {
                yield return wait;
            }

            // combat.pas:182.
            AgePassPending = false;
            foreach (var creature in creatures)
            {
                creature.Character.AgedSinceFight = false;
            }
        }

        DoneCleanup();
    }

    /// <summary>combat.pas:CreatureAction, lines 239-266.</summary>
    private IEnumerable<bool> CreatureAction(RoundCreature creature)
    {
        creature.AttacksTaken = 0;
        creature.AttackAngles = 0;
        creature.Guarding = false;
        services.TriggerEffects(creature, TurnStart);
        if (creature.Initiative <= 0)
        {
            yield break;
        }

        // A finished turn's marker: 20 becomes 19 (line 249).
        if (creature.Initiative == 20)
        {
            creature.Initiative = 19;
        }

        services.BeginTurn(creature);
        services.TriggerEffects(creature, ActionStart);
        if (creature.SpellCast == 0)
        {
            services.TriggerEffects(creature, NotCasting);
        }

        if (creature.Initiative > 0)
        {
            foreach (var wait in services.ActSteps(creature))
            {
                yield return wait;
            }
        }

        // The turn is over: the screen may show it before the next one starts.
        yield return false;
    }

    /// <summary>combat.pas:EndOfRound, lines 417-449.</summary>
    private void EndOfRound(ref bool done)
    {
        services.AdvanceRound();
        services.CountDownAreaEffects();
        state.RoundNumber++;
        services.UpdateHostileHpPercent();
        foreach (var creature in creatures)
        {
            services.TriggerEffects(creature, RoundEnd);
            services.ConsiderTerrainEffects(creature);
            if (creature.Character.Status == CreatureStatus.Dying)
            {
                creature.DyingTurns++;
                if (creature.DyingTurns > 9)
                {
                    creature.Character.Status = CreatureStatus.Dead;
                }
            }
        }

        // The source prints the dying-teammate line when someone was bandaged; the host's call does that.
        services.BandageDying();
        CountTeams();
        services.CenterView();
        if (teamCount[PlayerSide] == 0 || teamCount[EnemySide] == 0 || state.RoundNumber >= state.RoundLimit)
        {
            done = true;
        }
    }

    /// <summary>combat.pas:CombatDoneCleanup, lines 43-70 (the clouds, arena and palette are the host's).</summary>
    private void DoneCleanup()
    {
        foreach (var creature in creatures)
        {
            if (creature.Character.Effects.Any(e => e.Id == (byte)EffectKind.Charm) &&
                creature.Character.Status == CreatureStatus.Okay)
            {
                // A charmed member that is okay runs while more than one monster stands.
                creature.Character.Status = teamCount[EnemySide] > 1 ? CreatureStatus.Running : CreatureStatus.Okay;
            }

            services.RemoveEffectsAtZeroHitPoints(creature);
        }

        services.FinishCleanup();
    }
}
