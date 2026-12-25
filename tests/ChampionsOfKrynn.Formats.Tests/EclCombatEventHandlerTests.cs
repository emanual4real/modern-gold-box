using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class EclCombatEventHandlerTests
{
    [Fact]
    public void CombatEventRunsEncounterAndReturnsOutcome()
    {
        var party = new Party([CreatePlayer()]);
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3);
        var factory = new EclCombatEncounterFactory(
            new RecordingCatalog(includeLoot: true));
        var handler = new EclCombatEventHandler(
            party,
            encounter,
            factory,
            new FlatArena(),
            new FixedRandom(),
            (_, _) => new(1, 1),
            index => new(3 + index, 1),
            combatant => combatant.IsPartyMember
                ? new(2, 1, 8)
                : new(2, 1, 4));

        var session = CreateSession();
        session.SetTreasure(
            new(
                Money.Empty with { Silver = 100 },
                []));
        var response = handler.Handle(
            new(EclEventKind.Combat),
            session);

        Assert.NotNull(handler.LastEncounter);
        Assert.Equal(
            CombatOutcome.PlayerVictory,
            response?.CombatOutcome);
        Assert.Equal(
            502,
            Assert.Single(
                handler.LastExperienceAwards).Value);
        Assert.Equal(
            502,
            party.Members[0].Progression.Experience);
        Assert.Equal(
            200,
            handler.LastLoot.Money.Silver);
        Assert.Single(handler.LastLoot.Items);
        Assert.True(response?.BankFlagRaised);
        Assert.Null(session.ConsumeTreasure());
        Assert.Single(encounter.Monsters);
    }

    [Fact]
    public void CombatEventResolvesAndRetainsArenaPerEncounter()
    {
        var party = new Party([CreatePlayer()]);
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3);
        var arena = new CombatArenaState();
        var factoryCalls = 0;
        var placementCalls = 0;
        var handler = new EclCombatEventHandler(
            party,
            encounter,
            new EclCombatEncounterFactory(
                new RecordingCatalog()),
            () =>
            {
                factoryCalls++;
                return arena;
            },
            new FixedRandom(),
            (_, _) => new(1, 1),
            index => new(3 + index, 1),
            combatant => combatant.IsPartyMember
                ? new(2, 1, 8)
                : new(2, 1, 4),
            placeCombatants: (_, combatants) =>
            {
                placementCalls++;
                Assert.Equal(2, combatants.Count);
            });

        var session = CreateSession();
        session.Memory.WriteWord(0x4CF5, 1);
        handler.Handle(
            new(EclEventKind.Combat),
            session);

        Assert.Equal(1, factoryCalls);
        Assert.Equal(1, placementCalls);
        Assert.Same(arena, handler.LastArena);
        Assert.NotNull(handler.LastTerrain);
        Assert.Empty(handler.LastExperienceAwards);
    }

    [Fact]
    public void UsesCallerPartyPlacementAndWeaponResolution()
    {
        var party = new Party(
        [
            CreatePlayer(1),
            CreatePlayer(2),
        ]);
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3);
        var positions = new List<CombatPosition>();
        var weapons = new List<CombatantState>();
        var handler = new EclCombatEventHandler(
            party,
            encounter,
            new EclCombatEncounterFactory(
                new RecordingCatalog()),
            new FlatArena(),
            new FixedRandom(),
            (_, index) =>
            {
                var position = new CombatPosition(
                    1,
                    1 + index);
                positions.Add(position);
                return position;
            },
            index => new(3 + index, 1),
            combatant =>
            {
                weapons.Add(combatant);
                return combatant.IsPartyMember
                    ? new(2, 1, 8)
                    : new(2, 1, 4);
            });

        var response = handler.Handle(
            new(EclEventKind.Combat),
            CreateSession());

        Assert.Equal(
            CombatOutcome.PlayerVictory,
            response?.CombatOutcome);
        Assert.Equal(
            [new(1, 1), new(1, 2)],
            positions);
        Assert.Equal(3, weapons.Count);
        Assert.All(
            weapons,
            combatant => Assert.NotNull(
                combatant.PrimaryWeapon));
    }

    [Fact]
    public void ReadiedItemQuerySuppliesRangedAmmunitionToEclCombat()
    {
        var player = CreatePlayer();
        var party = new Party([player]);
        var baseItems = new BaseItemCatalog(
        [
            new(
                new(3),
                new(0, 1, 0, 0, 0, 6, 0, 0, 0, 1, 6, 0, 6, 0xff, 0x09)),
            new(
                new(30),
                new(11, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0)),
        ]);
        player.AddItem(new(
            new(1),
            "Synthetic bow",
            new(3),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
        });
        var arrows = new Item(
            new(2),
            "Synthetic arrows",
            new(30),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
            Quantity = 2,
        };
        player.AddItem(arrows);
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3);
        var handler = new EclCombatEventHandler(
            party,
            encounter,
            new EclCombatEncounterFactory(new RecordingCatalog()),
            new FlatArena(),
            new FixedRandom(),
            (_, _) => new(1, 1),
            index => new(3 + index, 1),
            combatant => combatant.IsPartyMember
                ? CombatWeaponProfileFactory.Create(
                    new(3),
                    baseItems.Require(new(3)))
                : new(2, 1, 4),
            roundLimit: 3,
            readiedItemQuery: new(baseItems));

        _ = handler.Handle(
            new(EclEventKind.Combat),
            CreateSession());

        var playerAction = Assert.Single(
            handler.LastEncounter!.Actions,
            action =>
                action.Actor == player.Identity.Id &&
                action.Ranged is not null);
        Assert.Equal(1, playerAction.Ranged?.AmmunitionConsumed);
        Assert.Equal(1, arrows.Quantity);
    }

    [Fact]
    public void CombatEventRecalculatesPartyAfterCleanup()
    {
        // postcbt.pas:PostCombat, lines 655-661; charhlp.pas:RecalcStats,
        // lines 723-726.
        var player = CreatePlayer();
        var party = new Party([player]);
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3);
        var handler = new EclCombatEventHandler(
            party,
            encounter,
            new EclCombatEncounterFactory(new RecordingCatalog()),
            new FlatArena(),
            new FixedRandom(),
            (_, _) => new(1, 1),
            index => new(3 + index, 1),
            combatant => combatant.IsPartyMember
                ? new(2, 1, 8)
                : new(2, 1, 4),
            readiedItemQuery: new(new BaseItemCatalog([])));
        player.Runtime.AdjustedThac0 = 99;

        _ = handler.Handle(
            new(EclEventKind.Combat),
            CreateSession());

        Assert.Equal(
            player.Progression.BaseThac0 +
                CharacterCombatAdjustments.StrengthToHit(player),
            (int)player.Runtime.AdjustedThac0!);
    }

    [Fact]
    public void NonCombatEventDelegatesToNextHandler()
    {
        var party = new Party([CreatePlayer()]);
        var encounter = new EclEncounterState();
        var next = new RecordingHandler();
        var handler = new EclCombatEventHandler(
            party,
            encounter,
            new EclCombatEncounterFactory(
                new RecordingCatalog()),
            new FlatArena(),
            new FixedRandom(),
            (_, _) => new(1, 1),
            index => new(3 + index, 1),
            combatant => combatant.IsPartyMember
                ? new(2, 1, 8)
                : new(2, 1, 4),
            next: next);

        var response = handler.Handle(
            new(EclEventKind.Approach),
            CreateSession());

        Assert.True(next.Handled);
        Assert.Equal(
            (ushort)12,
            response?.Number);
    }

    private static Character CreatePlayer(int id = 100) =>
        new(
            new(
                new(id),
                "Player",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Status = CreatureStatus.Okay,
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
            Progression = new()
            {
                BaseThac0 = 20,
                BaseArmorClass = 10,
                MovementBase = 12,
            },
        };

    private static EclSession CreateSession() =>
        new(
            new EclScript(
                [0x8014, 0x8014, 0x8014, 0x8014, 0x8014],
                new byte[64],
                20));

    private sealed class RecordingCatalog(
        bool includeLoot = false) : IEclCreatureCatalog
    {
        public Character Create(
            byte creatureId,
            int encounterIndex)
        {
            var character = new Character(
                new(
                    new(1_000 + encounterIndex),
                    "Goblin",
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
                Runtime = { Hostile = 1 },
                Status = CreatureStatus.Okay,
                CurrentHitPoints = 1,
                MaximumHitPoints = 1,
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    MovementBase = 12,
                    ExperienceAward = 100,
                },
            };
            if (includeLoot)
            {
                character.Money =
                    Money.Empty with { Silver = 100 };
                character.AddItem(new(
                    new(1),
                    "Loot",
                    new(1),
                    new StandardItemData(0, 0, 0))
                {
                    Plus = 1,
                });
            }
            return character;
        }
    }

    private sealed class FixedRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            maximumInclusive;
    }

    private sealed class FlatArena : ICombatArenaMap
    {
        public int? GetMovementCost(
            CombatPosition position) => 1;

        public int GetBlockingLevel(
            CombatPosition position) => 0;

        public int GetClearance(
            CombatPosition position) => 1;

        public bool IsStinkingCloud(
            CombatPosition position) => false;
    }

    private sealed class RecordingHandler : IEclEventHandler
    {
        public bool Handled { get; private set; }

        public EclEventResponse? Handle(
            EclEvent eclEvent,
            EclSession session)
        {
            Handled = true;
            return new(Number: 12);
        }
    }
}
