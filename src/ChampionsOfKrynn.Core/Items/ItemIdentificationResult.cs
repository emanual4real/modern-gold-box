namespace ChampionsOfKrynn.Core.Items;

public sealed record ItemIdentificationResult(
    bool Paid,
    bool Revealed,
    Money Pool);
