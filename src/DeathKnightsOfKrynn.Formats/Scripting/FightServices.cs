using DeathKnightsOfKrynn.Core.Camp;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// The services of <see cref="CombatLoop"/> over the ported fight: the effects, the clock, the terrain and clouds, the bandaging and the
/// monsters' and party members' turns, all through <see cref="FightAiServices"/>.
/// </summary>
// Unimplemented: the displays the loop's services stand for (CbtMap.ScrollView, DisplayMapViewCentered, the creature's statistics, the "continue
// the battle" menu, the messages), E2; combat.pas:AgingDeaths (123-): the age warnings and deaths after a fight in which someone aged; the free of
// the clouds and the arena (the machine keeps neither once the fight ends).
// PORT DEFECT: combat.pas:239-266 (CreatureAction) calls ManualControl for a party member unless it is quick-fighting
// (GDVars.quickFight), and ManualControl is the combat menu (E2, not built). A party member's turn is CombatAi.CombatAiControl, as if the
// player had quick-fighting on for everyone, so a fight is played out by the computer for both sides.
internal sealed class FightServices(
    IReadOnlyList<RoundCreature> creatures,
    FightAiServices fight,
    CombatState state,
    CombatAi ai,
    ZoneClock clock) : ICombatLoopServices
{
    // charhlp.pas:ProbeDirection(creature, CENTER): the cloud at the creature's own cell.
    public bool InStinkingCloud(RoundCreature creature) => fight.ProbeOwnCells(creature).StinkingCloud;

    public void RecalcAttacksLeft(RoundCreature creature) => ((ICreatureEquipmentHost)fight).RecalcAttacksLeft(creature);

    public byte AdjustMoveAttackRate(RoundCreature creature, byte rate) => fight.AdjustMoveAttackRate(creature, rate);

    public byte RecalcMovement(RoundCreature creature) => fight.RecalcMovement(creature);

    // combat.pas:99-100: UseLeadership and CombatStart's screen; CombatStart's placement was done by the machine.
    // Unimplemented: CbtActs.UseLeadership, which belongs to the screens (E2).
    public void PrepareFight()
    {
    }

    public void TriggerEffects(RoundCreature creature, int condition) => fight.Effects.Trigger(condition, creature);

    // combat.pas:251: GDVars.currentCharacter := the creature, then RecalcStats.
    public void BeginTurn(RoundCreature creature)
    {
        fight.Effects.State.CurrentCreature = creature;
        fight.RecalcStats(creature);
    }

    public void Act(RoundCreature creature) => ai.Control(creature);

    // combat.pas:420: GameTime.AdvanceTime(1, 1) on the zone's clock, which times the creatures' effects out.
    public void AdvanceRound() =>
        new GameTime(fight.Effects, creatures) { Backing = clock }.AdvanceTime(1, 1);

    public void CountDownAreaEffects() => AreaEffects.CountDownAreaEffects(state, false);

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

    public bool BandageDying() => fight.Map.BandageDying(false);

    public void CenterView()
    {
    }

    // Unimplemented: the "continue the battle" menu (combat.pas EndOfRound); the fight ends at the round limit.
    public bool AskContinueBattle() => false;

    public void RemoveEffectsAtZeroHitPoints(RoundCreature creature) => fight.Effects.RemoveEffectsAtZeroHitPoints(creature);

    public void FinishCleanup()
    {
    }

    public void AgingDeaths()
    {
    }
}
