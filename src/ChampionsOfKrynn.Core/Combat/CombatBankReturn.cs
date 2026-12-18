using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// One bank node handled by postcbt.pas:617-638 BankPoolClone.
/// </summary>
/// <param name="OwnerId">The node's owner (GDVars.curChar, line 629).</param>
/// <param name="Item">
/// The copy the owner now holds, or the banked weapon when
/// <paramref name="Failed"/>.
/// </param>
/// <param name="Failed">
/// Shop.GiveItemCopyToCreature's failed flag (shop.pas:104-107): the owner
/// could not carry the weapon, which is lost with its bank node.
/// </param>
public sealed record CombatBankReturn(
    CharacterId OwnerId,
    Item Item,
    bool Failed);
