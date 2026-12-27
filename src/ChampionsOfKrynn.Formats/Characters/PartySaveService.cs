using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Formats.Saves;
using ChampionsOfKrynn.Formats.World;
using ModernGoldBox.Formats;

namespace ChampionsOfKrynn.Formats.Characters;

/// <summary>Writes a party to a slot save file (<c>slotA.cok-save.json</c>).</summary>
public sealed class PartySaveService(string directory)
{
    private readonly KrynnSaveFileCodec codec = new();

    public string Save(Party party, char slot, bool overwrite)
    {
        ArgumentNullException.ThrowIfNull(party);
        return Save(new CampSession(party), slot, overwrite);
    }

    public string Save(CampSession session, char slot, bool overwrite)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (!SaveSlots.IsSlot(slot))
        {
            throw new ArgumentOutOfRangeException(
                nameof(slot),
                "A party save slot must be between A and J.");
        }

        var fullDirectory = SaveFiles.ValidateDirectory(directory);
        var name = KrynnSaveFileNames.Slot(slot);
        var existing = SaveFiles.Find(fullDirectory, name);
        if (existing is not null && !overwrite)
        {
            throw new PartySaveConflictException(
                $"Party save slot {slot} already exists.");
        }

        // gameinit.pas always has zone 0, so a camp with no world yet
        // saves a new game's.
        session.GetOrCreateKrynnWorld();
        var path = SaveFiles.WriteAtomic(
            fullDirectory,
            name,
            existing,
            codec.Write(KrynnSessionSaveMapper.FromSession(session)));
        try
        {
            CharacterStandaloneFileCleanup.Delete(session.Party, fullDirectory);
        }
        catch (Exception exception) when (
            exception is IOException or
                InvalidDataException or
                UnauthorizedAccessException)
        {
            throw new IOException(
                $"Slot {slot} was saved, but standalone character cleanup failed.",
                exception);
        }

        return path;
    }
}
