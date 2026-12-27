using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
namespace ChampionsOfKrynn.Core.Characters;

public sealed record CharacterModificationSnapshot(
    AbilityScore[] Abilities,
    byte ExceptionalStrength,
    byte MaximumHitPoints,
    string Name);
