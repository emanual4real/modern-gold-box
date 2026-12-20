using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Game;

namespace ChampionsOfKrynn.Formats.World;

/// <summary>
/// Reaches the zone storage behind a camp's <see cref="IKrynnWorld"/>, for
/// the code that runs scripts over it.
/// </summary>
public static class KrynnWorldAccess
{
    /// <summary>
    /// The camp's world, or the world of a new game when it has none: gameinit.pas
    /// always has zone 0 (lines 118-124).
    /// </summary>
    public static KrynnWorldState GetOrCreateKrynnWorld(
        this CampSession camp)
    {
        ArgumentNullException.ThrowIfNull(camp);
        return camp.WorldState is null
            ? (KrynnWorldState)camp.AdoptNewGameWorld(
                KrynnWorldState.CreateNewGame())
            : camp.RequireKrynnWorld();
    }

    /// <summary>The camp's world as zone storage. It must have one.</summary>
    public static KrynnWorldState RequireKrynnWorld(
        this CampSession camp)
    {
        ArgumentNullException.ThrowIfNull(camp);
        return camp.WorldState as KrynnWorldState ??
            throw new InvalidOperationException(
                "The camp has no Champions of Krynn world storage.");
    }
}
