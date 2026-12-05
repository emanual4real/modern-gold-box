using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatSpellEffectApplicationService
{
    private readonly IRandom random;
    private readonly SavingThrowService savingThrows;

    public CombatSpellEffectApplicationService(IRandom random)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        savingThrows = new(random);
    }

    public IReadOnlyList<CombatSpellEffectApplication> Apply(
        CombatantState caster,
        SpellId spell,
        IReadOnlyList<CombatantState> targets,
        sbyte saveModifier = 0,
        sbyte mageRobeAdjustment = 0,
        string? targetMessage = null,
        bool usedItem = false)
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
            var forcedSave =
                spell.Value is 79 or 81 &&
                index == targets.Count - 1;
            var saved = forcedSave ||
                savingThrows.Roll(
                    target.Character,
                    definition.SaveType,
                    saveModifier,
                    caster.Character).Saved;
            if (target.Character.Identity.Race == Race.Monster &&
                spell.Value is 23 or 49)
            {
                saved = true;
            }

            var saveNegates = definition.SaveEffect != 0;
            var applied = definition.Effect != 0 &&
                !(saved && saveNegates);
            if (applied)
            {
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
                applied = condition.PendingEffect is not null;
            }
            var duration = MagicSpellRules.CalculateSpellDuration(
                caster.Character,
                definition,
                random,
                inCombat: true,
                mageRobeAdjustment,
                usedItem);
            var presentationEvents = new List<SpellPresentationEvent>();
            if (index < targets.Count - 1)
            {
                // magic.pas:1147-1153 draws the bolt to every target except
                // the final listed target, which is visited first.
                presentationEvents.Add(new(
                    SpellPresentationEventKind.ProjectileAnimation,
                    caster.Character.Identity.Id,
                    spell,
                    target.Character.Identity.Id,
                    Origin: caster.Position,
                    Destination: target.Position));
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

                target.Character.AddEffectWithLifecycle(new(
                    effect,
                    duration,
                    strength,
                    0));
            }

            if (!applied || targetMessage is not null)
            {
                presentationEvents.Add(new(
                    SpellPresentationEventKind.TargetMessage,
                    caster.Character.Identity.Id,
                    spell,
                    target.Character.Identity.Id,
                    Text: applied
                        ? $"{target.Character.Identity.Name} {targetMessage}"
                        : $"{target.Character.Identity.Name} is Unaffected"));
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
