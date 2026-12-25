using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// SOURCE DEFECT: the spellDispatch handlers (magic.pas:2629-2735) of these
/// spells have empty bodies in this release, so CastSpell (magic.pas:907-985)
/// spends the spell and the handler does nothing.
/// </summary>
public sealed class EmptySourceHandlerSpellTests
{
    // spellDispatch entry and handler body lines in magic.pas:
    // 36, 90 SpellAnimateDead 1556-1558; 56 SpellRestoration 1929-1931;
    // 71 SpellCureCriticalWounds 2052-2057; 72 2059; 73 2061; 74 2063;
    // 76 SpellSlayLiving 2072-2077; 78 SpellEntangle 2079-2088; 79 2090;
    // 80 2092; 91 SpellCloudkill 2233-2254; 92 SpellConeOfCold 2256-2265;
    // 93 SpellFeeblemind 2267-2276; 98 SpellConeBlast 2293-2304.
    public static TheoryData<byte> EmptyHandlerSpells { get; } =
    [
        36, 56, 71, 72, 73, 74, 76, 78, 79, 80, 90, 91, 92, 93, 98,
    ];

    [Theory]
    [MemberData(nameof(EmptyHandlerSpells))]
    public void ProfileUsesTheSpellTableCastTimeAndRange(byte spell)
    {
        // gdconsts.pas:605- spellTbl castTime and rangeBase; a touch range
        // of 255 is stored as 1, as for the other catalog profiles.
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == SpellId.FromChampions(spell));

        var profile = SourceCombatSpellCatalog.Create().Get(SpellId.FromChampions(spell));

        Assert.True(profile.EmptySourceHandler);
        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(
            definition.RangeBase == 255 ? 1 : definition.RangeBase,
            profile.Range);
        Assert.Equal(CombatSpellEffectKind.None, profile.EffectKind);
        Assert.Null(profile.Effect);
        Assert.Null(profile.EffectMessage);
    }

    [Theory]
    [MemberData(nameof(EmptyHandlerSpells))]
    public void DispatchChangesNothingAndDrawsNoRandomNumber(byte spell)
    {
        var (session, caster, target) = CreateEncounter();
        // A Minor Globe on a level-1 druid spell's target (78, 79, 80)
        // would otherwise be reported as nullifying it; an empty handler
        // never reaches the globe check.
        target.Character.AddEffect(
            new(KnownEffectIds.MinorGlobe, 9, 3, 0));
        var effectsBefore = target.Character.Effects.ToArray();
        var cast = new CombatSpellCastOutcome(
            SpellId.FromChampions(spell),
            caster.Character.Identity.Id,
            target.Character.Identity.Id,
            Delayed: false,
            Completed: true);

        var result = new CombatSpellEffectDispatcher(
            SourceCombatSpellCatalog.Create(),
            new ThrowingRandom())
            .Dispatch(session, cast);

        Assert.Same(cast, result.Cast);
        Assert.Null(result.SavingThrow);
        Assert.Equal(0, result.AmountRolled);
        Assert.Equal(0, result.AmountApplied);
        Assert.Null(result.EffectApplied);
        Assert.False(result.MinorGlobeNullified);
        Assert.Null(result.SideApplications);
        Assert.Equal(20, target.Character.CurrentHitPoints);
        Assert.Equal(effectsBefore, target.Character.Effects);
        Assert.Equal(CreatureStatus.Okay, target.Character.Status);
    }

    [Theory]
    [MemberData(nameof(EmptyHandlerSpells))]
    public void AreaCastChangesNoTarget(byte spell)
    {
        // A ground-area or picked cast (cbtacts.pas:1114-1248
        // SelectCombatTargets) still reaches the same empty handler.
        var (session, caster, target) = CreateEncounter();
        var cast = new CombatSpellCastOutcome(
            SpellId.FromChampions(spell),
            caster.Character.Identity.Id,
            target.Character.Identity.Id,
            Delayed: false,
            Completed: true,
            TargetPosition: target.Position,
            AreaTargets:
            [
                target.Character.Identity.Id,
                caster.Character.Identity.Id,
            ]);

        var result = new CombatSpellEffectDispatcher(
            SourceCombatSpellCatalog.Create(),
            new ThrowingRandom())
            .Dispatch(session, cast);

        Assert.Equal(0, result.AmountApplied);
        Assert.Null(result.EffectApplied);
        Assert.Equal(20, target.Character.CurrentHitPoints);
        Assert.Equal(20, caster.Character.CurrentHitPoints);
        Assert.Empty(target.Character.Effects);
        Assert.Empty(caster.Character.Effects);
    }

    [Fact]
    public void CauseCriticalWoundsIsCastAndSpentAfterItsDelay()
    {
        // cbtacts.pas:1284-1290: castTime 8 div 3 delays the cast;
        // magic.pas:970 RemoveSpell spends it before the empty handler
        // (magic.pas:2059) runs.
        var (session, caster, target) = CreateEncounter();
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            9);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.CauseCriticalWounds));
        var command = new CombatSpellCommand(
            SourceCombatSpellCatalog.Create(),
            new FixedRandom(1));
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }

        var begun = command.Begin(session, caster, target, new(SpellKind.CauseCriticalWounds));
        Assert.True(begun.Delayed);
        Assert.Contains(
            caster.Character.Spells.Memorized,
            slot => slot?.Spell == new SpellId(SpellKind.CauseCriticalWounds));
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        var completed = command.Complete(session, caster, target);
        var result = new CombatSpellEffectDispatcher(
            SourceCombatSpellCatalog.Create(),
            new ThrowingRandom())
            .Dispatch(session, completed);

        Assert.True(completed.Completed);
        Assert.DoesNotContain(
            caster.Character.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == new SpellId(SpellKind.CauseCriticalWounds));
        Assert.Equal(0, result.AmountApplied);
        Assert.Equal(20, target.Character.CurrentHitPoints);
        Assert.Contains(
            result.PresentationEvents!,
            presentation =>
                presentation.Kind ==
                    SpellPresentationEventKind.CastMessage);
    }

    private static (
        CombatSession Session,
        CombatantState Caster,
        CombatantState Target) CreateEncounter()
    {
        var caster = Combatant(1, "Caster", new(1, 1));
        var target = Combatant(
            2,
            "Enemy",
            new(2, 1),
            CombatSide.Enemy);
        var session = new CombatSession(
            [caster, target],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound();
        return (session, caster, target);
    }

    private static CombatantState Combatant(
        int id,
        string name,
        CombatPosition position,
        CombatSide side = CombatSide.Player)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                name,
                Race.Human,
                CharacterClass.Cleric,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
        };
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            1);
        return new(
            character,
            side,
            position,
            side == CombatSide.Player);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class ThrowingRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            throw new InvalidOperationException(
                "An empty handler draws no random number.");
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }
}
