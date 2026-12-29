using ChampionsOfKrynn.Formats.World;

namespace ChampionsOfKrynn.Formats.Saves;

public static class KrynnWorldSaveMapper
{
    // includes/c_ifc.pas: MAIN_MENU.
    private const byte MainMenuInterfaceState = 0;

    public static KrynnWorldSave FromWorld(KrynnWorldState world)
    {
        ArgumentNullException.ThrowIfNull(world);
        var wallIds = world.WallIds.ToArray();
        var wallSlots = world.WallSlots.ToArray();
        return new(
            world.CurrentDisk,
            new(
                world.MapX,
                world.MapY,
                world.Facing,
                world.WallAhead,
                world.MapEvent),
            world.InterfaceState,
            Enumerable.Range(0, KrynnWorldState.WallSlotCount)
                .Select(index => new KrynnSaveWallSlot(
                    wallIds[index],
                    wallSlots[index]))
                .ToArray(),
            world.GameDelay,
            world.PicturesEnabled,
            world.AnimationsEnabled,
            Enumerable.Range(0, KrynnWorldLayout.Zone0.TopJunctionCount)
                .Select(world.TopJunctionCounter)
                .ToArray(),
            world.Zone0.ToArray(),
            world.Zone1.ToArray(),
            world.Zone2.ToArray(),
            world.ExploredCells.MapIds
                .Select(id => new KrynnSaveExploredMap(
                    id,
                    world.ExploredCells.Export(id),
                    world.ExploredCells.ExportDoors(id)))
                .ToArray());
    }

    /// <exception cref="InvalidDataException">A field is out of range.</exception>
    public static KrynnWorldState ToWorld(KrynnWorldSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        Validate(save);
        // saveload.pas:LoadGame, lines 711-712: after the read,
        // previousLocationType takes the saved interfaceState and
        // interfaceState becomes MAIN_MENU. The saved previousLocationType
        // is not kept, so the save does not hold one.
        var world = new KrynnWorldState(
            save.Zone0,
            save.Zone1,
            save.Zone2,
            save.CurrentDisk,
            save.Map.X,
            save.Map.Y,
            save.Map.Facing,
            save.Map.WallAhead,
            save.Map.Event,
            save.InterfaceState,
            MainMenuInterfaceState,
            save.WallSlots.Select(slot => slot.Id).ToArray(),
            save.WallSlots.Select(slot => slot.Slot).ToArray());
        // The named fields set the zone words they stand for, so the two
        // cannot disagree.
        world.SetGameDelay(save.GameDelay);
        world.SetPicturesEnabled(save.PicturesEnabled);
        world.SetAnimationsEnabled(save.AnimationsEnabled);
        for (var index = 0; index < save.TopJunctionCounters.Count; index++)
        {
            world.SetTopJunctionCounter(index, save.TopJunctionCounters[index]);
        }

        foreach (var explored in save.ExploredMaps ?? [])
        {
            world.ExploredCells.Import(explored.MapId, explored.Cells);
            if (explored.Doors is { } doors)
            {
                world.ExploredCells.ImportDoors(explored.MapId, doors);
            }
        }

        return world;
    }

    private static void Validate(KrynnWorldSave save)
    {
        if (save.Map is null ||
            save.WallSlots is null ||
            save.TopJunctionCounters is null ||
            save.Zone0 is null ||
            save.Zone1 is null ||
            save.Zone2 is null)
        {
            throw new InvalidDataException(
                "The world save is missing a field.");
        }

        if (save.Zone0.Length != KrynnWorldLayout.Zone0Length ||
            save.Zone1.Length != KrynnWorldLayout.Zone1Length ||
            save.Zone2.Length != KrynnWorldLayout.Zone2Length)
        {
            throw new InvalidDataException(
                "A world zone does not have its source length.");
        }

        if (save.WallSlots.Count != KrynnWorldState.WallSlotCount ||
            save.WallSlots.Any(slot => slot is null))
        {
            throw new InvalidDataException(
                "The world save needs exactly three wall slots.");
        }

        if (save.TopJunctionCounters.Count != KrynnWorldLayout.Zone0.TopJunctionCount)
        {
            throw new InvalidDataException(
                "The world save needs exactly three top-border counters.");
        }

        if (save.ExploredMaps is { } exploredMaps &&
            (exploredMaps.Any(map =>
                map?.Cells?.Length != ModernGoldBox.Formats.ExploredCells.MapLength ||
                map.Doors is { Length: not ModernGoldBox.Formats.ExploredCells.DoorsLength }) ||
             exploredMaps.Select(map => map.MapId).Distinct().Count() !=
                exploredMaps.Count))
        {
            throw new InvalidDataException(
                "The explored maps need distinct ids and 32 bytes of cells each.");
        }

        if (save.GameDelay > 9)
        {
            throw new InvalidDataException(
                "The game delay must be between 0 and 9.");
        }
    }
}
