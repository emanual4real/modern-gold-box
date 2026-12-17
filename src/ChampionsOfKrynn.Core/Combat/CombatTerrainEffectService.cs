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
        Character? currentCharacter = null,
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
            savingThrow = savingThrows.Roll(
                combatant.Character,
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
            var recipient = AddEffectWithMessage(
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
                if (effect == KnownEffectIds.Coughing &&
                    combatant.ItemUseAllowed)
                {
                    // effhndlr.pas:1023-1024 EffCoughing.
                    session.RecordEvent(new CombatCreatureMessageEvent(
                        combatant.Character.Identity.Id,
                        "is coughing",
                        Pause: true));
                }
                CombatEffectLifecycleService.ApplyAddition(
                    combatant,
                    effect);
            }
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
            cloudOwner,
            effectRecipient);
    }

    /// <summary>
    /// fxengine.pas:1035-1055 AddEffectWithMessage(cr, effect, duration,
    /// 255, 0, 0, saved, message): condition 9, then "is Unaffected" when
    /// the effect was stopped, else the timed copy is replaced, the effect
    /// added and the message shown with the effect flash.
    /// </summary>
    /// <returns>The creature given the effect, or null when it was
    /// stopped.</returns>
    /// <remarks>
    /// saveNegates is 0 (fxengine.pas:527, 537), so the saved argument
    /// never stops the effect.
    /// SOURCE DEFECT (effhndlr.pas:1582-1583, charhlp.pas:1468-1516): with
    /// currentSpell 0, EffReflectSpell reads spellTbl[0].area and
    /// CheckSpellResistance's GetCasterLevel reads spellTbl[0].castClass,
    /// both outside spellTbl[1..107] (gdconsts.pas:605). C# requires a
    /// defined value, so the port reads a zeroed record: area 0 (a d10
    /// roll of 1 reflects) and castClass 0.
    /// PORT DEFECT (fxengine.pas:355-357, effhndlr.pas:1941-1944): the
    /// source's magic-resistance roll is skipped when the global
    /// currentDamage is not 0 and elementMask has no bit $08, and Immune
    /// Cold reads elementMask; ConsiderTerrainEffects sets neither, so
    /// both keep whatever the last attack or spell left. The port keeps
    /// no currentDamage and uses elementMask 0, so it always rolls and
    /// Immune Cold never stops the effect.
    /// PORT DEFECT (charhlp.pas:1503-1507): GetCasterLevel's mage-robe
    /// adjustment is taken as 0, as CombatSpellEffectDispatcher takes it
    /// for Stinking Cloud itself.
    /// Unimplemented: effect 71's 'reflects the spell' message, its icon
    /// flight and its rewrite of spellTargets (effhndlr.pas:1584-1592); the
    /// shared condition 9 port records none of them.
    /// </remarks>
    private CombatantState? AddEffectWithMessage(
        CombatSession session,
        CombatantState target,
        CombatantState? owner,
        EffectId effect,
        ushort duration,
        string message,
        SpellId? currentSpell,
        bool usingItem)
    {
        // PORT DEFECT (fxengine.pas:524-526): a cloud cell with no node
        // gives FindCreatureAtCell no owner, and curChar is then read
        // through. The port's owner falls back to the first party member
        // (Resolve), and with none to the creature itself.
        var standIn = owner ?? target;
        var spell = currentSpell is { Value: > 0 } id
            ? KnownSpellDefinitions.All.Single(candidate =>
                candidate.Id == id)
            : new SpellDefinition(new(0), 0);
        // fxengine.pas:1041-1042: currentEffectId := effId, then
        // condition 9 on cr, which reflection may change to curChar.
        var condition = new CombatEffectApplicationConditionService(random)
            .Apply(
                target,
                standIn,
                spell,
                effect,
                CasterLevelRules.Calculate(
                    standIn.Character,
                    spell,
                    usedItem: usingItem),
                DamageElement.None);
        var recipient = condition.Target;
        if (condition.PendingEffect is null)
        {
            // fxengine.pas:1043-1044.
            session.RecordEvent(new CombatCreatureMessageEvent(
                recipient.Character.Identity.Id,
                "is Unaffected",
                Pause: true));
            return null;
        }

        // fxengine.pas:1046-1048.
        recipient.Character.RemoveFirstCopyIfTimed(effect);
        // fxengine.pas:1049: AddEffect runs no handler.
        recipient.Character.AddEffect(new ActiveEffect(
            effect,
            duration,
            255,
            0));
        // fxengine.pas:1050-1052: PrintNameStringAnim, then
        // ClearMessageWindow.
        session.RecordEvent(new CombatEffectMessageEvent(
            recipient.Character.Identity.Id,
            message));
        return recipient;
    }
}
