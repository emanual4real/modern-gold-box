using ModernGoldBox.Core.Items;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Core.Developer;
using DeathKnightsOfKrynn.Core.Items;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Characters;

namespace DeathKnightsOfKrynn.Formats.Tests.Developer;

// The developer console is port-only tooling; there is no Pascal routine to compare against. These tests pin what its commands change.
public sealed class DeathKnightsDeveloperCommandTests
{
    private sealed class Context : IDeathKnightsDeveloperContext
    {
        private readonly ScriptMachine machine = new(_ => [], _ => throw new NotSupportedException(), new SystemRandom());

        public Context()
        {
            var fighter = CharacterCreation.SetClass(CharacterCreation.Blank(new SystemRandom()), (byte)CharacterClass.Fighter);
            fighter.Identity.Name = "Sturm";
            var mage = CharacterCreation.SetClass(CharacterCreation.Blank(new SystemRandom()), (byte)CharacterClass.Mage);
            mage.Identity.Name = "Raistlin";
            machine.Party = [fighter, mage];
        }

        public IReadOnlyList<DeathKnightsCharacter> Party => machine.Party;

        public BaseItemTable? BaseItems => null;

        public IReadOnlyList<Item?> Templates { get; } =
        [
            null,
            new Item("", 18, [0, 0, 18], 0, 0, false, 7, false, 60, 0, 15, 0, 0, 0, null),
        ];

        public byte PartyMoveModifier => 0;

        public void WithEngine(DeathKnightsCharacter member, Action<EffectEngine, RoundCreature> rule)
        {
            var work = machine.BeginCampWork();
            work.Refresh();
            rule(work.Engine, work.Creatures.First(creature => ReferenceEquals(creature.Character, member)));
            work.Commit();
        }
    }

    private static (DeathKnightsDeveloperCommandExecutor Executor, Context Game) Create()
    {
        var game = new Context();
        return (new(game), game);
    }

    private static DeathKnightsCharacter Run(string line, int member = 0)
    {
        var (executor, game) = Create();
        var result = executor.Execute(line);
        Assert.True(result.Succeeded, string.Join('\n', result.Lines));
        return game.Party[member];
    }

    [Fact]
    public void GivesAnIdentifiedItemOfATypeWithItsPlusWord()
    {
        var item = Assert.Single(Run("give sturm item 18 plus 2").Items);

        Assert.Equal(2, item.Plus);
        Assert.Equal(0, item.UnidentifiedMask);
        Assert.Equal("Long Sword +2", ItemNames.Build(item, inventory: false, detectMagic: false).Trim());
    }

    [Fact]
    public void GivesATemplateAndTakesItBack()
    {
        var (executor, game) = Create();

        Assert.True(executor.Execute("give 1 template 1").Changed);
        Assert.Single(game.Party[0].Items);
        Assert.True(executor.Execute("take 1 item 1").Changed);
        Assert.Empty(game.Party[0].Items);
    }

    [Theory]
    [InlineData("give 1 item 99")]
    [InlineData("give 1 template 9")]
    [InlineData("set 1 silver 5")]
    [InlineData("set 1 steel 70000")]
    [InlineData("set 1 level fighter 19")]
    [InlineData("learn 1 detect magic")]
    public void RefusesWhatTheGameHasNot(string line)
    {
        var (executor, _) = Create();

        var result = executor.Execute(line);

        Assert.False(result.Succeeded);
        Assert.False(result.Changed);
    }

    [Fact]
    public void SetsHitPointsMoneyExperienceAndStatus()
    {
        var (executor, game) = Create();
        foreach (var line in new[] { "set 1 maxhp 40", "set 1 hp 5", "set 1 steel 900", "set 1 xp 25000", "set 1 status dead" })
        {
            Assert.True(executor.Execute(line).Changed, line);
        }

        var sturm = game.Party[0];
        Assert.Equal((5, 40), (sturm.HitPoints.Current, sturm.HitPoints.Maximum));
        Assert.Equal(900, sturm.Money.Steel);
        Assert.Equal(25000, sturm.Progression.Experience);
        Assert.Equal((CreatureStatus.Dead, false), (sturm.Status, sturm.Enabled));

        executor.Execute("heal 1");
        Assert.Equal((CreatureStatus.Okay, true, 40), (sturm.Status, sturm.Enabled, (int)sturm.HitPoints.Current));
    }

    [Fact]
    public void SetsAnAbility()
    {
        var sturm = Run("set sturm str 18 75");

        Assert.Equal((18, 75), (sturm.Abilities[0].Current, sturm.ExceptionalStrength));
    }

    [Theory]
    [InlineData("cleric")]
    [InlineData("druid")]
    [InlineData("fighter")]
    [InlineData("paladin")]
    [InlineData("ranger")]
    [InlineData("mage")]
    [InlineData("thief")]
    [InlineData("knight")]
    public void EveryClassTakesTheHighestLevel(string className)
    {
        var sturm = Run($"set sturm level {className} 18");

        Assert.Equal(18, sturm.Progression.HighestLevel);
    }

    [Fact]
    public void LearnsMemorizesAndForgetsASpell()
    {
        var (executor, game) = Create();

        Assert.True(executor.Execute("learn raistlin magic missile").Changed);
        Assert.True(executor.Execute("mem raistlin magic missile").Changed);
        var raistlin = game.Party[1];
        Assert.Equal(1, raistlin.Spells!.Known[14]);
        Assert.Equal(15, Assert.Single(raistlin.Spells.Memorized).Spell);
        Assert.True(executor.Execute("forget raistlin magic missile").Changed);
        Assert.Empty(raistlin.Spells.Memorized);
    }

    [Fact]
    public void AddsAndRemovesAnEffect()
    {
        var (executor, game) = Create();

        Assert.True(executor.Execute("effect add 1 blind").Changed);
        Assert.Contains(game.Party[0].Effects, effect => effect.Id == 33);
        Assert.True(executor.Execute("effect remove 1 blind").Changed);
        Assert.DoesNotContain(game.Party[0].Effects, effect => effect.Id == 33);
    }

    [Fact]
    public void ShowsAndListsWithoutChangingAnything()
    {
        var (executor, _) = Create();
        foreach (var line in new[] { "help", "party", "show all", "templates sword" })
        {
            var result = executor.Execute(line);

            Assert.True(result.Succeeded, line);
            Assert.False(result.Changed, line);
            Assert.NotEmpty(result.Lines);
        }
    }
}
