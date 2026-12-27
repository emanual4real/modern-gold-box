using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Formats.Import;

/// <summary>An imported character and what the import changed or dropped.</summary>
public sealed record ImportedCharacter(
    DeathKnightsCharacter Character,
    IReadOnlyList<string> Changes);

/// <summary>
/// The members and vault funds taken from a CoK slot save, and the names of
/// the NPCs that were left behind.
/// </summary>
public sealed record ImportedParty(
    IReadOnlyList<ImportedCharacter> Members,
    IReadOnlyList<string> LeftBehind,
    ushort VaultFunds)
{
    /// <summary>Characters the party limits refused (see <see cref="PartyLimits"/>), with the reason.</summary>
    public IReadOnlyList<(string Name, PartyAdditionFailure Reason)> Refused { get; init; } = [];
}
