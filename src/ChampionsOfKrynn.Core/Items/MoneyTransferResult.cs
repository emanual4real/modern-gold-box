namespace ChampionsOfKrynn.Core.Items;

public sealed record MoneyTransferResult(
    bool Succeeded,
    long Amount,
    Money Pool);
