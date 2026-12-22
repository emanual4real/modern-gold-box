using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Formats.Maps;
using ModernGoldBox.Engine;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclCombatArenaProvider
{
    private readonly EclResourceState resources;
    private readonly ExplorationMapState? mapState;
    private readonly IRandom random;
    private readonly bool view3d;
    private readonly Func<byte> terrainType;

    public EclCombatArenaProvider(
        EclResourceState resources,
        ExplorationMapState? mapState,
        IRandom random,
        bool view3d,
        Func<byte>? terrainType = null)
    {
        this.resources = resources ??
            throw new ArgumentNullException(nameof(resources));
        this.mapState = mapState;
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
        this.view3d = view3d;
        this.terrainType = terrainType ?? (() => 15);
    }

    public CombatArenaState Create()
    {
        if (!view3d)
        {
            return new WildernessArenaGenerator(random)
                .Generate(terrainType());
        }

        if (resources.Map is not { } loadedMap)
        {
            throw new InvalidOperationException(
                "A 3D ECL combat requires its GEO map resource.");
        }
        if (mapState is null)
        {
            throw new InvalidOperationException(
                "A 3D ECL combat requires exploration map state.");
        }

        return new DungeonArenaGenerator(random)
            .Generate(
                new GeoDungeonArenaSource(loadedMap),
                mapState.X,
                mapState.Y);
    }
}
