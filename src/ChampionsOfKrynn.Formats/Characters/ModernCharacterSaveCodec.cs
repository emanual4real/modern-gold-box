using System.Text.Json;

namespace ChampionsOfKrynn.Formats.Characters;

public sealed class ModernCharacterSaveCodec
{
    public const int CurrentVersion = 1;
    private const int MaximumLength = 16 * 1024;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
    };

    public byte[] Write(ModernCharacterSaveState state)
    {
        ArgumentNullException.ThrowIfNull(state);
        if (state.Version != CurrentVersion)
        {
            throw new ArgumentException(
                $"Unsupported modern save state version {state.Version}.",
                nameof(state));
        }

        Validate(state);
        var data = JsonSerializer.SerializeToUtf8Bytes(state, Options);
        if (data.Length > MaximumLength)
        {
            throw new InvalidDataException("Modern save sidecar exceeds its size limit.");
        }

        return data;
    }

    public ModernCharacterSaveState Read(ReadOnlySpan<byte> data)
    {
        if (data.Length > MaximumLength)
        {
            throw new InvalidDataException("Modern save sidecar exceeds its size limit.");
        }

        var state = JsonSerializer.Deserialize<ModernCharacterSaveState>(data);
        if (state is null)
        {
            throw new InvalidDataException("Modern save sidecar is not a valid state object.");
        }

        if (state.Version != CurrentVersion)
        {
            throw new InvalidDataException(
                $"Unsupported modern save state version {state.Version}.");
        }

        Validate(state);
        return state;
    }

    private static void Validate(ModernCharacterSaveState state)
    {
        if (state.Clock is null || state.Clock.Count != 7 || state.Clock.Any(value => value < 0))
        {
            throw new InvalidDataException("Modern save clock requires seven non-negative components.");
        }

        if (state.NaturalHealingElapsedMinutes is < 0 or >= 1_440)
        {
            throw new InvalidDataException("Modern save natural-healing carry is out of range.");
        }

        if (state.SaveCountSinceChallenge < 0)
        {
            throw new InvalidDataException("Modern save challenge count cannot be negative.");
        }

        if (state.SpellPreparationElapsedMinutes is null ||
            state.SpellPreparationElapsedMinutes.Values.Any(value => value < 0))
        {
            throw new InvalidDataException("Modern save spell-preparation progress is invalid.");
        }
    }
}
