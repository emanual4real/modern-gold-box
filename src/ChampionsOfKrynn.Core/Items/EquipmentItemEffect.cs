using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Items;

/// <summary>
/// viewchar.pas:576-610 ToggleItemEffect, run by ToggleReadyItem
/// (viewchar.pas:619-628, 658-661) only for an item whose special byte is
/// above $7F.
/// </summary>
internal static class EquipmentItemEffect
{
    /// <summary>
    /// viewchar.pas:596-609: the case on special and $7F. Kinds 0 and 2 grant
    /// or remove the item's effect (EffGrantItemEffect), 3 and 5 recalculate
    /// Strength, 9 removes effect 23 as the item comes off; 1 and 8 are
    /// empty branches and every other kind has none (the case has no else).
    /// </summary>
    /// <returns>
    /// The removal of an effect node, when the toggle removed one; its
    /// HandlerIncomplete flag tells the host that part of the removed
    /// effect's handler is not ported.
    /// </returns>
    public static EffectRemovalResult? Apply(
        Character character,
        Item item,
        bool equipping)
    {
        var (special, effectByte) = ReadVariant(item);
        var effect = EffectId.FromChampions(effectByte);
        // viewchar.pas:619, 627, 660: hasSpecial is special > $7F.
        if ((special & 0x80) == 0)
            return null;

        switch (special & 0x7F)
        {
            case 0 or 2:
                // viewchar.pas:598-602 sets overrideFlag and calls the
                // handler table with the special byte; the override
                // (effhndlr.pas:2111-2120 EffGrantItemEffect) clears the flag
                // and adds the item's effect with duration 0, strength 255 and
                // onRemove True, or removes the first node with that id
                // through RemoveEffect, which runs that effect's own handler.
                if (equipping)
                {
                    character.AddEffect(new(effect, 0, 255, 1));
                    return null;
                }
                return RemoveGrantedEffectWithResult(character, effect);
            case 3 or 5:
                // viewchar.pas:605-606: RecalcAbility(cr, 0), Strength.
                new AbilityRecalculationService()
                    .Recalculate(character, Ability.Strength);
                return null;
            case 9 when !equipping:
                // viewchar.pas:608-609.
                return RemoveGrantedEffectWithResult(
                    character,
                    KnownEffectIds.SpiritualHammer);
            default:
                // viewchar.pas:604, 607: kinds 1 and 8 are empty branches,
                // and no other kind has a branch.
                // SOURCE DEFECT (viewchar.pas:596-609): RecalcAbility
                // (fxengine.pas:825-885) also reads kind 2 (Dexterity), 6
                // (Constitution and Charisma), 8 (the ability its effect
                // names), 10 (Dexterity), 12 (Intelligence) and 13 (Strength
                // and Intelligence), but readying or unreadying such an item
                // recalculates none of them, and UseItemMenu's RecalcStats
                // (viewchar.pas:565, charhlp.pas:654) never calls
                // RecalcAbility. The change shows only at the next
                // RecalcAbility of that ability (for example Remove Curse,
                // magic.pas:1725, or the temple, temple.pas:180-181).
                // Preserved. Of these kinds the shipped ITEM1-3.DAX holds
                // only kind 2 (effect 77).
                return null;
        }
    }

    public static void RemoveGrantedEffect(
        Character character,
        EffectId effect)
    {
        RemoveGrantedEffectWithResult(character, effect);
    }

    /// <summary>
    /// fxengine.pas:274-302 RemoveEffect(cr, id, nil): the first node with
    /// the id, its handler when onRemove is set, then the unlink.
    /// </summary>
    public static EffectRemovalResult RemoveGrantedEffectWithResult(
        Character character,
        EffectId effect)
    {
        ArgumentNullException.ThrowIfNull(character);
        // Unimplemented: the parts of a removal handler that need the combat
        // layer (EffectHandlerDispatcher.RemovalNeedsOuterLayer), and every
        // removal handler the dispatcher does not port, are not run when an
        // item comes off; the node is still removed and the result carries
        // HandlerIncomplete. The combat AI's equipment pass and the player's
        // combat item menu (CharacterViewSession) hand it to
        // CombatSession.ApplyItemRemovalOuterLayer, which runs effect 117's
        // combat part; the views outside combat read
        // NoncombatHandlerIncomplete and run NoncombatItemRemoval for
        // effects 3, 13, 15, 18, 28, 71 and 95 (viewchar.pas:598-602,
        // effhndlr.pas:2111-2120, fxengine.pas:286-287).
        return character.RemoveEffectWithResult(effect, null);
    }

    internal static (byte Special, byte Effect) ReadVariant(Item item) =>
        item.Variant switch
        {
            StandardItemData standard => (standard.Special, standard.Effect),
            ScrollData scroll => (
                EncodeScrollSpell(scroll.Third),
                EncodeScrollSpell(scroll.Second)),
            _ => throw new ArgumentException($"Unsupported item variant {item.Variant.GetType().Name}.", nameof(item)),
        };

    /// <summary>
    /// The raw TItemRec.special byte (types.pas:34-39): the third byte of the
    /// variant part, which a scroll overlays with its third spell. Source
    /// loops that read item^.special without checking the item type (such as
    /// classcal.pas:162-168) see that byte for every variant.
    /// </summary>
    internal static byte ReadSpecial(Item item) =>
        item.Variant switch
        {
            StandardItemData standard => standard.Special,
            ScrollData scroll => EncodeScrollSpell(scroll.Third),
            RandomItemData random => EncodeScrollSpell(random.Third),
            _ => throw new ArgumentException($"Unsupported item variant {item.Variant.GetType().Name}.", nameof(item)),
        };

    private static byte EncodeScrollSpell(ScrollSpell spell) =>
        (byte)(spell.Spell.ChampionsNumber | (spell.Pending ? 0x80 : 0));
}
