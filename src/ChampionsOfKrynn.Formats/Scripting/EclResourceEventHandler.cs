namespace ChampionsOfKrynn.Formats.Scripting;

public sealed class EclResourceEventHandler : IEclEventHandler
{
    private readonly EclResourceState state;
    private readonly IEclResourceLoader loader;
    private readonly bool view3d;
    private readonly bool areaGraphics;
    private readonly IEclEventHandler? next;

    public EclResourceEventHandler(
        EclResourceState state,
        IEclResourceLoader loader,
        bool view3d,
        bool areaGraphics = false,
        IEclEventHandler? next = null)
    {
        this.state = state ?? throw new ArgumentNullException(nameof(state));
        this.loader = loader ?? throw new ArgumentNullException(nameof(loader));
        this.view3d = view3d;
        this.areaGraphics = areaGraphics;
        this.next = next;
    }

    public EclEventResponse? Handle(
        EclEvent eclEvent,
        EclSession session)
    {
        var values = eclEvent.Values;
        switch (eclEvent.Kind)
        {
            case EclEventKind.LoadFiles:
                if (values is not { Count: 3 })
                {
                    throw new InvalidOperationException(
                        "LOAD FILES requires three resolved values.");
                }

                var mapId = RequireByte(values[0], eclEvent.Kind);
                if (view3d && mapId is not (127 or 255))
                {
                    state.LoadMap(mapId, loader.LoadMap(mapId));
                }
                else
                {
                    state.SkipMapLoad();
                }

                return null;
            case EclEventKind.LoadPieces:
                LoadPieces(eclEvent);
                return null;
            default:
                return next?.Handle(eclEvent, session) ??
                    throw new InvalidOperationException(
                        $"No ECL event handler is configured for {eclEvent.Kind}.");
        }
    }

    private void LoadPieces(EclEvent eclEvent)
    {
        if (eclEvent.Values is not { Count: 3 } values)
        {
            throw new InvalidOperationException(
                "LOAD PIECES requires three resolved values.");
        }

        var first = RequireByte(values[0], eclEvent.Kind);
        var second = RequireByte(values[1], eclEvent.Kind);
        var third = RequireByte(values[2], eclEvent.Kind);
        if (first == 127)
        {
            LoadWallSet(0, 1);
            return;
        }

        if (areaGraphics)
        {
            LoadSlot(first, 1);
            if (third is not (127 or 255))
            {
                LoadWallSet(third, 3);
            }
            else
            {
                state.SetWallSet(3, null);
            }

            return;
        }

        LoadSlot(first, 1);
        LoadSlot(second, 2);
        LoadSlot(third, 3);
    }

    private void LoadSlot(byte id, int slot)
    {
        if (id == 255)
        {
            state.SetWallSet(slot, null);
        }
        else
        {
            LoadWallSet(id, slot);
        }
    }

    private void LoadWallSet(byte id, int slot)
    {
        loader.LoadWallSet(id, slot);
        state.SetWallSet(slot, id);
    }

    private static byte RequireByte(ushort value, EclEventKind kind) =>
        value <= byte.MaxValue
            ? (byte)value
            : throw new InvalidOperationException(
                $"ECL event {kind} value {value} is not a byte.");
}
