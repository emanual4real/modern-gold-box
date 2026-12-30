namespace ModernGoldBox.Core.Combat;

/// <summary>The bottom lines of a fight's rounds, in both games (decision of 2026-12-26: DKK's wording).</summary>
public static class RoundTexts
{
    /// <summary>A cloud has gone (DKK gdconsts.pas:763; CoK effhndlr.pas:1159 writes it with a capital).</summary>
    public const string AirClears = "the air clears a little...";

    /// <summary>A party member lies dying at the end of a round (DKK gdconsts.pas:929; CoK combat.pas:389 writes it with capitals).</summary>
    public const string TeammateDying = "your teammate is dying";
}
