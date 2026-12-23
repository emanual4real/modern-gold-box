using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:2204-2221 SpellFumble (spellDispatch 86, magic.pas:2714):
/// spellTargets[1] rolls RollSavingThrow(tgt, 4, 0). On a failure
/// AddEffectWithMessage (fxengine.pas:1035-1055) adds effect 27 for
/// CalcSpellDuration(86) at strength 0, onRemove 0, "is clumsy", and
/// EffHelpless (effhndlr.pas:734-740) ends the target's actions; on a save
/// it adds effect 42 (Slowed), "is slowed". Then ResolveSpell(86, 0, True,
/// 0, 0, 'is clumsy') (magic.pas:841-874) rolls a second save and adds
/// effect 27 at caster-level strength, onRemove 1.
/// </summary>
public sealed class FumbleSpellTests
{
    private static readonly SpellId Fumble = new(SpellKind.Fumble);
    private static readonly EffectId Clumsy = new(EffectKind.Befuddled);
    private const int SaveTarget = 10;
    private const int Fails = 5;
    private const int Saves = 20;

    [Fact]
    public void ProfileUsesTheSpellTableValues()
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == Fumble);

        var profile = SourceCombatSpellCatalog.Create().Get(Fumble);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(4, profile.CastTime);
        Assert.Equal(definition.RangeBase, profile.Range);
        Assert.Equal(0, profile.Range);
        // cbtacts.pas:1284: castTime div 3.
        Assert.Equal(1, profile.InitiativeDelay);
        Assert.Equal(CombatSpellTargetMode.Fumble, profile.TargetMode);
        Assert.Equal("is clumsy", profile.EffectMessage);
        // gdconsts.pas:861-863: area 4 (one pick), save type 4 negating,
        // effect 27 for 0 + 1 a level.
        Assert.Equal(4, definition.Area);
        Assert.Equal(1, definition.SaveEffect);
        Assert.Equal(4, definition.SaveType);
        Assert.Equal(EffectKind.Befuddled, definition.Effect);
        Assert.Equal(0, definition.DurationBase);
        Assert.Equal(1, definition.DurationPerLevel);
    }

    [Fact]
    public void FailingBothSavesEndsActionsAndLeavesTheResolveSpellNode()
    {
        var target = Target(2, "Orc", new(3, 5));
        var (session, caster) = CreateEncounter([target], level: 7);
        target.Initiative = 9;
        target.Movement = 6;
        // First save (line 2211), then ResolveSpell's save (line 856).
        // Duration 0 + 1 a level has no draw.
        var random = new SequenceRandom(Fails, Fails);

        var result = Dispatch(session, caster, target, random);

        // magic.pas:2213-2214: EffHelpless -> EndActions.
        Assert.Equal(0, target.Initiative);
        Assert.Equal(0, target.Movement);
        // ResolveSpell's AddEffectWithMessage removes the first node
        // (duration > 0, fxengine.pas:1047-1049) and adds its own at
        // caster level, onRemove 1.
        var effect = Assert.Single(
            target.Character.Effects,
            candidate => candidate.Id == Clumsy);
        Assert.Equal(7, effect.Strength);
        Assert.Equal(1, effect.OnRemove);
        Assert.Equal(7, effect.Duration);
        Assert.False(target.Character.HasEffect(KnownEffectIds.Slowed));
        Assert.Equal(
            ["Orc is clumsy", "Orc is clumsy"],
            TargetMessages(result));
        Assert.Equal(2, result.AmountApplied);
        Assert.Equal(Clumsy, result.EffectApplied);
        random.AssertExhausted();
    }

    [Fact]
    public void FailingThenSavingKeepsTheFirstNodeAndPrintsUnaffected()
    {
        var target = Target(2, "Orc", new(3, 5));
        var (session, caster) = CreateEncounter([target], level: 5);
        var random = new SequenceRandom(Fails, Saves);

        var result = Dispatch(session, caster, target, random);

        // magic.pas:2212: strength 0, onRemove 0.
        var effect = Assert.Single(
            target.Character.Effects,
            candidate => candidate.Id == Clumsy);
        Assert.Equal(0, effect.Strength);
        Assert.Equal(0, effect.OnRemove);
        Assert.Equal(5, effect.Duration);
        Assert.Equal(
            ["Orc is clumsy", "Orc is Unaffected"],
            TargetMessages(result));
        Assert.Contains(
            result.Events,
            step => step is CombatCreatureMessageEvent
            {
                Text: "is Unaffected",
                Pause: true,
            });
        Assert.Equal(1, result.AmountApplied);
        random.AssertExhausted();
    }

    [Fact]
    public void SavingThenFailingSlowsAndStillMakesClumsy()
    {
        // SOURCE DEFECT (magic.pas:2220): the closing ResolveSpell's second
        // save can make a target that saved the first roll clumsy.
        var target = Target(2, "Orc", new(3, 5));
        var (session, caster) = CreateEncounter([target], level: 4);
        target.Initiative = 9;
        var random = new SequenceRandom(Saves, Fails);

        var result = Dispatch(session, caster, target, random);

        var slowed = Assert.Single(
            target.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.Slowed);
        // magic.pas:2216: strength 0, onRemove 0.
        Assert.Equal(0, slowed.Strength);
        Assert.Equal(0, slowed.OnRemove);
        Assert.Equal(4, slowed.Duration);
        var clumsy = Assert.Single(
            target.Character.Effects,
            candidate => candidate.Id == Clumsy);
        Assert.Equal(4, clumsy.Strength);
        Assert.Equal(1, clumsy.OnRemove);
        // Only line 2214 runs EffHelpless; ResolveSpell's AddEffect runs
        // no handler.
        Assert.Equal(9, target.Initiative);
        Assert.Equal(
            ["Orc is slowed", "Orc is clumsy"],
            TargetMessages(result));
        Assert.Equal(2, result.AmountApplied);
        Assert.Equal(Clumsy, result.EffectApplied);
        random.AssertExhausted();
    }

    [Fact]
    public void SavingBothRollsOnlySlows()
    {
        var target = Target(2, "Orc", new(3, 5));
        var (session, caster) = CreateEncounter([target]);
        target.Initiative = 9;
        var random = new SequenceRandom(Saves, Saves);

        var result = Dispatch(session, caster, target, random);

        Assert.True(target.Character.HasEffect(KnownEffectIds.Slowed));
        Assert.False(target.Character.HasEffect(Clumsy));
        Assert.Equal(9, target.Initiative);
        Assert.Equal(
            ["Orc is slowed", "Orc is Unaffected"],
            TargetMessages(result));
        Assert.Equal(1, result.AmountApplied);
        Assert.Equal(KnownEffectIds.Slowed, result.EffectApplied);
        random.AssertExhausted();
    }

    [Fact]
    public void AnEarlierClumsyNodeStillEndsActionsWhenTheNewOneIsKeptOff()
    {
        // magic.pas:2213: HasEffect finds any effect 27, so a creature
        // whose new effect 27 condition 9 keeps off (effect 59 cancels
        // any pending effect) but that already had one loses its actions.
        var target = Target(2, "Orc", new(3, 5));
        target.Character.AddEffect(new(KnownEffectIds.CancelDamage, 0, 0, 0));
        target.Character.AddEffect(new(Clumsy, 0, 0, 0));
        var (session, caster) = CreateEncounter([target], level: 3);
        target.Initiative = 9;
        var random = new SequenceRandom(Fails, Fails);

        var result = Dispatch(session, caster, target, random);

        Assert.Equal(0, target.Initiative);
        // The earlier node (duration 0) is the only one left.
        var effect = Assert.Single(
            target.Character.Effects,
            candidate => candidate.Id == Clumsy);
        Assert.Equal(0, effect.Duration);
        Assert.Equal(
            ["Orc is Unaffected", "Orc is Unaffected"],
            TargetMessages(result));
        Assert.Equal(0, result.AmountApplied);
        Assert.Null(result.EffectApplied);
        random.AssertExhausted();
    }

    [Fact]
    public void WithoutAnEarlierNodeAKeptOffEffectLeavesActions()
    {
        var target = Target(2, "Orc", new(3, 5));
        target.Character.AddEffect(new(KnownEffectIds.CancelDamage, 0, 0, 0));
        var (session, caster) = CreateEncounter([target]);
        target.Initiative = 9;
        var random = new SequenceRandom(Fails, Fails);

        Dispatch(session, caster, target, random);

        Assert.Equal(9, target.Initiative);
        Assert.False(target.Character.HasEffect(Clumsy));
        random.AssertExhausted();
    }

    [Fact]
    public void OnlyTheFirstPickIsAffected()
    {
        var first = Target(2, "Orc", new(3, 5));
        var second = Target(3, "Kobold", new(4, 5));
        var (session, caster) = CreateEncounter([first, second]);
        var random = new SequenceRandom(Fails, Fails);
        var cast = new CombatSpellCastOutcome(
            Fumble,
            caster.Character.Identity.Id,
            first.Character.Identity.Id,
            Delayed: false,
            Completed: true,
            AreaTargets:
            [
                first.Character.Identity.Id,
                second.Character.Identity.Id,
            ]);

        new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                random)
            .Dispatch(session, cast);

        Assert.True(first.Character.HasEffect(Clumsy));
        Assert.False(second.Character.HasEffect(Clumsy));
        random.AssertExhausted();
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        IRandom random)
    {
        var cast = new CombatSpellCastOutcome(
            Fumble,
            caster.Character.Identity.Id,
            target.Character.Identity.Id,
            Delayed: false,
            Completed: true,
            AreaTargets: [target.Character.Identity.Id]);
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
        var caster = Combatant(1, "Caster", new(1, 5), CombatSide.Player);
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
        CombatPosition position)
    {
        var target = Combatant(id, name, position, CombatSide.Enemy);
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