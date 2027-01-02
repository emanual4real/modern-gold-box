using PoolOfRadiance.Core.Magic;
using ModernGoldBox.Core.Magic;
using ModernGoldBox.Core.Characters;

namespace PoolOfRadiance.Core.Characters;

/// <summary>The camp's Display list (OVL15.PAS:500-609, DisplaySpellEffects).</summary>
// DECIDED (user, 2026-12-27): the shared screens, so the Krynn games' list: the blank lines are passed over, and the
// window has no 'Display' title (OVL15.PAS:604).
public static class PoolEffectList
{
    // POOLVARS.PAS, SpellTable byte +$A (DS:31FA): the effect each spell 1..56 leaves, 0 for none; entry 0 is not read.
    private static readonly byte[] LeftBy =
    [
        0x00, 0x01, 0x02, 0x00, 0x00, 0x05, 0x08, 0x09, 0x0A, 0x00,
        0x0B, 0x05, 0x0C, 0x0D, 0x0E, 0x00, 0x08, 0x09, 0x10, 0x11,
        0x00, 0x35, 0x13, 0x34, 0x14, 0x15, 0x16, 0x33, 0x17, 0x18,
        0x19, 0x00, 0x1C, 0x1D, 0x1E, 0x26, 0x20, 0x00, 0x21, 0x00,
        0x22, 0x00, 0x31, 0x00, 0x24, 0x25, 0x00, 0x00, 0x27, 0x34,
        0x19, 0x00, 0x2D, 0x2E, 0x29, 0x2A, 0x00
    ];

    // OVL15.PAS:539-541: the effects named by their spell.
    private static readonly HashSet<byte> SpellEffects =
    [
        1, 2, 5, 8, 9, 10, 11, 12, 13, 14, 16, 17, 19, 20, 21, 22, 23, 24, 25, 28, 29, 32, 33, 34, 36, 37, 38, 39, 41, 42,
        45, 46, 49, 51, 52, 53
    ];

    // OVL15.PAS:570-585; the ids are POOLVARS.PAS:697-715 and OVL15.PAS:89-97.
    private static readonly Dictionary<byte, string> Labels = new()
    {
        [0x04] = "Studying Manual of Bodily Health",
        [0x07] = "Training with Manual of Bodily Health",
        [0x1B] = "Feather Fall",
        [0x1F] = "Helpless",
        [0x23] = "Prayer",
        [0x2C] = "Cause Disease",
        [0x32] = "Dreaded Mummy Disease",
        [0x36] = "Repulsed",
        [0x37] = "Poisoned",
        [0x3B] = "Regenerating",
        [0x3D] = "Fire Resistance",
        [0x47] = "Invisible",
        [0x48] = "Camouflaged",
        [0x59] = "Displaced"
    };

    public static IReadOnlyList<(string Text, bool Heading)> Rows(IEnumerable<PoolCharacter> party) =>
        EffectListRows.Build(party, member => member.Name, member => member.Effects.Select(effect => Name(PoolMagicIds.EffectNumber((EffectKind)effect.Id) ?? 0)));

    /// <summary>The name of one of the game's effects, or null when it has none.</summary>
    public static string? Name(byte effect) => EffectListRows.NameOf(
        effect, SpellEffects, Labels, PoolCharacter.SpellCount,
        spell => LeftBy[spell], spell => SpellNames.All[spell]);
}
