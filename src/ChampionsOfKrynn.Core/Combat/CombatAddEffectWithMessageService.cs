using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// fxengine.pas:1035-1056 AddEffectWithMessage for handlers that add an
/// effect to a creature in combat without a spell cast: the terrain clouds
/// (fxengine.pas:527, 537) and EffDragonFear (effhndlr.pas:1613).
/// </summary>
public sealed class CombatAddEffectWithMessageService
{
    private readonly IRandom random;

    public CombatAddEffectWithMessageService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    /// <summary>
    /// fxengine.pas:1035-1055 AddEffectWithMessage(cr, effect, duration,
    /// strength, onRemove, saveNegates, saved, message): condition 9, then
    /// "is Unaffected" when
    /// the effect was stopped, else the timed copy is replaced, the effect
    /// added and the message shown with the effect flash.
    /// </summary>
    /// <returns>The creature given the effect, or null when it was
    /// stopped.</returns>
    /// <remarks>
    /// The saved argument never stops the effect: the clouds pass
    /// saveNegates 0 (fxengine.pas:527, 537) and EffDragonFear passes saved
    /// 0 (effhndlr.pas:1613).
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
    public CombatantState? Add(
        CombatSession session,
        CombatantState target,
        CombatantState? owner,
        EffectId effect,
        ushort duration,
        string message,
        SpellId? currentSpell,
        bool usingItem,
        byte strength = 255,
        byte onRemove = 0)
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
            strength,
            onRemove));
        // fxengine.pas:1050-1052: PrintNameStringAnim, then
        // ClearMessageWindow.
        session.RecordEvent(new CombatEffectMessageEvent(
            recipient.Character.Identity.Id,
            message));
        return recipient;
    }
}
