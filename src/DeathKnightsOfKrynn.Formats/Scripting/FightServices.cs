using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// The services of <see cref="CombatLoop"/> over the ported fight: the effects, the clock, the terrain and clouds, the bandaging and the
/// monsters' and party members' turns, all through <see cref="FightAiServices"/>.
/// </summary>
// Unimplemented: the displays the loop's services stand for (CbtMap.ScrollView, DisplayMapViewCentered, the creature's statistics, the "continue
// the battle" menu, the messages), E2; the free of
// the clouds and the arena (the machine keeps neither once the fight ends).
// PORT DEFECT: with no manual control supplied by the host (a test, or no screen) a party member's turn is CombatAi.CombatAiControl, as if the
// player had quick-fighting on for everyone (combat.pas:239-266 would call ManualControl).
internal sealed class FightServices(
    IReadOnlyList<RoundCreature> creatures,
    FightAiServices fight,
    CombatState state,
    CombatAi ai,
    ZoneClock clock,
    ManualHook manual) : ICombatLoopServices
{
    // charhlp.pas:ProbeDirection(creature, CENTER): the cloud at the creature's own cell.
    public bool InStinkingCloud(RoundCreature creature) => fight.ProbeOwnCells(creature).StinkingCloud;

    public void RecalcAttacksLeft(RoundCreature creature) => ((ICreatureEquipmentHost)fight).RecalcAttacksLeft(creature);

    public byte AdjustMoveAttackRate(RoundCreature creature, byte rate) => fight.AdjustMoveAttackRate(creature, rate);

    public byte RecalcMovement(RoundCreature creature) => fight.RecalcMovement(creature);

    // combat.pas:99-100: UseLeadership, then CombatStart (whose placement the machine did). The knights who led are kept for the screen.
    // The machine prepares the fight when it is made, so the screen can announce the leaders before the first turn; the loop's own call is then a no-op.
    public void PrepareFight()
    {
        if (!prepared)
        {
            prepared = true;
            fight.Map.CenterOnPartyHead();
            manual.Leadership = fight.Special.UseLeadership(creatures);
        }
    }

    private bool prepared;

    public void RecalcStats(RoundCreature creature) => fight.RecalcStats(creature);

    public void TriggerEffects(RoundCreature creature, int condition) => fight.Effects.Trigger(condition, creature);

    // combat.pas:251: GDVars.currentCharacter := the creature, then RecalcStats.
    public void BeginTurn(RoundCreature creature)
    {
        fight.Effects.State.CurrentCreature = creature;
        CentreView(creature);
        fight.RecalcStats(creature);
    }

    // combat.pas:253-254: showTurn (the party's creatures, or one whose icon is in view) and CbtMap.DisplayMapViewCentered(cr, 2, True): the view
    // moves to the creature whose turn begins when it is more than 2 cells from the middle. Done before the effects of the turn's start.
    private void CentreView(RoundCreature creature)
    {
        if (creature.Character.Combat.Side == 0 || fight.Map.CombatIconVisible(creature, false))
        {
            fight.Map.ScrollViewTo(creature.X, creature.Y, 2);
            fight.TurnCursor = creature;
            fight.Present?.Invoke();
        }
        else
        {
            fight.TurnCursor = null;
        }
    }

    public void Act(RoundCreature creature) => ai.Control(creature);

    // combat.pas:239-266: a creature that is quick-fighting is played by the computer, and so is every creature of the monsters' side;
    // a party member who is not quick-fighting is the player's (ManualControl), when the host supplies one.
    public IEnumerable<bool> ActSteps(RoundCreature creature)
    {
        // A space bar pressed while the turn before was shown is taken before this turn is given out, so that a party member whose turn
        // it now is gets the menu. Left to CombatAiControl it would end that turn with nothing done: the source would already have read
        // the key in the turn during which it was pressed (combatai.pas:501-532).
        fight.TakeRelease();
        var combat = creature.Character.Combat;
        // An NPC of the party goes on quick-fight as the fight starts (UseLeadership), and a knight may lead it back to the player's control.
        if (combat.Side != 0 || combat.QuickFight != 0 || manual.Control is null || manual.Actions is null)
        {
            Act(creature);
        }
        else
        {
            foreach (var wait in manual.Control.Turn(creature, manual.Actions))
            {
                yield return wait;
            }
        }

        // What the turn's last effects said goes before the next creature's turn.
        fight.Cues.ClearWindow();
    }

    // combat.pas:420: GameTime.AdvanceTime(1, 1) on the zone's clock, which times the creatures' effects out.
    public void AdvanceRound() =>
        new GameTime(fight.Effects, creatures) { Backing = clock }.AdvanceTime(1, 1);

    // fxengine.pas:1178-1180.
    public void CountDownAreaEffects()
    {
        if (AreaEffects.CountDownAreaEffects(state, false))
        {
            fight.Cues.BottomLine(ModernGoldBox.Core.Combat.RoundTexts.AirClears);
        }
    }

    // cbtacts.pas:1342-1361.
    public void UpdateHostileHpPercent()
    {
        var maximum = 0;
        var current = 0;
        foreach (var creature in creatures.Where(c => c.Character.Combat.Side == 1))
        {
            if (creature.Character.Enabled)
            {
                current += creature.Character.HitPoints.Current;
            }
            maximum += creature.Character.HitPoints.Maximum;
        }
        if (maximum > 0)
        {
            state.HostileHpPercent = 20 * current / maximum * 5;
        }
    }

    public void ConsiderTerrainEffects(RoundCreature creature) => fight.TerrainEffectsAt(creature, 0);

    // combat.pas:442.
    public bool BandageDying()
    {
        var dying = fight.Map.BandageDying(false);
        if (dying)
        {
            fight.Cues.BottomLine(ModernGoldBox.Core.Combat.RoundTexts.TeammateDying);
        }

        return dying;
    }

    public void CenterView()
    {
    }

    // combat.pas:446-448: "continue battle? " after the party has won; the player's control asks it, and the computer's turn never does.
    public bool AskContinueBattle() => false;

    public IEnumerable<bool> ContinueBattleSteps(Action<bool> answer)
    {
        if (manual.Control is null)
        {
            answer(false);
            yield break;
        }
        foreach (var wait in manual.Control.ContinueBattle(answer))
        {
            yield return wait;
        }
    }

    public void RemoveEffectsAtZeroHitPoints(RoundCreature creature) => fight.Effects.RemoveEffectsAtZeroHitPoints(creature);

    public void FinishCleanup()
    {
    }

    public void AgingDeaths()
    {
        _ = WalkAging().Count();
        fight.Cues.Cues.Clear();
    }

    public IEnumerable<bool> AgingDeathSteps()
    {
        if (manual.Control is null)
        {
            AgingDeaths();
            yield break;
        }

        // What the last round said is shown first.
        yield return true;
        var pages = Krynn.Core.Combat.AgingDeaths.Pages(
            WalkAging(), creature => creature.Character.Identity.Name, creature => creature.Character.Identity.Gender != 0);
        foreach (var page in pages)
        {
            if (page.Kind == ModernGoldBox.Core.Combat.AgingPageKind.Death)
            {
                // fxengine.pas:208-222 KillCreature: its cues are the message and the fall, then PauseOnly.
                fight.Cues.Add(new CombatCue(null, string.Empty, false, false, true));
                yield return true;
                continue;
            }

            foreach (var wait in manual.Control.ShowAging([page]))
            {
                yield return wait;
            }
        }
    }

    private IEnumerable<Krynn.Core.Combat.AgeEvent<RoundCreature>> WalkAging() => CombatRules.WalkAgingDeaths(
        creatures,
        fight.IsNotPcNpc,
        (creature, status) => fight.Effects.KillCreature(creature, status, Krynn.Core.Combat.AgingDeaths.Death));
}
