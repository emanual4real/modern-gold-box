using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// The services of <see cref="CombatLoop"/> while the fight itself is not ported: every effect, the clock, the view
/// and the menus do nothing, and a party member's turn defeats every monster, so the party wins in the first round.
/// </summary>
// Unimplemented: every member except the stand-in turn; see ICombatLoopServices for what each is in the source.
// PORT DEFECT: combat.pas:239-266 (CreatureAction) lets the player or CombatAi.CombatAiControl choose what a creature
// does. Here a party member, when it acts, puts every monster out of the fight (Dead, 0 hit points, not enabled) and
// a monster takes its turn through CombatAi when the machine supplies one. This replaces a fight that is not ported.
internal sealed class StandInCombatServices(
    IReadOnlyList<RoundCreature> creatures,
    Action<RoundCreature>? monsterTurn = null,
    Action<RoundCreature, int>? triggerEffects = null,
    Action<RoundCreature>? beginTurn = null) : ICombatLoopServices
{
    private const int PlayerSide = 0;

    public bool InStinkingCloud(RoundCreature creature) => false;

    public void RecalcAttacksLeft(RoundCreature creature)
    {
    }

    public byte AdjustMoveAttackRate(RoundCreature creature, byte rate) => rate;

    // Unimplemented: charhlp.pas:RecalcMovement (786-809). The character's own movement doubled, as its last line does.
    public byte RecalcMovement(RoundCreature creature) =>
        (byte)Math.Min(255, creature.Character.Combat.CurrentMovement * 2);

    public void PrepareFight()
    {
    }

    // The effects of the condition run when the machine supplies the engine (turn start, action start, round end and the rest).
    public void TriggerEffects(RoundCreature creature, int condition) => triggerEffects?.Invoke(creature, condition);

    // combat.pas:251: GDVars.currentCharacter := the creature whose turn it is.
    public void BeginTurn(RoundCreature creature) => beginTurn?.Invoke(creature);

    public void Act(RoundCreature creature)
    {
        if (creature.Character.Combat.Side != PlayerSide)
        {
            // combat.pas:239-266: a monster is under computer control (CombatAi.CombatAiControl).
            monsterTurn?.Invoke(creature);
            return;
        }

        foreach (var monster in creatures.Where(c => c.Character.Combat.Side != PlayerSide))
        {
            monster.Character = monster.Character with
            {
                Enabled = false,
                Status = CreatureStatus.Dead,
                HitPoints = monster.Character.HitPoints with { Current = 0 },
            };
        }
    }

    public void AdvanceRound()
    {
    }

    public void CountDownAreaEffects()
    {
    }

    public void UpdateHostileHpPercent()
    {
    }

    public void ConsiderTerrainEffects(RoundCreature creature)
    {
    }

    public bool BandageDying() => false;

    public void CenterView()
    {
    }

    public bool AskContinueBattle() => false;

    public void RemoveEffectsAtZeroHitPoints(RoundCreature creature)
    {
    }

    public void FinishCleanup()
    {
    }

    public void AgingDeaths()
    {
    }
}
