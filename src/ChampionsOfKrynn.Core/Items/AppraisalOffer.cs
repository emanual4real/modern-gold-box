namespace ChampionsOfKrynn.Core.Items;

/// <summary>
/// A gem or jewel taken out of a character's coins and valued, before the
/// player chooses to sell or keep it (money.pas:AppraiseMenu, lines 798-829
/// and 855-874).
/// </summary>
/// <param name="Kind">Whether a gem or a jewel was valued.</param>
/// <param name="Value">The rolled value in steel.</param>
/// <param name="MustSell">
/// True when the character cannot carry one more unit of weight or already
/// holds 16 items, so Keep is not offered.
/// </param>
public sealed record AppraisalOffer(
    AppraisalKind Kind,
    ushort Value,
    bool MustSell);
