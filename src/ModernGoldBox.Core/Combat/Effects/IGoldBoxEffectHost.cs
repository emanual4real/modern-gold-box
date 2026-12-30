using ModernGoldBox.Core.Combat;

namespace ModernGoldBox.Core.Combat.Effects;

/// <summary>The item FindDamagingWeapon returns.</summary>
/// <param name="Plus">Its magical plus.</param>
/// <param name="WeaponClass">The game's own byte for the kind of weapon; only that game's rules read it.</param>
public readonly record struct DamagingWeaponInfo(int Plus, byte WeaponClass);

/// <summary>What the handlers read of a row of the spell table.</summary>
/// <param name="Level">The spell's level.</param>
/// <param name="Targeting">How it is aimed (CoK <c>area</c>, DKK <c>targeting</c>).</param>
public readonly record struct EffectSpellInfo(int Level, byte Targeting);

/// <summary>What the handlers CoK and DKK share ask of the rest of the game, beyond what the engine itself asks.</summary>
public interface IGoldBoxEffectHost<TCreature> : IEffectHost<TCreature>
    where TCreature : CombatCreature, IGoldBoxEffectSubject
{
    /// <summary>CharHlp.RecalcStats.</summary>
    void RecalcStats(TCreature creature);

    /// <summary>The magical plus of the creature's readied weapon (equipped[0]^.plus); 0 with none.</summary>
    byte WeaponPlus(TCreature creature);

    /// <summary>
    /// EffHndlr.FindDamagingWeapon (CoK 1221-1232, DKK 1087-1099): the missile the readied weapon fires or throws, else the readied
    /// weapon; null with nothing readied (equipped[0] = nil), which is also how a caller tests for a readied weapon.
    /// </summary>
    DamagingWeaponInfo? FindDamagingWeapon(TCreature creature);

    /// <summary>
    /// Pathing.BuildTargetList(cell, range, any direction, ...) for the creature: everything in the arena a line reaches within the
    /// range, the creature itself first (GDVars.targetList[1]) and then the rest nearest first.
    /// </summary>
    IReadOnlyList<TCreature> BuildTargetList(TCreature seeker, byte range);

    /// <summary>FxEngine.RollSavingThrow(creature, saveType, modifier): a saving throw of the given type, true when made.</summary>
    bool RollSavingThrow(TCreature creature, byte saveType, byte modifier);

    /// <summary>CharHlp.CalcDistance(creature, target).</summary>
    byte Distance(TCreature creature, TCreature? target);

    /// <summary>
    /// Shows the flames of an immolating creature with their sound: CharHlp.ScatterCombatIcon(1, 24, fireballSound), the small burst
    /// about its cell.
    /// </summary>
    void ShowImmolation(TCreature creature);

    /// <summary>The spell's row; null for 0 or a number outside the table.</summary>
    EffectSpellInfo? Spell(byte spell);

    /// <summary>The creature carries the hammer of the Spiritual Hammer spell (item type 6, third name id 121).</summary>
    bool HasSpiritualHammer(TCreature creature);

    /// <summary>Takes away the creature's first such hammer.</summary>
    void RemoveSpiritualHammer(TCreature creature);

    /// <summary>Gives the creature the hammer (+1, effect 23, special $80); false when it already carries 16 items.</summary>
    bool GiveSpiritualHammer(TCreature creature);
}
