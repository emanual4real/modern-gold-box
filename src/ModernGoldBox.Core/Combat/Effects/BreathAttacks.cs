namespace ModernGoldBox.Core.Combat.Effects;

/// <summary>A monster's breath weapon: one row of a game's table.</summary>
/// <param name="ElementMask">GDVars.elementMask while it strikes.</param>
/// <param name="Width">CollectConeTargets' ray count: 1, 3, or 255 for an area at the end.</param>
/// <param name="Reach">The cone's length in cells.</param>
/// <param name="Uses">The breaths it has in a fight.</param>
/// <param name="AimSpell">The spell id whose targeting picks the cell aimed at.</param>
/// <param name="Text">What the breather is said to do.</param>
/// <param name="SparesAllies">It is not breathed when a creature of the breather's own side is in the cone.</param>
public sealed record BreathAttack(
    byte ElementMask, byte Width, byte Reach, byte Uses, byte AimSpell, string Text, bool SparesAllies = true);

/// <summary>What <see cref="BreathAttacks"/> asks of a game.</summary>
public interface IBreathHost<TCreature>
    where TCreature : class
{
    /// <summary>castTargetMenu(aimSpell) for a monster: picks the cell aimed at; false when there is none.</summary>
    bool Aim(TCreature breather, byte aimSpell);

    /// <summary>CollectConeTargets from the breather toward the cell aimed at.</summary>
    IReadOnlyList<TCreature> Cone(TCreature breather, byte width, byte reach);

    bool IsOwnSide(TCreature breather, TCreature target);

    /// <summary>The message, and whatever the game shows with it, before anyone is struck.</summary>
    void Announce(TCreature breather, string text, TCreature first);

    /// <summary>A save (type 3) halves the breather's maximum hit points of damage.</summary>
    void Strike(TCreature breather, TCreature target, byte elementMask);

    void EndActions(TCreature breather);
}

/// <summary>
/// The cone breaths of both games (decision MG-14, user, 2026-12-24): magic.pas EffDragonBreath, EffBreatheAcid and
/// EffBreathePoison (CoK), EffDragonBreath (DKK, 2710-).
/// </summary>
public static class BreathAttacks
{
    /// <summary>Breathes if a cell can be aimed at and the cone holds someone it may strike; true when it did.</summary>
    public static bool Breathe<TCreature>(IBreathHost<TCreature> host, TCreature breather, BreathAttack breath)
        where TCreature : class
    {
        ArgumentNullException.ThrowIfNull(host);
        ArgumentNullException.ThrowIfNull(breather);
        ArgumentNullException.ThrowIfNull(breath);
        if (!host.Aim(breather, breath.AimSpell))
        {
            return false;
        }

        var targets = host.Cone(breather, breath.Width, breath.Reach);
        if (targets.Count == 0 || breath.SparesAllies && targets.Any(target => host.IsOwnSide(breather, target)))
        {
            return false;
        }

        host.Announce(breather, breath.Text, targets[0]);
        foreach (var target in targets)
        {
            host.Strike(breather, target, breath.ElementMask);
        }

        host.EndActions(breather);
        return true;
    }
}
