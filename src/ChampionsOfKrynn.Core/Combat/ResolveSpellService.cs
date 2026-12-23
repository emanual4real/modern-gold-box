using Krynn.Core.Moons;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class ResolveSpellService
{
    private readonly IRandom random;
    private readonly SavingThrowService savingThrows;
    private readonly CombatIncomingDamageEffectService incomingDamage;
    private readonly CombatSession? session;
    private readonly Func<
        CombatantState,
        CombatantState,
        bool>? attackRoll;

    public ResolveSpellService(
        IRandom random,
        Func<CombatantState, CombatantState, bool>? attackRoll = null,
        CombatSession? session = null)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
        this.attackRoll = attackRoll;
        this.session = session;
        incomingDamage = new(random);
        savingThrows = new(random);
    }

    public ResolveSpellResult Resolve(
        CombatantState caster,
        SpellId spell,
        IReadOnlyList<CombatantState?> targets,
        byte effectStrength = 0,
        bool onRemove = false,
        byte damage = 0,
        byte elementMask = 0,
        string? targetMessage = null,
        bool usedItem = false,
        IRobeMoonSource? moon = null,
        byte diceCount = 0,
        bool? multiTarget = null,
        bool callHandlerOnAdd = true)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(targets);
        var definition = KnownSpellDefinitions.Find(spell) ??
            throw new ArgumentOutOfRangeException(
                nameof(spell),
                $"Spell {spell.ChampionsNumber} has no source definition.");
        var activeElementMask = damage == 0 ? (byte)0 : elementMask;
        if (targets.Count == 0)
        {
            return new(activeElementMask, []);
        }

        var strength = effectStrength == 0
            ? checked((byte)CasterLevelRules.Calculate(
                caster.Character,
                definition,
                moon ?? session?.RobeMoon,
                usedItem))
            : effectStrength;
        var effect = new EffectId(definition.Effect);
        var applications = new List<ResolveSpellApplication>();
        var remainingDamage = damage;
        foreach (var target in targets)
        {
            if (target is null)
            {
                continue;
            }

            var saved = definition.SaveEffect != 0 &&
                savingThrows.Roll(
                    target.Character,
                    definition.SaveType,
                    opposingCharacter: caster.Character,
                    element: ToDamageElement(activeElementMask)).Saved;
            var attackHit = true;
            if (definition.RangeBase == 255)
            {
                attackHit = attackRoll?.Invoke(caster, target) ??
                    throw new InvalidOperationException(
                        "A fixed-range-255 spell requires an attack-roll service.");
                if (!attackHit)
                {
                    remainingDamage = 0;
                    saved = true;
                }
            }

            var casterLevel = CasterLevelRules.Calculate(
                caster.Character,
                definition,
                moon ?? session?.RobeMoon,
                usedItem);
            // magic.pas:866-867: InflictNonWeaponDamage, and with it
            // condition 6 (fxengine.pas:978-986: magic resistance,
            // reflection, effect 59 and the rest), runs only when damage
            // is above 0. An effect-only ResolveSpell, or one whose attack
            // roll missed (line 864), goes straight to AddEffectWithMessage
            // and its condition 9.
            var incoming = remainingDamage == 0
                ? new CombatIncomingDamageResult(
                    target,
                    0,
                    definition.Effect == EffectKind.None ? null : effect)
                : incomingDamage.Apply(
                    target,
                    caster,
                    definition,
                    remainingDamage,
                    diceCount,
                    activeElementMask,
                    definition.Effect == EffectKind.None
                        ? null
                        : effect,
                    casterLevel,
                    saved,
                    multiTarget ?? targets.Count > 1,
                    session);
            var resolvedTarget = incoming.Target;
            var pendingEffect = incoming.PendingEffect;
            if (pendingEffect is not null)
            {
                var application =
                    new CombatEffectApplicationConditionService(
                        random).Apply(
                            resolvedTarget,
                            caster,
                            definition,
                            pendingEffect.Value,
                            casterLevel,
                            ToDamageElement(activeElementMask),
                            session);
                resolvedTarget = application.Target;
                pendingEffect = application.PendingEffect;
            }
            var damageAfterEffects = incoming.Damage;
            var reducedDamage = saved
                ? definition.SaveEffect switch
                {
                    1 => 0,
                    2 => damageAfterEffects / 2,
                    _ => damageAfterEffects,
                }
                : damageAfterEffects;
            // magic.pas:869-870: InflictNonWeaponDamage, which in a session
            // records the damage, lost-spell and down events in order.
            var appliedDamage = remainingDamage == 0
                ? 0
                : session is null
                    ? CombatDamageService.Apply(
                        resolvedTarget,
                        reducedDamage).Applied
                    : CombatNonWeaponDamageService.Inflict(
                        session,
                        resolvedTarget,
                        reducedDamage,
                        activeElementMask)?.Applied ?? 0;
            if (session is not null &&
                (remainingDamage == 0 || reducedDamage == 0))
            {
                // Port guard kept from before the events: a target left
                // out of play by the effects above is still resolved.
                session.ResolveHitPointZeroEffects(resolvedTarget);
            }
            var duration = definition.Effect == EffectKind.None
                ? (ushort)0
                : MagicSpellRules.CalculateSpellDuration(
                    caster.Character,
                    definition,
                    random,
                    inCombat: true,
                    moon ?? session?.RobeMoon,
                    usedItem);
            var effectApplied = pendingEffect is not null &&
                !(saved && definition.SaveEffect != 0);
            var events = new List<SpellPresentationEvent>();
            if (effectApplied)
            {
                // fxengine.pas:1046-1048 (AddEffectWithMessage).
                resolvedTarget.Character.RemoveFirstCopyIfTimed(effect);

                var added = new ActiveEffect(
                    effect,
                    duration,
                    strength,
                    onRemove ? (byte)1 : (byte)0);
                // fxengine.pas:637-655 AddEffect runs no handler. A caller
                // that runs it itself afterwards, as SpellCharmPerson does
                // (magic.pas:1247-1248), passes callHandlerOnAdd false.
                if (callHandlerOnAdd)
                {
                    resolvedTarget.Character.AddEffectWithLifecycle(added);
                }
                else
                {
                    resolvedTarget.Character.AddEffect(added);
                }
            }

            if (definition.Effect != EffectKind.None &&
                (!effectApplied || targetMessage is not null))
            {
                var message = new SpellPresentationEvent(
                    SpellPresentationEventKind.TargetMessage,
                    caster.Character.Identity.Id,
                    spell,
                    resolvedTarget.Character.Identity.Id,
                    Text: effectApplied
                        ? $"{resolvedTarget.Character.Identity.Name} {targetMessage}"
                        : $"{resolvedTarget.Character.Identity.Name} is Unaffected",
                    // fxengine.pas:1045-1052 AddEffectWithMessage: a taken
                    // effect's message goes through PrintNameStringAnim
                    // (the effect flash); "is Unaffected" through
                    // PrintCreatureMessage.
                    EffectAnimation: effectApplied);
                events.Add(message);
                session?.RecordEvent(effectApplied
                    ? new CombatSpellPresentationEvent(message)
                    // Line 1045: PrintCreatureMessage(cr, 'is Unaffected',
                    // 10, True) pauses and clears.
                    : new CombatCreatureMessageEvent(
                        resolvedTarget.Character.Identity.Id,
                        "is Unaffected",
                        Pause: true));
            }

            applications.Add(new(
                resolvedTarget,
                saved,
                attackHit,
                appliedDamage,
                effectApplied,
                effect,
                duration,
                strength,
                events));
        }

        return new(0, applications);
    }

    private static DamageElement ToDamageElement(byte elementMask) =>
        (elementMask & 0x02) != 0
            ? DamageElement.Cold
            : (elementMask & 0x01) != 0
                ? DamageElement.Fire
                : DamageElement.None;
}
