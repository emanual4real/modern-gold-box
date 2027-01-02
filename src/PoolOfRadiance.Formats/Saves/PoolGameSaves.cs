using ModernGoldBox.Formats;
using PoolOfRadiance.Core;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Formats.Characters;
using PoolOfRadiance.Formats.Scripting;

namespace PoolOfRadiance.Formats.Saves;

/// <summary>A saved game: where the party is, the time and the party.</summary>
/// <param name="Clock">The seven parts of the game clock.</param>
/// <param name="Difficulty">1 (Novice) to 5 (Champion).</param>
/// <param name="GameSpeed">The text delay, 0 (fastest) to 9 (slowest), as in the Krynn games.</param>
/// <param name="Script">The script's variables and bytes, or null for a party that has not begun adventuring.</param>
/// <param name="Explored">The squares the party has stood in, map by map, for the area map.</param>
public sealed record PoolGameSave(
    int Column, int Row, int Facing, bool Searching, IReadOnlyList<long> Clock, IReadOnlyList<PoolCharacter> Party,
    int Difficulty = 3, int GameSpeed = PoolGameSave.DefaultGameSpeed, PoolScriptState? Script = null,
    IReadOnlyList<PoolExploredMap>? Explored = null)
{
    public const int DefaultGameSpeed = 4;
}

/// <summary>
/// The explored squares of one map (<see cref="ExploredCells.Export"/>) and its known secret doors
/// (<see cref="ExploredCells.ExportDoors"/>).
/// </summary>
public sealed record PoolExploredMap(byte MapId, byte[] Cells, byte[]? Doors = null);

/// <summary>
/// Pool of Radiance's saved games, <c>slotA.por-save.json</c> to <c>slotJ.por-save.json</c>, in the shared
/// <see cref="SaveEnvelope"/>.
/// </summary>
// DECIDED (user, 2026-12-29): OVL17.PAS:704-790 (SaveGame) writes savgam<letter>.dat and CHRDAT<letter><n> files; the port writes one
// JSON file of its own and reads no original ones (docs/dev/PoR/PLAN.md, D6).
// The tile set and the wall sets are in the script's words, as the source also stores them there (OVL17.PAS:729-737).
// The view follows from the script block and word $49E6, which are saved.
// Not applicable: the picture settings (OVL17.PAS:736); the camp menu the user chose has no Pics.
public sealed class PoolGameSaves(string directory)
{
    public const string Suffix = ".por-save.json";

    // OVL17.PAS:622, the names of up to eight party members.
    private const int MaximumMembers = 8;
    private const int Version = 1;
    private const int MaximumLength = 2 * 1024 * 1024;

    /// <summary>The slots that have a saved game.</summary>
    public IReadOnlyList<char> Existing() => SaveSlots.Existing(directory, Suffix);

    /// <summary>
    /// Writes the slot, over what it held, then removes the character files of the members: they are in the saved game
    /// now (OVL17.PAS:770-786).
    /// </summary>
    public void Save(char slot, PoolGameSave save)
    {
        var full = SaveFiles.ValidateDirectory(directory);
        var name = SaveSlots.FileName(slot, Suffix);
        SaveFiles.WriteAtomic(full, name, SaveFiles.Find(full, name), Encode(save));
        RemoveCharacterFiles(save.Party);
    }

    /// <summary>Reads the slot, and removes the character files of its members (OVL17.PAS:655-672).</summary>
    /// <exception cref="InvalidDataException">The file is not a saved Pool of Radiance game.</exception>
    public PoolGameSave Load(char slot)
    {
        var full = SaveFiles.ValidateDirectory(directory);
        var path = SaveFiles.Find(full, SaveSlots.FileName(slot, Suffix)) ??
            throw new FileNotFoundException($"There is no saved game {slot}.");
        var save = Decode(BoundedFile.Read(path, MaximumLength));
        RemoveCharacterFiles(save.Party);
        return save;
    }

    public static byte[] Encode(PoolGameSave save)
    {
        ArgumentNullException.ThrowIfNull(save);
        return SaveEnvelope.Write(
            new SaveHeader(SaveEnvelope.SaveFormat, Version, PoolOfRadianceModule.GameId),
            new Record(save.Column, save.Row, save.Facing, save.Searching, [.. save.Clock],
                [.. save.Party.Select(PoolCharacterFiles.ToRecord)], save.Difficulty, save.GameSpeed,
                save.Script, save.Explored is null ? null : [.. save.Explored]),
            maximumLength: MaximumLength);
    }

    public static PoolGameSave Decode(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var (_, r) = SaveEnvelope.Read<Record>(
            data, SaveEnvelope.SaveFormat, PoolOfRadianceModule.GameId, Version, maximumLength: MaximumLength);
        if (r.Column is < 0 or > 15 || r.Row is < 0 or > 15 || r.Facing is not (0 or 2 or 4 or 6) ||
            r.Clock is not { Length: 7 } || r.Clock.Any(part => part is < 0 or > ushort.MaxValue) ||
            r.Party is not { Length: > 0 and <= MaximumMembers } ||
            r.Difficulty is < 1 or > 5 || r.GameSpeed is < 0 or > 9 ||
            r.Script is { IsComplete: false } ||
            r.Explored?.Any(map => map?.Cells?.Length != ExploredCells.MapLength) == true)
        {
            throw new InvalidDataException("The saved game has a value out of range.");
        }
        return new PoolGameSave(
            r.Column, r.Row, r.Facing, r.Searching, r.Clock, [.. r.Party.Select(PoolCharacterFiles.FromRecord)], r.Difficulty, r.GameSpeed,
            r.Script, r.Explored);
    }

    // A file of the same name that holds another character is left alone, and so is one that cannot be removed: the
    // game is already saved or read.
    private void RemoveCharacterFiles(IReadOnlyList<PoolCharacter> party)
    {
        var files = new PoolCharacterFiles(directory);
        foreach (var member in party)
        {
            try
            {
                files.Delete(member);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
            {
            }
        }
    }

    private sealed record Record(
        int Column, int Row, int Facing, bool Searching, long[] Clock, PoolCharacterFiles.Record[] Party,
        int Difficulty = 3, int GameSpeed = PoolGameSave.DefaultGameSpeed, PoolScriptState? Script = null,
        PoolExploredMap[]? Explored = null);
}
