using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:1952-1962 SpellGiantStrength in combat (the item spell 59).
/// </summary>
public sealed class CombatGiantStrengthTests
{
    private static readonly SpellId GiantStrength = new(SpellKind.Spell59);

    /// <summary>
    /// spellTbl[59] (gdconsts.pas:780-782): cast time 0, range 0, area 0.
    /// </summary>
    [Fact]
    public void CatalogHasGiantStrengthProfile()
    {
        var profile = SourceCombatSpellCatalog.Create().Get(GiantStrength);

        Assert.Equal(CombatSpellTargetMode.GiantStrength, profile.TargetMode);
        Assert.Equal(0, profile.CastTime);
        Assert.Equal(0, profile.Range);
    }

    /// <summary>
    /// Lines 1957-1960: base Strength 10 is below 21, so 'is stronger' is
    /// printed with the pause; effect 113 is added at StrengthModifier(21,
    /// 0) = 121, onRemove 1, for RollDice(1, 4) * 10 + 40 (a 3 gives 70);
    /// RecalcAbility raises current Strength to 21.
    /// </summary>
    [Fact]
    public void WeakerTargetIsAnnouncedAndGainsStrength21()
    {
        var (session, user) = Arena(baseStrength: 10);

        var result = Dispatch(session, user, new FixedRandom(3));

        Assert.Equal(
            ["1: is stronger (pause)"],
            Describe(result.Events));
        Assert.Equal(
            ["Fighter is stronger"],
            result.PresentationEvents!.Select(e => e.Text));
        Assert.Equal([(113, 70, 121, 1)], Effects(user));
        Assert.Equal(21, user.Character.Abilities[Ability.Strength].Current);
        Assert.Equal(1, result.AmountApplied);
        Assert.Equal(KnownEffectIds.GiantStrength, result.EffectApplied);
    }

    /// <summary>
    /// RollDice(1, 4) bounds: 1 gives 50 minutes, 4 gives 80.
    /// </summary>
    [Theory]
    [InlineData(1, 50)]
    [InlineData(4, 80)]
    public void DurationIsOneD4TimesTenPlusForty(int roll, int duration)
    {
        var (session, user) = Arena(baseStrength: 10);

        Dispatch(session, user, new FixedRandom(roll));

        Assert.Equal(
            duration,
            Assert.Single(user.Character.Effects).Duration);
    }

    /// <summary>
    /// fxengine.pas:757-762: base Strength 21 is not below 21, so nothing
    /// prints, but line 1959 still adds the effect. SOURCE DEFECT: the
    /// source stores an uninitialized effStrength; the port stores 121.
    /// </summary>
    [Fact]
    public void TargetAlreadyAt21IsSilentButStillGetsTheEffect()
    {
        var (session, user) = Arena(baseStrength: 21);

        var result = Dispatch(session, user, new FixedRandom(2));

        Assert.Empty(Describe(result.Events));
        Assert.Empty(result.PresentationEvents ?? []);
        Assert.Equal([(113, 60, 121, 1)], Effects(user));
        Assert.Equal(21, user.Character.Abilities[Ability.Strength].Current);
    }

    /// <summary>
    /// fxengine.pas:757-758: only base Strength is compared, not the
    /// current value, so a base-18 user whose current Strength is already
    /// raised is still announced.
    /// </summary>
    [Fact]
    public void ComparisonUsesBaseStrength()
    {
        var (session, user) = Arena(baseStrength: 18);
        user.Character.Abilities[Ability.Strength] = new(18, 22);

        var result = Dispatch(session, user, new FixedRandom(1));

        Assert.Equal(
            ["1: is stronger (pause)"],
            Describe(result.Events));
        Assert.Equal(
            ["Fighter is stronger"],
            result.PresentationEvents!.Select(e => e.Text));
    }

    /// <summary>
    /// fxengine.pas:636-655 AddEffect appends without replacing an earlier
    /// copy, so a second dose leaves two effect 113 nodes.
    /// </summary>
    [Fact]
    public void SecondDoseAppendsAnotherCopy()
    {
        var (session, user) = Arena(baseStrength: 10);

        Dispatch(session, user, new FixedRandom(1));
        Dispatch(session, user, new FixedRandom(4));

        Assert.Equal(
            [(113, 50, 121, 1), (113, 80, 121, 1)],
            Effects(user));
    }

    private static IReadOnlyList<(int Id, int Duration, int Strength, int OnRemove)> Effects(
        CombatantState combatant) =>
        combatant.Character.Effects
            .Select(effect => (
                (int)effect.Id.ChampionsNumber,
                (int)effect.Duration,
                (int)effect.Strength,
                (int)effect.OnRemove))
            .ToArray();

    private static IReadOnlyList<string> Describe(IEnumerable<CombatEvent> events) =>
        events.Select(e => e switch
        {
            CombatCreatureMessageEvent message =>
                $"{message.Creature.Value}: {message.Text}" +
                (message.Pause ? " (pause)" : ""),
            CombatSpellPresentationEvent presentation =>
                presentation.Presentation.Text ?? "",
            _ => e.ToString()!,
        }).ToArray();

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState user,
        IRandom random)
    {
        var cast = new CombatSpellCastOutcome(
            GiantStrength,
            user.Character.Identity.Id,
            user.Character.Identity.Id,
            Delayed: false,
            Completed: true);
        return new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                random)
            .Dispatch(session, cast);
    }

    private static (CombatSession Session, CombatantState User) Arena(
        byte baseStrength)
    {
        var user = new CombatantState(
            Character(1, "Fighter", baseStrength),
            CombatSide.Player,
            new(1, 1),
            true);
        var enemy = new CombatantState(
            Character(2, "Enemy", 10),
            CombatSide.Enemy,
            new(9, 1),
            false);
        enemy.Character.Runtime.Hostile = 1;
        var session = new CombatSession(
            [user, enemy],
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound();
        session.TakeEvents();
        while (!ReferenceEquals(session.Current, user))
        {
            session.AdvanceTurn();
        }
        return (session, user);
    }

    private static Character Character(int id, string name, byte strength)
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
            Status = CreatureStatus.Okay,
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };
        character.Progression.SetClassLevel((int)CharacterClass.Fighter, 5);
        character.Abilities[Ability.Strength] = new(strength, strength);
        return character;
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
