using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatTurnUndeadCommandTests
{
    [Fact]
    public void TurnsOrDestroysUsingInjectedTable()
    {
        var cleric = CreateCombatant(1, new(1, 1), CombatSide.Player);
        cleric.InitiativeModifier = 5;
        cleric.Character.Progression.SetClassLevel(0, 5);
        var first = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        first.UndeadLevel = 3;
        var second = CreateCombatant(3, new(3, 1), CombatSide.Enemy);
        second.UndeadLevel = 2;
        var session = CreateSession(cleric, first, second);

        var result = new CombatTurnUndeadCommand(
            new SequenceRandom(15, 2),
            new FixedTurnTable(level => level == 3 ? (sbyte)-1 : (sbyte)10))
            .Execute(session, cleric, 5);

        Assert.Equal(2, result.Affected);
        Assert.Contains(first.Character.Identity.Id, result.Destroyed);
        Assert.Contains(second.Character.Identity.Id, result.Turned);
        Assert.Equal(CreatureStatus.Gone, first.Character.Status);
        Assert.Equal(CreatureStatus.Running, second.Character.Status);
        Assert.Equal(1, cleric.TurnUses);
        Assert.Equal(0, cleric.Initiative);
    }

    [Fact]
    public void FailedTurnLowersLevelCapAndContinues()
    {
        var cleric = CreateCombatant(1, new(1, 1), CombatSide.Player);
        cleric.InitiativeModifier = 5;
        cleric.Character.Progression.SetClassLevel(0, 1);
        var high = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        high.UndeadLevel = 3;
        var low = CreateCombatant(3, new(3, 1), CombatSide.Enemy);
        low.UndeadLevel = 2;
        var session = CreateSession(cleric, high, low);

        var result = new CombatTurnUndeadCommand(
            new SequenceRandom(10, 1),
            new FixedTurnTable(level => (sbyte)(level == 3 ? 20 : 5)))
            .Execute(session, cleric, 1);

        Assert.Contains(low.Character.Identity.Id, result.Turned);
        Assert.True(high.IsInPlay);
    }

    private static CombatSession CreateSession(params CombatantState[] combatants)
    {
        var session = new CombatSession(combatants, new FixedRandom(1));
        session.Start();
        session.BeginRound();
        return session;
    }

    private static CombatantState CreateCombatant(
        int id,
        CombatPosition position,
        CombatSide side) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Combatant {id}",
                    Race.Human,
                    CharacterClass.Cleric,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
                Progression = new() { MovementBase = 12 },
            },
            side,
            position,
            side == CombatSide.Player);

    private sealed class FixedTurnTable(Func<int, sbyte> get) : ITurnUndeadTable
    {
        public sbyte GetRequirement(int undeadLevel, int turningLevel) =>
            get(undeadLevel);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(values[index++], minimumInclusive, maximumInclusive);
    }
}
