using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Core.Magic;

internal static class SideEffectRemovalHandler
{
    public static bool CanHandle(EffectId id) =>
        id == KnownEffectIds.ClearStinkingCloud ||
        id == KnownEffectIds.Charm ||
        id == KnownEffectIds.ConfusedBerserk ||
        id == KnownEffectIds.Berserk ||
        id == KnownEffectIds.RecalcLevelBucket ||
        id == KnownEffectIds.SpiritualHammer ||
        id == KnownEffectIds.Fear ||
        id == KnownEffectIds.Silence ||
        id == KnownEffectIds.Coughing ||
        IsCombatActionEffect(id) ||
        id == KnownEffectIds.AttackPenaltyTwo ||
        id == KnownEffectIds.AttackPenaltyOne ||
        id == KnownEffectIds.RenewInvisibility ||
        id == KnownEffectIds.LastingInvisibility ||
        id == KnownEffectIds.EndTransformation ||
        id == KnownEffectIds.ExplodeOnRemoval;

    public static bool TryApply(Character character, EffectId id, byte strength)
    {
        if (id == KnownEffectIds.ClearStinkingCloud)
        {
            return true;
        }

        if (id == KnownEffectIds.Charm)
        {
            character.Runtime.Hostile = (sbyte)((strength & 0x40) / 64);
            if (character.Identity.Npc == 0xB3)
            {
                character.Identity.SetNpc(0);
                character.Runtime.QuickFight = 0;
            }
            return true;
        }

        if (id == KnownEffectIds.ConfusedBerserk)
        {
            if (character.Identity.Npc == 0xB3)
                character.Identity.SetNpc(0);
            character.Runtime.Hostile = unchecked((sbyte)strength);
            return true;
        }

        if (id == KnownEffectIds.Berserk)
        {
            if (character.Identity.Npc == 0xb3)
            {
                character.Identity.SetNpc(0);
                character.Runtime.QuickFight = 0;
            }
            character.Runtime.Hostile = 0;
            return true;
        }

        if (id == KnownEffectIds.RecalcLevelBucket)
        {
            CharacterDerivedStatCalculator.RecalculateLevelBucket(character);
            return true;
        }

        if (id == KnownEffectIds.SpiritualHammer)
        {
            var hammer = character.Inventory.FirstOrDefault(item =>
                item.Type == KnownItemTypes.SpiritualHammer &&
                item.ThirdNameId == 121);
            if (hammer is not null)
            {
                character.RemoveItem(hammer.Id);
            }
            new AbilityRecalculationService()
                .Recalculate(character);
            return true;
        }

        if (id == KnownEffectIds.Fear)
        {
            if (character.Identity.Npc == 0xB3)
            {
                character.Identity.SetNpc(0);
                character.Runtime.QuickFight = 0;
            }
            return true;
        }

        if (id == KnownEffectIds.Silence ||
            id == KnownEffectIds.Coughing ||
            IsCombatActionEffect(id))
        {
            return true;
        }

        if (id == KnownEffectIds.AttackPenaltyTwo)
        {
            character.Runtime.AttackRollPenaltyAdjustment += 2;
            return true;
        }

        if (id == KnownEffectIds.AttackPenaltyOne)
        {
            character.Runtime.AttackRollPenaltyAdjustment += 1;
            return true;
        }

        if (id == KnownEffectIds.RenewInvisibility)
        {
            character.AddEffect(new(
                KnownEffectIds.Invisibility,
                1,
                12,
                0));
            return true;
        }

        if (id == KnownEffectIds.LastingInvisibility)
        {
            character.AddEffect(new(
                KnownEffectIds.Invisibility,
                255,
                255,
                0));
            return true;
        }

        if (id == KnownEffectIds.EndTransformation)
        {
            character.AddEffect(new(KnownEffectIds.CancelDamage, 0, 255, 0));
            character.AddEffect(new(KnownEffectIds.ExplodeOnRemoval, 3, 255, 1));
            character.RemoveEffect(new(4));
            character.RemoveEffect(KnownEffectIds.Animated);
            character.RemoveEffect(new(48));
            character.RemoveEffect(new(57));
            return true;
        }

        if (id == KnownEffectIds.ExplodeOnRemoval)
        {
            character.Status = CreatureStatus.Gone;
            character.InPlay = false;
            return true;
        }

        return false;
    }

    private static bool IsCombatActionEffect(EffectId id) =>
        id.Value is 27 or 31 or 51 or 52 or 53 or 106;
}
