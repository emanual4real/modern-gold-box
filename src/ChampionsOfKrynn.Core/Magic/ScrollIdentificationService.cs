using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class ScrollIdentificationService
{
    private readonly BaseItemCatalog? baseItems;

    public ScrollIdentificationService(
        BaseItemCatalog? baseItems = null)
    {
        this.baseItems = baseItems;
    }

    public bool CanRead(
        Character character,
        Item scroll)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(scroll);
        if (!ScrollCastingRules.IsReadable(scroll))
        {
            return false;
        }

        if (character.HasEffect(KnownEffectIds.ReadMagic) ||
            CanClericRead(character) && IsSlotTwelve(scroll))
        {
            scroll.ClearIdentification();
        }

        return (scroll.UnidentifiedMask & 0x07) == 0;
    }

    private bool IsSlotTwelve(Item scroll) =>
        baseItems?.Require(scroll.Type).Slot == 12 ||
        baseItems is null && scroll.Type.Value is 39 or 40;

    // PORT DEFECT (user decision 2026-12-23): the source also counts the earlier class levels (classLevels2, dualClassThreshold); no CoK code sets them, so only the plain class level counts.
    private static bool CanClericRead(Character character) =>
        character.Progression.ClassLevels[
            (int)CharacterClass.Cleric] > 0;
}
