using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class CombatDefenderDamageEffectTests
{
    // effhndlr.pas:1206-1238: EffProtNormalMissiles calls AvoidMissile with chance 100, so every d100 avoids.
    [Fact]
    public void AvoidMissileRollsD100AndAlwaysAvoids()
    {
        for (var d100 = 1; d100 <= 100; d100++)
        {
            var (session, attacker, defender) = Missile(new(3, 1), d100, out var random);

            var avoided = Avoids(session, attacker, defender);

            Assert.True(avoided);
            Assert.Equal([(1, 100)], random.Requests);
            Assert.Contains(
                new CombatCreatureMessageEvent(defender.Character.Identity.Id, "Avoids it", Pause: true),
                session.TakeEvents());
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
        var (session, attacker, defender) = Missile(new(x, y), 1, out var random);

        Assert.False(Avoids(session, attacker, defender));
        Assert.Empty(random.Requests);
        Assert.Empty(session.TakeEvents());
    }

    // charhlp.pas:1421-1436 CalcDistance measures from the nearest cell of a 2x2 attacker, here at (2, 1).
    [Fact]
    public void AvoidMissileMeasuresFromTheNearestCellOfALargeAttacker()
    {
        var (session, attacker, defender) = Missile(new(3, 1), 1, out var random, large: true);

        Assert.False(Avoids(session, attacker, defender));
        Assert.Empty(random.Requests);
    }

    [Fact]
    public void AvoidMissileNeedsReadiedWeaponBeforeRolling()
    {
        var (session, attacker, defender) = Missile(new(5, 1), 1, out var random, armed: false);

        Assert.False(Avoids(session, attacker, defender));
        Assert.Empty(random.Requests);
        Assert.Empty(session.TakeEvents());
    }

    private static (CombatSession Session, CombatantState Attacker, CombatantState Defender) Missile(
        CombatPosition position, int d100, out RecordingRandom random, bool armed = true, bool large = false)
    {
        var attacker = CreateCombatant(1, new(1, 1), CombatSide.Player);
        if (large)
        {
            attacker.Character.Appearance = new() { IconDimensions = 4 };
        }

        if (armed)
        {
            attacker.SetPrimaryWeapon(new(2, 1, 6, Range: 4, Ranged: true));
        }

        var defender = CreateCombatant(2, position, CombatSide.Enemy);
        defender.Character.AddEffect(new(KnownEffectIds.ProtectionFromNormalMissiles, 0, 1, 0));
        random = new RecordingRandom(d100);
        var session = new CombatSession([attacker, defender], random);
        random.Requests.Clear();
        return (session, attacker, defender);
    }

    private static bool Avoids(CombatSession session, CombatantState attacker, CombatantState defender)
    {
        session.Effects.State.CurrentDamage = 5;
        return EffectTestRolls.Roll(session, EffectCondition.WeaponDamageDefender, defender, attacker, 10) == -1;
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
