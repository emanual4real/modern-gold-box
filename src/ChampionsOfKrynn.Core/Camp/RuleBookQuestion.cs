namespace ChampionsOfKrynn.Core.Camp;

/// <summary>
/// One question of camp.pas:98-170 RuleBookCheck: word
/// <see cref="WordNumber"/> after <see cref="Heading"/> on page
/// <see cref="PageNumber"/>. <see cref="Journal"/> is true for the
/// gdconsts.pas:196-235 entries past 25, which camp.pas:157-162 labels
/// "journal" instead of "rule book".
/// </summary>
public sealed record RuleBookQuestion(
    byte WordNumber,
    byte PageNumber,
    string Heading,
    string Answer,
    bool Journal);
