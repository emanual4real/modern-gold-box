using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:2109-2126 SpellConfusion (spellDispatch 82,
/// magic.pas:2710): RollDice(2, 8) caps spellTargetCount, then each kept
/// target from the first rolls RollSavingThrow(tgt, 4, 0) and
/// AddEffectWithMessage (fxengine.pas:1035-1055) adds effect 35 for
/// CalcSpellDuration(82) at strength 0, onRemove 0, save negating, with
/// "is confused".
/// </summary>
public sealed class ConfusionSpellTests
{
    private static readonly SpellId Confusion = new(SpellKind.Confusion);
    private const int SaveTarget = 10;
    private const int Fails = 5;
    private const int Saves = 20;

    [Fact]
    public void ProfileUsesTheSpellTableValues()
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == Confusion);

        var profile = SourceCombatSpellCatalog.Create().Get(Confusion);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(4, profile.CastTime);
        Assert.Equal(definition.RangeBase, profile.Range);
        Assert.Equal(12, profile.Range);
        // cbtacts.pas:1284: castTime div 3.
        Assert.Equal(1, profile.InitiativeDelay);
        Assert.Equal(CombatSpellTargetMode.Confusion, profile.TargetMode);
        Assert.Equal("is confused", profile.EffectMessage);
        // gdconsts.pas:849-851: area 11 (radius 3), 2 + 1 a level.
        Assert.Equal(11, definition.Area);
        Assert.Equal(1, definition.SaveEffect);
        Assert.Equal(4, definition.SaveType);
        Assert.Equal(EffectKind.Confused, definition.Effect);
        Assert.Equal(2, definition.DurationBase);
        Assert.Equal(1, definition.DurationPerLevel);
    }

    [Fact]
    public void TwoDEightCutsTheListAndKeptTargetsAreConfusedFirstToLast()
    {
        var first = Target(2, "Orc");
        var second = Target(3, "Kobold");
        var third = Target(4, "Goblin");
        var (session, caster) = CreateEncounter([first, second, third], level: 7);
        // 2d8 = 1 + 1 = 2 (line 2118) keeps the first two (line 2119); the
        // third rolls no save. AddEffect runs no handler, so effect 35's
        // d100 (effhndlr.pas:1075) is not drawn.
        var random = new SequenceRandom(1, 1, Fails, Fails);

        var result = Dispatch(session, caster, random, first, second, third);

        foreach (var confused in new[] { first, second })
        {
            var effect = Assert.Single(
                confused.Character.Effects,
                candidate => candidate.Id == KnownEffectIds.Confusion);
            // magic.pas:2124: strength 0, onRemove 0; CalcSpellDuration(82)
            // is 2 + 1 * caster level (magic.pas:826).
            Assert.Equal(0, effect.Strength);
            Assert.Equal(0, effect.OnRemove);
            Assert.Equal(2 + 7, effect.Duration);
        }
        Assert.False(third.Character.HasEffect(KnownEffectIds.Confusion));
        Assert.Equal(2, result.AmountRolled);
        Assert.Equal(2, result.AmountApplied);
        Assert.Equal(KnownEffectIds.Confusion, result.EffectApplied);
        Assert.Equal(
            ["Orc is confused", "Kobold is confused"],
            TargetMessages(result));
        // Unlike ApplyEffectToTargets (magic.pas:1147-1153), no bolt.
        Assert.DoesNotContain(
            (result.SideApplications ?? [])
                .SelectMany(application => application.PresentationEvents),
            step => step.Kind == SpellPresentationEventKind.ProjectileAnimation);
        random.AssertExhausted();
    }

    [Fact]
    public void ASavedTargetIsUnaffected()
    {
        var first = Target(2, "Orc");
        var second = Target(3, "Kobold");
        var (session, caster) = CreateEncounter([first, second]);
        var random = new SequenceRandom(8, 8, Saves, Fails);

        var result = Dispatch(session, caster, random, first, second);

        Assert.False(first.Character.HasEffect(KnownEffectIds.Confusion));
        Assert.True(second.Character.HasEffect(KnownEffectIds.Confusion));
        Assert.Equal(
            ["Orc is Unaffected", "Kobold is confused"],
            TargetMessages(result));
        Assert.Equal(1, result.AmountApplied);
        random.AssertExhausted();
    }

    [Fact]
    public void TheDiceAreRolledEvenWithNoTargets()
    {
        var (session, caster) = CreateEncounter([]);
        var random = new SequenceRandom(3, 4);

        var result = Dispatch(session, caster, random);

        Assert.Equal(7, result.AmountRolled);
        Assert.Equal(0, result.AmountApplied);
        Assert.Null(result.EffectApplied);
        Assert.Empty(result.SideApplications ?? []);
        random.AssertExhausted();
    }

    [Fact]
    public void APositiveDurationConfusionIsReplaced()
    {
        // fxengine.pas:1046-1048.
        var target = Target(2, "Orc");
        target.Character.AddEffect(new(KnownEffectIds.Confusion, 1, 0, 0));
        var (session, caster) = CreateEncounter([target], level: 3);
        var random = new SequenceRandom(1, 1, Fails);

        Dispatch(session, caster, random, target);

        var effect = Assert.Single(
            target.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.Confusion);
        Assert.Equal(2 + 3, effect.Duration);
        random.AssertExhausted();
    }

    [Theory]
    // CheckSpellResistance (fxengine.pas:348-365): chance is the
    // resistance plus (11 - GetCasterLevel) * 5 = 10 + 8 * 5 = 50, from
    // the caster level and not the strength 0 the effect is added at.
    [InlineData(50, false)]
    [InlineData(51, true)]
    public void MagicResistanceUsesTheCasterLevel(int d100, bool confused)
    {
        var target = Target(2, "Orc");
        target.Character.Runtime.MagicResistance = 10;
        var (session, caster) = CreateEncounter([target], level: 3);
        var random = new SequenceRandom(1, 1, Fails, d100);

        var result = Dispatch(session, caster, random, target);

        Assert.Equal(
            confused,
            target.Character.HasEffect(KnownEffectIds.Confusion));
        Assert.Equal(
            [confused ? "Orc is confused" : "Orc is Unaffected"],
            TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void ACreatureAimedCastTargetsEveryCreatureWithinThreeCells()
    {
        // cbtacts.pas:1201-1210: area 11 builds the radius (11 and 7) = 3
        // target list around the aimed creature's cell.
        var chosen = Target(2, "Chosen", new(8, 5));
        var near = Target(3, "Near", new(11, 5));
        var distant = Target(4, "Distant", new(12, 5));
        var (session, caster) = CreateEncounter([chosen, near, distant], level: 7);
        caster.Character.Abilities[Ability.Intelligence] = new(18, 18);
        caster.Character.Spells.SetMemorized(0, Confusion);

        var command = new CombatSpellCommand(
            SourceCombatSpellCatalog.Create(),
            new SequenceRandom());
        var cast = command.Begin(
            session,
            caster,
            chosen,
            Confusion,
            computerCaster: true);
        if (cast.Delayed)
        {
            // magic.pas:946: the list is built when the spell resolves.
            while (!ReferenceEquals(session.Current, caster))
            {
                Assert.True(session.AdvanceTurn());
            }
            cast = command.Complete(session, caster, chosen);
        }

        Assert.NotNull(cast.AreaTargets);
        Assert.Contains(chosen.Character.Identity.Id, cast.AreaTargets!);
        Assert.Contains(near.Character.Identity.Id, cast.AreaTargets!);
        Assert.DoesNotContain(distant.Character.Identity.Id, cast.AreaTargets!);
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        IRandom random,
        params CombatantState[] targets)
    {
        var cast = new CombatSpellCastOutcome(
            Confusion,
            caster.Character.Identity.Id,
            targets.Length == 0
                ? caster.Character.Identity.Id
                : targets[0].Character.Identity.Id,
            Delayed: false,
            Completed: true,
            AreaTargets: targets
                .Select(target => target.Character.Identity.Id)
                .ToArray());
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
        int level = 1)
    {
        var caster = Combatant(1, "Caster", new(1, 1), CombatSide.Player);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            (sbyte)level);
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

    private static CombatantState Target(
        int id,
        string name,
        CombatPosition? position = null)
    {
        var target = Combatant(
            id,
            name,
            position ?? new((byte)(3 + id), 5),
            CombatSide.Enemy);
        target.Character.SavingThrows.Set(4, SaveTarget);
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
