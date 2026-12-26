using ModernGoldBox.Core.Combat;
namespace ChampionsOfKrynn.Core.Characters;

internal static class NoncombatHitPointRestoration
{
    /// <summary>The shared RestoreHitPoints rule outside a fight.</summary>
    public static bool Restore(Character character, int hitPoints, bool onlyWhenHurt = false) =>
        HitPointRestoration.Restore(character, unchecked((byte)hitPoints), onlyWhenHurt, inCombat: false);
}
