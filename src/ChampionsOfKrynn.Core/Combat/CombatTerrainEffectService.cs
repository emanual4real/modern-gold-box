using Krynn.Core.Characters;
using Krynn.Core.SavingThrows;
using ModernGoldBox.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Combat.Events;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatTerrainEffectService
{
    private readonly IRandom random;
    private readonly CombatAddEffectWithMessageService effectAdder;

    public CombatTerrainEffectService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
        effectAdder = new(random);
    }

    /// <summary>
    /// fxengine.pas:506-547 ConsiderTerrainEffects.
    /// </summary>
    /// <param name="currentSpell">
    /// GDVars.currentSpell, read by condition 9 when a cloud adds its
    /// effect: the spell being cast for SpellStinkingCloud's own call
    /// (magic.pas:971-972, 1512), otherwise null for 0, which CastSpell
    /// leaves after every spell (magic.pas:973).
    /// </param>
    /// <param name="currentCharacter">
    /// GDVars.curChar when the cloud save rolls: the mover, or the
    /// Stinking Cloud caster. Null when no save can roll.
    /// </param>
    /// <param name="usingItem">
    /// GDVars.usingItemFlag, read by GetCasterLevel (charhlp.pas:1516-1517)
    /// for the magic-resistance roll.
    /// </param>
    public CombatTerrainEffectResult Resolve(
        CombatSession session,
        CombatantState combatant,
        bool allowCloudEffect,
        CombatantState? currentCharacter = null,
        SpellId? currentSpell = null,
        bool usingItem = false)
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
        var inCloudkill = false;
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
            inCloudkill |= terrain == CombatTerrainKind.Cloudkill;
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
        CharacterId? effectRecipient = null;
        if (inCloud &&
            allowCloudEffect &&
            combatant.UndeadLevel == 0 &&
            !combatant.Character.HasEffect(
                KnownEffectIds.Helpless) &&
            !combatant.Character.HasEffect(
                KnownEffectIds.ImmuneParalysisPoison))
        {
            // fxengine.pas:521: the save reads curChar for effects
            // 8/9/45/46: the mover (combat.pas:490, combatai.pas:456) or
            // the cloud's caster (magic.pas:1512). The round-start call
            // (combat.pas:380) passes b = 0 and never reaches this save.
            savingThrow = session.EffectsFor(random).RollSave(
                combatant,
                0,
                0,
                currentCharacter);
            var effect = savingThrow.Saved
                ? KnownEffectIds.Coughing
                : KnownEffectIds.Helpless;
            // fxengine.pas:527 and 537: the duration argument is rolled
            // before AddEffectWithMessage runs.
            var duration = checked((ushort)(
                random.Next(1, 4) + 1));
            // fxengine.pas:523-526 and 533-536: the cloud's owner stands in
            // as curChar while the effect is added and its handler runs.
            var owner = cloudOwner is { } ownerId
                ? session.Combatants.FirstOrDefault(candidate =>
                    candidate.Character.Identity.Id == ownerId)
                : null;
            var recipient = effectAdder.Add(
                session,
                combatant,
                owner,
                effect,
                duration,
                savingThrow.Saved
                    ? "starts to cough"
                    : "chokes and gags from nausea",
                currentSpell,
                usingItem);
            if (recipient is not null)
            {
                appliedEffect = effect;
                effectRecipient = recipient.Character.Identity.Id;
            }
            // fxengine.pas:528-530 and 539-540: the handler runs when cr
            // holds the effect, whoever AddEffectWithMessage gave it to:
            // a reflected effect goes to curChar and runs no handler, and
            // a cough cr already had runs its handler even when this one
            // was stopped.
            // SOURCE DEFECT (fxengine.pas:528-530): the cough handler is
            // passed eff, left by the failed effect-99 search (nil), not
            // eff2. EffCoughing does not read its handler data, so
            // nothing depends on it.
            if (combatant.Character.HasEffect(effect))
            {
                // EffCoughing prints 'is coughing' itself
                // (effhndlr.pas:1023-1024).
                CombatEffectLifecycleService.ApplyAddition(
                    combatant,
                    effect);
                // DECIDED (user, 2026-12-24, EH-2): DKK's rule (fxengine.pas:543-548, DKK): a creature that starts to cough loses the
                // spell it was casting. CoK (528-530) leaves it to be cast.
                if (effect == KnownEffectIds.Coughing && combatant.SpellCast > 0)
                {
                    var engine = session.EffectsFor(random);
                    engine.Messages.SpellLost(combatant, engine.Texts.LostSpell);
                    engine.Host.RemoveSpell(combatant, combatant.SpellCast);
                    engine.Host.EndActions(combatant);
                }
            }
        }

        if (inCloudkill && combatant.IsInPlay)
        {
            ApplyCloudkill(session, combatant);
        }

        var damageRolled = 0;
        var damageApplied = 0;
        if (inAcidPool && combatant.IsInPlay)
        {
            // fxengine.pas:542-543: InflictNonWeaponDamage(cr, 1d6, 0,
            // False).
            // PORT DEFECT: the source words the damage with whatever
            // GDVars.elementMask the last writer left; the port uses mask 0, the value
            // cbtacts.pas:286, magic.pas:873 and fxengine.pas:1115 leave.
            var engine = session.EffectsFor(random);
            var hitPoints = combatant.HitPoints;
            engine.State.ElementMask = 0;
            damageRolled = engine.RollDamageDice(1, 6);
            engine.InflictNonWeaponDamage(combatant, (byte)damageRolled, 0, false);
            damageApplied = Math.Max(0, hitPoints - combatant.HitPoints);
        }

        return new(
            combatant.Character.Identity.Id,
            inCloud,
            inAcidPool,
            savingThrow,
            appliedEffect,
            damageRolled,
            damageApplied,
            cloudOwner,
            effectRecipient);
    }
    // DECIDED (user, 2026-12-24, MG-1): fxengine.pas (DKK) ConsiderTerrainEffects, the harmful cloud: levels 0 to 4 die,
    // 5 saves at -4 and 6 saves, 7 and above are unharmed. CoK (fxengine.pas:506-547) has no Cloud Kill.
    private void ApplyCloudkill(CombatSession session, CombatantState combatant)
    {
        var effects = session.EffectsFor(random);
        var dies = combatant.Character.Progression.HighestLevel switch
        {
            <= 4 => true,
            5 => !effects.RollSave(combatant, 0, -4, null).Saved,
            6 => !effects.RollSave(combatant, 0, 0, null).Saved,
            _ => false,
        };
        if (!dies)
        {
            return;
        }

        session.RecordEvent(new CombatCreatureMessageEvent(
            combatant.Character.Identity.Id,
            "is poisoned"));
        session.RecordEvent(new CombatPauseEvent());
        combatant.Character.AddEffect(new(KnownEffectIds.Poisoned, 0, 255, 0));
        session.KillCreature(combatant, CreatureStatus.Dead, "is killed");
    }

}
