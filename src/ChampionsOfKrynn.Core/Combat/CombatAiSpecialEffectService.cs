using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatAiSpecialEffectService
{
    private readonly IRandom random;

    public CombatAiSpecialEffectService(IRandom random)
    {
        this.random = random ??
            throw new ArgumentNullException(nameof(random));
    }

    public bool Apply(
        CombatSession session,
        CombatantState creature,
        EffectId effectId,
        CombatAiSpecialEffectContext context)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(context);
        var effect = creature.Character.Effects.FirstOrDefault(
            candidate => candidate.Id == effectId);
        if (effect is null)
        {
            return false;
        }

        // EffThrowFireball picks its own target (magic.pas:2382), so it
        // does not use the context's list.
        if (effectId == new EffectId(EffectKind.StoredFireball))
        {
            return ApplyFireball(session, creature);
        }

        if (context.Targets.Count == 0)
        {
            return false;
        }

        if (effectId.ChampionsNumber is 6 or 83 or 104 or 84 or 85 or 90)
        {
            return ApplyBreath(
                session,
                creature,
                effect,
                context.Targets,
                effectId);
        }

        if (effectId == new EffectId(EffectKind.DispellingEvil))
        {
            return ApplyBlindBreathOrBolt(
                session,
                creature,
                effect,
                context.Targets[0]);
        }

        if (effectId == KnownEffectIds.RandomDispelMagic)
        {
            if (random.Next(1, 20) != 1)
            {
                return false;
            }

            ApplyDispelMagic(creature, context.Targets[0]);
            return true;
        }

        return false;
    }

    private bool ApplyBreath(
        CombatSession session,
        CombatantState creature,
        ActiveEffect effect,
        IReadOnlyList<CombatantState> targets,
        EffectId effectId)
    {
        var strength = effect.Strength;
        if (session.Round <= 1 || strength > 3)
        {
            strength = effectId.ChampionsNumber == 6 ? (byte)1 : (byte)3;
        }

        if (strength == 0)
        {
            return false;
        }

        byte mask = effectId.ChampionsNumber switch
        {
            6 or 83 => (byte)0x22,
            104 => 0x21,
            84 => 0x20,
            85 => 0x24,
            90 => 0x30,
            _ => throw new InvalidOperationException(),
        };
        foreach (var target in targets.Where(candidate =>
                     candidate.IsInPlay &&
                     candidate.Side != creature.Side))
        {
            ApplyBreathDamage(
                session,
                creature,
                target,
                mask);
        }

        creature.Character.ReplaceEffectNode(
            effect,
            effect with
            {
                Strength = unchecked((byte)(strength - 1)),
            });
        creature.EndActions();
        return true;
    }

    private bool ApplyBlindBreathOrBolt(
        CombatSession session,
        CombatantState creature,
        ActiveEffect effect,
        CombatantState target)
    {
        var strength = effect.Strength;
        if (session.Round <= 1)
        {
            strength = 3;
        }
        if (random.Next(1, 100) > 75 || strength == 0)
        {
            return false;
        }

        if (random.Next(1, 100) <= 25)
        {
            // magic.pas:2337: curChar is the breathing creature on its own
            // turn, the opposing creature for effects 8/9/45/46.
            var saved = new SavingThrowService(random, session.RobeMoon).Roll(
                target.Character,
                3,
                0,
                creature.Character).Saved;
            var damage = saved ? 10 : 20;
            CombatDamageService.Apply(target, damage);
            session.ResolveHitPointZeroEffects(target);
            if (!saved)
            {
                target.Character.AddEffect(new(
                    KnownEffectIds.Blind,
                    0,
                    0,
                    0));
            }
            strength--;
            if (!saved)
            {
                creature.EndActions();
            }
        }
        else
        {
            var bolts = 0;
            while (bolts < 2 && target.IsInPlay)
            {
                CombatDamageService.Apply(
                    target,
                    random.Next(1, 8) + 2);
                session.ResolveHitPointZeroEffects(target);
                bolts++;
            }
            creature.EndActions();
        }

        creature.Character.ReplaceEffectNode(
            effect,
            effect with { Strength = strength });
        return true;
    }

    /// <summary>
    /// magic.pas:2374-2394 EffThrowFireball. Line 2380 sets multiTarget.
    /// Line 2382: castTargetMenu(47, True, accepted), which in combat is
    /// SelectCombatTargets (combat.pas:104). Spell 47 has area 11, so
    /// (cbtacts.pas:1201-1210) SelectSpellTarget's computer branch
    /// (cbtacts.pas:1083-1101) runs AcquireTarget(curChar,
    /// CalcSpellRange(47), 0, 1); spellTbl[47].effect is 0, so a helpless
    /// pick is never turned down. On success BuildTargetList(targetX,
    /// targetY, area and 7 = 3, 255, 1, arena) makes the list: every
    /// creature within 3 cells of the picked one, of either side, nearest
    /// first. Unlike SpellFireball there is no 2D radius-2 rebuild. Line
    /// 2383: with no pick the handler exits and effect 78 stays. Line
    /// 2387: 'throws a fireball' with the effect flag (pause). Line 2392:
    /// ResolveSpell(47, 0, False, RollDamageDice(15, 6), 9, ''): eff 0
    /// gives the caster level, saveEffect 2 halves the damage on a save of
    /// type 4, and diceCount 15 is left for the fire-resistance handler
    /// (effhndlr.pas:1383-1392). Line 2393 removes effect 78. Actions are
    /// not ended.
    /// </summary>
    /// <remarks>
    /// PORT DEFECT (shared, CombatSession.CollectSpellTargets): the list
    /// is taken from the in-play combatants, not from the arena arrays
    /// (pathing.pas:245-300). Line 2386's ScrollView, line 2388's
    /// BuildIconFacings and lines 2389-2391's icon flight are presentation
    /// and are not modelled.
    /// </remarks>
    private bool ApplyFireball(
        CombatSession session,
        CombatantState creature)
    {
        var spell = KnownSpellDefinitions.All.Single(
            definition => definition.Id == new SpellId(SpellKind.Fireball));
        // magic.pas:794-805 CalcSpellRange(47) for curChar, the creature.
        var range = MagicSpellRules.CalculateSpellRange(
            creature.Character,
            spell,
            moon: session.RobeMoon);
        // cbtacts.pas:1087: AcquireTarget(curChar, range, 0, 1): relaxed
        // 0, forceNew 1. It also sets the creature's combat target.
        if (!new CombatTargetAcquisitionService(random).Acquire(
                session,
                creature,
                range,
                relaxed: false,
                forceNew: true) ||
            creature.TargetId is not { } pickedId)
        {
            return false;
        }

        var picked = session.GetCombatant(pickedId);
        var targets = session.CollectSpellTargets(
                picked.Position,
                iconSize: 1,
                spell.Area & 7)
            .Select(entry => (CombatantState?)entry.Target)
            .ToArray();
        session.RecordEvent(new CombatCreatureMessageEvent(
            creature.Character.Identity.Id,
            "throws a fireball",
            Pause: true));
        // magic.pas:2392: RollDamageDice(15, 6) is a Byte, at most 90.
        var damage = 0;
        for (var die = 0; die < 15; die++)
        {
            damage += random.Next(1, 6);
        }

        new ResolveSpellService(random, session: session).Resolve(
            creature,
            spell.Id,
            targets,
            damage: checked((byte)damage),
            elementMask: 9,
            diceCount: 15,
            multiTarget: true);
        creature.Character.RemoveEffect(new EffectId(EffectKind.StoredFireball));
        return true;
    }

    private void ApplyBreathDamage(
        CombatSession session,
        CombatantState creature,
        CombatantState target,
        byte elementMask)
    {
        var spell = new SpellDefinition(
            new(0),
            0,
            Area: 15);
        var saved = new SavingThrowService(random, session.RobeMoon).Roll(
            target.Character,
            3,
            opposingCharacter: creature.Character).Saved;
        var incoming =
            new CombatIncomingDamageEffectService(random).Apply(
                target,
                creature,
                spell,
                creature.Character.MaximumHitPoints,
                0,
                elementMask,
                null,
                creature.Character.Progression.HighestLevel,
                saved,
                true,
                session);
        var damage = saved
            ? incoming.Damage / 2
            : incoming.Damage;
        CombatDamageService.Apply(
            incoming.Target,
            damage);
        session.ResolveHitPointZeroEffects(incoming.Target);
    }

    // PORT DEFECT: effhndlr.pas:1632-1634 EffRandomDispelMagic runs
    // spellDispatch[41], the whole of SpellDispelMagic (magic.pas:
    // 1602-1698). This copy does only the target pass, once, with no
    // 'is affected' message and no 3x3 cloud pass
    // (CombatSpellEffectDispatcher.DispatchDispelMagic).
    private void ApplyDispelMagic(
        CombatantState creature,
        CombatantState target)
    {
        var spell = KnownSpellDefinitions.All.Single(
            definition => definition.Id == new SpellId(SpellKind.DispelMagic));
        var casterLevel = CasterLevelRules.Calculate(
            creature.Character,
            spell);
        foreach (var effect in target.Character.Effects.ToArray())
        {
            if (effect.Strength >= 255)
            {
                continue;
            }

            var level = effect.Strength & 0x0f;
            var chance = casterLevel > level
                ? 50 + (casterLevel - level) * 5
                : casterLevel < level
                    ? 50 - (level - casterLevel) * 2
                    : 50;
            if (random.Next(1, 100) <= chance)
            {
                target.Character.RemoveEffectNode(effect);
            }
        }
    }
}
