using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

/// <summary>
/// magic.pas:1137-1168 ApplyEffectToTargets: the current spell's
/// spellTbl effect, at caster-level strength and onRemove 0, on each target
/// from the last to the first, through AddEffectWithMessage
/// (fxengine.pas:1035-1055).
/// </summary>
public sealed class CombatSpellEffectApplicationService
{
    private readonly IRandom random;
    private readonly SavingThrowService savingThrows;
    private readonly CombatSession? session;

    /// <param name="random">The shared random source.</param>
    /// <param name="session">
    /// When given, each target's bolt and message is recorded in the
    /// session's ordered events, as ResolveSpellService does.
    /// </param>
    public CombatSpellEffectApplicationService(
        IRandom random,
        CombatSession? session = null)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        savingThrows = new(random);
        this.session = session;
    }

    public IReadOnlyList<CombatSpellEffectApplication> Apply(
        CombatantState caster,
        SpellId spell,
        IReadOnlyList<CombatantState> targets,
        sbyte saveModifier = 0,
        sbyte mageRobeAdjustment = 0,
        string? targetMessage = null,
        bool usedItem = false,
        bool callHandlerOnAdd = true)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(targets);
        var definition = KnownSpellDefinitions.All.FirstOrDefault(candidate =>
            candidate.Id == spell) ??
            throw new ArgumentException(
                $"Spell {spell.Value} has no source definition.",
                nameof(spell));
        var effect = new EffectId(definition.Effect);
        var strength = checked((byte)CasterLevelRules.Calculate(
            caster.Character,
            definition,
            mageRobeAdjustment,
            usedItem));
        var applications = new List<CombatSpellEffectApplication>();
        for (var index = targets.Count - 1; index >= 0; index--)
        {
            var target = targets[index] ??
                throw new ArgumentException(
                    "Spell targets cannot contain null entries.",
                    nameof(targets));
            var presentationEvents = new List<SpellPresentationEvent>();
            if (index < targets.Count - 1)
            {
                // magic.pas:1147-1153 draws the bolt to every target except
                // the final listed target, which is visited first, before
                // the save.
                var bolt = new SpellPresentationEvent(
                    SpellPresentationEventKind.ProjectileAnimation,
                    caster.Character.Identity.Id,
                    spell,
                    target.Character.Identity.Id,
                    Origin: caster.Position,
                    Destination: target.Position);
                presentationEvents.Add(bolt);
                session?.RecordEvent(new CombatSpellPresentationEvent(bolt));
            }
            var forcedSave =
                spell.Value is 79 or 81 &&
                index == targets.Count - 1;
            var saved = forcedSave ||
                savingThrows.Roll(
                    target.Character,
                    definition.SaveType,
                    saveModifier,
                    caster.Character).Saved;
            // magic.pas:1160-1162: the target's race, before any
            // reflection in AddEffectWithMessage.
            if (target.Character.Identity.Race == Race.Monster &&
                spell.Value is 23 or 49)
            {
                saved = true;
            }

            // magic.pas:1155-1159: the forced save of spells 79 and 81
            // always negates; otherwise spellTbl's saveEffect decides.
            var saveNegates = forcedSave || definition.SaveEffect != 0;
            // magic.pas:1163-1166: CalcSpellDuration is an argument of
            // AddEffectWithMessage, so it is drawn before condition 9.
            var duration = MagicSpellRules.CalculateSpellDuration(
                caster.Character,
                definition,
                random,
                inCombat: true,
                mageRobeAdjustment,
                usedItem);
            var applied = false;
            if (definition.Effect != 0)
            {
                // fxengine.pas:1042-1044: condition 9 (magic resistance,
                // reflection, immunities, Minor Globe) runs before the
                // saved test, so a saved target still draws its rolls.
                var condition =
                    new CombatEffectApplicationConditionService(
                        random).Apply(
                            target,
                            caster,
                            definition,
                            effect,
                            strength,
                            DamageElement.None);
                target = condition.Target;
                applied = condition.PendingEffect is not null &&
                    !(saved && saveNegates);
            }
            if (applied)
            {
                var existing = target.Character.Effects.FirstOrDefault(
                    candidate =>
                        candidate.Id == effect &&
                        candidate.Duration > 0);
                if (existing is not null)
                {
                    target.Character.RemoveEffect(effect, existing);
                }

                var added = new ActiveEffect(effect, duration, strength, 0);
                // fxengine.pas:637-655 AddEffect runs no handler. A caller
                // that runs it itself afterwards, as SpellCharmMonsters
                // does (magic.pas:2104-2106), passes callHandlerOnAdd
                // false.
                if (callHandlerOnAdd)
                {
                    target.Character.AddEffectWithLifecycle(added);
                }
                else
                {
                    target.Character.AddEffect(added);
                }
            }

            if (!applied || targetMessage is not null)
            {
                var message = new SpellPresentationEvent(
                    SpellPresentationEventKind.TargetMessage,
                    caster.Character.Identity.Id,
                    spell,
                    target.Character.Identity.Id,
                    Text: applied
                        ? $"{target.Character.Identity.Name} {targetMessage}"
                        : $"{target.Character.Identity.Name} is Unaffected",
                    // fxengine.pas:1045-1052: a taken effect's message goes
                    // through PrintNameStringAnim (the effect flash); "is
                    // Unaffected" through PrintCreatureMessage.
                    EffectAnimation: applied);
                presentationEvents.Add(message);
                session?.RecordEvent(applied
                    ? new CombatSpellPresentationEvent(message)
                    // Line 1045: PrintCreatureMessage(cr, 'is Unaffected',
                    // 10, True) pauses and clears.
                    : new CombatCreatureMessageEvent(
                        target.Character.Identity.Id,
                        "is Unaffected",
                        Pause: true));
            }

            applications.Add(new(
                target,
                applied,
                saved,
                effect,
                duration,
                strength,
                presentationEvents));
        }

        return applications;
    }
}
