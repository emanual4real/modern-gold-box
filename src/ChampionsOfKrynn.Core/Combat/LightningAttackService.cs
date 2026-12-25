using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// magic.pas:1807-1826 LightningAttackAt.
/// </summary>
public sealed class LightningAttackService
{
    private readonly SavingThrowService saves;
    private readonly IRandom random;

    public LightningAttackService(IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        saves = new(random);
        this.random = random;
    }

    /// <summary>
    /// Lines 1815-1820: the bolt is blocked at a cell whose terrain index
    /// is above 0 with movement cost 255 on a 3D map
    /// (zone0^.view3dFlag = 1), unless it was blocked already; otherwise
    /// the flag is cleared. Lines 1821-1823: a creature covering the cell,
    /// other than <paramref name="excluded"/>, rolls a saving throw of
    /// <paramref name="saveType"/> and takes
    /// InflictNonWeaponDamage(tgt, damage, 2, saved) (fxengine.pas:974-1033)
    /// under the elementMask the handler set.
    /// </summary>
    /// <param name="caster">GDVars.curChar, the spell's caster.</param>
    /// <param name="spell">
    /// spellTbl[currentSpell], read by condition 6 (reflection's area, the
    /// minor globe's level).
    /// </param>
    /// <param name="multiTarget">
    /// GDVars.multiTarget, read by EffMirrorImage (effhndlr.pas:1006-1007):
    /// 1 inside LightningPath (magic.pas:1863) and for a spell whose
    /// SelectCombatTargets branch sets it (areas 8-14 and 15,
    /// cbtacts.pas:1196, 1209); 0 after the area 0-7 branches, which leave
    /// line 1128's clear, so Mirror Image can absorb Javelin of
    /// Lightning's first strike.
    /// </param>
    public LightningAttackResult AttackAt(
        CombatSession session,
        CombatantState caster,
        SpellDefinition spell,
        int x,
        int y,
        byte damage,
        int saveType,
        byte elementMask,
        CharacterId? excluded,
        bool previouslyBlocked,
        bool multiTarget)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(spell);
        var contents = session.GetArenaContents(x, y);
        var blocked =
            contents.TerrainId != 0 &&
            session.GetArenaMovementCost(x, y) == byte.MaxValue &&
            session.View3D &&
            !previouslyBlocked;
        var target = contents.Occupant is { } occupant &&
            occupant.Character.Identity.Id != excluded
                ? occupant
                : null;
        if (target is null)
        {
            return new(blocked, null, 0);
        }

        // Line 1823: RollSavingThrow(tgt, saveType, 0), then
        // InflictNonWeaponDamage. Its lines 980-988: condition 6 with
        // currentDamage = damage, then the save halves the damage
        // (saveReduction 2) or condition 20 runs.
        var saved = saves.Roll(
            target.Character,
            saveType,
            opposingCharacter: caster.Character).Saved;
        // The handlers draw the dice with RollDice, not RollDamageDice, so
        // GDVars.diceCount is whatever the last RollDamageDice left; only
        // EffRingFireRes reads it, and only for element bit 1, which no
        // lightning caller (masks $0C, $04, $24) sets.
        // EffReflectSpell (effhndlr.pas:1579-1597) replaces the creature
        // InflictNonWeaponDamage damages with the caster; its move of
        // targetX/targetY to the caster (lines 1585-1586) is reported as
        // Reflected for the handler to apply. Spell 51 (area 8) can never
        // be reflected; spell 60 (area 4) can.
        var engine = session.EffectsFor(random);
        using var casting = engine.Casting(caster, spell, elementMask, areaSpell: multiTarget);
        var (damaged, dealt) = engine.InflictNonWeaponDamage(target, damage, 2, saved);
        // Port guard: a target left out of play without damage is still
        // resolved.
        if (dealt == 0)
        {
            session.ResolveHitPointZeroEffects(damaged);
        }
 // Line 1824: BuildIconFacings(19) is presentation only.
        return new(
            blocked,
            damaged,
            dealt,
            saved,
            Reflected: !ReferenceEquals(damaged, target));
    }
}
