using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>Synthetic creatures shared by the Phase 8 combat tests.</summary>
internal static class CombatSessionTestCreatures
{
    /// <summary>
    /// A creature that is not in the session, for a target that has left the fight or never was in it. (CoK's
    /// combatant used to hold its target as an id, and the tests named an id no creature had.)
    /// </summary>
    public static CombatantState Absent(int id) =>
        Create(id, CombatSide.Enemy, new(CombatPosition.MaximumX, CombatPosition.MaximumY));

    public static CombatantState Create(
        int id,
        CombatSide side,
        CombatPosition position,
        byte hitPoints = 10) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Creature {id}",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = hitPoints,
                MaximumHitPoints = hitPoints,
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    MovementBase = 12,
                },
            },
            side,
            position,
            side == CombatSide.Player);

    public sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
