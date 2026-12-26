using Krynn.Core.Moons;
using Krynn.Core.SavingThrows;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;
using Xunit;

namespace Krynn.Core.Tests;

// fxengine.pas RollSavingThrow: CoK 589-616, DKK 631-663.
public sealed class EffectSavingThrowsTests
{
    private const byte Helper = 200;

    private sealed class Body : ICombatCharacter, ISavingThrower
    {
        public ModernGoldBox.Core.Characters.CreatureStatus Status { get; set; }

        public string Name => "Body";
        public bool InPlay => true;
        public int CurrentHitPoints => 1;
        public int MaximumHitPoints => 1;
        public byte Dexterity => 10;
        public byte SecondaryAttackRate => 0;
        public byte AttackLevel => 0;
        public byte IconDimensions => 1;
        public sbyte SaveBonus => 1;
        public byte RobeOrder => 1;
        public bool HasMageLevels => true;
        public byte SaveValue(int saveType) => 12;
    }

    private sealed class Subject(Body body) : CombatCreature(body), IEffectSubject
    {
        public Body Body => body;
        public IReadOnlyList<Effect> Effects { get; set; } = [];
        public byte SpellResistance => 0;
        public CreatureStatus Status { get; set; }
        public bool InPlay { get; set; } = true;
        public byte HitPoints { get; set; } = 1;
        public byte MaximumHitPoints => 1;
        public bool OnlyGoesDown => false;
        public bool IsAnimatedMember => false;
    }

    private sealed class Game(byte phase) : IEffectHost<Subject>, IRobeMoonSource
    {
        public IEnumerable<Subject> Party => [];
        public byte CasterLevel(byte spell) => 0;
        public bool InRange(Subject carrier, byte range, Subject creature) => false;
        public void RemoveSpell(Subject creature, byte spell) { }
        public void EndActions(Subject creature) { }
        public void InflictDamage(Subject creature, byte damage) { }
        public void CreatureDowned(Subject creature) { }
        public byte RobeMoonPhase(byte robeOrder) => phase;
    }

    private sealed class Fixed(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => value;
    }

    private sealed class Engine(Game game, int roll) : EffectEngine<Subject>(game, Tables, new Fixed(roll))
    {
        public override bool InCombat => true;
        public override void RecalcAbility(Subject creature, int ability) { }
    }

    private static readonly EffectTables Tables = new()
    {
        Conditions = new Dictionary<byte, byte[]> { [EffectCondition.SavingThrow] = [Helper] },
        EndAtZeroHitPoints = [],
        AuraRanges = new Dictionary<byte, byte>(),
        NotStoppedByResistance = [],
        AbilityAfterRemoval = new Dictionary<byte, int[]>(),
        Texts = new()
        {
            Unaffected = "", Cured = "", Killed = "", LostSpell = "", GoesDown = "", DyingSuffix = "", TakesPrefix = "", PointsOfDamage = "",
            OnePointOfDamage = "", FromFire = "", FromCold = "", FromElectricity = "", FromAcid = "", FromMagic = "",
        },
    };

    // The save is 12 and the save bonus 1.
    [Theory]
    [InlineData(11, 1, 0, 0, true)]
    [InlineData(10, 1, 0, 0, false)]
    [InlineData(11, 0, 0, 0, false)] // a new moon takes 1 off
    [InlineData(10, 2, 0, 0, true)] // a full moon adds 1
    [InlineData(13, 1, 254, 0, true)] // the modifier is a ShortInt: -2
    [InlineData(12, 1, 254, 0, false)]
    [InlineData(8, 1, 0, 3, true)] // an effect of condition 12 adds 3
    [InlineData(1, 2, 20, 9, false)] // a 1 always fails
    [InlineData(20, 1, 200, 0, true)] // a 20 always makes it
    public void TheThrowAddsTheBonusTheMoonAndTheEffects(int roll, byte phase, byte modifier, byte helped, bool saved)
    {
        var game = new Game(phase);
        var engine = new Engine(game, roll);
        engine.Register(Helper, (e, _) => e.State.CurrentSaveRoll += helped);
        var creature = new Subject(new Body()) { Effects = [new Effect(Helper, 0, 0, 0)] };

        Assert.Equal(saved, EffectSavingThrows.Roll(engine, creature, creature.Body, 4, modifier, game));
        Assert.Equal(saved, engine.State.CurrentSaveResult);
    }

    [Fact]
    public void ADancingCreatureFailsEvenOnATwenty()
    {
        var game = new Game(1);
        var creature = new Subject(new Body()) { Effects = [new Effect((byte)EffectKind.Dancing, 0, 0, 0)] };

        Assert.False(EffectSavingThrows.Roll(new Engine(game, 20), creature, creature.Body, 0, 0, game));
    }
}
