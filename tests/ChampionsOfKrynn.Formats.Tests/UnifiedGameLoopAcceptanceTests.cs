using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Game;
using ChampionsOfKrynn.Formats.Scripting;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class UnifiedGameLoopAcceptanceTests
{
    [Fact]
    public void CampExplorationEclCombatPostCombatReturnsToExploration()
    {
        var party = new Party([CreatePlayer()]);
        var camp = new CampSession(party);
        camp.Enter();
        camp.Exit();

        var loop = new GameLoopSession();
        loop.EnterExploration();

        var encounter = new EclEncounterState();
        var factory = new EclCombatEncounterFactory(
            new SyntheticCatalog());
        var combatHandler = new EclCombatEventHandler(
            party,
            encounter,
            factory,
            new FlatArena(),
            new FixedRandom(20),
            (_, _) => new(1, 1),
            index => new(3 + index, 1),
            combatant => combatant.IsPartyMember
                ? new(2, 1, 8)
                : new(2, 1, 4),
            roundLimit: 3);
        var encounterHandler = new EclEncounterEventHandler(
            encounter,
            view3d: false,
            next: combatHandler);
        var script = CreateScript(
        [
            0x0B, 0, 7, 0, 1, 0, 3,
            0x24,
            0x00,
        ]);
        var ecl = new EclScriptCoordinator(
            new EclVirtualMachine(new FixedRandom(20)),
            new GameClock(),
            encounterHandler);

        loop.StartCombat();
        var result = ecl.Run(script);
        loop.EnterPostCombat();

        var resolution = PostCombatResolver.Resolve(
            party,
            duel: false,
            reviveZone: false,
            flee: false);
        var completed = loop.CompletePostCombat(
            resolution.Outcome);

        Assert.True(result.Stopped);
        Assert.Equal(
            CombatOutcome.PlayerVictory,
            combatHandler.LastEncounter?.Outcome.Outcome);
        Assert.Equal(
            CombatOutcome.PlayerVictory,
            resolution.Outcome);
        Assert.Equal(
            GameLoopPhase.Exploration,
            completed.Current);
        Assert.Empty(encounter.Monsters);
    }

    private static EclSession CreateScript(byte[] instructions)
    {
        const int headerLength = 20;
        var code = new byte[64];
        Array.Copy(
            instructions,
            0,
            code,
            headerLength,
            instructions.Length);
        return new(
            new EclScript(
                [0x8014, 0x8014, 0x8014, 0x8014, 0x8014],
                code,
                headerLength));
    }

    private static Character CreatePlayer() =>
        new(
            new(
                new(100),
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

    private sealed class SyntheticCatalog : IEclCreatureCatalog
    {
        public Character Create(
            byte creatureId,
            int encounterIndex) =>
            new(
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
                Status = CreatureStatus.Okay,
                CurrentHitPoints = 2,
                MaximumHitPoints = 2,
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    MovementBase = 12,
                },
            };
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class FlatArena : ICombatArenaMap
    {
        public int? GetMovementCost(
            CombatPosition position) => 1;

        public int GetBlockingLevel(
            CombatPosition position) => 0;

        public int GetClearance(
            CombatPosition position) => 1;
    }
}
