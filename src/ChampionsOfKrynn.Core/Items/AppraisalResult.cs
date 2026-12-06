namespace ChampionsOfKrynn.Core.Items;

public sealed record AppraisalResult(
    ushort Value,
    bool Kept,
    bool Lost,
    Money Pool);
