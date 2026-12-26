using ChampionsOfKrynn.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Magic;

/// <summary>
/// The handlers of effects a character gets outside a fight (removed False): what they change on the character. Removals run on the
/// shared effect engine (<see cref="Camp.CampEffects"/>).
/// </summary>
// Unimplemented: additions outside a fight are not yet on the shared effect engine.
internal static class EffectAddition
{
    public static void Apply(Character character, EffectId id, ActiveEffect node)
    {
        if (id == KnownEffectIds.Charm)
        {
            // effhndlr.pas:854: every call but a removal sets morale to
            // 100, marked or not.
            // PORT DEFECT: the source writes the global
            // GDVars.effectScratch.morale (effhndlr.pas:854), the scratch
            // CheckMorale (combatai.pas:677-689) and the movement test
            // (combatai.pas:390) read; the port keeps it per character in
            // Runtime.Morale. CombatEffectConditionService sets its own
            // morale for condition 17.
            character.Runtime.Morale = 100;
            if ((node.Strength & 0x20) != 0)
            {
                return;
            }

            // effhndlr.pas:842-851. combatAddr^.target := nil and
            // CountTeams (lines 849-850) need the combat state; the cast's
            // combat adapter is CombatSpellEffectDispatcher
            // .DispatchCharmPerson.
            // Unimplemented: the same target and side update for EffCharm
            // calls outside that cast (conditions 15 and 19 in
            // CombatEffectConditionService, Charm Monsters).
            var strength = unchecked((byte)(
                node.Strength + 0x20 +
                character.Runtime.Hostile * 64));
            character.ReplaceEffectNode(node, node with
            {
                Strength = strength,
            });
            character.Runtime.Hostile =
                unchecked((sbyte)(strength / 128));
            character.Runtime.QuickFight = 1;
            if (character.Identity.Npc <= 0x7F)
            {
                character.Identity.SetNpc(0xB3);
            }
            return;
        }

        if (id == KnownEffectIds.Friends)
        {
            new AbilityRecalculationService()
                .Recalculate(character, Ability.Charisma);
            return;
        }

        if (id == KnownEffectIds.StrengthBonus ||
            id == KnownEffectIds.StrengthBonusTwelve)
        {
            new AbilityRecalculationService()
                .Recalculate(character, Ability.Strength);
            return;
        }

        if (id == new EffectId(EffectKind.Shield))
        {
            // effhndlr.pas:894-895: a stored acCur[0] below 57 becomes 57.
            // The port keeps the decoded armor class (60 - acCur[0]), so
            // an armor class above 3 becomes 3.
            character.Runtime.FrontArmorClass = Math.Min(
                character.Runtime.FrontArmorClass ??
                    character.Progression.BaseArmorClass,
                60 - 57);
            return;
        }

        // effhndlr.pas:951-954 EffSpiritualHammer only removes the hammer
        // when removed is True; adding never takes it away. The spell
        // handler grants it explicitly (magic.pas:1413).
        if (id == KnownEffectIds.SpiritualHammer)
        {
            return;
        }

        // Every other handler changes nothing on the character as it is added outside a fight.
    }
}
