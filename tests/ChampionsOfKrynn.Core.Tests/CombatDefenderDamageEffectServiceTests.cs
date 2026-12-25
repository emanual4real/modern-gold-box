using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatDefenderDamageEffectServiceTests
{
    // effhndlr.pas:1206-1218 AvoidMissile: FxEngine.RollDice(1, 100) <=
    // chance avoids, printing "Avoids it" with the effect flag. Whole
    // domain: every d100 against every Byte chance.
    [Fact]
    public void AvoidMissileUsesD100AtMostChanceOverWholeDomain()
    {
        var attacker = CreateCombatant(1, new(1, 1), CombatSide.Player);
        attacker.SetPrimaryWeapon(new(2, 1, 6, Range: 4, Ranged: true));
        var defender = CreateCombatant(2, new(3, 1), CombatSide.Enemy);
        var session = new CombatSession([attacker, defender], new RecordingRandom(1));
        for (var chance = 0; chance <= byte.MaxValue; chance++)
        {
            for (var d100 = 1; d100 <= 100; d100++)
            {
                var events = new List<CombatEvent>();
                var random = new RecordingRandom(d100);

                var avoided = new CombatDefenderDamageEffectService(random)
                    .AvoidMissile(session, attacker, defender, (byte)chance, events);

                Assert.Equal(d100 <= chance, avoided);
                Assert.Equal([(1, 100)], random.Requests);
                Assert.Equal(
                    avoided
                        ? [new CombatCreatureMessageEvent(
                            defender.Character.Identity.Id,
                            "Avoids it",
                            Pause: true)]
                        : Array.Empty<CombatEvent>(),
                    events);
            }
        }
    }

    // effhndlr.pas:1208-1210: equipped[0] <> nil and CalcDistance > 1 are
    // tested before RollDice; Turbo Pascal's short-circuit evaluation
    // leaves the d100 unrolled when either fails. CalcDistance is the
    // doubled target-list distance shr 1, so a diagonal neighbor (3 shr 1)
    // is at distance 1 too.
    [Theory]
    [InlineData(2, 1)]
    [InlineData(2, 2)]
    [InlineData(1, 2)]
    [InlineData(0, 0)]
    public void AvoidMissileNeedsDistanceAboveOneBeforeRolling(int x, int y)
    {
        var attacker = CreateCombatant(1, new(1, 1), CombatSide.Player);
        attacker.SetPrimaryWeapon(new(2, 1, 6, Range: 4, Ranged: true));
        var defender = CreateCombatant(2, new(x, y), CombatSide.Enemy);
        var random = new RecordingRandom(1);
        var events = new List<CombatEvent>();

        Assert.False(new CombatDefenderDamageEffectService(random)
            .AvoidMissile(new([attacker, defender], random), attacker, defender, 100, events));
        Assert.Empty(random.Requests);
        Assert.Empty(events);
    }

    // charhlp.pas:1421-1436 CalcDistance measures from the nearest cell of a 2x2 attacker, here at (2, 1).
    [Fact]
    public void AvoidMissileMeasuresFromTheNearestCellOfALargeAttacker()
    {
        var attacker = CreateCombatant(1, new(1, 1), CombatSide.Player);
        attacker.Character.Appearance = new() { IconDimensions = 4 };
        attacker.SetPrimaryWeapon(new(2, 1, 6, Range: 4, Ranged: true));
        var defender = CreateCombatant(2, new(3, 1), CombatSide.Enemy);
        var random = new RecordingRandom(1);

        Assert.False(new CombatDefenderDamageEffectService(random)
            .AvoidMissile(new([attacker, defender], random), attacker, defender, 100, []));
        Assert.Empty(random.Requests);
    }

    [Fact]
    public void AvoidMissileNeedsReadiedWeaponBeforeRolling()
    {
        var attacker = CreateCombatant(1, new(1, 1), CombatSide.Player);
        var defender = CreateCombatant(2, new(5, 1), CombatSide.Enemy);
        var random = new RecordingRandom(1);
        var events = new List<CombatEvent>();

        Assert.False(new CombatDefenderDamageEffectService(random)
            .AvoidMissile(new([attacker, defender], random), attacker, defender, 100, events));
        Assert.Empty(random.Requests);
        Assert.Empty(events);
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
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
            },
            side,
            position,
            side == CombatSide.Player);

    private sealed class RecordingRandom(int value) : IRandom
    {
        public List<(int Minimum, int Maximum)> Requests { get; } = [];

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            Requests.Add((minimumInclusive, maximumInclusive));
            return value;
        }
    }
}
