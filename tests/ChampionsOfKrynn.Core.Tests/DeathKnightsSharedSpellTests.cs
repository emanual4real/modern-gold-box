using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// DECIDED (user, 2026-12-24, MG-1): spells whose CoK handler is empty
/// (CoK magic.pas:2052-2088, 2256-2265) take DKK's handler.
/// </summary>
public sealed class DeathKnightsSharedSpellTests
{
    [Fact]
    public void FlameStrikeDealsSixDice()
    {
        // DKK magic.pas:2260-2263.
        var (session, caster, target) = CreateEncounter();

        Dispatch(session, caster, target, SpellKind.FlameStrike, roll: 1);

        Assert.Equal(14, target.Character.CurrentHitPoints);
    }

    [Fact]
    public void SlayLivingKillsOnAFailedSave()
    {
        // DKK magic.pas:2286-2303.
        var (session, caster, target) = CreateEncounter();

        Dispatch(session, caster, target, SpellKind.SlayLiving, roll: 1);

        Assert.Equal(CreatureStatus.Dead, target.Character.Status);
    }

    [Fact]
    public void SlayLivingWoundsOnAMadeSave()
    {
        // DKK magic.pas:2297-2300: 2d8 and 1.
        var (session, caster, target) = CreateEncounter();

        Dispatch(session, caster, target, SpellKind.SlayLiving, roll: 20);

        Assert.Equal(3, target.Character.CurrentHitPoints);
    }

    [Theory]
    [InlineData(1, true)]
    [InlineData(20, false)]
    public void EntangleIsNegatedByASave(int roll, bool entangled)
    {
        // DKK magic.pas:2305-2318.
        var (session, caster, target) = CreateEncounter();

        Dispatch(session, caster, target, SpellKind.Entangle, roll);

        Assert.Equal(
            entangled,
            target.Character.Effects.Any(
                effect => effect.Id == new EffectId(EffectKind.Entangled)));
    }

    [Fact]
    public void InvisibilityToAnimalsAddsDarkQueensEffect()
    {
        // DECIDED (user, 2026-12-25): DQK spell 80 and effects.c:667-673.
        var (session, caster, target) = CreateEncounter(CombatSide.Player);
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }

        Dispatch(session, caster, target, SpellKind.InvisibilityToAnimals, roll: 20);

        Assert.Contains(
            target.Character.Effects,
            effect => effect.Id == new EffectId(EffectKind.InvisibleToAnimals));
    }

    [Fact]
    public void FaerieFireNeverHighlightsTheLastPick()
    {
        // DKK magic.pas:2320-2323 and 1264-1268: the last pick counts as saved, and the save negates. The effect is DQK's
        // (DECIDED, user, 2026-12-25).
        var (session, caster, target) = CreateEncounter();

        new CombatSpellEffectDispatcher(
            SourceCombatSpellCatalog.Create(),
            new FixedRandom(1))
            .Dispatch(
                session,
                new CombatSpellCastOutcome(
                    new(SpellKind.FaerieFire),
                    caster.Character.Identity.Id,
                    target.Character.Identity.Id,
                    Delayed: false,
                    Completed: true,
                    TargetPosition: target.Position,
                    AreaTargets: [target.Character.Identity.Id, caster.Character.Identity.Id]));

        var highlighted = new EffectId(EffectKind.Highlighted);
        Assert.Contains(target.Character.Effects, effect => effect.Id == highlighted);
        Assert.DoesNotContain(caster.Character.Effects, effect => effect.Id == highlighted);
    }

    [Fact]
    public void ConeOfColdDealsADieAndAPointALevel()
    {
        // DKK magic.pas:2479-2491.
        var (session, caster, target) = CreateEncounter();
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            9);

        Dispatch(session, caster, target, SpellKind.ConeOfCold, roll: 1);

        Assert.Equal(2, target.Character.CurrentHitPoints);
    }

    private static void Dispatch(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        SpellKind spell,
        int roll) =>
        new CombatSpellEffectDispatcher(
            SourceCombatSpellCatalog.Create(),
            new FixedRandom(roll))
            .Dispatch(
                session,
                new CombatSpellCastOutcome(
                    new(spell),
                    caster.Character.Identity.Id,
                    target.Character.Identity.Id,
                    Delayed: false,
                    Completed: true,
                    TargetPosition: target.Position));

    private static (
        CombatSession Session,
        CombatantState Caster,
        CombatantState Target) CreateEncounter(CombatSide targetSide = CombatSide.Enemy)
    {
        var caster = Combatant(1, "Caster", new(1, 1), CombatSide.Player);
        var target = Combatant(2, "Target", new(2, 1), targetSide);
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
        CombatSide side)
    {
        var character = new Character(
            new CharacterIdentity(new(id), name, Race.Human, CharacterClass.Cleric, 0, 0),
            new(),
            new())
        {
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
        };
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Progression.SetClassLevel((int)CharacterClass.Cleric, 9);
        return new(character, side, position, side == CombatSide.Player);
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;
        public int GetBlockingLevel(CombatPosition position) => 0;
        public int GetClearance(CombatPosition position) => 1;
        public bool IsStinkingCloud(CombatPosition position) => false;
    }
}
