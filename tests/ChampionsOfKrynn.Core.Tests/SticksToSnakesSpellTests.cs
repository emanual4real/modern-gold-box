using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:2040-2049 SpellSticksToSnakes (spellDispatch 70,
/// magic.pas:2698) on spellTargets[1]: below levelHighest 6,
/// ResolveSpell(70, GetCasterLevel, False, 0, 8, '') (magic.pas:841-874)
/// adds effect 3 with no save (spellTbl[70] saveEffect 0) for 0 + 2 a
/// level, then, if the target has effect 3, EffSticksToSnakes
/// (effhndlr.pas:767-781) runs on it at once. Otherwise the target
/// "smashes them flat".
/// </summary>
public sealed class SticksToSnakesSpellTests
{
    private static readonly SpellId SticksToSnakes = new(SpellKind.SticksToSnakes);

    [Fact]
    public void ProfileUsesTheSpellTableValues()
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == SticksToSnakes);

        var profile = SourceCombatSpellCatalog.Create().Get(SticksToSnakes);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(7, profile.CastTime);
        Assert.Equal(definition.RangeBase, profile.Range);
        Assert.Equal(3, profile.Range);
        // cbtacts.pas:1284: castTime div 3.
        Assert.Equal(2, profile.InitiativeDelay);
        Assert.Equal(CombatSpellTargetMode.SticksToSnakes, profile.TargetMode);
        // magic.pas:2045: ResolveSpell gets an empty message.
        Assert.Null(profile.EffectMessage);
        // gdconsts.pas:813-815: area 4 (one pick), no save, effect 3 for
        // 0 + 2 a level, cleric level 4.
        Assert.Equal(4, definition.Area);
        Assert.Equal(0, definition.SaveEffect);
        Assert.Equal(EffectKind.Snakes, definition.Effect);
        Assert.Equal(0, definition.DurationBase);
        Assert.Equal(2, definition.DurationPerLevel);
    }

    [Fact]
    public void ALowLevelTargetFightsSnakesAndItsAttacksComeOffTheStrength()
    {
        var target = Target(2, "Orc", highestLevel: 5);
        var (session, caster) = CreateEncounter([target], level: 7);
        // Phase one 2 attacks, phase two 1 attack.
        target.AttacksLeft1 = 2;
        target.AttacksLeft2 = 1;
        var penalty = target.GetAttacksRemaining(1) + target.GetAttacksRemaining(2);
        Assert.Equal(3, penalty);
        target.Initiative = 9;
        // No save, no dice in the duration: no draws.
        var random = new SequenceRandom();

        var result = Dispatch(session, caster, target, random);

        // Strength 7 (caster level) less 3 attacks; duration 0 + 2 * 7.
        var effect = Assert.Single(
            target.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.SticksToSnakes);
        Assert.Equal(4, effect.Strength);
        Assert.Equal(0, effect.OnRemove);
        Assert.Equal(14, effect.Duration);
        // fxengine.pas:1051: empty message, so no target message.
        Assert.Empty(TargetMessages(result));
        Assert.Contains(
            result.Events,
            step => step is CombatEffectMessageEvent
            {
                Text: "is fighting with snakes",
            } message && message.Creature == target.Character.Identity.Id);
        // effhndlr.pas:780 EndActions.
        Assert.Equal(0, target.Initiative);
        Assert.Equal(0, target.Movement);
        Assert.Equal(1, result.AmountApplied);
        Assert.Equal(KnownEffectIds.SticksToSnakes, result.EffectApplied);
        random.AssertExhausted();
    }

    [Fact]
    public void AttacksNotBelowTheStrengthRemoveTheEffectAtOnce()
    {
        var target = Target(2, "Orc", highestLevel: 1);
        var (session, caster) = CreateEncounter([target], level: 3);
        // Phase one 2, phase two 1: 3 is not below strength 3.
        target.AttacksLeft1 = 2;
        target.AttacksLeft2 = 1;
        var random = new SequenceRandom();

        var result = Dispatch(session, caster, target, random);

        // effhndlr.pas:774-776: strength > penalty is false, so removed.
        Assert.False(target.Character.HasEffect(KnownEffectIds.SticksToSnakes));
        Assert.Contains(
            result.Events,
            step => step is CombatEffectMessageEvent
            {
                Text: "is fighting with snakes",
            });
        Assert.Equal(1, result.AmountApplied);
        random.AssertExhausted();
    }

    [Fact]
    public void WithNoAttacksLeftTheStrengthIsKept()
    {
        var target = Target(2, "Orc", highestLevel: 0);
        var (session, caster) = CreateEncounter([target], level: 4);
        target.AttacksLeft1 = 0;
        target.AttacksLeft2 = 0;
        var random = new SequenceRandom();

        Dispatch(session, caster, target, random);

        var effect = Assert.Single(
            target.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.SticksToSnakes);
        Assert.Equal(4, effect.Strength);
        random.AssertExhausted();
    }

    [Theory]
    // CheckSpellResistance (fxengine.pas:348-365): chance is the
    // resistance plus (11 - GetCasterLevel) * 5 = 10 + 4 * 5 = 30.
    [InlineData(30, false)]
    [InlineData(31, true)]
    public void AMagicResistantTargetRollsResistanceOnce(int d100, bool affected)
    {
        // magic.pas:866-867: ResolveSpell's damage is 0, so condition 6
        // does not run; only AddEffectWithMessage's condition 9
        // (fxengine.pas:1042-1044) draws the d100.
        var target = Target(2, "Orc", highestLevel: 1);
        target.Character.Runtime.MagicResistance = 10;
        var (session, caster) = CreateEncounter([target], level: 7);
        target.AttacksLeft1 = 0;
        target.AttacksLeft2 = 0;
        var random = new SequenceRandom(d100);

        var result = Dispatch(session, caster, target, random);

        Assert.Equal(
            affected,
            target.Character.HasEffect(KnownEffectIds.SticksToSnakes));
        // magic.pas:2045: the handler runs only when the effect is there.
        Assert.Equal(
            affected,
            result.Events.Any(step => step is CombatEffectMessageEvent
            {
                Text: "is fighting with snakes",
            }));
        random.AssertExhausted();
    }

    [Theory]
    [InlineData(6)]
    [InlineData(12)]
    public void ATargetOfLevelSixOrMoreSmashesThemFlat(sbyte highestLevel)
    {
        var target = Target(2, "Ogre", highestLevel);
        var (session, caster) = CreateEncounter([target], level: 9);
        target.Initiative = 9;
        var random = new SequenceRandom();

        var result = Dispatch(session, caster, target, random);

        // magic.pas:2048: PrintCreatureMessage(target, msg, 10, True).
        Assert.False(target.Character.HasEffect(KnownEffectIds.SticksToSnakes));
        Assert.Contains(
            result.Events,
            step => step is CombatCreatureMessageEvent
            {
                Text: "smashes them flat",
                Pause: true,
            });
        Assert.DoesNotContain(
            result.Events,
            step => step is CombatEffectMessageEvent);
        Assert.Equal(9, target.Initiative);
        Assert.Equal(0, result.AmountApplied);
        random.AssertExhausted();
    }

    [Fact]
    public void ANegativeLevelIsBelowSix()
    {
        // magic.pas:2044: levelHighest is a ShortInt, compared signed.
        var target = Target(2, "Orc", highestLevel: -1);
        var (session, caster) = CreateEncounter([target], level: 2);
        target.AttacksLeft1 = 0;
        target.AttacksLeft2 = 0;
        var random = new SequenceRandom();

        Dispatch(session, caster, target, random);

        Assert.True(target.Character.HasEffect(KnownEffectIds.SticksToSnakes));
        random.AssertExhausted();
    }

    [Fact]
    public void AnEarlierPermanentNodeIsTheOneTheHandlerSpends()
    {
        var target = Target(2, "Orc", highestLevel: 2);
        var (session, caster) = CreateEncounter([target], level: 5);
        // fxengine.pas:1047-1049 keeps a duration-0 node; the new one is
        // added after it and HasEffect (magic.pas:2045) finds the first.
        target.Character.AddEffect(new(KnownEffectIds.SticksToSnakes, 0, 10, 0));
        target.AttacksLeft1 = 2;
        target.AttacksLeft2 = 0;
        var random = new SequenceRandom();

        Dispatch(session, caster, target, random);

        var effects = target.Character.Effects
            .Where(candidate => candidate.Id == KnownEffectIds.SticksToSnakes)
            .ToArray();
        Assert.Equal(2, effects.Length);
        Assert.Equal(8, effects[0].Strength);
        Assert.Equal(0, effects[0].Duration);
        Assert.Equal(5, effects[1].Strength);
        Assert.Equal(10, effects[1].Duration);
        random.AssertExhausted();
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        IRandom random)
    {
        var cast = new CombatSpellCastOutcome(
            SticksToSnakes,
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
        int level)
    {
        var caster = Combatant(1, "Caster", new(1, 5), CombatSide.Player);
        // spellTbl[70] castClass 0 (cleric).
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

    private static CombatantState Target(int id, string name, sbyte highestLevel)
    {
        var target = Combatant(id, name, new(2 + id, 5), CombatSide.Enemy);
        target.Character.Progression.HighestLevel = highestLevel;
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
