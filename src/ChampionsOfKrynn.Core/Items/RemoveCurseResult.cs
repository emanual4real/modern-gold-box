namespace ChampionsOfKrynn.Core.Items;

public sealed record RemoveCurseResult(
    bool EffectRemoved,
    int ItemsUnequipped);
