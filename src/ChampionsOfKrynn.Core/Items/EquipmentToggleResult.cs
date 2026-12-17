using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Items;

/// <param name="EffectRemoval">
/// The effect node an unready removed (viewchar.pas:596-609, kinds 0, 2
/// and 9), or null when it removed none.
/// </param>
public sealed record EquipmentToggleResult(
    bool Succeeded,
    bool Equipped,
    EquipmentToggleFailure Failure = EquipmentToggleFailure.None,
    ItemId? OccupyingItem = null,
    EffectRemovalResult? EffectRemoval = null);
