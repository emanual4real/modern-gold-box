using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using Xunit;

namespace ModernGoldBox.Core.Tests;

// fxengine.pas (CoK 245-473, 620-740, 976-1083; DKK 208-514, 677-760, 1004-1111), where both sources agree. The effect lists here are
// made up, to show that the engine takes them from the game.
public sealed class EffectEngineTests
{
    private const byte First = 201;
    private const byte Second = 202;
    private const byte Aura = 203;
    private const byte Berserk = 77;
    private const byte Invisible = 25;

    private sealed class Body : ICombatCharacter
    {
        public ModernGoldBox.Core.Characters.CreatureStatus Status { get; set; }

        public string Name => "Body";
        public bool InPlay => true;
        public int CurrentHitPoints => 0;
        public int MaximumHitPoints => 0;
        public byte Dexterity => 10;
        public byte SecondaryAttackRate => 0;
        public byte AttackLevel => 0;
        public byte IconDimensions => 1;
    }

    private sealed class Subject() : CombatCreature(new Body()), IEffectSubject
    {
        public IReadOnlyList<Effect> Effects { get; set; } = [];
        public byte SpellResistance { get; set; }
        public CreatureStatus Status { get; set; }
        public bool InPlay { get; set; } = true;
        public byte HitPoints { get; set; } = 10;
        public byte MaximumHitPoints => 20;
        public bool OnlyGoesDown { get; set; }
        public bool IsAnimatedMember { get; set; }
    }

    private sealed class Script(params int[] values) : IRandom
    {
        private readonly Queue<int> values = new(values);

        public int Next(int minimumInclusive, int maximumInclusive) => values.Dequeue();
    }

    private sealed class Game : IEffectHost<Subject>, ICombatMessages<Subject>
    {
        public List<string> Log { get; } = [];
        public List<Subject> Members { get; } = [];
        public byte? RangeAsked { get; private set; }
        public bool Near { get; set; } = true;
        public CreatureStatus DownStatus { get; set; } = CreatureStatus.Dying;

        public IEnumerable<Subject> Party => Members;
        public byte CasterLevel(byte spell) => 11;

        public bool InRange(Subject carrier, byte range, Subject creature)
        {
            RangeAsked = range;
            return Near;
        }

        public void RemoveSpell(Subject creature, byte spell) => Log.Add($"forget {spell}");

        public void EndActions(Subject creature)
        {
            creature.SpellCast = 0;
            Log.Add("end");
        }

        public void InflictDamage(Subject creature, byte damage)
        {
            if (damage >= creature.HitPoints)
            {
                creature.HitPoints = 0;
                creature.InPlay = false;
                creature.Status = DownStatus;
            }
            else
            {
                creature.HitPoints -= damage;
            }
        }

        public void CreatureDowned(Subject creature) => Log.Add("falls");
        public void CreatureMessage(Subject creature, string text, bool pause) => Log.Add(text);
        public void NameAnimation(Subject creature, bool effect, string text) => Log.Add("*" + text);
        public void SpellLine(string text) => Log.Add(text);
        public void Pause() => Log.Add("pause");
    }

    private sealed class Engine(Game game, bool inCombat, params int[] rolls)
        : EffectEngine<Subject>(game, Tables, new Script(rolls))
    {
        public List<int> Recalculated { get; } = [];
        public override bool InCombat => inCombat;
        public override void RecalcAbility(Subject creature, int ability) => Recalculated.Add(ability);
    }

    private static readonly EffectTables Tables = new()
    {
        Conditions = new Dictionary<byte, byte[]>
        {
            [EffectCondition.TurnStart] = [Second, First, Aura],
            [EffectCondition.DamageTaken] = [First],
            [EffectCondition.DamageNotSaved] = [Second],
            [EffectCondition.EffectAdded] = [First],
            [EffectCondition.HitPointsZero] = [Second],
        },
        EndAtZeroHitPoints = [First],
        AuraRanges = new Dictionary<byte, byte> { [Aura] = 4 },
        NotStoppedByResistance = [Second],
        AbilityAfterRemoval = new Dictionary<byte, int[]> { [Second] = [5] },
        Texts = new()
        {
            Unaffected = "unaffected", Cured = "cured", Killed = "killed", LostSpell = "lost", GoesDown = "down", DyingSuffix = "+dying",
            TakesPrefix = "takes ", PointsOfDamage = " points", OnePointOfDamage = "takes 1 point",
            FromFire = " fire", FromCold = " cold", FromElectricity = " shock", FromAcid = " acid", FromMagic = " magic",
        },
    };

    private static Engine Make(Game game, bool inCombat = true, params int[] rolls) => new(game, inCombat, rolls) { Messages = game };

    private static Effect Node(byte id, ushort duration = 3, byte onRemove = 0) => new(id, duration, 7, onRemove);

    [Fact]
    public void AConditionFiresTheGamesEffectsInTheGamesOrder()
    {
        var game = new Game();
        var engine = Make(game);
        engine.Register(First, (_, _) => game.Log.Add("first"));
        engine.Register(Second, (_, _) => game.Log.Add("second"));
        var creature = new Subject { Effects = [Node(First), Node(Second)] };

        engine.Trigger(EffectCondition.TurnStart, creature);
        engine.Trigger(EffectCondition.MoraleCheck, creature); // not listed: fires nothing

        Assert.Equal(["second", "first"], game.Log);
    }

    [Fact]
    public void AHandlerThatReplacesTheCreatureChangesWhoTheRestActOn()
    {
        var game = new Game();
        var engine = Make(game);
        var other = new Subject { Effects = [Node(First)] };
        Subject? seen = null;
        engine.Register(Second, (e, _) => e.State.Redirect = other);
        engine.Register(First, (_, call) => seen = call.Creature);

        engine.Trigger(EffectCondition.TurnStart, new Subject { Effects = [Node(Second), Node(First)] });

        Assert.Same(other, seen);
        Assert.Null(engine.State.Redirect);
    }

    [Fact]
    public void DamageAndTheEffectFollowAReplacedCreature()
    {
        // InflictNonWeaponDamage and AddEffectWithMessage pass their creature to TriggerEffectsWithCondition by var
        // (CoK fxengine.pas:981, 1043), so the rest of each acts on the creature a handler put there.
        var game = new Game();
        var engine = Make(game);
        var reflector = new Subject { Effects = [Node(First)] };
        var caster = new Subject();
        engine.Register(First, (e, _) => e.State.Redirect = caster);

        var (damaged, dealt) = engine.InflictNonWeaponDamage(reflector, 4, 0, true);
        var (recipient, accepted) = engine.OfferEffect(reflector, Aura);

        Assert.Same(caster, damaged);
        Assert.Equal(4, dealt);
        Assert.Equal(10, reflector.HitPoints);
        Assert.Equal(6, caster.HitPoints);
        Assert.Same(caster, recipient);
        Assert.True(accepted);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, false, true)] // outside combat any carrier counts
    public void AnAuraReachesACreatureInTheGamesRange(bool inCombat, bool near, bool fires)
    {
        var game = new Game { Near = near };
        var carried = Node(Aura);
        game.Members.Add(new Subject { Effects = [carried] });
        var engine = Make(game, inCombat);
        Effect? found = null;
        engine.Register(Aura, (_, call) => found = call.Node);

        engine.TriggerEffect(new Subject(), Aura);

        Assert.Equal(fires, ReferenceEquals(carried, found));
        Assert.Equal(inCombat ? (byte)4 : null, game.RangeAsked);
    }

    [Theory]
    [InlineData(50, 0, 0)]
    [InlineData(51, 9, First)]
    public void ResistanceStopsAMagicalAttackOnD100(int roll, byte damage, byte effect)
    {
        // Caster level 11 leaves the resistance as it is.
        var engine = Make(new Game(), true, roll);
        engine.State.CurrentDamage = 9;
        engine.State.CurrentEffectId = First;
        engine.State.ElementMask = 0x08;

        engine.CheckSpellResistance(new Subject { SpellResistance = 50 });

        Assert.Equal(damage, engine.State.CurrentDamage);
        Assert.Equal(effect, engine.State.CurrentEffectId);
    }

    [Fact]
    public void ResistanceKeepsTheEffectsTheGameLists()
    {
        var engine = Make(new Game(), true, 1);
        engine.State.CurrentEffectId = Second;

        engine.CheckSpellResistance(new Subject { SpellResistance = 50 });

        Assert.Equal(Second, engine.State.CurrentEffectId);
    }

    [Fact]
    public void RemovingAnEffectRunsItsHandlerFirstAndWorksOutTheGamesAbility()
    {
        var engine = Make(new Game());
        var creature = new Subject { Effects = [Node(Second, onRemove: 1), Node(Second)] };
        var countWhenRun = 0;
        engine.Register(Second, (_, call) => countWhenRun = call.Removed ? call.Creature.Effects.Count : -1);

        engine.RemoveEffect(creature, Second);

        Assert.Equal(2, countWhenRun);
        Assert.Single(creature.Effects);
        Assert.Equal([5], engine.Recalculated);
    }

    [Theory]
    [InlineData((ushort)3, 1)] // a copy that lasts is replaced
    [InlineData((ushort)0, 2)] // one with no end stays beside the new one
    public void AnAddedEffectReplacesACopyThatLasts(ushort duration, int count)
    {
        var game = new Game();
        var creature = new Subject { Effects = [Node(Second, duration)] };

        Assert.True(Make(game).AddEffectWithMessage(creature, Second, 9, 1, false, false, false, "glows"));

        Assert.Equal(count, creature.Effects.Count);
        Assert.Equal(9, creature.Effects[^1].Duration);
        Assert.Equal(["*glows"], game.Log);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ARefusedOrSavedEffectIsNotAdded(bool refused)
    {
        var game = new Game();
        var engine = Make(game);
        engine.Register(First, (e, _) => e.NullifyAttack(0));
        var creature = new Subject { Effects = refused ? [Node(First)] : [] };

        Assert.False(engine.AddEffectWithMessage(creature, Second, 9, 1, false, saveNegates: true, saved: !refused));

        Assert.DoesNotContain(creature.Effects, effect => effect.Id == Second);
        Assert.Equal(["unaffected"], game.Log);
    }

    [Fact]
    public void DamageBreaksACastAndDropsTheCreature()
    {
        var game = new Game();
        var engine = Make(game);
        engine.State.ElementMask = 0x01;
        var creature = new Subject { SpellCast = 12, CanCast = true, Effects = [Node(First), Node(Second)] };
        engine.Register(Second, (_, _) => game.Log.Add("second"));

        engine.InflictNonWeaponDamage(creature, 10, 0, false);

        Assert.Equal(["second", "*takes 10 points fire", "lost", "forget 12", "end", "down+dying", "second", "falls"], game.Log);
        Assert.False(creature.CanCast);
        Assert.DoesNotContain(creature.Effects, effect => effect.Id == First);
    }

    [Theory]
    [InlineData(1, 10)] // a save takes it all
    [InlineData(2, 6)] // or half
    [InlineData(0, 1)]
    public void ASaveReducesTheDamageAndSkipsTheUnsavedEffects(byte reduction, byte left)
    {
        var game = new Game();
        var engine = Make(game);
        engine.Register(Second, (_, _) => game.Log.Add("second"));
        var creature = new Subject { Effects = [Node(Second)] };

        engine.InflictNonWeaponDamage(creature, 9, reduction, true);

        Assert.Equal(left, creature.HitPoints);
        Assert.DoesNotContain("second", game.Log);
    }

    [Theory]
    [InlineData(CreatureStatus.Unconscious, false, "down")]
    [InlineData(CreatureStatus.Dying, false, "down+dying")]
    [InlineData(CreatureStatus.Dead, false, "killed")]
    [InlineData(CreatureStatus.Dead, true, "down")] // decision EH-6
    public void TheDownLineFollowsTheStatusAndTheFlag(CreatureStatus status, bool onlyGoesDown, string expected)
    {
        var game = new Game { DownStatus = status };

        Make(game, inCombat: false).InflictNonWeaponDamage(new Subject { OnlyGoesDown = onlyGoesDown }, 10, 0, false);

        // Both sources test (elementMask and $08) = elementMask, which no element at all passes too: "from magic".
        Assert.Equal(["*takes 10 points magic", expected, "pause"], game.Log);
    }

    [Fact]
    public void KillingTellsDropsAndPauses()
    {
        var game = new Game();
        var engine = Make(game);
        var creature = new Subject { Effects = [Node(First)] };

        engine.KillCreature(creature, CreatureStatus.Stoned, "is stone");
        engine.KillCreature(creature, CreatureStatus.Dead); // already gone: only the line

        Assert.Equal(["is stone", "falls", "pause", "killed"], game.Log);
        Assert.Equal(CreatureStatus.Stoned, creature.Status);
        Assert.Equal(0, creature.HitPoints);
        Assert.Empty(creature.Effects);
    }

    [Theory]
    [InlineData(true, CreatureStatus.Unconscious, false)]
    [InlineData(false, CreatureStatus.Okay, true)]
    public void HealingWakesADyingCreatureOnlyOutsideAFight(bool inCombat, CreatureStatus status, bool inPlay)
    {
        var creature = new Subject { Status = CreatureStatus.Dying, InPlay = false, HitPoints = 0 };

        Assert.True(Make(new Game(), inCombat).RestoreHitPoints(creature, 90, false));

        Assert.Equal((status, inPlay, (byte)20), (creature.Status, creature.InPlay, creature.HitPoints));
    }

    [Fact]
    public void HealingSkipsTheDeadAndTheUnhurt()
    {
        var engine = Make(new Game());

        Assert.False(engine.RestoreHitPoints(new Subject { Status = CreatureStatus.Dead }, 5, false));
        Assert.False(engine.RestoreHitPoints(new Subject { HitPoints = 20 }, 5, true));
        Assert.True(engine.RestoreHitPoints(new Subject { HitPoints = 20 }, 5, false));
    }

    [Fact]
    public void ABerserkAnimatedMemberComesBackToThePlayersSide()
    {
        var animated = new Subject { Side = CombatSide.Enemy, IsAnimatedMember = true, Effects = [Node(Berserk)] };
        var other = new Subject { Side = CombatSide.Enemy, Effects = [Node(Berserk)] };
        var engine = Make(new Game());

        engine.RemoveEffectsAtZeroHitPoints(animated);
        engine.RemoveEffectsAtZeroHitPoints(other);

        Assert.Equal((CombatSide.Player, CombatSide.Enemy), (animated.Side, other.Side));
    }

    [Fact]
    public void EveryInvisibilityGoesAtOnceAndACureTakesOneCopy()
    {
        var game = new Game();
        var engine = Make(game);
        var creature = new Subject { Effects = [Node(Invisible), Node(First), Node(Invisible), Node(First)] };

        engine.RemoveInvisibility(creature);
        Assert.True(engine.RemoveEffectWithMessage(creature, First));
        Assert.False(engine.RemoveEffectWithMessage(creature, Second));

        Assert.Equal([First], creature.Effects.Select(effect => effect.Id));
        Assert.Equal(["cured"], game.Log);
    }

    private sealed record Charm(byte Effect, byte Special) : IEffectItem;

    [Fact]
    public void AnItemLendsItsEffectUntilItIsPutAway()
    {
        var engine = Make(new Game());
        var creature = new Subject();
        var item = new Charm(First, 0);

        engine.CallItemHandler(creature, item, false);
        Assert.Equivalent(new Effect(First, 0, 255, 1), Assert.Single(creature.Effects));

        engine.CallItemHandler(creature, item, true);
        Assert.Empty(creature.Effects);
        Assert.False(engine.State.HandlerOverrideActive);
    }
}
