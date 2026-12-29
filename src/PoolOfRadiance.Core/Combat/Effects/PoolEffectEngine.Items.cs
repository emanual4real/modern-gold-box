using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Magic;

namespace PoolOfRadiance.Core.Combat;

/// <summary>What readying an item starts and putting it away ends (OVL12.PAS, the handlers of affects $80 to $8B).</summary>
public sealed partial class PoolEffectEngine
{
    private const byte ItemEffect = 0x80;
    private const byte Gauntlets = 0x83;
    private const byte AlignmentBound = 0x84;
    private const byte GiantsWeapon = 0x87;
    private const byte HammerHeld = 0x89;
    private const byte LastItemEffect = 0x8B;

    // OVL12.PAS:173, the data of the effect an item names.
    private const byte ItemData = 0x0C;
    private const byte HammerEffect = 0x17;
    private const byte StrengthEffect = 0x26;
    private const byte GiantStrength = 19;

    /// <summary>
    /// OVL19.PAS:570-608: an item whose third byte is above $7F has its effect run as it is readied and as it is put
    /// away. A handler may refuse the item, which is then not readied.
    /// </summary>
    public void ItemReadied(PoolCreature creature, Item item, bool putAway)
    {
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(item);
        var member = creature.Member;
        switch (item.Special)
        {
            case Gauntlets:
                Gauntlet(creature, putAway);
                break;
            // OVL12.PAS:2327-2346: the second byte holds the alignment and, above it, the damage to another's.
            case AlignmentBound:
                if (!putAway && (item.Effect & 0x0F) != (int)member.Alignment)
                {
                    item.Equipped = false;
                    State.ElementMask = Magic;
                    InflictNonWeaponDamage(creature, (byte)(item.Effect >> 4), 0, false);
                    State.ElementMask = 0;
                }

                break;
            case GiantsWeapon:
                if (!putAway && member.Score(Ability.Strength) < GiantStrength)
                {
                    item.Equipped = false;
                    Messages.CreatureMessage(creature, "Must have Giant Strength", true);
                }

                break;
            case HammerHeld:
                if (putAway)
                {
                    RemoveEffect(creature, PoolEffectTables.Id(HammerEffect));
                }

                break;
            case >= ItemEffect and <= LastItemEffect:
                // OVL12.PAS:2241-2253, ApplyItemSecondAffect.
                if (putAway)
                {
                    RemoveEffect(creature, PoolEffectTables.Id(item.Effect));
                }
                else
                {
                    Add(creature, item.Effect, 0, ItemData, false);
                    CallHandler(PoolEffectTables.Id(item.Effect), creature, null, false);
                }

                break;
        }
    }

    // OVL12.PAS:2268-2325, GiveExceptionalStrength: 18/100 while worn.
    private void Gauntlet(PoolCreature creature, bool putAway)
    {
        var member = creature.Member;
        if (!putAway)
        {
            var (raised, data) = PoolStrength.Raise(member, 18, 100);
            if (raised)
            {
                Messages.CreatureMessage(creature, "is stronger", true);
            }

            Add(creature, StrengthEffect, 0, data, true);
            return;
        }

        var has = member.Score(Ability.Strength) == 18 && member.ExceptionalStrength == 100;
        var id = PoolEffectTables.Id(StrengthEffect);
        var worn = member.Effects.FirstOrDefault(effect =>
            effect.Id == id && (has || PoolStrength.Decode(effect.Strength) == (18, 100)));
        if (worn is not null)
        {
            RemoveEffect(creature, id, worn);
        }
    }
}
