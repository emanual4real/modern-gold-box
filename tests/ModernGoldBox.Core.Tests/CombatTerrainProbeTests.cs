using ModernGoldBox.Core.Combat;

namespace ModernGoldBox.Core.Tests;

// cbtmap.pas ProbeDirection under DKK's rule (DKK 495-534), which both games run (decisions CM-3 and CM-4).
public sealed class CombatTerrainProbeTests
{
    private const byte Cloud = 29, Pool = 30, Kill = 28, Rough = 26, Wall = 1;

    private sealed class Policy : ICombatPolicy
    {
        public int? DemoMonsterDistance => null;

        public int TerrainCount => 31;

        public CombatTerrain GetTerrain(byte terrainId) => terrainId switch
        {
            Rough => new(2, 1, 0, 0),
            Wall => new(255, 1, 2, 0),
            _ => new(1, 1, 0, 0),
        };

        public CombatSpecialTerrains SpecialTerrains { get; } = new(Cloud, 31, Pool, Kill);
    }

    private sealed class Character : ICombatCharacter
    {
        public ModernGoldBox.Core.Characters.CreatureStatus Status { get; set; }

        public string Name => "C";
        public bool InPlay => true;
        public int CurrentHitPoints => 1;
        public int MaximumHitPoints => 1;

        public byte Dexterity => 10;
        public byte SecondaryAttackRate => 0;
        public byte AttackLevel => 1;

        public byte IconDimensions => 1;
    }

    private sealed class Cells(Dictionary<(int, int), byte> terrain, Dictionary<(int, int), CombatCreature> creatures)
        : ICombatCellReader
    {
        private readonly Policy policy = new();

        public CombatCreature? OccupantAt(int x, int y) => creatures.GetValueOrDefault((x, y));

        public byte? TerrainIdAt(int x, int y) =>
            x is < 0 or > 49 || y is < 0 or > 24 ? (byte)0 : terrain.GetValueOrDefault((x, y), (byte)23);

        public int MovementCostAt(int x, int y) => policy.GetTerrain(TerrainIdAt(x, y)!.Value).MovementCost;
    }

    private static readonly GridPoint[] Wide = [new(10, 10), new(11, 10)];

    private static CombatProbe North(Dictionary<(int, int), byte> terrain, CombatCreature? self = null,
        Dictionary<(int, int), CombatCreature>? creatures = null, GridPoint[]? footprint = null) =>
        CombatTerrainProbe.Probe(self ?? new CombatCreature(new Character()), footprint ?? Wide, 0,
            new Cells(terrain, creatures ?? []), new Policy());

    [Fact]
    public void OpenGroundReportsTheStartTerrain()
    {
        var probe = North([]);

        Assert.Equal((byte)23, probe.TerrainId);
        Assert.Equal(1, probe.MovementCost);
        Assert.False(probe.StinkingCloud || probe.AcidPool || probe.Cloudkill);
    }

    [Fact]
    public void ACloudCellCompetesForTheTerrainAndSetsItsFlag()
    {
        // CM-3: cost 1 against cost 1, so the later cell, the cloud, wins.
        var probe = North(new() { [(11, 9)] = Cloud });

        Assert.Equal((byte)Cloud, probe.TerrainId);
        Assert.True(probe.StinkingCloud);
    }

    [Fact]
    public void ACostlierCellBeatsACloud()
    {
        var probe = North(new() { [(10, 9)] = Rough, [(11, 9)] = Cloud });

        Assert.Equal((byte)Rough, probe.TerrainId);
        Assert.Equal(2, probe.MovementCost);
        Assert.True(probe.StinkingCloud);
    }

    [Fact]
    public void TheProbeKnowsEveryCloudTheGameHas()
    {
        // CM-4: acid pool and cloudkill flags are both reported.
        var probe = North(new() { [(10, 9)] = Pool, [(11, 9)] = Kill });

        Assert.True(probe.AcidPool);
        Assert.True(probe.Cloudkill);
        Assert.False(probe.StinkingCloud);
    }

    [Fact]
    public void LeavingTheArenaSticksButLaterFlagsAreStillRead()
    {
        // From (0, 10) and (1, 10) going west: (-1, 10) is off the arena, then (0, 10) holds a pool.
        var probe = CombatTerrainProbe.Probe(new CombatCreature(new Character()), [new(0, 10), new(1, 10)], 6,
            new Cells(new() { [(0, 10)] = Pool }, []), new Policy());

        Assert.True(probe.LeavesArena);
        Assert.True(probe.AcidPool);
    }

    [Fact]
    public void TheProberIsNotItsOwnOccupantButAnotherCreatureIs()
    {
        var self = new CombatCreature(new Character());
        var other = new CombatCreature(new Character());

        var probe = North([], self, new() { [(10, 9)] = self, [(11, 9)] = other });

        Assert.Same(other, probe.Occupant);
    }
}
