using ModernGoldBox.Core.Magic;

namespace Krynn.Core.Spells;

/// <summary>The spell names of the Krynn games: the shared list and the deities' gift spells (gdconsts.pas:spellNames, ids 101..107).</summary>
public static class KrynnSpellNames
{
    /// <summary>The spell's name, or empty for a spell without one.</summary>
    public static string Get(SpellKind spell) => spell switch
    {
        KrynnSpells.ProtectionFromEvilRadiusGift => "Protection From Evil 10' Radius",
        KrynnSpells.SilenceRadiusGift => "Silence 15' radius",
        KrynnSpells.DetectMagicGift => "Detect Magic",
        KrynnSpells.RemoveCurseGift => "Remove Curse",
        KrynnSpells.BlessGift => "Bless",
        KrynnSpells.CharmPersonGift => "Charm Person",
        KrynnSpells.BurningHandsGift => "Burning Hands",
        _ => SpellNameTable.Get(spell),
    };
}
