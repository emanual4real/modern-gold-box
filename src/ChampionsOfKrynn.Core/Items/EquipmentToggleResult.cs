namespace ChampionsOfKrynn.Core.Items;

public sealed record EquipmentToggleResult(
    bool Succeeded,
    bool Equipped,
    EquipmentToggleFailure Failure = EquipmentToggleFailure.None,
    ItemId? OccupyingItem = null);
