using System.Text.Json;

namespace ChampionsOfKrynn.Formats.Characters;

public sealed class ModernPartySaveCodec
{
    public const int CurrentVersion = 1;
    private const int MaximumLength = 16 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
    };

    public byte[] Write(ModernPartySaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        Validate(state);
        var data = JsonSerializer.SerializeToUtf8Bytes(state, Options);
        if (data.Length > MaximumLength)
        {
            throw new InvalidDataException("Modern party save manifest exceeds its size limit.");
        }

        return data;
    }

    public ModernPartySaveState Read(ReadOnlySpan<byte> data)
    {
        if (data.Length > MaximumLength)
        {
            throw new InvalidDataException("Modern party save manifest exceeds its size limit.");
        }

        var state = JsonSerializer.Deserialize<ModernPartySaveState>(data);
        if (state is null)
        {
            throw new InvalidDataException("Modern party save manifest is not a state object.");
        }

        Validate(state);
        return state;
    }

    private static void Validate(ModernPartySaveState state)
    {
        if (state.Version != CurrentVersion)
        {
            throw new InvalidDataException(
                $"Unsupported modern party save version {state.Version}.");
        }

        if (state.Slot is < 'A' or > 'J')
        {
            throw new InvalidDataException("Party save slot must be between A and J.");
        }

        if (state.Members is null || state.Members.Count is < 1 or > 8)
        {
            throw new InvalidDataException("Party save requires one to eight members.");
        }

        if (state.Members.Any(member =>
                member is null ||
                string.IsNullOrWhiteSpace(member.FileStem) ||
                !string.Equals(
                    Path.GetFileName(member.FileStem),
                    member.FileStem,
                    StringComparison.Ordinal) ||
                member.CharacterId < 0) ||
            state.Members.Select(member => member.FileStem)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Count() != state.Members.Count ||
            state.Members.Select(member => member.CharacterId).Distinct().Count() != state.Members.Count)
        {
            throw new InvalidDataException("Party save member references are invalid.");
        }

        if (!state.Members.Any(member => member.CharacterId == state.SelectedCharacterId))
        {
            throw new InvalidDataException("The selected character is not present in the party save.");
        }
    }
}
