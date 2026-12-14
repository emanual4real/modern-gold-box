namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// What combatai.pas:606-648 CheckKeystroke did.
/// </summary>
/// <param name="TookControl">Space put the current creature itself back
/// under manual control: its initiative is now the turn-finished marker
/// and its computer turn ends (the routine's result).</param>
/// <param name="MagicEnabled">The quick-magic flag after the key.</param>
/// <param name="BottomLine">The PrintBottomLine text, if any.</param>
public sealed record CombatAiKeystrokeResult(
    bool TookControl,
    bool MagicEnabled,
    string? BottomLine = null);
