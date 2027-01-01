using ModernGoldBox.Scripting;
using System.Text.Json;
using System.Text.Json.Serialization;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Formats.Scripting;
using ModernGoldBox.Formats;

namespace DeathKnightsOfKrynn.Formats.Saves;

/// <summary>
/// A saved Death Knights of Krynn game: where the party is, the script
/// variables and the party. The port's own format; the original's save files
/// are not read (CLAUDE.md).
/// </summary>
// saveload.pas:SaveGame also keeps GDVars.currentCharacter (the member the menus act on) and textDelay; both are saved here.
// saveload.pas:SaveGame (836-) writes the disk, the three zones (which hold the clock that drives the spell preparation, the moons and the
// script variables), the map state, the two interface states, the wall sets, the member count and names, and the vault. It is reached only
// from the camp (interfaceState CAMPING), so there is no fight in progress to save. Unimplemented: the two interface states (the port
// loads into the exploration view) and the loading of Champions of Krynn saves (saveload.pas:690-702).
public sealed record DkkGameSave(
    int Disk,
    byte ScriptId,
    int X,
    int Y,
    MapFacing Facing,
    byte Event,
    byte WallAhead,
    IReadOnlyList<WallSetLoad> WallSets,
    byte[] Zone0,
    byte[] Zone1,
    byte[] Zone2,
    IReadOnlyList<DeathKnightsCharacter> Party,
    ushort VaultFunds,
    int CurrentIndex = 0,
    byte TextDelay = 4,
    bool AtPartyMenu = false,
    IReadOnlyList<DkkExploredMap>? Explored = null);

/// <summary>One map's explored cells and revealed secret doors (<see cref="ExploredCells"/>).</summary>
public sealed record DkkExploredMap(byte MapId, byte[] Cells, byte[]? Doors = null);

public sealed class DkkGameSaveCodec
{
    public const string GameId = "death-knights-of-krynn";
    public const int CurrentVersion = 1;
    public const int MaximumLength = 4 * 1024 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        WriteIndented = true,
        RespectNullableAnnotations = true,
        RespectRequiredConstructorParameters = true,
        Converters = { new JsonStringEnumConverter(allowIntegerValues: false) },
    };

    public byte[] Write(DkkGameSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        Validate(save);
        return SaveEnvelope.Write(
            new SaveHeader(SaveEnvelope.SaveFormat, CurrentVersion, GameId),
            save,
            Options,
            MaximumLength);
    }

    /// <exception cref="InvalidDataException">The file is not a valid DKK save.</exception>
    public DkkGameSave Read(ReadOnlySpan<byte> data)
    {
        var (_, save) = SaveEnvelope.Read<DkkGameSave>(
            data,
            SaveEnvelope.SaveFormat,
            GameId,
            CurrentVersion,
            Options,
            MaximumLength);
        Validate(save);
        return save;
    }

    private static void Validate(DkkGameSave save)
    {
        if (save.Disk is < 1 or > 3 ||
            !Enum.IsDefined(save.Facing) ||
            save.Zone0?.Length != 0x400 ||
            save.Zone1?.Length != 0x400 ||
            save.Zone2?.Length != 0x200 ||
            save.WallSets is null ||
            save.Party is null)
        {
            throw new InvalidDataException("The save is not a valid Death Knights of Krynn game.");
        }
        if (save.CurrentIndex < -1 || save.CurrentIndex >= save.Party.Count || (save.CurrentIndex == -1 && save.Party.Count > 0))
        {
            throw new InvalidDataException("The save's current member is not in its party.");
        }
        if (save.WallSets.Any(load => load.Slot is < 0 or > 3))
        {
            throw new InvalidDataException("The save names a wall set slot that does not exist.");
        }
        if (save.Explored?.Any(map => map?.Cells?.Length != ExploredCells.MapLength ||
            map.Doors is { Length: not ExploredCells.DoorsLength }) == true)
        {
            throw new InvalidDataException("The save's explored cells do not fit a map.");
        }
    }
}
