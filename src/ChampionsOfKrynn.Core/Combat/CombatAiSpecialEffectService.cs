using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;
using Krynn.Core.Combat.Effects;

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

        // The breaths aim for themselves (castTargetMenu), as EffThrowFireball does.
        if (effectId.ChampionsNumber == LightningBreath)
        {
            return ApplyLightningBreath(session, creature, effect);
        }

        if (Breaths.TryGetValue(effectId.ChampionsNumber, out var breath))
        {
            return ApplyBreath(session, creature, effect, breath);
        }

        if (context.Targets.Count == 0)
        {
            return false;
        }

        if (effectId == new EffectId(EffectKind.BlindBreathOrBolt))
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

    private const byte LightningBreath = 85;
    private const byte LightningBoltSpell = 51;

    // magic.pas:EffBreathePoison, EffBreatheAcid and EffDragonBreath (CoK), for the shared routine (decision MG-14). Effects
    // 6, 83 and 104 are the dragon breaths; 84 poisons an area 3 cells on without looking for allies.
    private static readonly Dictionary<byte, BreathAttack> Breaths = new()
    {
        [6] = new(0x22, 3, 8, 1, 61, "breathes cold"),
        [83] = new(0x22, 3, 7, 3, 61, "breathes cold"),
        [104] = new(0x21, 3, 9, 3, 61, "breathes Fire"),
        [84] = new(0x20, 255, 3, 3, 36, "breathes poison", SparesAllies: false),
        [90] = new(0x30, 1, 6, 3, 61, "breathes acid"),
    };

    private bool ApplyBreath(
        CombatSession session,
        CombatantState creature,
        ActiveEffect effect,
        BreathAttack breath)
    {
        // EffDragonBreath also refills a count above 3, as a monster record may hold.
        var refillAbove = effect.Id.ChampionsNumber is 6 or 83 or 104;
        var node = SetBreathsAtStart(session, creature, effect, breath.Uses, refillAbove);
        if (node.Strength == 0)
        {
            return false;
        }

        var host = new BreathHost(session, random);
        if (!BreathAttacks.Breathe(host, creature, breath))
        {
            return false;
        }

        SetStrength(creature, node, unchecked((byte)(node.Strength - 1)));
        return true;
    }

    // magic.pas:EffBreatheLightning (CoK): the bolt of Lightning Bolt, for the breather's maximum hit points.
    private bool ApplyLightningBreath(
        CombatSession session,
        CombatantState creature,
        ActiveEffect effect)
    {
        var node = SetBreathsAtStart(session, creature, effect, 3, refillAbove: false);
        var host = new BreathHost(session, random);
        if (node.Strength == 0 || !host.Aim(creature, LightningBoltSpell))
        {
            return false;
        }

        session.RecordEvent(new CombatCreatureMessageEvent(
            creature.Character.Identity.Id,
            "Breathes!",
            Pause: true));
        const byte mask = 0x24;
        var spell = KnownSpellDefinitions.All.Single(
            definition => definition.Id == new SpellId(SpellKind.LightningBolt));
        // hpMax is a Byte.
        var damage = unchecked((byte)creature.Character.MaximumHitPoints);
        var aimed = host.Aimed;
        var first = new LightningAttackService(random).AttackAt(
            session, creature, spell, aimed.X, aimed.Y, damage, 3, mask,
            excluded: null, previouslyBlocked: false, multiTarget: false);
        new LightningPathService(random).Execute(
            session, creature, spell, first.Reflected ? creature.Position : aimed, 10, damage, 3, mask, bounce: false);
        SetStrength(creature, node, unchecked((byte)(node.Strength - 1)));
        creature.EndActions();
        return true;
    }

    private static ActiveEffect SetBreathsAtStart(
        CombatSession session,
        CombatantState creature,
        ActiveEffect effect,
        byte uses,
        bool refillAbove) =>
        session.Round <= 1 || refillAbove && effect.Strength > 3
            ? SetStrength(creature, effect, uses)
            : effect;

    private static ActiveEffect SetStrength(CombatantState creature, ActiveEffect effect, byte strength)
    {
        var replacement = effect with { Strength = strength };
        creature.Character.ReplaceEffectNode(effect, replacement);
        return replacement;
    }

    private sealed class BreathHost(CombatSession session, IRandom random) : IBreathHost<CombatantState>
    {
        public CombatPosition Aimed { get; private set; }

        public bool Aim(CombatantState breather, byte aimSpell)
        {
            // cbtacts.pas:1083-1101: a computer caster's pick for an area spell, as ApplyFireball makes it.
            var spell = KnownSpellDefinitions.All.Single(definition => definition.Id == SpellId.FromChampions(aimSpell));
            var range = MagicSpellRules.CalculateSpellRange(breather.Character, spell, moon: session.RobeMoon);
            if (!new CombatTargetAcquisitionService(random).Acquire(
                    session, breather, range, relaxed: false, forceNew: true) ||
                breather.TargetId is not { } picked)
            {
                return false;
            }

            Aimed = session.GetCombatant(picked).Position;
            return true;
        }

        public IReadOnlyList<CombatantState> Cone(CombatantState breather, byte width, byte reach) =>
            new CombatSpellConeTargetCollector().Collect(session, breather, Aimed, width, reach).Targets;

        public bool IsOwnSide(CombatantState breather, CombatantState target) => target.Side == breather.Side;

        // Unimplemented: the breather's facing and the flight of the icon (magic.pas:EffDragonBreath, CombatAnimateMovingIcon).
        public void Announce(CombatantState breather, string text, CombatantState first) =>
            session.RecordEvent(new CombatCreatureMessageEvent(breather.Character.Identity.Id, text, Pause: true));

        public void Strike(CombatantState breather, CombatantState target, byte elementMask)
        {
            var effects = session.EffectsFor(random);
            var previous = (effects.State.CurrentCreature, effects.State.ElementMask);
            effects.State.CurrentCreature = breather;
            effects.State.ElementMask = elementMask;
            var saved = effects.RollSave(target, 3, 0, breather).Saved;
            effects.InflictNonWeaponDamage(
                target, unchecked((byte)breather.Character.MaximumHitPoints), 2, saved);
            (effects.State.CurrentCreature, effects.State.ElementMask) = previous;
        }

        public void EndActions(CombatantState breather) => breather.EndActions();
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
            var saved = session.EffectsFor(random).RollSave(target, 3, 0, creature).Saved;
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

        new ResolveSpellService(random, session).Resolve(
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
