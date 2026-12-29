using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;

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

        Assert.Equal(4, combatants.Count);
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

    // eclvm.pas:282-330: the first of a group has the record's lists, every copy has them newest first.
    [Fact]
    public void TheCopiesOfAMonsterCarryTheirEffectsInReverse()
    {
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 3, 3);
        var factory = new EclCombatEncounterFactory(new RecordingCatalog(effects: [1, 2, 3]));

        var combatants = factory.CreateCombatants(encounter, [], index => new(10 + index, 10));

        Assert.Equal(
            [[1, 2, 3], [3, 2, 1], [3, 2, 1]],
            combatants.Select(combatant => combatant.Character.Effects.Select(effect => (int)effect.Strength).ToArray()));
    }

    [Fact]
    public void RecordHostileBytePicksEachLoadedCreaturesSide()
    {
        // eclvm.pas:230-279 EclLoadMonster links the record as loaded; a
        // C_Side.PLAYER (0) record fights beside the party as a non-party
        // creature (combatst.pas:532-540).
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 2, 3);
        encounter.LoadMonster(9, 1, 4);
        var factory = new EclCombatEncounterFactory(
            new RecordingCatalog(
                creatureId => creatureId == 7 ? (sbyte)0 : (sbyte)1));

        var combatants = factory.CreateCombatants(
            encounter,
            [CreateCombatant(100, 0, CombatSide.Player)],
            index => new(10 + index, 10));

        Assert.Equal(
            [CombatSide.Player, CombatSide.Player, CombatSide.Enemy],
            combatants.Skip(1).Select(combatant => combatant.Side));
        Assert.All(
            combatants.Skip(1),
            combatant => Assert.False(combatant.IsPartyMember));
    }

    [Theory]
    // eclvm.pas:258-265: hit points * (dungeonLevel + 1) div 4 for an enemy
    // on dungeon levels 1..5 only.
    [InlineData(0, 1, 40, 40, 40, 40)]
    [InlineData(1, 1, 40, 40, 20, 20)]
    [InlineData(3, 1, 40, 30, 40, 30)]
    [InlineData(5, 1, 40, 30, 60, 45)]
    [InlineData(6, 1, 40, 40, 40, 40)]
    [InlineData(5, 0, 40, 40, 40, 40)]
    // A zero result sets both to 1, even when the other was not zero.
    [InlineData(1, 1, 9, 1, 1, 1)]
    // SOURCE DEFECT: eclvm.pas:259-260 stores the Word product in a Byte.
    [InlineData(5, 1, 255, 200, 126, 44)]
    public void ScalesEnemyHitPointsByDungeonLevel(
        ushort dungeonLevel,
        sbyte hostile,
        byte maximum,
        byte current,
        byte expectedMaximum,
        byte expectedCurrent)
    {
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3, dungeonLevel);
        var factory = new EclCombatEncounterFactory(
            new RecordingCatalog(
                _ => hostile,
                (maximum, current)));

        var creature = factory.CreateCombatants(
            encounter,
            [CreateCombatant(100, 0, CombatSide.Player)],
            index => new(10 + index, 10))[1].Character;

        Assert.Equal(expectedMaximum, creature.MaximumHitPoints);
        Assert.Equal(expectedCurrent, creature.CurrentHitPoints);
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

    private sealed class RecordingCatalog(
        Func<byte, sbyte>? hostile = null,
        (byte Maximum, byte Current)? hitPoints = null,
        byte[]? effects = null) : IEclCreatureCatalog
    {
        public List<(byte CreatureId, int Index)> Requests { get; } = [];

        public Character Create(byte creatureId, int encounterIndex)
        {
            Requests.Add((creatureId, encounterIndex));
            Character character = new(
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
                // eclvm.pas:230-279: an enemy record's hostile byte is
                // C_Side.ENEMY (1) unless the test says otherwise.
                Runtime = { Hostile = hostile?.Invoke(creatureId) ?? 1 },
                CurrentHitPoints = hitPoints?.Current ?? 10,
                MaximumHitPoints = hitPoints?.Maximum ?? 10,
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    MovementBase = 12,
                },
            };
            foreach (var strength in effects ?? [])
            {
                character.AddEffect(new(new(ModernGoldBox.Core.Magic.EffectKind.ProtectionFromEvil), 0, strength, 0));
            }
            return character;
        }
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            minimumInclusive;
    }
}
