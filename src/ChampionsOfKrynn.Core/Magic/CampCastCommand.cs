using Krynn.Core.Magic;
using Krynn.Core.Moons;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Magic;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class CampCastCommand
{
    private readonly IRandom random;
    private readonly Action<Character>? statsRecalculation;
    private readonly IRobeMoonSource? moon;
    private readonly ItemUseService? itemUse;

    public CampCastCommand(
        IRandom random,
        ItemUseService? itemUse = null,
        EquipmentRecalculationService? statsRecalculation = null,
        IRobeMoonSource? moon = null)
    {
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        this.itemUse = itemUse;
        this.moon = moon;
        this.statsRecalculation = statsRecalculation is null
            ? null
            : character => statsRecalculation.Recalculate(character);
    }

    /// <summary>Whether a spell has a handler outside a fight.</summary>
    public bool Supports(SpellId spell) => CampEffects.Handles((byte)spell.Kind, random);

    /// <summary>
    /// magic.pas:933-941 CastSpell: a caster under effect 74 miscasts half the time, before a target is picked; the spell is kept.
    /// </summary>
    public bool RollsMiscast(Character caster) =>
        caster.HasEffect(KnownEffectIds.RandomDispelMagic) && random.Next(1, 2) == 1;

    public CampCastResult Execute(Character caster, Character target, SpellId spell)
    {
        ArgumentNullException.ThrowIfNull(target);
        return Execute(
            caster,
            [target],
            spell,
            SpellCastSource.Memorized);
    }

    public CampCastResult Execute(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell,
        SpellCastSource? source = null,
        CampCastDecision? decision = null)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(targets);
        if (targets.Count == 0)
        {
            return CampCastResult.Failure(spell, "The spell target selection was canceled.");
        }

        source ??= SpellCastSource.Memorized;
        decision ??= new();
        if (!decision.CampMenuChecked)
        {
            var policy = SpellActivityPolicy.Check(caster, SpellActivity.Cast);
            if (!policy.Allowed)
            {
                return CampCastResult.Failure(spell, policy.FailureReason!);
            }
        }

        var sourceFailure = ValidateSource(
            caster,
            source,
            spell,
            decision.ScrollReadChecked,
            out var scrollReadFailed);
        if (sourceFailure is not null)
        {
            // viewchar.pas:803-804 UseItem: a failed scroll read prints
            // "oops!" and casts nothing; the result flags it so the
            // presentation can show that message.
            return CampCastResult.Failure(spell, sourceFailure) with
            {
                ScrollReadFailed = scrollReadFailed,
            };
        }

        var definition = KnownSpellDefinitions.Find(spell);
        if (definition is null)
        {
            return CampCastResult.Failure(
                spell,
                "That spell has no source definition.");
        }

        if (source.Kind == SpellCastSourceKind.Memorized &&
            !decision.CampMenuChecked &&
            !MagicSpellRules.ClassCanCastSpell(
                caster,
                spell,
                inCombat: false))
        {
            return CampCastResult.Failure(
                spell,
                "This character cannot cast that spell outside combat.");
        }

        if (definition.Targeting == 0)
        {
            if (source.Kind == SpellCastSourceKind.Memorized &&
                decision.LoseCombatOnlySpell)
            {
                ConsumeSource(caster, source, spell);
            }
            else if (source.Kind == SpellCastSourceKind.Item &&
                     decision.AcceptCombatOnlyItem)
            {
                // magic.pas:926-928: Yes to "Use it?" sets sel (UseItem's
                // done) True without dispatching the spell, so UseItem
                // still spends the item (viewchar.pas:812-820).
                // SOURCE DEFECT: the charge or scroll spell is lost with
                // no effect.
                ConsumeSource(caster, source, spell);
                return new(
                    false,
                    spell,
                    FailureReason:
                        "That item can only be used in combat.",
                    CombatOnlyItemAccepted: true);
            }

            return CampCastResult.Failure(
                spell,
                "That spell can't be cast outside combat.");
        }

        if (definition.Targeting == 1 &&
            (targets.Count != 1 || !ReferenceEquals(caster, targets[0])))
        {
            return CampCastResult.Failure(
                spell,
                "That spell targets the caster.");
        }

        if (definition.Targeting == 2 && targets.Count != 1)
        {
            return CampCastResult.Failure(
                spell,
                "That spell targets one party member.");
        }

        if (definition.Targeting is not (1 or 2 or 4))
        {
            return CampCastResult.Failure(
                spell,
                "That spell has an unsupported noncombat targeting mode.");
        }

        if (!Supports(spell))
        {
            return CampCastResult.Failure(
                spell,
                "That spell's noncombat handler is not implemented.");
        }

        if (!decision.MiscastChecked && RollsMiscast(caster))
        {
            return CampCastResult.Failure(spell, "The spell miscasts.")
                .WithPresentationEvents(
                    CastMessage(caster, spell, "miscasts"));
        }

        while (caster.RemoveEffect(KnownEffectIds.Invisibility))
        {
        }

        if (spell.ChampionsNumber == 85 &&
            decision.FireShieldHot is null &&
            !decision.AbortFireShield &&
            caster.Runtime.QuickFight == 0)
        {
            return CampCastResult.Failure(
                spell,
                "Fire Shield requires a hot or cold flame choice.");
        }

        if (!ConsumeSource(caster, source, spell))
        {
            throw new InvalidOperationException("The selected memorized spell could not be consumed.");
        }

        var result = spell.ChampionsNumber == 85 && decision.AbortFireShield
            ? new CampCastResult(true, spell)
            : Cast(caster, targets, spell, source, decision);
        // magic.pas:943-944: the "casts" message needs ai <> 0 and a
        // memorized spell (usingItemFlag 0).
        return source.Kind == SpellCastSourceKind.Memorized &&
               decision.AnnounceCast
            ? result.WithPresentationEvents(
                CastMessage(caster, spell, "casts"))
            : result;
    }

    // magic.pas:CastSpell runs the spell's handler on the same casting core as a fight (ChampionsCampCaster).
    // DECIDED (user, 2026-12-26): camp spells read as they do in a fight and in DKK: "is uncursed", "is fire-resistant",
    // "is hasted" (also Potion of Speed), "is unaffected" (CoK magic.pas:1714, 1367, 1795, 1936 and fxengine.pas:1035-1056 differ),
    // and Strength gives Knights and Rangers 1d8 (magic.pas:1515-1554, CoK, leaves their die unset). A cold Fire Shield says
    // "is protected" and Turn Invisible "is invisible" (CoK magic.pas:2171-2200 and 2288-2291 print nothing).
    // DECIDED (user, 2026-12-24, MG-1): Cure Critical Wounds and Raise Dead are DKK's (magic.pas:2227-2284, DKK); CoK
    // magic.pas:2052-2070 are empty.
    private CampCastResult Cast(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell,
        SpellCastSource source,
        CampCastDecision decision)
    {
        var target = targets[0];
        var hitPoints = target.CurrentHitPoints;
        var effects = target.Effects.ToArray();
        var equipped = target.Inventory.Count(item => item.Equipped);
        var up = target.InPlay;
        var messages = CampEffects.Cast(
            caster,
            targets,
            (byte)spell.Kind,
            source.Kind == SpellCastSourceKind.Item,
            decision.FireShieldHot is { } hot ? (hot ? 0 : 1) : null,
            random,
            statsRecalculation,
            moon);
        return new CampCastResult(true, spell)
        {
            HealingApplied = Math.Max(0, target.CurrentHitPoints - hitPoints),
            EffectsRemoved = effects.Count(effect => !target.Effects.Any(kept => ReferenceEquals(kept, effect))),
            ItemsUnequipped = equipped - target.Inventory.Count(item => item.Equipped),
            TargetRestored = !up && target.InPlay,
        }.WithPresentationEvents(
            messages
                .Where(message => message.Kind == CreatureMessageKind.Creature && message.Text.Length != 0)
                .Select(message =>
                {
                    var named = targets.FirstOrDefault(member => member.Identity.Id == message.Character) ?? caster;
                    return new SpellPresentationEvent(
                        SpellPresentationEventKind.TargetMessage,
                        caster.Identity.Id,
                        spell,
                        named.Identity.Id,
                        Text: $"{named.Identity.Name} {message.Text}");
                })
                .ToArray());
    }

    private string? ValidateSource(
        Character caster,
        SpellCastSource source,
        SpellId spell,
        bool scrollReadChecked,
        out bool scrollReadFailed)
    {
        scrollReadFailed = false;
        if (source.Kind == SpellCastSourceKind.Memorized)
        {
            return caster.Spells.Memorized.Any(slot =>
                slot is { Pending: false } && slot.Spell == spell)
                    ? null
                    : "That spell is not currently memorized.";
        }

        if (source.Item is not { } item)
        {
            return "The item spell source has no item.";
        }

        if (!caster.Inventory.Contains(item))
        {
            return "The item cast source is not in the caster inventory.";
        }
        if (ScrollCastingRules.IsReadable(item))
        {
            if (!ScrollCastingRules.ContainsSpell(item, spell))
            {
                return "That scroll does not contain the selected spell.";
            }
            if (scrollReadChecked ||
                ScrollCastingRules.CanUse(caster, random))
            {
                return null;
            }
            scrollReadFailed = true;
            return "The character could not read the scroll.";
        }
        if (item.Variant is not StandardItemData standard ||
            standard.Special >= 0x80 ||
            standard.Effect != spell.ChampionsNumber ||
            itemUse is null)
        {
            return
                "That item cannot cast the selected spell with the " +
                "current item catalog.";
        }

        return null;
    }

    private bool ConsumeSource(
        Character caster,
        SpellCastSource source,
        SpellId spell)
    {
        if (source.Kind == SpellCastSourceKind.Memorized)
        {
            return caster.Spells.ExpendMemorized(spell);
        }

        var item = source.Item ??
            throw new InvalidOperationException(
                "An item cast requires a source item.");
        return item.Type.Value is 39 or 40
            ? ItemUseService.CompleteScrollUse(
                caster,
                item,
                spell) != ItemUseResult.Unchanged
            : itemUse?.CompleteSuccessfulUse(
                caster,
                item,
                spell) != ItemUseResult.Unchanged;
    }

    private static SpellPresentationEvent CastMessage(
        Character caster,
        SpellId spell,
        string text) =>
        new(
            SpellPresentationEventKind.CastMessage,
            caster.Identity.Id,
            spell,
            Text: $"{caster.Identity.Name} {text} {KnownSpellNames.Get(spell) ?? $"spell {spell.ChampionsNumber}"}");
}
