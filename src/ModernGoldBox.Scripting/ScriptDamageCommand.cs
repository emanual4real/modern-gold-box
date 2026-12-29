namespace ModernGoldBox.Scripting;

/// <summary>What the DAMAGE command rolls and does, which each game supplies. Members are places in the party from 0.</summary>
public interface IScriptDamageHost
{
    int Count { get; }

    /// <summary>The selected member.</summary>
    int Selected { get; }

    /// <summary>The damage: the command's dice and bonus.</summary>
    ushort RollAmount();

    /// <summary>A place from 1 to the party's size.</summary>
    int RollPlace();

    /// <summary>Whether the member makes a saving throw of a kind (from 0).</summary>
    bool Saves(int member, byte kind, byte modifier);

    /// <summary>Whether an attack of no attacker, of a level, hits the member.</summary>
    bool Hits(int member, byte level);

    void Hurt(int member, ushort amount);
}

/// <summary>
/// The DAMAGE command of the script machine, a trap or an ambush (PoR OVL03.PAS:DamagePartyCommand, 1768-1860; DKK
/// eclvm.pas:EclDamage, 1155-1246). The first operand's bit 7 asks for saving throws: then bit 6 takes the whole party
/// (bit 5: no save), and the last operand's bit 7 the selected member (kind 0: no save, else the kind less one), else one
/// member at random. With bit 7 clear the first operand counts attacks, each on a member at random.
/// </summary>
public static class ScriptDamageCommand
{
    private const byte SaveMode = 0x80, WholeParty = 0x40, NoSave = 0x20, SelectedOnly = 0x80, KindMask = 0x07;

    /// <param name="flags">The first operand.</param>
    /// <param name="variable">The last operand: the attack level, or the save kind.</param>
    /// <param name="modifierMask">The bits of the first operand that modify a save.</param>
    /// <param name="halfFlag">The bit of the first operand that leaves half the damage on a save, or 0 for none (PoR).</param>
    public static void Run(byte flags, byte variable, IScriptDamageHost host, byte modifierMask, byte halfFlag)
    {
        ArgumentNullException.ThrowIfNull(host);
        var amount = host.RollAmount();
        var all = (flags & WholeParty) != 0;
        if (host.Count == 0)
        {
            return;
        }
        var place = all ? 0 : host.RollPlace();
        // A place past the party, which the sources follow as a bad pointer, is the last member.
        int Member(int rolled) => Math.Clamp(rolled - 1, 0, host.Count - 1);

        if ((flags & SaveMode) == 0)
        {
            for (var attack = 0; attack < flags; attack++)
            {
                var target = Member(host.RollPlace());
                if (host.Hits(target, variable))
                {
                    host.Hurt(target, amount);
                }
                amount = host.RollAmount();
            }
            return;
        }

        var modifier = (byte)(flags & modifierMask);
        var kind = (byte)(variable & KindMask);
        void Saving(int member, byte saveKind)
        {
            if (!host.Saves(member, saveKind, modifier))
            {
                host.Hurt(member, amount);
            }
            else if ((flags & halfFlag) != 0)
            {
                host.Hurt(member, (ushort)(amount / 2));
            }
        }

        if (all)
        {
            for (var member = 0; member < host.Count; member++)
            {
                if ((flags & NoSave) != 0)
                {
                    host.Hurt(member, amount);
                }
                else
                {
                    Saving(member, kind);
                }
            }
        }
        else if ((variable & SelectedOnly) != 0)
        {
            if (kind == 0)
            {
                host.Hurt(Math.Max(host.Selected, 0), amount);
            }
            else
            {
                Saving(Math.Max(host.Selected, 0), (byte)(kind - 1));
            }
        }
        else
        {
            Saving(Member(place), kind);
        }
    }

    /// <summary>
    /// The line for a hit (PoR OVL07.PAS:DamageWithMessage, 1079-1108; DKK eclmenu.pas:EclInflictDamage, 900-925): a hit 10 or
    /// more past the hit points "dies".
    /// </summary>
    public static TextEvent HitText(string name, int hitPoints, ushort amount) => new(
        hitPoints + 10 < amount ? $"  {name} dies. " : $"  {name} is hit FOR {amount} points of Damage.",
        NewPage: false,
        Damage: true);
}
