// Developer tool support: generated from the Pascal; do not reorder.

namespace DeathKnightsOfKrynn.Core.Developer;

/// <summary>GDConsts.effectNames (gdconsts.pas:1572-, DKK), by effect id 1..120. Many ids have no name.</summary>
public static class DeathKnightsEffectNames
{
    private static readonly string[] Names =
    [
        "Blessed", "", "Harrassed by Snakes", "Dispelling Evil", "Detecting Magic", "Entangled", "",
        "Protected from Evil", "Wearing Macical Boots", "Resistant to Cold", "Charmed", "Enlarged",
        "Magically Highlighted", "Friendly", "Slow Poison", "Reading Magic", "Shielded", "",
        "Able to Find Traps", "Fire Resistant (spell)", "Silenced", "", "Carries Spiritual Hammer",
        "Sees Invisible", "Invisible (spell)", "", "Befuddled", "Duplicated", "Weakened", "Nauseated",
        "Helpless", "", "Blind", "", "Confused", "Accursed", "Blinking", "Strengthened", "Hastened", "",
        "Protected from Normal Missiles", "Slowed", "", "", "Protected from evil 10' radius", "", "",
        "toughened from barkskin", "Praying", "Fire Shield, Hot flames", "", "Held", "Asleep",
        "Fire Shield, Cold flames", "POISONED", "", "Forced To Dance", "Mind Blanked",
        "Within Major Globe of Invulnerability", "Armored", "Mentally Enfeebled", "",
        "Within Minor Globe of Invulnerability", "", "", "", "", "", "", "", "", "", "Immune to dragon breath",
        "Fire Touch", "", "", "", "", "", "", "", "", "", "", "", "", "", "", "Wearing Magical Cloak", "", "",
        "", "", "", "", "", "", "", "", "", "", "", "", "", "", "", "Berserk", "", "", "", "", "",
        "Frost Giant Strength", "", "", "", "", "", "", "",
    ];

    /// <summary>The name of an effect id; empty for 0, an id past the table and the ids with no name.</summary>
    public static string Get(byte effect) => effect >= 1 && effect <= Names.Length ? Names[effect - 1] : "";

    public static int Count => Names.Length;
}
