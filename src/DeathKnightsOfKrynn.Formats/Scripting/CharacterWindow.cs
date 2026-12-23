using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;

namespace DeathKnightsOfKrynn.Formats.Scripting;

/// <summary>
/// The current character as the script sees it: fields behind the zone-1
/// addresses $7C00-$7FFF (eclmenu.pas:SpecialReadZ1 and SpecialWriteZ1, lines
/// 416-512). The machine owns the party; a write replaces the member.
/// </summary>
internal sealed class CharacterWindow(ScriptMachine machine)
{
    private const int Zone1 = 0x7C00;

    /// <summary>The value at an address, or null when it is not one of the fields.</summary>
    public ushort? Read(ushort address)
    {
        if (machine.CurrentCharacter is not { } c)
        {
            return null;
        }
        var offset = address - Zone1;
        switch (offset)
        {
            case >= 0x00 and <= 0x0F:
                return Name(c, offset);
            case >= 0x14 and <= 0x1A:
                // SOURCE DEFECT: eclmenu.pas:424 indexes stats[6], one past the
                // six pairs; it reads the exceptional-strength bytes that follow
                // (types.pas:135-137). C# has no such overlay, so they are named.
                return offset - 0x14 < 6 ? c.Abilities[offset - 0x14].Current : c.BaseExceptionalStrength;
            case >= 0x1B and <= 0x64:
                return c.Spells is null ? (ushort)0 : Slot(c.Spells, offset - 0x1B);
            case >= 0x65 and <= 0x6B:
                return offset - 0x65 < 6 ? c.Abilities[offset - 0x65].Base : c.ExceptionalStrength;
            case 0x71:
                return c.Combat.BaseThac0;
            case 0x72:
                return (byte)c.Identity.Race;
            case 0x74:
                return c.Identity.Age;
            case 0x76:
                return c.HitPoints.Maximum;
            case >= 0x9A and <= 0x9E:
                return c.Combat.SavingThrows[offset - 0x9A];
            case 0x9F:
                return c.Combat.CurrentMovement;
            case >= 0xA5 and <= 0xAC:
                return c.Combat.ThiefSkills[offset - 0xA5];
            case 0xB8:
                return c.Identity.Npc;
            case 0xBB:
                return c.Identity.RobeOrder;
            case 0xBC:
                return (byte)c.Identity.Deity;
            case 0xBF:
                return c.Identity.KnightOrder;
            case >= 0xC3 and <= 0xC8:
                return Coin(c.Money, (offset - 0xC3) / 2);
            case 0xD3:
                return c.Combat.SpellResistance;
            case 0xD6:
                return (byte)c.Identity.Gender;
            case 0xD8:
                return (byte)c.Identity.Alignment;
            case 0xEB:
                return ClassMask(c);
            case 0x100:
                return c.Enabled ? (ushort)1 : (ushort)0x80;
            case 0x10E:
                return c.Combat.AdjustedThac0;
            case 0x10F:
                return (byte)c.Combat.FrontArmorClass;
            case 0x110:
                return (byte)c.Combat.RearArmorClass;
            case 0x119:
                return c.HitPoints.Current;
            case 0x11A:
                return c.Combat.CurrentMovement;
            case 0x2B1 or 0x2B4:
                return (ushort)machine.CurrentIndex;
            default:
                return null;
        }
    }

    /// <summary>Applies a write to the fields a script may change.</summary>
    public void Write(ushort address, ushort value)
    {
        if (machine.CurrentCharacter is not { } c)
        {
            return;
        }
        var offset = address - Zone1;
        switch (offset)
        {
            // A write to the name ($7C00) sets nameCellWritten, which only the
            // dead bit-7 branch of LOAD CHARACTER reads (eclmenu.pas:487).
            case >= 0x1B and <= 0x64:
                if (c.Spells is { } spells)
                {
                    machine.ReplaceCurrent(c with { Spells = WithSlot(spells, offset - 0x1B, (byte)value) });
                }
                break;
            case 0xB8:
                machine.ReplaceCurrent(c with { Identity = c.Identity with { Npc = (byte)value } });
                break;
            case >= 0xC3 and <= 0xC8:
                machine.ReplaceCurrent(c with { Money = WithCoin(c.Money, (offset - 0xC3) / 2, value) });
                break;
            case 0x100:
                if (value == 1)
                {
                    machine.ReplaceCurrent(c with { Status = CreatureStatus.Okay, Enabled = true });
                }
                break;
            case 0x10C:
                // Side 0 is the player's and 1 the enemy's (includes/c_side.pas).
                switch (value)
                {
                    case 0 or 0x80:
                        machine.ReplaceCurrent(c with
                        {
                            Combat = c.Combat with { Side = 0, QuickFight = (byte)(value == 0x80 ? 1 : 0) },
                        });
                        break;
                    case 0x81:
                        machine.ReplaceCurrent(c with { Combat = c.Combat with { Side = 1, QuickFight = 1 } });
                        break;
                }
                break;
            case 0x119:
                machine.ReplaceCurrent(c with { HitPoints = c.HitPoints with { Current = (byte)value } });
                break;
            // Unimplemented: $7F12 (offset $312), which swaps to a disk
            // (DaxIo.PushState, eclmenu.pas:508).
        }
    }

    // Name bytes copy iconDimensions bytes of the name, from the character at
    // the offset, into a word (eclmenu.pas:429).
    private static ushort Name(DeathKnightsCharacter c, int offset)
    {
        ushort value = 0;
        for (var i = 0; i < Math.Min((int)c.Appearance.IconDimensions, 2); i++)
        {
            var at = offset + i;
            // SOURCE DEFECT: eclmenu.pas:429 reads past the end of a short name
            // into whatever follows it; C# has no such bytes, so they read 0.
            var letter = at < c.Identity.Name.Length ? (byte)c.Identity.Name[at] : (byte)0;
            value |= (ushort)(letter << (8 * i));
        }
        return value;
    }

    private static ushort Slot(SpellBlock spells, int slot)
    {
        foreach (var memorized in spells.Memorized)
        {
            if (memorized.Slot == slot)
            {
                return (ushort)(memorized.Spell | (memorized.Pending ? 0x80 : 0));
            }
        }
        return 0;
    }

    private static SpellBlock WithSlot(SpellBlock spells, int slot, byte raw)
    {
        var memorized = spells.Memorized.Where(m => m.Slot != slot).ToList();
        if (raw != 0)
        {
            memorized.Add(new MemorizedSpell(slot, (byte)(raw & 0x7F), (raw & 0x80) != 0));
        }
        return spells with { Memorized = memorized.OrderBy(m => m.Slot).ToList() };
    }

    private static ushort Coin(Money money, int index) => index switch
    {
        0 => money.Steel,
        1 => money.Gems,
        _ => money.Jewelry,
    };

    private static Money WithCoin(Money money, int index, ushort value) => index switch
    {
        0 => money with { Steel = value },
        1 => money with { Gems = value },
        _ => money with { Jewelry = value },
    };

    private static ushort ClassMask(DeathKnightsCharacter c)
    {
        ushort value = 0;
        bool Has(CharacterClass kind) => c.Progression.ClassLevels[(int)kind] > 0;
        if (Has(CharacterClass.Mage)) value += 1;
        if (Has(CharacterClass.Cleric)) value += 2;
        if (Has(CharacterClass.Thief)) value += 4;
        if (Has(CharacterClass.Fighter)) value += 8;
        if (Has(CharacterClass.Knight)) value += 0x10;
        if (Has(CharacterClass.Paladin)) value += 0x40;
        if (Has(CharacterClass.Ranger)) value += 0x80;
        return value;
    }
}
