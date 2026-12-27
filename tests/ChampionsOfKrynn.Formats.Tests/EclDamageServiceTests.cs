using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclDamageServiceTests
{
    [Fact]
    public void WholePartyDamageSkipsSavesAndAppliesSourceRoll()
    {
        var party = new Party(
        [
            Character(1, 20),
            Character(2, 20),
        ]);
        var results = new EclDamageService(
                new FixedRandom(3))
            .Apply(
                party,
                [0xE0, 2, 4, 1, 0]);

        Assert.Equal(2, results.Count);
        Assert.All(
            results,
            result =>
            {
                Assert.Equal(7, result.Damage);
                Assert.Equal(7, result.Applied);
                Assert.False(result.Saved);
                Assert.True(result.Hit);
                Assert.Contains("is hit FOR 7", result.Message);
            });
        Assert.All(
            party.Members,
            member =>
                Assert.Equal(
                    13,
                    member.CurrentHitPoints));
    }

    [Fact]
    public void LethalEclDamageUsesSourceDeathMessage()
    {
        var party = new Party([Character(1, 10)]);

        var result = Assert.Single(
            new EclDamageService(new FixedRandom(20))
                .Apply(party, [0xE0, 1, 20, 1, 0]));

        Assert.Equal("Hero 1 dies.", result.Message);
    }

    [Fact]
    public void CurrentCharacterSaveAvoidsDamage()
    {
        var current = Character(1, 10);
        var other = Character(2, 10);
        var party = new Party([current, other]);
        party.Select(current.Identity.Id);

        var result = Assert.Single(
            new EclDamageService(
                    new FixedRandom(20))
                .Apply(
                    party,
                    [0x80, 1, 6, 0, 0x81]));

        Assert.True(result.Saved);
        Assert.False(result.Hit);
        Assert.Equal(0, result.Applied);
        Assert.Equal(
            10,
            current.CurrentHitPoints);
        Assert.Equal(
            10,
            other.CurrentHitPoints);
    }

    [Fact]
    public void NonAreaAttacksRollFreshDamagePerAttempt()
    {
        var party = new Party(
        [
            Character(1, 20),
            Character(2, 20),
        ]);
        var results = new EclDamageService(
                new SequenceRandom(
                    4,
                    2,
                    2,
                    20,
                    2,
                    1,
                    20,
                    1))
            .Apply(
                party,
                [2, 1, 4, 0, 60]);

        Assert.Equal(2, results.Count);
        Assert.All(
            results,
            result => Assert.True(result.Hit));
        Assert.Equal(
            [4, 2],
            results.Select(
                result => result.Damage));
    }

    [Fact]
    public void CurrentCharacterDamageStillRollsUnusedRandomTarget()
    {
        // EclDamage, eclvm.pas:1516-1520, 1532-1538 rolls a target
        // before selecting the current-character branch.
        var current = Character(1, 10);
        var other = Character(2, 10);
        var party = new Party([current, other]);
        var random = new SequenceRandom(2, 1);
        var results = new EclDamageService(random).Apply(
            party, [0x80, 0, 0, 1, 0x81]);

        Assert.False(Assert.Single(results).Saved);
        Assert.Equal(9, current.CurrentHitPoints);
        Assert.Equal(10, other.CurrentHitPoints);
    }

    [Fact]
    public void PartyEventHandlerRecordsDamageApplications()
    {
        var party = new Party(
        [
            Character(1, 20),
        ]);
        var handler =
            new EclPartyEventHandler(
                party,
                random: new FixedRandom(2));
        var session = new EclSession(
            new EclScript(
                [0x8000, 0x8000, 0x8000, 0x8000, 0x8000],
                new byte[1],
                0));

        handler.Handle(
            new(
                EclEventKind.Damage,
                Values: [0xE0, 1, 4, 0, 0]),
            session);

        Assert.Single(
            handler.DamageApplications);
        Assert.Equal(
            2,
            party.Current!
                .MaximumHitPoints -
                party.Current.CurrentHitPoints);
    }

    [Theory]
    [InlineData(2, true)]
    [InlineData(0, false)]
    public void AreaSaveReadsCurrentCharacterForProtectionFromEvil(
        sbyte currentAlignment,
        bool protectedSaved)
    {
        // eclvm.pas:1528 rolls each member's save while curChar is the
        // party's current character; EffProtEvil (effhndlr.pas:809-815)
        // adds 2 when that character is evil.
        var current = new Character(
            new CharacterIdentity(new(1), "Hero 1", Race.Human,
                CharacterClass.Fighter, 0, currentAlignment),
            new(),
            new())
        {
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
        };
        current.SavingThrows.Set(0, 20);
        var protectedMember = Character(2, 20);
        protectedMember.SavingThrows.Set(0, 12);
        protectedMember.AddEffect(new(new(EffectKind.ProtectionFromEvil), 0, 1, 0));
        var party = new Party([current, protectedMember]);
        party.Select(current.Identity.Id);

        var results = new EclDamageService(new FixedRandom(10))
            .Apply(party, [0xC0, 1, 6, 0, 0x00]);

        Assert.Equal(2, results.Count);
        Assert.False(results[0].Saved);
        Assert.Equal(protectedSaved, results[1].Saved);
    }

    // charhlp.pas:1308-1339 InflictDamage runs no effect, so effect 59 (Cancel Damage) does not stop a script's damage.
    [Fact]
    public void ScriptDamageRunsNoDamageEffects()
    {
        var member = Character(1, 20);
        member.AddEffect(new(ChampionsOfKrynn.Core.Magic.KnownEffectIds.CancelDamage, 0, 0, 0));

        var result = Assert.Single(new EclDamageService(new FixedRandom(3)).Apply(new Party([member]), [0xE0, 2, 4, 1, 0]));

        Assert.Equal(7, result.Applied);
        Assert.Equal(13, member.CurrentHitPoints);
    }

    // fxengine.pas:599-606: a mage of a robe order adds 1 to the save roll at moon phase 2 and takes 1 away at phase 0.
    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, true)]
    public void ScriptSaveReadsTheRobeMoon(byte phase, bool saved)
    {
        var mage = new Character(
            new CharacterIdentity(new(1), "Mage", Race.Human, CharacterClass.Mage, 0, 0) { RobeOrder = 1 }, new(), new())
        {
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
        };
        mage.Progression.SetClassLevel((int)CharacterClass.Mage, 1);
        mage.SavingThrows.Set(0, 11);

        var result = Assert.Single(new EclDamageService(new FixedRandom(10), new Moon(phase))
            .Apply(new Party([mage]), [0xC0, 1, 6, 0, 0x00]));

        Assert.Equal(saved, result.Saved);
    }

    // fxengine.pas:619-628: RollDice keeps its sum in a Byte, and a die with no sides rolls Random(0) + 1.
    [Theory]
    [InlineData(2, 0, 2)]
    [InlineData(2, 200, 144)]
    public void ScriptDiceFollowRollDice(byte count, byte sides, int damage)
    {
        var result = Assert.Single(new EclDamageService(new FixedRandom(200))
            .Apply(new Party([Character(1, 250)]), [0xE0, count, sides, 0, 0]));

        Assert.Equal(damage, result.Damage);
    }

    private sealed class Moon(byte phase) : Krynn.Core.Moons.IRobeMoonSource
    {
        public byte RobeMoonPhase(byte robeOrder) => phase;
    }

    private static Character Character(
        int id,
        byte hitPoints) =>
        new(
            new CharacterIdentity(
                new(id),
                $"Hero {id}",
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

    private sealed class FixedRandom(
        int value) : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }

    private sealed class SequenceRandom(
        params int[] values) : IRandom
    {
        private int index;

        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                values[index++],
                minimumInclusive,
                maximumInclusive);
    }
}
