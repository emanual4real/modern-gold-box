using ChampionsOfKrynn.Core.Combat.Effects;
using ChampionsOfKrynn.Core.Magic;
using Krynn.Core.Combat;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat.Shared;

/// <summary>
/// combat.pas (CoK) on the shared fight loop (<see cref="CombatLoop{TCreature}"/>): the start and end of a fight, each creature's turn and
/// the end of a round. The player's turns, the question whether to go on and the aging notices are the screen's, through the hooks.
/// </summary>
// PORT DEFECT: with no <see cref="ManualTurn"/> hook (a test) a party member's turn is the computer's (combat.pas calls ManualControl).
// Unimplemented: the scroll back to the middle of the arena at the end of a round (combat.pas:390).
public sealed class ChampionsFightServices(ChampionsFight fight, ChampionsAiServices ai, GameClock? clock = null)
    : ICombatLoopServices<CombatantState>
{
    private bool prepared;

    /// <summary>Told each time the clock's hours carry into a new day, when the moons on the frame move (gametime.pas:174).</summary>
    public Action? HourCarried { get; set; }

    /// <summary>The player's turn, a step at a time.</summary>
    public Func<CombatantState, IEnumerable<bool>>? ManualTurn { get; set; }

    /// <summary>"Continue Battle:" once the party has won; it reports the answer.</summary>
    public Func<Action<bool>, IEnumerable<bool>>? ContinueBattle { get; set; }

    /// <summary>Shows the warnings and deaths of age after the fight.</summary>
    public Func<IReadOnlyList<AgingPage<CombatantState>>, IEnumerable<bool>>? ShowAging { get; set; }

    /// <summary>The knights who led an ally, and the allies; the screen announces the first.</summary>
    public IReadOnlyList<(CombatantState Leader, CombatantState Led)> Leadership { get; private set; } = [];

    /// <summary>The fight loop over these services; a spell that takes time moves its caster in the loop's order.</summary>
    public CombatLoop<CombatantState> CreateLoop(byte surpriseMask = 0, bool demoMode = false)
    {
        var loop = new CombatLoop<CombatantState>(fight.Creatures, fight.State, this, fight.Dice, demoMode) { SurpriseMask = surpriseMask };
        ai.Spells.DelayTurn = loop.DelayTurn;
        return loop;
    }

    // DECIDED (user, 2026-12-24, CB-9): DKK's leadership (combat.pas:81, DKK), before CombatStart. A screen may call this first, to
    // announce the leaders; the loop's own call is then a no-op.
    public void PrepareFight()
    {
        if (prepared)
        {
            return;
        }

        prepared = true;
        fight.Map.CenterOnPartyHead();
        foreach (var creature in fight.Creatures)
        {
            creature.ClearTransientState();
            creature.EffectEngine = () => fight.Effects;
            creature.StatsRecalculation = _ => fight.RecalcStats(creature);
            // An effect that runs out in the fight runs its handler before it goes (fxengine.pas:285-294).
            creature.Character.CombatRemovalHandler = record =>
                ChampionsEffectNodes.RecordOf(fight.Effects.RunRemovalHandler(creature, ChampionsEffectNodes.NodeOf(record)));
        }

        Leadership = KnightLeadership.Use(fight.Creatures, new DiceRoller(fight.Dice));
    }

    public bool InStinkingCloud(CombatantState creature) => fight.Movement.Probe(creature, 8).StinkingCloud;

    public void RecalcAttacksLeft(CombatantState creature) => fight.RecalcAttacksLeft(creature);

    public byte AdjustMoveAttackRate(CombatantState creature, byte rate) => fight.Effects.AdjustMoveAttackRate(creature, rate);

    public byte RecalcMovement(CombatantState creature) => ai.RecalcMovement(creature);

    public void RecalcStats(CombatantState creature) => fight.RecalcStats(creature);

    public void TriggerEffects(CombatantState creature, int condition) => fight.Effects.Trigger(condition, creature);

    // combat.pas:204-208: the creature becomes the current one, the view moves to it when it can be seen, and its statistics are
    // worked out again.
    public void BeginTurn(CombatantState creature)
    {
        fight.Effects.State.CurrentCreature = creature;
        fight.TurnCursor = null;
        if (creature.Side == CombatSide.Player || fight.Map.CombatIconVisible(creature, false))
        {
            fight.Map.ScrollViewTo(creature.X, creature.Y, 2);
            fight.TurnCursor = creature;
            fight.Present?.Invoke();
        }

        fight.RecalcStats(creature);
    }

    public void Act(CombatantState creature) => ai.Ai.Control(creature);

    public IEnumerable<bool> ActSteps(CombatantState creature)
    {
        // A space bar pressed while the turn before was shown is taken before this turn is given out.
        ai.TakeRelease();
        var runtime = creature.Character.Runtime;
        if (creature.Side != CombatSide.Player || runtime.QuickFight != 0 || ManualTurn is null)
        {
            Act(creature);
        }
        else
        {
            foreach (var wait in ManualTurn(creature))
            {
                yield return wait;
            }
        }

        fight.Cues.ClearWindow();
    }

    // combat.pas:126 (CoK): the queued explosions go off after each creature's action.
    public void AfterTurn() => fight.ProcessExplosionQueue();

    // combat.pas:373: GameTime.AdvanceTime(1, 1): a minute on the clock, which ages every creature's effects.
    public void AdvanceRound()
    {
        var advance = clock?.Advance(GameClockUnit.Minute, 1);
        for (long carry = 0; carry < (advance?.HourCarries ?? 0); carry++)
        {
            HourCarried?.Invoke();
        }

        var years = advance?.YearBoundaryCrossings ?? 0;
        foreach (var creature in fight.Creatures)
        {
            if (years > 0)
            {
                creature.Character.Identity.Age = checked((ushort)(creature.Character.Identity.Age + years));
            }

            creature.Character.TimeOutEffects(1, (_, effect) => effect, out _);
        }
    }

    // DECIDED (user, 2026-12-24, MG-5): the clouds count down at the end of a round (combat.pas:425, DKK).
    public void CountDownAreaEffects()
    {
        if (AreaEffects.CountDownAreaEffects(fight.State, false))
        {
            fight.Cues.BottomLine(RoundTexts.AirClears);
        }
    }

    // cbtacts.pas:1415-1434: what the monsters have left, in steps of 5; kept when none has maximum hit points.
    public void UpdateHostileHpPercent()
    {
        ushort maximum = 0;
        ushort current = 0;
        foreach (var creature in fight.Creatures.Where(c => c.Side == CombatSide.Enemy))
        {
            maximum = unchecked((ushort)(maximum + creature.Character.MaximumHitPoints));
            if (creature.Character.InPlay)
            {
                current = unchecked((ushort)(current + creature.Character.CurrentHitPoints));
            }
        }

        if (maximum != 0)
        {
            fight.State.HostileHpPercent = unchecked((byte)(unchecked((ushort)(current * 20)) / maximum * 5));
        }
    }

    public void ConsiderTerrainEffects(CombatantState creature) => fight.Terrain.Consider(creature, 0);

    public bool BandageDying()
    {
        var dying = fight.Map.BandageDying(false);
        if (dying)
        {
            fight.Cues.BottomLine(RoundTexts.TeammateDying);
        }

        return dying;
    }

    public void CenterView()
    {
    }

    public bool AskContinueBattle() => false;

    public IEnumerable<bool> ContinueBattleSteps(Action<bool> answer)
    {
        if (ContinueBattle is null)
        {
            answer(false);
            yield break;
        }

        foreach (var wait in ContinueBattle(answer))
        {
            yield return wait;
        }
    }

    public void RemoveEffectsAtZeroHitPoints(CombatantState creature) => fight.Effects.RemoveEffectsAtZeroHitPoints(creature);

    // The hooks into the fight come off the characters, which outlive it.
    public void FinishCleanup()
    {
        foreach (var creature in fight.Creatures)
        {
            creature.Character.CombatRemovalHandler = null;
            creature.EffectEngine = null;
        }
    }

    public void AgingDeaths() => _ = WalkAging().Count;

    public IEnumerable<bool> AgingDeathSteps()
    {
        var pages = WalkAging();
        if (ShowAging is null)
        {
            yield break;
        }

        foreach (var wait in ShowAging(pages))
        {
            yield return wait;
        }
    }

    public bool IsCharmed(CombatantState creature) => creature.Character.HasEffect(new EffectId(EffectKind.Charm));

    public bool AgedSinceFight(CombatantState creature) => creature.Character.AgedSinceFight;

    public void ClearAgedSinceFight(CombatantState creature) => creature.Character.AgedSinceFight = false;

    // DECIDED (user, 2026-12-25, CB-10): as Death Knights of Krynn (combat.pas:116, 123-185); CoK's source has no death from age.
    private IReadOnlyList<AgingPage<CombatantState>> WalkAging()
    {
        var events = Krynn.Core.Combat.AgingDeaths.Walk(
            fight.Creatures,
            creature => creature.IsPartyMember,
            creature => creature.Character.Status,
            creature => (creature.Character.Identity.Race, (int)creature.Character.Identity.Age),
            creature => creature.Character.InPlay && creature.Character.Status == CreatureStatus.Okay &&
                creature.Side != CombatSide.Enemy,
            creature => fight.Effects.KillCreature(creature, CreatureStatus.Gone, Krynn.Core.Combat.AgingDeaths.Death));
        return [.. Krynn.Core.Combat.AgingDeaths.Pages(
            events,
            creature => creature.Character.Identity.Name,
            creature => creature.Character.Identity.Gender != 0)];
    }
}
