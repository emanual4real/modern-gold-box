using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Combat;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatTurnUndeadCommandTests
{
    [Fact]
    public void TurnsOrDestroysUsingInjectedTable()
    {
        var cleric = CreateCombatant(1, new(1, 1), CombatSide.Player);
        cleric.Character.Abilities[Ability.Dexterity] = new(25, 25);
        cleric.Character.Progression.SetClassLevel(0, 5);
        var first = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        first.UndeadLevel = 3;
        var second = CreateCombatant(3, new(3, 1), CombatSide.Enemy);
        second.UndeadLevel = 2;
        var session = CreateSession(cleric, first, second);

        var result = new CombatTurnUndeadCommand(
            new SequenceRandom(15, 2),
            TurnUndeadTable.Uniform(level => level == 3 ? (sbyte)-1 : (sbyte)10))
            .Execute(session, cleric);

        Assert.Equal(2, result.Affected);
        Assert.Contains(first.Character.Identity.Id, result.Destroyed);
        Assert.Contains(second.Character.Identity.Id, result.Turned);
        Assert.Equal(CreatureStatus.Gone, first.Character.Status);
        Assert.Equal(CreatureStatus.Running, second.Character.Status);
        Assert.Equal(1, cleric.TurnAttempts);
        Assert.Equal(0, cleric.Initiative);
    }

    // cbtacts.pas:690-733: "turns undead..." and PauseOnly; for each
    // creature affected, its side-panel print, then "Is destroyed" with
    // CreatureDowned while still in play (713-714) or PutOutOfPlayWithStatus
    // 'is turned' (711), and ClearMessageWindow (725); a final clear (733).
    [Fact]
    public void RecordsTurnUndeadEventsInSourceOrder()
    {
        var cleric = CreateCombatant(1, new(1, 1), CombatSide.Player);
        cleric.Character.Abilities[Ability.Dexterity] = new(25, 25);
        cleric.Character.Progression.SetClassLevel(0, 5);
        var first = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        first.UndeadLevel = 3;
        var second = CreateCombatant(3, new(3, 1), CombatSide.Enemy);
        second.UndeadLevel = 2;
        var session = CreateSession(cleric, first, second);
        CharacterId Id(CombatantState combatant) =>
            combatant.Character.Identity.Id;

        var result = new CombatTurnUndeadCommand(
            new SequenceRandom(15, 2),
            TurnUndeadTable.Uniform(level => level == 3 ? (sbyte)-1 : (sbyte)10))
            .Execute(session, cleric);

        Assert.Equal(
            [
                new CombatCreatureMessageEvent(Id(cleric), "turns undead..."),
                new CombatPauseEvent(),
                new CombatCreatureMessageEvent(Id(first), "Is destroyed"),
                new CombatCreatureDownedEvent(Id(first)),
                new CombatMessageWindowClearedEvent(),
                new CombatCreatureRemovedEvent(Id(second), "is turned"),
                new CombatMessageWindowClearedEvent(),
                new CombatMessageWindowClearedEvent(),
            ],
            result.Events.Where(item => item is not CombatCreatureInfoEvent));
        Assert.Equal(
            [Id(first), Id(second)],
            result.Events.OfType<CombatCreatureInfoEvent>()
                .Select(print => print.Info.Creature));
        Assert.Empty(session.TakeEvents());
    }

    // cbtacts.pas:729-730: with no creature turned, PrintBottomLine
    // 'Nothing Happens...' after the loop, before the final
    // ClearMessageWindow (733). With no undead at all the loop never runs
    // (line 703).
    [Fact]
    public void NoUndeadPrintsNothingHappensOnTheBottomLine()
    {
        var cleric = CreateCombatant(1, new(1, 1), CombatSide.Player);
        cleric.Character.Progression.SetClassLevel(0, 5);
        var session = CreateSession(cleric);

        var result = new CombatTurnUndeadCommand(
            new SequenceRandom(15, 2),
            TurnUndeadTable.Uniform(_ => 1))
            .Execute(session, cleric);

        Assert.False(result.AnyTurned);
        Assert.Equal(
            [
                new CombatCreatureMessageEvent(
                    cleric.Character.Identity.Id,
                    "turns undead..."),
                new CombatPauseEvent(),
                new CombatBottomLineEvent("Nothing Happens..."),
                new CombatMessageWindowClearedEvent(),
            ],
            result.Events);
    }

    // Lines 703-705 and 729-730: a roll below Abs(needed) only lowers
    // levelCap, so turnedAny stays False and the bottom line prints.
    [Fact]
    public void FailedRollsPrintNothingHappens()
    {
        var cleric = CreateCombatant(1, new(1, 1), CombatSide.Player);
        cleric.Character.Abilities[Ability.Dexterity] = new(25, 25);
        cleric.Character.Progression.SetClassLevel(0, 1);
        var undead = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        undead.UndeadLevel = 3;
        var session = CreateSession(cleric, undead);

        var result = new CombatTurnUndeadCommand(
            new SequenceRandom(10, 1),
            TurnUndeadTable.Uniform(_ => 20))
            .Execute(session, cleric);

        Assert.False(result.AnyTurned);
        Assert.True(undead.IsInPlay);
        Assert.Equal(
            [
                new CombatBottomLineEvent("Nothing Happens..."),
                new CombatMessageWindowClearedEvent(),
            ],
            result.Events.Skip(2));
    }

    [Fact]
    public void FailedTurnLowersLevelCapAndContinues()
    {
        var cleric = CreateCombatant(1, new(1, 1), CombatSide.Player);
        cleric.Character.Abilities[Ability.Dexterity] = new(25, 25);
        cleric.Character.Progression.SetClassLevel(0, 1);
        var high = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        high.UndeadLevel = 3;
        var low = CreateCombatant(3, new(3, 1), CombatSide.Enemy);
        low.UndeadLevel = 2;
        var session = CreateSession(cleric, high, low);

        var result = new CombatTurnUndeadCommand(
            new SequenceRandom(10, 1),
            TurnUndeadTable.Uniform(level => (sbyte)(level == 3 ? 20 : 5)))
            .Execute(session, cleric);

        Assert.Contains(low.Character.Identity.Id, result.Turned);
        Assert.True(high.IsInPlay);
    }

    [Fact]
    public void IncrementsTurnUseBeforeSourceOrderedDiceAndEndsActions()
    {
        var cleric = CreateCombatant(1, new(1, 1), CombatSide.Player);
        cleric.Character.Progression.SetClassLevel(0, 5);
        var session = CreateSession(cleric);
        var random = new ObservingRandom(cleric);
        cleric.TurnAttempts = byte.MaxValue;
        cleric.CanCast = true;
        cleric.QueuedSpell = new SpellId(SpellKind.BlessCleric);
        cleric.Guarding = true;

        new CombatTurnUndeadCommand(
            random,
            TurnUndeadTable.Uniform(_ => 1))
            .Execute(session, cleric);

        // DKK's order (CB-3): the d20 first; the count is rolled when the first undead is found.
        Assert.Equal([(1, 20, (byte)0)], random.Calls);
        Assert.Equal(0, cleric.TurnAttempts);
        Assert.True(cleric.CanCast);
        Assert.Null(cleric.QueuedSpell);
        Assert.False(cleric.Guarding);
        Assert.Equal(0, cleric.Movement);
        Assert.Equal(0, cleric.Initiative);
    }

    // CB-4 (user, 2026-12-24): a paladin above level 2 turns undead too.
    [Theory]
    [InlineData(CharacterClass.Cleric, 1, true)]
    [InlineData(CharacterClass.Paladin, 2, false)]
    [InlineData(CharacterClass.Paladin, 3, true)]
    [InlineData(CharacterClass.Fighter, 9, false)]
    public void ClericsAndPaladinsAreOfferedTurn(CharacterClass @class, int level, bool offered)
    {
        var turner = CreateCombatant(1, new(1, 1), CombatSide.Player);
        turner.Character.Progression.SetClassLevel(0, 0);
        turner.Character.Progression.SetClassLevel((int)@class, (sbyte)level);

        Assert.Equal(offered, CombatTurnUndeadCommand.IsOffered(turner, undeadCount: 1));
        Assert.False(CombatTurnUndeadCommand.IsOffered(turner, undeadCount: 0));
    }

    // CoK gdconsts.pas:146: nothing turns undead of level 12.
    [Fact]
    public void UndeadOfLevelTwelveAreImmune()
    {
        var cleric = CreateCombatant(1, new(1, 1), CombatSide.Player);
        cleric.Character.Abilities[Ability.Dexterity] = new(25, 25);
        cleric.Character.Progression.SetClassLevel(0, 14);
        var undead = CreateCombatant(2, new(2, 1), CombatSide.Enemy);
        undead.UndeadLevel = 12;
        var session = CreateSession(cleric, undead);

        Assert.False(new CombatTurnUndeadCommand(new FixedRandom(20)).Execute(session, cleric).AnyTurned);
    }

    [Fact]
    public void CombatStartResetsTurnUseCount()
    {
        var cleric = CreateCombatant(1, new(1, 1), CombatSide.Player);
        cleric.TurnAttempts = 4;
        var session = new CombatSession([cleric], new FixedRandom(1));

        session.Start();

        Assert.Equal(0, cleric.TurnAttempts);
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

    private sealed class ObservingRandom(CombatantState cleric) : IRandom
    {
        public List<(int Minimum, int Maximum, byte TurnUses)> Calls { get; } = [];

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            Calls.Add((
                minimumInclusive,
                maximumInclusive,
                cleric.TurnAttempts));
            return minimumInclusive;
        }
    }
}
