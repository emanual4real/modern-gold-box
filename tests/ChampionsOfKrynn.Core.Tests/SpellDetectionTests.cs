using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class SpellDetectionTests
{
    [Fact]
    public void CampDetectionAddsSourceDurationAndCasterStrength()
    {
        var caster = Character(1, CharacterClass.Cleric);
        caster.Spells.SetMemorized(0, new(SpellKind.DetectMagicCleric));

        var result = new CampCastCommand(new FixedRandom(1))
            .Execute(caster, caster, new(SpellKind.DetectMagicCleric));

        Assert.True(result.Succeeded);
        Assert.Equal(
            new ActiveEffect(
                KnownEffectIds.GenericNoOpFive,
                10,
                1,
                0),
            Assert.Single(caster.Effects));
    }

    [Fact]
    public void CombatDetectionUsesProductionProfileAndReplacement()
    {
        var casterState = Combatant(1, CombatSide.Player, new(1, 1));
        var enemy = Combatant(2, CombatSide.Enemy, new(5, 1));
        var session = Session(casterState, enemy);
        var caster = casterState.Character;
        caster.AddEffect(new(
            KnownEffectIds.GenericNoOpFive,
            1,
            9,
            0));
        caster.Spells.SetMemorized(0, new(SpellKind.DetectMagicCleric));
        while (!ReferenceEquals(session.Current, casterState))
        {
            Assert.True(session.AdvanceTurn());
        }
        var catalog = SourceCombatSpellCatalog.Create();
        var outcome = new CombatSpellCommand(
            catalog,
            new FixedRandom(1))
            .Begin(
                session,
                casterState,
                casterState,
                new(SpellKind.DetectMagicCleric));

        var result = new CombatSpellEffectDispatcher(
            catalog,
            new FixedRandom(1))
            .Dispatch(session, outcome);

        Assert.True(outcome.Completed);
        Assert.Equal(1, result.AmountApplied);
        Assert.Equal(
            new ActiveEffect(
                KnownEffectIds.GenericNoOpFive,
                10,
                1,
                0),
            Assert.Single(caster.Effects));
    }

    [Fact]
    public void SourceCatalogIncludesAllDetectionAliases()
    {
        var catalog = SourceCombatSpellCatalog.Create();

        Assert.All(
            new[] { 5, 11, 103 },
            id => Assert.Equal(
                CombatSpellTargetMode.ResolvedSingle,
                catalog.Get(SpellId.FromChampions((byte)id)).TargetMode));
    }

    private static CombatSession Session(
        params CombatantState[] combatants)
    {
        var session = new CombatSession(
            combatants,
            new FixedRandom(1),
            arenaMap: new OpenArena());
        session.Start();
        session.BeginRound();
        return session;
    }

    private static CombatantState Combatant(
        int id,
        CombatSide side,
        CombatPosition position) =>
        new(
            Character(id, CharacterClass.Cleric),
            side,
            position,
            side == CombatSide.Player);

    private static Character Character(
        int id,
        CharacterClass characterClass)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                $"Character {id}",
                Race.Human,
                characterClass,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 10,
            MaximumHitPoints = 10,
        };
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Abilities[Ability.Intelligence] = new(9, 9);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            1);
        character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        return character;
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
