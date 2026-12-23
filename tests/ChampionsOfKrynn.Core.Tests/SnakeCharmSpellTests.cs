using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:1390-1407 SpellSnakeCharm (spellDispatch 27, magic.pas:2655):
/// spellTemp1 starts at the caster's hpCur; every creature from partyHead
/// with charType bit $10, inPlay set, no effect 51 and hpCur no more than
/// what is left is taken and spends its hpCur. ResolveSpell(27, 0, False,
/// 0, 0, 'is charmed') (magic.pas:841-874) then adds effect 51 with no save
/// (spellTbl[27] saveEffect 0) for 0 + 0 a level, at caster-level strength,
/// onRemove 0.
/// </summary>
public sealed class SnakeCharmSpellTests
{
    private static readonly SpellId SnakeCharm = new(SpellKind.SnakeCharm);
    private const byte SnakeType = 0x10;

    [Fact]
    public void ProfileUsesTheSpellTableValues()
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == SnakeCharm);

        var profile = SourceCombatSpellCatalog.Create().Get(SnakeCharm);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(5, profile.CastTime);
        Assert.Equal(definition.RangeBase, profile.Range);
        Assert.Equal(3, profile.Range);
        // cbtacts.pas:1284: castTime div 3.
        Assert.Equal(1, profile.InitiativeDelay);
        Assert.Equal(CombatSpellTargetMode.SnakeCharm, profile.TargetMode);
        Assert.Equal("is charmed", profile.EffectMessage);
        // gdconsts.pas:684-686: area 240 (low nibble 0, the caster), no
        // save, effect 51 for 0 + 0 a level.
        Assert.Equal(240, definition.Area);
        Assert.Equal(0, definition.SaveEffect);
        Assert.Equal(EffectKind.Effect51, definition.Effect);
        Assert.Equal(0, definition.DurationBase);
        Assert.Equal(0, definition.DurationPerLevel);
    }

    [Fact]
    public void TheCastersHitPointsAreSpentInListOrderAndATooLargeSnakeIsSkipped()
    {
        var first = Snake(2, "Viper", hitPoints: 8);
        var large = Snake(3, "Python", hitPoints: 15);
        var second = Snake(4, "Adder", hitPoints: 10);
        var last = Snake(5, "Asp", hitPoints: 2);
        var (session, caster) = CreateEncounter(
            [first, large, second, last],
            casterHitPoints: 20,
            level: 7);

        // No save, duration 0 + 0 a level: no draws.
        var random = new SequenceRandom();
        var result = Dispatch(session, caster, first, random);

        // 20 - 8 = 12; 15 > 12 skipped; 12 - 10 = 2; 2 - 2 = 0 (>=).
        foreach (var charmed in new[] { first, second, last })
        {
            var effect = Assert.Single(
                charmed.Character.Effects,
                candidate => candidate.Id == KnownEffectIds.SnakeCharmed);
            Assert.Equal(7, effect.Strength);
            Assert.Equal(0, effect.OnRemove);
            Assert.Equal(0, effect.Duration);
        }
        Assert.False(large.Character.HasEffect(KnownEffectIds.SnakeCharmed));
        Assert.Equal(
            ["Viper is charmed", "Adder is charmed", "Asp is charmed"],
            TargetMessages(result));
        Assert.Equal(3, result.AmountApplied);
        Assert.Equal(KnownEffectIds.SnakeCharmed, result.EffectApplied);
        // The caster's hit points are only a budget.
        Assert.Equal(20, caster.Character.CurrentHitPoints);
        random.AssertExhausted();
    }

    [Fact]
    public void OnlyCharTypeBit10IsASnake()
    {
        var orc = Target(2, "Orc", 0x0F, hitPoints: 1, CombatSide.Enemy);
        var snake = Target(3, "Viper", 0x30, hitPoints: 1, CombatSide.Enemy);
        var (session, caster) = CreateEncounter([orc, snake]);
        var random = new SequenceRandom();

        var result = Dispatch(session, caster, orc, random);

        // magic.pas:1399: the cast's own target is not read.
        Assert.False(orc.Character.HasEffect(KnownEffectIds.SnakeCharmed));
        Assert.True(snake.Character.HasEffect(KnownEffectIds.SnakeCharmed));
        Assert.Equal(["Viper is charmed"], TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void ASnakeOutOfPlayOrAlreadyCharmedIsSkippedAndSpendsNothing()
    {
        var down = Snake(2, "Viper", hitPoints: 10);
        down.Character.InPlay = false;
        var charmed = Snake(3, "Adder", hitPoints: 10);
        charmed.Character.AddEffect(new(KnownEffectIds.SnakeCharmed, 0, 0, 0));
        var fresh = Snake(4, "Asp", hitPoints: 10);
        var (session, caster) = CreateEncounter(
            [down, charmed, fresh],
            casterHitPoints: 10);
        var random = new SequenceRandom();

        var result = Dispatch(session, caster, fresh, random);

        Assert.False(down.Character.HasEffect(KnownEffectIds.SnakeCharmed));
        Assert.Single(
            charmed.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.SnakeCharmed);
        Assert.True(fresh.Character.HasEffect(KnownEffectIds.SnakeCharmed));
        Assert.Equal(["Asp is charmed"], TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void SnakesOnEitherSideAndTheCasterItselfCount()
    {
        // magic.pas:1397-1405 checks no side, range or line of sight.
        var friend = Target(2, "Pet", SnakeType, hitPoints: 3, CombatSide.Player);
        var far = Target(3, "Viper", SnakeType, hitPoints: 3, CombatSide.Enemy, new(20, 20));
        var (session, caster) = CreateEncounter(
            [friend, far],
            casterHitPoints: 10,
            casterType: SnakeType);
        var random = new SequenceRandom();

        var result = Dispatch(session, caster, far, random);

        // The caster is first from partyHead: 10 >= 10, so it charms
        // itself and nothing is left for the others.
        Assert.True(caster.Character.HasEffect(KnownEffectIds.SnakeCharmed));
        Assert.False(friend.Character.HasEffect(KnownEffectIds.SnakeCharmed));
        Assert.False(far.Character.HasEffect(KnownEffectIds.SnakeCharmed));
        Assert.Equal(["Caster is charmed"], TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void AFriendlyAndADistantSnakeAreCharmed()
    {
        var friend = Target(2, "Pet", SnakeType, hitPoints: 3, CombatSide.Player);
        var far = Target(3, "Viper", SnakeType, hitPoints: 3, CombatSide.Enemy, new(20, 20));
        var (session, caster) = CreateEncounter([friend, far]);
        var random = new SequenceRandom();

        var result = Dispatch(session, caster, far, random);

        Assert.Equal(
            ["Pet is charmed", "Viper is charmed"],
            TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void WithNoSnakeNothingHappens()
    {
        var orc = Target(2, "Orc", 0, hitPoints: 1, CombatSide.Enemy);
        var (session, caster) = CreateEncounter([orc]);
        var random = new SequenceRandom();

        var result = Dispatch(session, caster, orc, random);

        // magic.pas:851: spellTargetCount 0 exits ResolveSpell.
        Assert.Empty(TargetMessages(result));
        Assert.Equal(0, result.AmountApplied);
        Assert.Null(result.EffectApplied);
        random.AssertExhausted();
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        IRandom random)
    {
        var cast = new CombatSpellCastOutcome(
            SnakeCharm,
            caster.Character.Identity.Id,
            target.Character.Identity.Id,
            Delayed: false,
            Completed: true);
        return new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                random)
            .Dispatch(session, cast);
    }

    private static string[] TargetMessages(CombatSpellEffectResult result) =>
        (result.SideApplications ?? [])
            .SelectMany(application => application.PresentationEvents)
            .Where(step => step.Kind == SpellPresentationEventKind.TargetMessage)
            .Select(step => step.Text ?? string.Empty)
            .ToArray();

    private static (CombatSession Session, CombatantState Caster) CreateEncounter(
        IReadOnlyList<CombatantState> targets,
        byte casterHitPoints = 50,
        int level = 3,
        byte casterType = 0)
    {
        var caster = Combatant(1, "Caster", new(1, 5), CombatSide.Player);
        caster.Character.CurrentHitPoints = casterHitPoints;
        caster.Character.MaximumHitPoints = Math.Max(casterHitPoints, (byte)1);
        caster.Character.Identity.SetCharacterType(casterType);
        // spellTbl[27] castClass 0 (cleric).
        caster.Character.Progression.SetClassLevel(0, (sbyte)level);
        var session = new CombatSession(
            [caster, .. targets],
            new SequenceRandom(Enumerable.Repeat(1, 64).ToArray()),
            arenaMap: new CombatArenaState(26));
        session.Start();
        session.BeginRound();
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        return (session, caster);
    }

    private static CombatantState Snake(int id, string name, byte hitPoints) =>
        Target(id, name, SnakeType, hitPoints, CombatSide.Enemy);

    private static CombatantState Target(
        int id,
        string name,
        byte characterType,
        byte hitPoints,
        CombatSide side,
        CombatPosition? position = null)
    {
        var target = Combatant(id, name, position ?? new(2 + id, 5), side);
        target.Character.Identity.SetCharacterType(characterType);
        target.Character.CurrentHitPoints = hitPoints;
        target.Character.MaximumHitPoints = hitPoints;
        return target;
    }

    private static CombatantState Combatant(
        int id,
        string name,
        CombatPosition position,
        CombatSide side)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                name,
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
            Appearance = new() { IconDimensions = 1 },
        };
        character.Runtime.Hostile = side == CombatSide.Player ? (sbyte)0 : (sbyte)1;
        return new(
            character,
            side,
            position,
            side == CombatSide.Player);
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            if (index >= values.Length)
            {
                throw new InvalidOperationException(
                    $"Unexpected draw {index + 1} ({minimumInclusive}-{maximumInclusive}).");
            }
            var value = values[index++];
            Assert.InRange(value, minimumInclusive, maximumInclusive);
            return value;
        }

        public void AssertExhausted() =>
            Assert.Equal(values.Length, index);
    }
}
