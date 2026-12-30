using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Combat.Effects;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Magic;

namespace PoolOfRadiance.Core.Combat;

/// <summary>What the effects ask that is the same in a fight and in camp.</summary>
internal static class PoolEffectRules
{
    // RES12.PAS:203-204, the caster levels of a spell from an item and of one of class 2.
    private const byte ItemSpellLevel = 6;
    private const byte SpecialSpellLevel = 12;

    // OVL12.PAS, GiveSpiritualHammer: item type $14 with third name $F3; a character carries 16 items.
    private const byte HammerType = 0x14;
    private const byte HammerNameId = 0xF3;
    private const int ItemLimit = 16;

    // RES12.PAS:1550-1559, SpellCasterLevel of the current character.
    public static byte CasterLevel(PoolEffectEngine effects, byte spell)
    {
        var spellClass = PoolSpellTable.Row(PoolSpellCaster.Number(spell)).Class;
        if (spellClass is not (0 or 1))
        {
            return SpecialSpellLevel;
        }

        if (effects.State.UsingItem)
        {
            return ItemSpellLevel;
        }

        return effects.State.CurrentCreature?.Member.Level(
            spellClass == 0 ? CharacterClass.Cleric : CharacterClass.MagicUser) ?? 0;
    }

    // A spell lost is spent as a cast one is: the slot waits for the next rest.
    // DECIDED (user, 2026-12-29, D1): RES12.PAS:931-945, ForgetSpell clears the slot.
    // SOURCE DEFECT (C# requirement): ForgetSpell takes it from SelectedCharacter, who need not be the one hurt; the port
    // takes it from the caster.
    public static void ForgetSpell(PoolCharacter member, byte spell)
    {
        var number = PoolMagicIds.SpellNumber((SpellKind)spell);
        var slots = member.MemorizedSpells;
        var slot = Array.FindIndex(slots, held => held.Spell == number && !held.Pending);
        if (number is not null && slot >= 0)
        {
            slots[slot] = new(number.Value, true);
        }
    }

    /// <summary>OVL24.PAS:430-448, SavingThrow, with the save effects.</summary>
    public static bool RollSavingThrow(
        PoolEffectEngine effects, IRandom random, PoolCreature creature, byte saveType, byte modifier)
    {
        var roll = random.Next(1, 20);
        if (roll is 1 or 20)
        {
            return effects.State.CurrentSaveResult = roll == 20;
        }

        var member = creature.Member;
        effects.State.CurrentSaveType = saveType;
        effects.State.CurrentSaveRoll = unchecked((byte)(roll + member.Combat.SaveBonus + (sbyte)modifier));
        effects.Trigger(EffectCondition.SavingThrow, creature);
        return effects.State.CurrentSaveResult = saveType < member.SavingThrows.Length &&
            unchecked((sbyte)effects.State.CurrentSaveRoll) >= member.SavingThrows[saveType];
    }

    public static bool HasSpiritualHammer(PoolCharacter member) => member.Items.Any(IsHammer);

    public static void RemoveSpiritualHammer(PoolCharacter member)
    {
        if (member.Items.FirstOrDefault(IsHammer) is { } hammer)
        {
            member.Items.Remove(hammer);
        }
    }

    public static bool GiveSpiritualHammer(PoolCharacter member)
    {
        if (member.Items.Count >= ItemLimit)
        {
            return false;
        }

        // Its affects $17 and $89: the spell's effect, and the handler that ends it when the hammer goes.
        member.Items.Add(new("", HammerType, [0, 0x14, HammerNameId], 1, 0, false, 0, false, 0, 1, 0, 0, 0x17, 0x89, null));
        return true;
    }

    private static bool IsHammer(Item item) => item.Type == HammerType && item.NameIds[2] == HammerNameId;
}
