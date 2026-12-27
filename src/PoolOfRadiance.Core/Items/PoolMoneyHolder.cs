using ModernGoldBox.Core.Treasure;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Items;

/// <summary>A Pool of Radiance character as the shared <see cref="PartyMoneyRules"/> see it (OVL21.PAS:79-375).</summary>
/// <remarks>
/// The coin types are <see cref="CoinKind"/>. The carried weight is worked out from the items and coins
/// (<see cref="PoolInventory.CarriedWeight"/>), so a change to it is not stored.
/// </remarks>
// DECIDED (user, 2026-12-27): the Krynn games' money rules, not Pool of Radiance's, which differ in four places:
// - OVL21.PAS:204-219 adds a traded coin's weight back to the giver, so the taker's does not grow until it is worked out
//   again, and repeated trades can overload the taker.
// - OVL21.PAS:298-303 gives a member the odd coin only when the whole remainder would fit.
// - OVL21.PAS:244-264, 281 divide by the animated members too, who are not paid, and OVL21.PAS:318-336 wraps the room of
//   an overloaded member, who can then take the whole remainder.
// - OVL21.PAS:359-375 refuses a take whose asked amount is too heavy although the pool holds less.
public sealed class PoolMoneyHolder(PoolCharacter character) : IMoneyHolder
{
    public static int Kinds { get; } = Enum.GetValues<CoinKind>().Length;

    // Unimplemented: the computer-run and animated members (+$84); no character is one yet.
    public byte Npc => 0;

    public long CarryingCapacity => PoolInventory.Capacity(character);

    public long Encumbrance
    {
        get => PoolInventory.CarriedWeight(character);
        set { }
    }

    public long Coins(int type) => character.Coins[type];

    public void SetCoins(int type, long count) => character.Coins[type] = checked((ushort)count);
}
