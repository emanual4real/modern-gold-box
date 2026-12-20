using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Formats.World;

namespace ChampionsOfKrynn.Formats.Saves;

/// <summary>Maps a camp session to a slot save file and back.</summary>
public static class KrynnSessionSaveMapper
{
    public const int MaximumMembers = Party.MaximumMembers;

    // CampSession.NaturalHealingMinutes: the carry is below one day.
    private const int NaturalHealingMinutes = 1_440;

    private static readonly KrynnCharacterSaveMapper CharacterMapper = new();

    /// <summary>
    /// Maps a session to a slot save. The session must have a world and a
    /// selected character.
    /// </summary>
    public static KrynnSaveFile FromSession(CampSession session)
    {
        ArgumentNullException.ThrowIfNull(session);
        if (session.Party.Members.Count is < 1 or > MaximumMembers)
        {
            throw new InvalidOperationException(
                "A party save requires one to eight members.");
        }

        var selected = session.Party.Current?.Identity.Id.Value
            ?? throw new InvalidOperationException(
                "A party save requires a selected character.");
        return new(
            KrynnWorldSaveMapper.FromWorld(session.RequireKrynnWorld()),
            new(
                selected,
                session.NaturalHealingElapsedMinutes,
                session.SaveCountSinceChallenge,
                session.Party.Members
                    .Select(member => new KrynnPartyMemberSave(
                        member.Identity.Id.Value,
                        CharacterMapper.ToSave(member)))
                    .ToArray()));
    }

    /// <summary>
    /// Builds the session a slot save holds. As saveload.pas:LoadGame
    /// loads each member through LoadChar (lines 677-684), the optional
    /// recalculation is applied to every member.
    /// </summary>
    /// <exception cref="InvalidDataException">The save is not valid.</exception>
    public static CampSession ToSession(
        KrynnSaveFile file,
        LoadedCharacterRecalculation? recalculation)
    {
        ArgumentNullException.ThrowIfNull(file);
        var party = file.Party;
        if (party.Members is null ||
            party.Members.Count is < 1 or > MaximumMembers)
        {
            throw new InvalidDataException(
                "A party save requires one to eight members.");
        }

        if (party.Members.Any(member => member is null || member.Id < 0) ||
            party.Members.Select(member => member.Id).Distinct().Count() !=
                party.Members.Count)
        {
            throw new InvalidDataException(
                "The party members need distinct, non-negative ids.");
        }

        if (party.Members.All(member => member.Id != party.SelectedCharacterId))
        {
            throw new InvalidDataException(
                "The selected character is not a party member.");
        }

        if (party.NaturalHealingElapsedMinutes is < 0 or >= NaturalHealingMinutes ||
            party.SaveCountSinceChallenge < 0)
        {
            throw new InvalidDataException(
                "The natural-healing carry or the challenge count is out of range.");
        }

        var members = party.Members
            .Select(member => CharacterMapper.ToDomain(
                member.Character,
                new(member.Id),
                itemIndex => new(checked(member.Id * 1_000 + itemIndex))))
            .ToArray();
        var world = KrynnWorldSaveMapper.ToWorld(file.World);
        var session = new CampSession(new Party(members));
        session.Party.Select(new(party.SelectedCharacterId));
        // The seven clock words, tick to year (gametime.pas:201-208).
        var clock = Enumerable.Range(0, KrynnWorldLayout.Zone0.ClockWordCount)
            .Select(index => (long)System.Buffers.Binary.BinaryPrimitives
                .ReadUInt16LittleEndian(world.Zone0.Slice(
                    KrynnWorldLayout.Zone0.Clock + index * sizeof(ushort),
                    sizeof(ushort))))
            .ToArray();
        session.RestoreModernState(
            clock,
            party.NaturalHealingElapsedMinutes,
            party.SaveCountSinceChallenge);
        session.RestoreWorldState(world);
        if (recalculation is not null)
        {
            foreach (var member in session.Party.Members)
            {
                recalculation.Recalculate(member);
            }
        }

        return session;
    }
}
