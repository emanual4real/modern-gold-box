namespace ChampionsOfKrynn.Formats.Saves;

/// <summary>
/// The world of a Champions of Krynn slot save. The three zones are stored
/// whole, because scripts keep story progress in them. The values the game
/// keeps outside the zones are named fields, and so are the zone words that
/// the port itself defines (game delay, display options, top-border
/// counters); a load sets those zone words from the named fields.
/// </summary>
public sealed record KrynnWorldSave(
    byte CurrentDisk,
    KrynnSaveMapPosition Map,
    byte InterfaceState,
    IReadOnlyList<KrynnSaveWallSlot> WallSlots,
    byte GameDelay,
    bool PicturesEnabled,
    bool AnimationsEnabled,
    IReadOnlyList<ushort> TopJunctionCounters,
    byte[] Zone0,
    byte[] Zone1,
    byte[] Zone2,
    IReadOnlyList<KrynnSaveExploredMap>? ExploredMaps = null);

/// <summary>
/// The explored cells of one 3D map (<see cref="ModernGoldBox.Formats.ExploredCells"/>).
/// </summary>
public sealed record KrynnSaveExploredMap(
    byte MapId,
    byte[] Cells,
    byte[]? Doors = null);

/// <summary>The party's position on the current 3D map.</summary>
public sealed record KrynnSaveMapPosition(
    sbyte X,
    sbyte Y,
    byte Facing,
    byte WallAhead,
    byte Event);

/// <summary>A loaded wall set: its DAX id and the wall slot it fills.</summary>
public sealed record KrynnSaveWallSlot(
    short Id,
    short Slot);

/// <summary>
/// The party of a slot save: its members with their characters, which
/// member is selected, and the camp's own counters.
/// </summary>
public sealed record KrynnPartySave(
    int SelectedCharacterId,
    int NaturalHealingElapsedMinutes,
    int SaveCountSinceChallenge,
    IReadOnlyList<KrynnPartyMemberSave> Members);

public sealed record KrynnPartyMemberSave(
    int Id,
    Characters.KrynnCharacterSave Character);
