using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

internal static class SideEffectRemovalHandler
{
    public static bool TryApply(Character character, EffectId id, byte strength)
    {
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

        return false;
    }
}
