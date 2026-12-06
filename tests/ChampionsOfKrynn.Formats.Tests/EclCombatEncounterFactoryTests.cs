using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclCombatEncounterFactoryTests
{
    [Fact]
    public void ExpandsEclGroupsIntoUniqueEnemyCombatants()
    {
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 2, 3);
        encounter.LoadMonster(9, 1, 4);
        var catalog = new RecordingCatalog();
        var player = CreateCombatant(100, 0, CombatSide.Player);
        var factory = new EclCombatEncounterFactory(catalog);

        var combatants = factory.CreateCombatants(
            encounter,
            [player],
            index => new(10 + index, 10));
        var session = new CombatSession(combatants, new FixedRandom());

        Assert.Equal(4, session.Combatants.Count);
        Assert.Equal(
            [(byte)7, 7, 9],
            catalog.Requests.Select(request => request.CreatureId));
        Assert.All(
            combatants.Skip(1),
            combatant =>
            {
                Assert.Equal(CombatSide.Enemy, combatant.Side);
                Assert.False(combatant.IsPartyMember);
            });
        Assert.True(
            combatants
                .Select(combatant => combatant.Character.Identity.Id)
                .Distinct()
                .Count() == combatants.Count);
    }

    [Fact]
    public void RejectsOverlappingEnemyPlacement()
    {
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 2, 3);
        var factory = new EclCombatEncounterFactory(
            new RecordingCatalog());

        var combatants = factory.CreateCombatants(
            encounter,
            [CreateCombatant(100, 0, CombatSide.Player)],
            _ => new(10, 10));

        Assert.Throws<ArgumentException>(
            () => new CombatSession(combatants, new FixedRandom()));
    }

    [Fact]
    public void SkipsCatalogIdentityThatCollidesWithParty()
    {
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3);
        var catalog = new RecordingCatalog();

        var combatants = new EclCombatEncounterFactory(catalog)
            .CreateCombatants(
                encounter,
                [CreateCombatant(
                    1_001,
                    0,
                    CombatSide.Player)],
                _ => new(10, 10));

        Assert.NotEqual(
            combatants[0].Character.Identity.Id,
            combatants[1].Character.Identity.Id);
        Assert.Equal([1, 2], catalog.Requests.Select(
            request => request.Index));
    }

    private static CombatantState CreateCombatant(
        int id,
        int x,
        CombatSide side) =>
        new(
            new Character(
                new(
                    new(id),
                    $"Combatant {id}",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new()),
            side,
            new(x, 0),
            side == CombatSide.Player);

    private sealed class RecordingCatalog : IEclCreatureCatalog
    {
        public List<(byte CreatureId, int Index)> Requests { get; } = [];

        public Character Create(byte creatureId, int encounterIndex)
        {
            Requests.Add((creatureId, encounterIndex));
            return new(
                new CharacterIdentity(
                    new(1_000 + encounterIndex),
                    $"Creature {creatureId} {encounterIndex}",
                    Race.Monster,
                    CharacterClass.Fighter,
                    0,
                    0)
                {
                    CreatureId = creatureId,
                },
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    MovementBase = 12,
                },
            };
        }
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
