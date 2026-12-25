using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatAcceptanceScenarioTests
{
    [Fact]
    public void MovesAttacksWinsAndCleansUpHeadlessEncounter()
    {
        var player = CreateCombatant(1, new(1, 1), CombatSide.Player, 10);
        var enemy = CreateCombatant(2, new(3, 1), CombatSide.Enemy, 3);
        player.Character.Abilities[Ability.Dexterity] = new(25, 25);
        var session = new CombatSession([player, enemy], new FixedRandom(1));
        session.Start();
        session.BeginRound();
        Assert.Same(player, session.Current);
        var move = new CombatMoveCommand(
            new CombatAttackCommand(new FixedRandom(20)));

        var movement = move.Execute(
            session,
            player.Character.Identity.Id,
            new(2, 1));
        player.QueuedSpell = new(SpellKind.CureLightWounds);
        var attack = new CombatAttackCommand(new FixedRandom(20)).Execute(
            session,
            player,
            enemy,
            4);
        while (session.AdvanceTurn())
        {
        }

        var round = session.EndRound();
        var ended = session.EndAndCleanup(round.Outcome);

        Assert.True(movement.Moved);
        Assert.True(attack.Hit);
        Assert.Equal(CreatureStatus.Dying, attack.DefenderStatus);
        Assert.Equal(CombatOutcome.PlayerVictory, round.Outcome);
        Assert.Equal(1, round.PlayerSurvivors);
        Assert.Equal(0, round.EnemySurvivors);
        Assert.Equal(CombatOutcome.PlayerVictory, ended.Outcome);
        Assert.False(session.IsActive);
        Assert.Null(player.QueuedSpell);
        Assert.Equal(10, player.Character.CurrentHitPoints);
        Assert.Equal(0, player.Initiative);
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side,
        byte hitPoints)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Combatant {id}",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = hitPoints,
            MaximumHitPoints = hitPoints,
            Progression = new()
            {
                BaseThac0 = 20,
                BaseArmorClass = 10,
                MovementBase = 12,
            },
        };
        return new(character, side, position, side == CombatSide.Player);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
