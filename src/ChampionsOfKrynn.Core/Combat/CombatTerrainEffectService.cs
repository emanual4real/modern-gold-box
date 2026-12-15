using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Combat.Events;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatTerrainEffectService
{
    private readonly IRandom random;
    private readonly SavingThrowService savingThrows;

    public CombatTerrainEffectService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
        savingThrows = new(random);
    }

    public CombatTerrainEffectResult Resolve(
        CombatSession session,
        CombatantState combatant,
        bool allowCloudEffect)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(combatant);
        if (!combatant.IsInPlay)
        {
            return new(
                combatant.Character.Identity.Id,
                false,
                false);
        }

        var inCloud = false;
        var inAcidPool = false;
        CharacterId? cloudOwner = null;
        foreach (var tile in GridIconFootprint.GetTiles(
                     new(
                         combatant.Position.X,
                         combatant.Position.Y),
                     (byte)(combatant.Character.Appearance.IconDimensions & 0x07)))
        {
            var terrain = session.Terrain.GetTerrain(
                new(tile.X, tile.Y));
            if (terrain == CombatTerrainKind.StinkingCloud)
            {
                inCloud = true;
                cloudOwner ??= session.Terrain.FindCloudOwner(
                    new(tile.X, tile.Y));
            }
            inAcidPool |= terrain == CombatTerrainKind.AcidPool;
        }
        if (inCloud && cloudOwner is null)
        {
            cloudOwner = session.Combatants
                .FirstOrDefault(candidate =>
                    candidate.IsPartyMember)
                ?.Character.Identity.Id;
        }

        SavingThrowResult? savingThrow = null;
        EffectId? appliedEffect = null;
        if (inCloud &&
            allowCloudEffect &&
            combatant.UndeadLevel == 0 &&
            !combatant.Character.HasEffect(
                KnownEffectIds.Helpless) &&
            !combatant.Character.HasEffect(
                KnownEffectIds.ImmuneParalysisPoison))
        {
            savingThrow = savingThrows.Roll(
                combatant.Character,
                0);
            appliedEffect = savingThrow.Saved
                ? KnownEffectIds.Coughing
                : KnownEffectIds.Helpless;
            var duration = checked((ushort)(
                random.Next(1, 4) + 1));
            // fxengine.pas:524-526 and 532-534: AddEffectWithMessage
            // (fxengine.pas:1035-1053) replaces a timed effect of the id,
            // adds the new one, then PrintNameStringAnim and
            // ClearMessageWindow.
            // Unimplemented: AddEffectWithMessage's condition 9 and its
            // "is Unaffected" path (fxengine.pas:1042-1044).
            ReplacePositiveDuration(
                combatant,
                appliedEffect.Value,
                duration);
            session.RecordEvent(new CombatEffectMessageEvent(
                combatant.Character.Identity.Id,
                savingThrow.Saved
                    ? "starts to cough"
                    : "chokes and gags from nausea"));
            // fxengine.pas:528-529 and 535-536: then the effect's handler.
            // EffCoughing (effhndlr.pas:1021-1024) prints 'is coughing'
            // (pause) while the creature may still use items.
            if (appliedEffect == KnownEffectIds.Coughing &&
                combatant.ItemUseAllowed)
            {
                session.RecordEvent(new CombatCreatureMessageEvent(
                    combatant.Character.Identity.Id,
                    "is coughing",
                    Pause: true));
            }
            CombatEffectLifecycleService.ApplyAddition(
                combatant,
                appliedEffect.Value);
        }

        var damageRolled = 0;
        var damageApplied = 0;
        if (inAcidPool)
        {
            damageRolled = random.Next(1, 6);
            // fxengine.pas:542-543: InflictNonWeaponDamage(cr, 1d6, 0,
            // False).
            // Unimplemented: conditions 6 and 20 on the creature before the damage
            // (fxengine.pas:978-986).
            // PORT DEFECT: the source words the damage with whatever
            // GDVars.elementMask the last writer left; the port uses mask 0, the value
            // cbtacts.pas:286, magic.pas:873 and fxengine.pas:1115 leave.
            damageApplied = CombatNonWeaponDamageService.Inflict(
                session,
                combatant,
                damageRolled,
                elementMask: 0)?.Applied ?? 0;
        }

        return new(
            combatant.Character.Identity.Id,
            inCloud,
            inAcidPool,
            savingThrow,
            appliedEffect,
            damageRolled,
            damageApplied,
            cloudOwner);
    }

    private static void ReplacePositiveDuration(
        CombatantState combatant,
        EffectId effect,
        ushort duration)
    {
        var existing = combatant.Character.Effects
            .FirstOrDefault(candidate =>
                candidate.Id == effect &&
                candidate.Duration > 0);
        if (existing is not null)
        {
            combatant.Character.RemoveEffect(
                effect,
                existing);
        }

        var node = new ActiveEffect(
            effect,
            duration,
            255,
            0);
        combatant.Character.AddEffect(node);
    }
}
