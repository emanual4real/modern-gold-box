using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Characters;

/// <summary>
/// The end of saveload.pas:LoadChar (lines 511-512): CharHlp.RecalcStats,
/// then ClassCal.RecalcClassStats, on a character read from a save.
/// </summary>
public sealed class LoadedCharacterRecalculation
{
    private readonly EquipmentRecalculationService? equipment;
    private readonly CharacterDerivedStatCalculator classStats;

    public LoadedCharacterRecalculation(BaseItemCatalog? baseItems = null)
    {
        equipment = baseItems is null
            ? null
            : new EquipmentRecalculationService(baseItems);
        classStats = new CharacterDerivedStatCalculator(
            baseItems?.ToClassMasks());
    }

    public void Recalculate(Character character)
    {
        ArgumentNullException.ThrowIfNull(character);
        // saveload.pas:511.
        // PORT DEFECT: skipped without an item catalog; the source always
        // runs RecalcStats.
        equipment?.Recalculate(character);
        // saveload.pas:512. Without an item catalog the uncursed
        // class-mask unreadying (classcal.pas RecalcClassStats) is skipped.
        classStats.Recalculate(character);
    }
}
