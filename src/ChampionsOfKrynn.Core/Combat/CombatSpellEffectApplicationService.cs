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
            applications.Add(AddEffectWithMessage(
                caster,
                spell,
                definition,
                target,
                effect,
                effectStrength: strength,
                casterLevel: strength,
                saved,
                saveNegates,
                duration,
                targetMessage,
                callHandlerOnAdd,
                presentationEvents));
        }

        return applications;
    }

    /// <summary>
    /// magic.pas:2109-2126 SpellConfusion's loop: the spell's effect on
    /// each target from the first to the last, with a save at modifier 0
    /// that always negates, at the given effect strength and onRemove 0,
    /// through AddEffectWithMessage (fxengine.pas:1035-1055). Unlike
    /// ApplyEffectToTargets it draws no bolt and forces no save.
    /// </summary>
    /// <param name="effectStrength">
    /// The strength AddEffect stores; SpellConfusion passes 0
    /// (magic.pas:2124).
    /// </param>
    public IReadOnlyList<CombatSpellEffectApplication> ApplyInPickOrder(
        CombatantState caster,
        SpellId spell,
        IReadOnlyList<CombatantState> targets,
        byte effectStrength,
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
        // Condition 9's magic resistance reads GetCasterLevel
        // (CheckSpellResistance, fxengine.pas:348-365), whatever strength
        // the effect gets.
        var casterLevel = checked((byte)CasterLevelRules.Calculate(
            caster.Character,
            definition,
            usedItem: usedItem));
        var applications = new List<CombatSpellEffectApplication>();
        foreach (var picked in targets)
        {
            var target = picked ??
                throw new ArgumentException(
                    "Spell targets cannot contain null entries.",
                    nameof(targets));
            // magic.pas:2123: RollSavingThrow(tgt, 4, 0). SpellConfusion
            // names save type 4 itself; spellTbl[82] has the same type.
            var saved = savingThrows.Roll(
                target.Character,
                definition.SaveType,
                0,
                caster.Character).Saved;
            // magic.pas:2124: CalcSpellDuration is an argument, so it is
            // drawn before condition 9.
            var duration = MagicSpellRules.CalculateSpellDuration(
                caster.Character,
                definition,
                random,
                inCombat: true,
                usedItem: usedItem);
            applications.Add(AddEffectWithMessage(
                caster,
                spell,
                definition,
                target,
                effect,
                effectStrength,
                casterLevel,
                saved,
                // magic.pas:2124: saveNegates is the literal 1.
                saveNegates: true,
                duration,
                targetMessage,
                // fxengine.pas:637-655 AddEffect runs no handler.
                callHandlerOnAdd: false,
                []));
        }

        return applications;
    }

    /// <summary>
    /// magic.pas:2147-2169 SpellFear's loop: each target from the first to
    /// the last rolls RollSavingThrow(tgt, 4, 0) (line 2159). One that
    /// fails goes through AddEffectWithMessage (fxengine.pas:1035-1055)
    /// with effect 111 for CalcSpellDuration(84) at strength 0, onRemove
    /// 1, saveNegates 1 and saved 0 (line 2161), then is turned, set to
    /// quick fight, made NPC 0xB3 when its npc byte is 0x7F or less, and
    /// loses its target (lines 2162-2165). One that saves prints "is
    /// unaffected" through PrintCreatureMessage (line 2167) and draws no
    /// duration.
    /// </summary>
    public IReadOnlyList<CombatSpellEffectApplication> ApplyFear(
        CombatantState caster,
        SpellId spell,
        IReadOnlyList<CombatantState> targets,
        string? targetMessage,
        bool usedItem = false)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(targets);
        var definition = KnownSpellDefinitions.All.FirstOrDefault(candidate =>
            candidate.Id == spell) ??
            throw new ArgumentException(
                $"Spell {spell.Value} has no source definition.",
                nameof(spell));
        // magic.pas:2161 names effect 111 itself; spellTbl[84] has the
        // same effect.
        var effect = new EffectId(definition.Effect);
        // Condition 9's magic resistance reads GetCasterLevel
        // (CheckSpellResistance, fxengine.pas:348-365).
        var casterLevel = checked((byte)CasterLevelRules.Calculate(
            caster.Character,
            definition,
            usedItem: usedItem));
        var applications = new List<CombatSpellEffectApplication>();
        foreach (var picked in targets)
        {
            var target = picked ??
                throw new ArgumentException(
                    "Spell targets cannot contain null entries.",
                    nameof(targets));
            // magic.pas:2159: RollSavingThrow(tgt, 4, 0).
            var saved = savingThrows.Roll(
                target.Character,
                definition.SaveType,
                0,
                caster.Character).Saved;
            if (saved)
            {
                // magic.pas:2167: PrintCreatureMessage(tgt, 'is
                // unaffected', 10, True), in lower case, unlike
                // AddEffectWithMessage's "is Unaffected".
                var unaffected = new SpellPresentationEvent(
                    SpellPresentationEventKind.TargetMessage,
                    caster.Character.Identity.Id,
                    spell,
                    target.Character.Identity.Id,
                    Text: $"{target.Character.Identity.Name} is unaffected");
                session?.RecordEvent(new CombatCreatureMessageEvent(
                    target.Character.Identity.Id,
                    "is unaffected",
                    Pause: true));
                applications.Add(new(
                    target,
                    Applied: false,
                    Saved: true,
                    effect,
                    Duration: 0,
                    Strength: 0,
                    [unaffected]));
                continue;
            }

            // magic.pas:2161: CalcSpellDuration is an argument, so it is
            // drawn before condition 9.
            var duration = MagicSpellRules.CalculateSpellDuration(
                caster.Character,
                definition,
                random,
                inCombat: true,
                usedItem: usedItem);
            var application = AddEffectWithMessage(
                caster,
                spell,
                definition,
                target,
                effect,
                effectStrength: 0,
                casterLevel,
                saved: false,
                saveNegates: true,
                duration,
                targetMessage,
                // fxengine.pas:637-655 AddEffect runs no handler.
                callHandlerOnAdd: false,
                [],
                onRemove: 1);
            target = application.Target;
            // magic.pas:2162-2165 run whatever AddEffectWithMessage did.
            // SOURCE DEFECT: magic.pas:2160-2166 sets the fear state
            // after AddEffectWithMessage without checking whether
            // condition 9 (fxengine.pas:1042-1045: magic resistance,
            // reflection, immunity, Minor Globe) kept effect 111 off, so a
            // creature that "is Unaffected" still runs in terror, with no
            // effect 111 whose removal (onRemove 1) would restore its NPC
            // byte and quick fight.
            target.Turned = true;
            target.Character.Runtime.QuickFight = 1;
            if (target.Character.Identity.Npc <= 0x7F)
            {
                target.Character.Identity.SetNpc(0xB3);
            }
            target.Target = null;
            applications.Add(application);
        }

        return applications;
    }

    /// <summary>
    /// magic.pas:2204-2219 SpellFumble up to its closing ResolveSpell: the
    /// target rolls RollSavingThrow(tgt, 4, 0) (line 2211). One that fails
    /// goes through AddEffectWithMessage (fxengine.pas:1035-1055) with
    /// effect 27 for CalcSpellDuration(86) at strength 0, onRemove 0,
    /// saveNegates 0, saved 0 and "is clumsy" (line 2212); if it then has
    /// any effect 27, EffHelpless (effhndlr.pas:734-740) ends its actions
    /// (lines 2213-2214). One that saves goes through AddEffectWithMessage
    /// with effect 42 (Slowed) and "is slowed" instead (lines 2216-2218).
    /// </summary>
    /// <remarks>
    /// Line 2210 sets elementMask to $40 for the save and condition 9.
    /// No reader in this build tests bit $40 (effhndlr.pas and
    /// fxengine.pas test only $01, $02, $08 and $20), so the port passes
    /// no element. The save at line 2211 names type 4 itself; spellTbl[86]
    /// has the same type.
    /// </remarks>
    public CombatSpellEffectApplication ApplyFumble(
        CombatantState caster,
        SpellId spell,
        CombatantState target,
        bool usedItem = false)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(target);
        var definition = KnownSpellDefinitions.All.FirstOrDefault(candidate =>
            candidate.Id == spell) ??
            throw new ArgumentException(
                $"Spell {spell.Value} has no source definition.",
                nameof(spell));
        // Condition 9's magic resistance reads GetCasterLevel
        // (CheckSpellResistance, fxengine.pas:348-365).
        var casterLevel = checked((byte)CasterLevelRules.Calculate(
            caster.Character,
            definition,
            usedItem: usedItem));
        // magic.pas:2211: RollSavingThrow(tgt, 4, 0).
        var saved = savingThrows.Roll(
            target.Character,
            definition.SaveType,
            0,
            caster.Character).Saved;
        // magic.pas:2212 names effect 27 itself, the spellTbl[86] effect;
        // line 2216 names C_Effect.SLOWED (42, c_effect.pas:16).
        var effect = saved
            ? KnownEffectIds.Slowed
            : new EffectId(definition.Effect);
        // magic.pas:2212 and 2216: CalcSpellDuration(86) is an argument,
        // so it is drawn before condition 9.
        var duration = MagicSpellRules.CalculateSpellDuration(
            caster.Character,
            definition,
            random,
            inCombat: true,
            usedItem: usedItem);
        var application = AddEffectWithMessage(
            caster,
            spell,
            definition,
            target,
            effect,
            effectStrength: 0,
            casterLevel,
            // magic.pas:2212 and 2216 pass saveNegates 0 and saved 0, so
            // only condition 9 can keep the effect off.
            saved: false,
            saveNegates: false,
            duration,
            saved ? "is slowed" : "is clumsy",
            // fxengine.pas:637-655 AddEffect runs no handler; the handler
            // runs below.
            callHandlerOnAdd: false,
            []);
        target = application.Target;
        // magic.pas:2213-2214 and 2217-2218: HasEffect finds any node of
        // the effect, including one the creature had before the cast.
        if (target.Character.HasEffect(effect))
        {
            if (!saved)
            {
                // EffHelpless (effhndlr.pas:734-740) is EndActions; its
                // combat adapter is CombatEffectLifecycleService.
                CombatEffectLifecycleService.ApplyAddition(target, effect);
            }
            // EffSlow (effhndlr.pas:1240-1243) halves the scratch global
            // moveAttackMultiplier, which cbtacts.pas:223, 252 and 573
            // reload before every use, so a call here changes nothing
            // that lasts and the port runs nothing for it.
        }

        return application with { Saved = saved };
    }

    /// <summary>
    /// magic.pas:2184-2196 SpellFireShield's two AddEffectWithMessage
    /// calls on curChar (fxengine.pas:1035-1055): Hot adds effect 50 with
    /// 'is protected' then 112 with no message; Cold adds 54 then 112, both
    /// with no message. Each is strength 0, onRemove 0, saveNegates 0,
    /// saved 0, and draws its own CalcSpellDuration(85) before its own
    /// condition 9 (magic resistance, reflection, immunities, Minor Globe),
    /// which can print 'is Unaffected' for either.
    /// </summary>
    public IReadOnlyList<CombatSpellEffectApplication> ApplyFireShield(
        CombatantState caster,
        SpellId spell,
        bool hot,
        bool usedItem = false)
    {
        ArgumentNullException.ThrowIfNull(caster);
        var definition = KnownSpellDefinitions.All.FirstOrDefault(candidate =>
            candidate.Id == spell) ??
            throw new ArgumentException(
                $"Spell {spell.Value} has no source definition.",
                nameof(spell));
        // Condition 9's magic resistance reads GetCasterLevel
        // (CheckSpellResistance, fxengine.pas:348-365).
        var casterLevel = checked((byte)CasterLevelRules.Calculate(
            caster.Character,
            definition,
            usedItem: usedItem));
        (EffectId Effect, string? Message)[] steps = hot
            ? [(KnownEffectIds.FireVulnerable, "is protected"),
               (KnownEffectIds.ZapAttacker, null)]
            : [(KnownEffectIds.ColdVulnerable, null),
               (KnownEffectIds.ZapAttacker, null)];
        var applications = new List<CombatSpellEffectApplication>();
        foreach (var (effect, message) in steps)
        {
            // CalcSpellDuration(85) is an argument, so it is drawn before
            // condition 9 (durBase 2 plus 1 a level, magic.pas:826).
            var duration = MagicSpellRules.CalculateSpellDuration(
                caster.Character,
                definition,
                random,
                inCombat: true,
                usedItem: usedItem);
            applications.Add(AddEffectWithMessage(
                caster,
                spell,
                definition,
                caster,
                effect,
                effectStrength: 0,
                casterLevel,
                saved: false,
                saveNegates: false,
                duration,
                message,
                // fxengine.pas:637-655 AddEffect runs no handler.
                callHandlerOnAdd: false,
                [],
                namedEffect: true));
        }
        return applications;
    }

    /// <summary>
    /// fxengine.pas:1035-1055 AddEffectWithMessage.
    /// </summary>
    private CombatSpellEffectApplication AddEffectWithMessage(
        CombatantState caster,
        SpellId spell,
        SpellDefinition definition,
        CombatantState target,
        EffectId effect,
        byte effectStrength,
        byte casterLevel,
        bool saved,
        bool saveNegates,
        ushort duration,
        string? targetMessage,
        bool callHandlerOnAdd,
        List<SpellPresentationEvent> presentationEvents,
        byte onRemove = 0,
        bool namedEffect = false)
    {
        var applied = false;
        // A handler that names its effect itself (namedEffect) passes it
        // whatever spellTbl's effect is; SpellFireShield's spellTbl effect
        // is 0 (gdconsts.pas:859-860).
        if (namedEffect || definition.Effect != 0)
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
                        casterLevel,
                        DamageElement.None);
            target = condition.Target;
            applied = condition.PendingEffect is not null &&
                !(saved && saveNegates);
        }
        if (applied)
        {
            // fxengine.pas:1046-1048 (AddEffectWithMessage).
            target.Character.RemoveFirstCopyIfTimed(effect);

            var added = new ActiveEffect(
                effect,
                duration,
                effectStrength,
                onRemove);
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

        return new(
            target,
            applied,
            saved,
            effect,
            duration,
            effectStrength,
            presentationEvents);
    }
}
