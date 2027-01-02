using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;

namespace ChampionsOfKrynn.Presentation.Characters;

public sealed record CharacterSheetView(
    string Name,
    string Status,
    string Gender,
    ushort Age,
    string Alignment,
    string Race,
    string CharacterClass,
    string Levels,
    int Experience,
    IReadOnlyList<(Ability Ability, int Current, bool Modified, byte ExceptionalStrength, string ExceptionalStrengthText, bool ModifiedExceptionalStrength)> Abilities,
    IReadOnlyList<(CoinType Type, long Amount)> Money,
    int CurrentHitPoints,
    int MaximumHitPoints,
    int ArmorClass,
    int Encumbrance,
    int Thac0,
    int Movement,
    string Damage,
    string? WeaponName,
    string? ArmorName)
{
    /// <summary>The colour of <see cref="Name"/> (viewchar.pas:153).</summary>
    public byte NameColor { get; init; } = 11;
}
