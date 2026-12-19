using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Exploration;

/// <param name="Opened">A member opened the barrier.</param>
/// <param name="SuccessfulCharacter">The member who opened it.</param>
/// <param name="Rolls">The dice rolled, in party order.</param>
/// <param name="ClearsBashChoice">
/// explore.pas:BashDoor, lines 119 and 127: at a held barrier (type 3) a
/// member tried whose Strength is below 18/91 sets doorOpen[0] := 0, so
/// Bash leaves the locked-door menu, even when a later member opens it.
/// </param>
public sealed record BashDoorResult(
    bool Opened,
    CharacterId? SuccessfulCharacter,
    IReadOnlyList<int> Rolls,
    bool ClearsBashChoice = false);
