using DispelMagicRules = Krynn.Core.Magic.DispelMagicRules;
using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Moons;
using Krynn.Core.Spells;
using Krynn.Core.Deities;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Magic;

public sealed class CampSpellHandlerDispatcher
{
    private readonly IRandom random;
    private readonly Action<Character>? statsRecalculation;
    private readonly IRobeMoonSource? moon;
    private readonly IReadOnlyDictionary<SpellId, Func<Character, IReadOnlyList<Character>, SpellId, CampCastResult>> handlers;

    /// <param name="statsRecalculation">
    /// CharHlp.RecalcStats for handlers that call it, such as
    /// EffSpiritualHammer (effhndlr.pas:982); null without an item catalog.
    /// </param>
    public CampSpellHandlerDispatcher(
        IRandom random,
        Action<Character>? statsRecalculation = null,
        IRobeMoonSource? moon = null)
    {
        this.moon = moon;
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        this.statsRecalculation = statsRecalculation;
        handlers = new Dictionary<SpellId, Func<Character, IReadOnlyList<Character>, SpellId, CampCastResult>>
        {
            [new(SpellKind.CureLightWounds)] = CastCureLightWounds,
            [new(SpellKind.BlessCleric)] = CastBless,
            [new(KrynnSpells.BlessGift)] = CastBless,
            [new(SpellKind.DetectMagicCleric)] = CastDetection,
            [new(SpellKind.DetectMagicMage)] = CastDetection,
            [new(KrynnSpells.DetectMagicGift)] = CastDetection,
            [new(SpellKind.ProtectionFromEvil)] = CastProtection,
            [new(SpellKind.ProtectionFromGoodCleric)] = CastProtection,
            [new(SpellKind.ProtectionFromEvilMage)] = CastProtection,
            [new(SpellKind.ProtectionFromGoodMage)] = CastProtection,
            [new(SpellKind.ReadMagic)] = CastDetection,
            [new(SpellKind.FindTraps)] = CastDetection,
            [new(SpellKind.ProtectionFromEvil10Radius)] = CastProtection,
            [new(SpellKind.ProtectionFromGoodRadius)] = CastProtection,
            [new(SpellKind.ProtectionEvil10Radius)] = CastProtection,
            [new(KrynnSpells.ProtectionFromEvilRadiusGift)] = CastProtection,
            [new(SpellKind.ResistCold)] = CastResistCold,
            [new(SpellKind.Shield)] = CastProtection,
            [new(SpellKind.ResistFire)] = CastProtection,
            [new(SpellKind.SpiritualHammer)] = CastSpiritualHammer,
            [new(SpellKind.DetectInvisibility)] = CastDetection,
            [new(SpellKind.Invisibility)] = CastProtection,
            [new(SpellKind.MirrorImage)] = CastMirrorImage,
            [new(SpellKind.Strength)] = CastStrength,
            [new(SpellKind.AnimateDead)] = CastNoOp,
            [new(SpellKind.Prayer)] = CastPrayer,
            [new(SpellKind.Enlarge)] = CastEnlarge,
            [new(SpellKind.Reduce)] = CastReduce,
            [new(SpellKind.Friends)] = CastFriends,
            [new(SpellKind.SlowPoison)] = CastSlowPoison,
            [new(SpellKind.CureBlindness)] = CastCureBlindness,
            [new(SpellKind.CureDisease)] = CastCureDisease,
            [new(SpellKind.RemoveCurseCleric)] = CastRemoveCurse,
            [new(SpellKind.DispelMagic)] = CastDispelMagic,
            [new(SpellKind.DispelMagicMage)] = CastDispelMagic,
            [new(SpellKind.Haste)] = CastHaste,
            [new(SpellKind.InvisibilityRadius)] = CastInvisibilityRadius,
            [new(SpellKind.ProtectionFromNormalMissiles)] = CastProtection,
            [new(SpellKind.Restoration)] = CastRestoration,
            [new(SpellKind.Spell57)] = CastPotionOfSpeed,
            [new(SpellKind.CureSeriousWounds)] = CastCureSeriousWounds,
            [new(SpellKind.Spell59)] = CastGiantStrength,
            [new(SpellKind.Spell62)] = CastPotionOfHealing,
            [new(SpellKind.ReflectSpellItem)] = CastProtection,
            [new(SpellKind.NeutralizePoison)] = CastNeutralizePoison,
            [new(SpellKind.CureCriticalWounds)] = CastCureCriticalWounds,
            [new(SpellKind.RaiseDead)] = CastRaiseDead,
            [new(SpellKind.DetectMagicDruid)] = CastDetection,
            [new(SpellKind.InvisibilityToAnimals)] = CastProtection,
            [new(SpellKind.FireShield)] = CastNoOp,
            [new(SpellKind.MinorGlobeOfInvulnerability)] = CastProtection,
            [new(SpellKind.RemoveCurse)] = CastRemoveCurse,
            [new(SpellKind.Spell95)] = CastProtection,
            [new(SpellKind.Spell96)] = CastProtection,
            [new(SpellKind.Spell97)] = CastProtection,
            [new(SpellKind.Spell99)] = CastPotionOfHealing,
            [new(SpellKind.AnimateDeadDruid)] = CastNoOp,
            [new(KrynnSpells.RemoveCurseGift)] = CastRemoveCurse,
        };
    }

    public bool Supports(SpellId spell) =>
        handlers.ContainsKey(spell);

    public CampCastResult Dispatch(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell,
        SpellCastSource? source = null,
        bool? fireShieldHot = null)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(targets);
        if (!handlers.TryGetValue(spell, out var handler))
        {
            throw new InvalidOperationException(
                $"Spell {spell.ChampionsNumber} has no noncombat handler.");
        }

        if (targets.Count == 0)
        {
            throw new ArgumentException(
                "A dispatched spell must have at least one target.",
                nameof(targets));
        }
        if (spell.ChampionsNumber == 85)
        {
            return CastFireShield(
                caster,
                targets,
                spell,
                fireShieldHot ??
                    (caster.Runtime.QuickFight != 0
                        ? random.Next(1, 10) > 5
                        : (bool?)null));
        }

        if (source?.Kind == SpellCastSourceKind.Item)
        {
            if (spell.ChampionsNumber == 12)
            {
                return CastEnlarge(caster, targets, spell, true);
            }
            if (spell.ChampionsNumber == 14)
            {
                return CastFriends(caster, targets, spell, true);
            }
        }

        return handler(caster, targets, spell);
    }

    private CampCastResult CastCureLightWounds(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        CastHealing(
            caster,
            targets[0],
            spell,
            Roll(DeityRules.HealsBonus(caster.Identity.Deity) ? 2 : 1, 8));

    /// <summary>
    /// magic.pas:1189-1192 SpellBless: CastOneSide(curChar^.hostile,
    /// 'is Blessed') (magic.pas:1175-1187) drops the other side, then
    /// ResolveSpell.
    /// </summary>
    private CampCastResult CastBless(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var selected = new CastOneSideTargetSelector()
            .Select(
                targets,
                spell,
                (byte)caster.Runtime.Hostile);
        return ResolveSpell(caster, spell, selected, message: "is Blessed");
    }

    /// <summary>
    /// magic.pas:1217-1220 SpellDetection (29, 77): ResolveSpell(spell, 0,
    /// False, 0, 0, 'is affected').
    /// </summary>
    private CampCastResult CastDetection(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        ResolveSpell(caster, spell, [targets[0]], message: "is affected");

    /// <summary>
    /// The plain ResolveSpell(currentSpell, 0, False, 0, 0, msg) handlers
    /// and their messages: SpellShield 'is shielded' (magic.pas:1315-1318),
    /// SpellResistFire 'is fire resistant' (1364-1367), SpellInvisibility
    /// 'is invisible' (1416-1419), SpellProtection 'is protected'
    /// (1222-1225), SpellDustOfDisappearance 'is invisible' (1984-1987),
    /// SpellMinorGlobeOfInvulnerability 'is protected' (2228-2231), and
    /// SpellImmuneBreath, SpellImmuneParalysis and SpellTurnInvisible with
    /// no message (2278-2291). Targeting 4 (Dust) takes the caster's side.
    /// </summary>
    private CampCastResult CastProtection(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);
        // PORT DEFECT: magic.pas:1984-1987 SpellDustOfDisappearance (63)
        // resolves every target in the list; the camp keeps only the
        // caster's side. Party members share one hostile byte in camp, so
        // the two agree there.
        IReadOnlyList<Character?> selected = definition.Targeting == 4
            ? new CastOneSideTargetSelector().Select(
                targets,
                spell,
                (byte)caster.Runtime.Hostile)
            : [targets[0]];
        var message = spell.ChampionsNumber switch
        {
            19 => "is shielded",
            24 => "is fire resistant",
            // 80 is DKK's handler (DECIDED, MG-1); see SourceCombatSpellCatalog.
            30 or 63 or 80 => "is invisible",
            95 or 96 or 97 => "",
            _ => "is protected",
        };
        return ResolveSpell(caster, spell, selected, message: message);
    }

    /// <summary>
    /// magic.pas:1227-1230 SpellResistCold: ResolveSpell(spell, 0, False,
    /// 0, 0, 'is cold-resistant').
    /// </summary>
    private CampCastResult CastResistCold(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        ResolveSpell(caster, spell, [targets[0]], message: "is cold-resistant");

    /// <summary>
    /// magic.pas:1426-1433 SpellMirrorImage: the strength RollDice(1, 4)
    /// shl 4 or the caster level is rolled first, then ResolveSpell with it
    /// and 'is duplicated'.
    /// </summary>
    private CampCastResult CastMirrorImage(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);
        var strength = unchecked((byte)(
            random.Next(1, 4) << 4 |
            CasterLevelRules.Calculate(caster, definition,
            moon: moon)));
        return ResolveSpell(
            caster,
            spell,
            [targets[0]],
            effectStrength: strength,
            message: "is duplicated");
    }

    /// <summary>
    /// magic.pas:1410-1414 SpellSpiritualHammer: ResolveSpell(spell, 0,
    /// True, 0, 0, '') then effect handler 23 on the target, which runs
    /// even when condition 9 kept the effect off (effhndlr.pas:980 prints
    /// 'Gains an item').
    /// </summary>
    private CampCastResult CastSpiritualHammer(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        var result = ResolveSpell(
            caster,
            spell,
            [target],
            onRemove: true,
            message: "");
        if (!SpiritualHammerService.Grant(target, statsRecalculation))
        {
            return result;
        }
        // WithPresentationEvents puts new events first, so the result is
        // rebuilt to keep 'Gains an item' after ResolveSpell's message.
        return CampCastResult.Success(spell, result.EffectsRemoved)
            .WithPresentationEvents(
                [.. result.PresentationEvents ?? [],
                 TargetMessage(caster, target, spell, "Gains an item")]);
    }

    /// <summary>
    /// magic.pas:1700-1705 SpellPrayer: ResolveSpell with strength caster
    /// level + curChar^.hostile * 16 and 'is praying'.
    /// </summary>
    private CampCastResult CastPrayer(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);
        // PORT DEFECT: SpellPrayer resolves every target in the list; the
        // camp keeps only the caster's side. Party members share one
        // hostile byte in camp, so the two agree there.
        var selected = new CastOneSideTargetSelector()
            .Select(
                targets,
                spell,
                (byte)caster.Runtime.Hostile);
        var strength = checked((byte)(
            CasterLevelRules.Calculate(caster, definition,
            moon: moon) +
            caster.Runtime.Hostile * 16));
        return ResolveSpell(
            caster,
            spell,
            selected,
            effectStrength: strength,
            message: "is praying");
    }

    /// <summary>
    /// magic.pas:1416-1419 SpellInvisibility for spell 50: ResolveSpell(
    /// spell, 0, False, 0, 0, 'is invisible').
    /// </summary>
    private CampCastResult CastInvisibilityRadius(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        // PORT DEFECT: SpellInvisibility resolves every target in the list;
        // the camp keeps only the caster's side. Party members share one
        // hostile byte in camp, so the two agree there.
        var selected = new CastOneSideTargetSelector()
            .Select(
                targets,
                spell,
                (byte)caster.Runtime.Hostile);
        return ResolveSpell(caster, spell, selected, message: "is invisible");
    }

    /// <summary>
    /// magic.pas:1793-1796 SpellHaste: HasteSlowLogic(SLOWED,
    /// curChar^.hostile, 'is Hasted') (magic.pas:1771-1791). In list
    /// order, a target whose Byte(hostile) is the caster's, while the
    /// caster-level budget is above 0, spends one; RemoveEffectWithMessage
    /// (fxengine.pas:706-716) then cures its first Slowed node with 'is
    /// Cured' and drops it. Every other target is dropped. ResolveSpell
    /// (magic.pas:841-874) gives the rest effect 39 at caster-level
    /// strength through AddEffectWithMessage (fxengine.pas:1035-1056).
    /// Then condition 18 (fxengine.pas:459-461): EffHasted (effhndlr.pas:
    /// 1124-1132) marks the first Hasted node with $10 when it lacks it,
    /// prints 'ages' and adds a year; EffSlow's multiplier change leaves
    /// nothing lasting. The combat port is
    /// CombatSpellEffectDispatcher.DispatchHasteSlow.
    /// </summary>
    private CampCastResult CastHaste(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);
        var casterLevel = checked((byte)CasterLevelRules.Calculate(
            caster,
            definition,
            moon: moon));
        // magic.pas:1779: the budget is a Byte copy of the caster level.
        var budget = casterLevel;
        var team = unchecked((byte)caster.Runtime.Hostile);
        var kept = new List<Character>();
        var messages = new List<SpellPresentationEvent>();
        foreach (var target in targets)
        {
            if (target is null ||
                unchecked((byte)target.Runtime.Hostile) != team ||
                budget == 0)
            {
                continue;
            }
            budget--;
            // fxengine.pas:709-713: HasEffect's first node; the message
            // prints before the removal.
            var slowed = target.Effects.FirstOrDefault(effect =>
                effect.Id == KnownEffectIds.Slowed);
            if (slowed is null)
            {
                kept.Add(target);
                continue;
            }
            messages.Add(TargetMessage(caster, target, spell, "is Cured"));
            target.RemoveEffect(KnownEffectIds.Slowed, slowed);
        }

        // magic.pas:1787: ResolveSpell(currentSpell, 0, False, 0, 0,
        // 'is Hasted') on the targets kept.
        var resolved = ResolveSpell(caster, spell, kept, message: "is Hasted");
        messages.AddRange(resolved.PresentationEvents ?? []);

        // magic.pas:1788-1790: condition 18 on every target ResolveSpell
        // was given, whether or not the effect took.
        foreach (var target in kept)
        {
            if (target.TryMarkEffectStrengthBit(KnownEffectIds.Hasted, 0x10))
            {
                messages.Add(TargetMessage(caster, target, spell, "ages"));
                target.Identity.Age = unchecked((ushort)(target.Identity.Age + 1));
                target.AgedSinceFight = true;
            }
        }

        // The count is the Haste effects added, as before; cures are not
        // counted.
        return CampCastResult.Success(spell, resolved.EffectsRemoved)
            .WithPresentationEvents(messages.ToArray());
    }

    private static CampCastResult CastRestoration(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        CampCastResult.Success(spell, 0);

    /// <summary>
    /// magic.pas:1933-1937 SpellPotionOfSpeed: RemoveEffectWithMessage
    /// (fxengine.pas:706-716) cures the first Slowed node with 'is Cured';
    /// otherwise ResolveSpell(currentSpell, 0, False, 0, 0, 'is Speedy').
    /// </summary>
    private CampCastResult CastPotionOfSpeed(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        var slowed = target.Effects.FirstOrDefault(effect =>
            effect.Id == KnownEffectIds.Slowed);
        if (slowed is not null)
        {
            target.RemoveEffect(KnownEffectIds.Slowed, slowed);
            return CampCastResult.Success(spell, 1)
                .WithPresentationEvents(TargetMessage(
                    caster,
                    target,
                    spell,
                    "is Cured"));
        }

        return ResolveSpell(caster, spell, [target], message: "is Speedy");
    }

    private CampCastResult CastPotionOfHealing(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        CastHealing(
            caster,
            targets[0],
            spell,
            Roll(2, 4) + 2);

    private static CampCastResult CastNoOp(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        CampCastResult.Success(spell, 0);

    /// <summary>
    /// magic.pas:1515-1554 SpellStrength; see
    /// <see cref="AbilityEffectSpellService.ApplyStrength"/>.
    /// </summary>
    private CampCastResult CastStrength(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        new AbilityEffectSpellService(random, moon).ApplyStrength(
                caster,
                targets[0],
                inCombat: false) switch
        {
            StrengthSpellOutcome.Applied =>
                CampCastResult.Success(spell, 1),
            StrengthSpellOutcome.Unchanged =>
                CampCastResult.Success(spell, 0),
            _ => CampCastResult.Failure(
                spell,
                "The target has no source Strength hit-die class."),
        };

    /// <summary>
    /// magic.pas:1952-1962 SpellGiantStrength; see
    /// <see cref="AbilityEffectSpellService.ApplyGiantStrength"/>. 'is
    /// stronger' (line 1958) prints only when 21 beats the target's base
    /// Strength; the effect is added either way.
    /// </summary>
    private CampCastResult CastGiantStrength(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        var stronger = new AbilityEffectSpellService(random, moon)
            .ApplyGiantStrength(target);
        var result = CampCastResult.Success(spell, 1);
        return stronger
            ? result.WithPresentationEvents(TargetMessage(
                caster,
                target,
                spell,
                "is stronger"))
            : result;
    }

    private CampCastResult CastDispelMagic(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var casterLevel = CasterLevelRules.Calculate(
            caster,
            KnownSpellDefinitions.All.Single(
                candidate => candidate.Id == spell),
            moon: moon);
        var removed = 0;
        var messages = new List<SpellPresentationEvent>();
        // DECIDED (user, 2026-12-25): each target is dispelled, as DQK (spellfx.c spell_dispel_magic); CoK (magic.pas:1635-1637) read
        // spellTargets[1] on every pass.
        foreach (var target in targets)
        {
            var before = removed;
            foreach (var effect in target.Effects
                         .Where(effect => effect.Strength < 255)
                         .ToArray())
            {
                if (random.Next(1, 100) > DispelMagicRules.Chance(casterLevel, effect.Strength & 0x0f))
                {
                    continue;
                }

                // magic.pas:1650 RemoveEffect(tgt, eff^.id, eff) runs the
                // node's removal handler. Outside combat the combat-only
                // layers have nothing to act on, and 23 and 30 still need
                // RecalcStats (EffectRemovalResult
                // .HandlerIncomplete, NoncombatRemovalLayer).
                var removal = target.RemoveEffectWithResult(effect.Id, effect);
                if (!removal.Removed)
                {
                    continue;
                }
                if (removal.HandlerIncomplete)
                {
                    NoncombatRemovalLayer.Apply(
                        target,
                        effect.Id,
                        statsRecalculation);
                }
                removed++;
                // What the handler printed, such as a member collapsing as Slow Poison ends.
                messages.AddRange(removal.Messages
                    .Where(printed => printed.Kind == CreatureMessageKind.Creature)
                    .Select(printed => TargetMessage(caster, target, spell, printed.Text)));
            }
            if (removed > before)
            {
                messages.Add(TargetMessage(caster, target, spell, "is affected"));
            }
        }
        var result = CampCastResult.Success(spell, removed);
        return removed > 0
            ? result.WithPresentationEvents([.. messages])
            : result;
    }

    /// <summary>
    /// magic.pas:2171-2200 SpellFireShield on curChar: Hot is
    /// AddEffectWithMessage(curChar, 50, CalcSpellDuration(85), 0, 0, 0, 0,
    /// 'is protected') then effect 112 with no message; Cold is effect 54
    /// then 112, both with no message. Each call draws its own duration
    /// and runs condition 9 (fxengine.pas:1035-1056).
    /// </summary>
    private CampCastResult CastFireShield(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell,
        bool? hot)
    {
        if (hot is null)
        {
            return CampCastResult.Failure(
                spell,
                "Fire Shield requires a hot or cold flame choice.");
        }
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);
        var casterLevel = checked((byte)CasterLevelRules.Calculate(
            caster,
            definition,
            moon: moon));
        var messages = new List<SpellPresentationEvent>();
        var applied = 0;
        foreach (var (effect, message) in hot.Value
                     ? new[] { (new EffectId(EffectKind.FireShieldHot), "is protected"), (new EffectId(EffectKind.ShockAttacker), "") }
                     : [(new EffectId(EffectKind.FireShieldCold), ""), (new EffectId(EffectKind.ShockAttacker), "")])
        {
            var duration = MagicSpellRules.CalculateSpellDuration(
                caster,
                definition,
                random,
                inCombat: false,
            moon: moon);
            if (AddEffectWithMessage(
                    caster,
                    caster,
                    spell,
                    definition,
                    effect,
                    duration,
                    strength: 0,
                    onRemove: false,
                    saved: false,
                    casterLevel,
                    message,
                    messages))
            {
                applied++;
            }
        }
        return CampCastResult.Success(spell, applied)
            .WithPresentationEvents(messages.ToArray());
    }

    private static bool HasActiveLevel(
        Character character,
        CharacterClass characterClass)
    {
        var index = (int)characterClass;
        // DECIDED (user decision 2026-12-23): the source also counts the earlier class levels (classLevels2, dualClassThreshold); no CoK code sets them, so only the plain class level counts.
        return character.Progression.ClassLevels[index] > 0;
    }

    private CampCastResult CastEnlarge(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        CastEnlarge(caster, targets, spell, false);

    /// <summary>
    /// magic.pas:1255-1280 SpellEnlarge: no condition 9, so a Minor Globe
    /// does not stop it. AdjustForNewStrength decides; the target prints
    /// 'is stronger' or a lowercase 'is unaffected' through
    /// PrintCreatureMessage.
    /// </summary>
    private CampCastResult CastEnlarge(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell,
        bool usedItem)
    {
        var target = targets[0];
        var applied = new AbilityEffectSpellService(random, moon).ApplyEnlarge(
            caster,
            target,
            inCombat: false,
            usedItem);
        return CampCastResult.Success(spell, applied ? 1 : 0)
            .WithPresentationEvents(TargetMessage(
                caster,
                target,
                spell,
                applied ? "is stronger" : "is unaffected"));
    }

    /// <summary>
    /// magic.pas:1282-1296 SpellReduce: no condition 9. A failed save
    /// (type 4) removes the first Enlarge effect (12) with 'has been
    /// reduced'; otherwise nothing prints.
    /// </summary>
    private CampCastResult CastReduce(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        if (!new AbilityEffectSpellService(random, moon).ApplyReduce(target, caster))
        {
            return CampCastResult.Success(spell, 0);
        }

        return CampCastResult.Success(spell, 1)
            .WithPresentationEvents(TargetMessage(
                caster,
                target,
                spell,
                "has been reduced"));
    }

    private CampCastResult CastFriends(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        CastFriends(caster, targets, spell, false);

    /// <summary>
    /// magic.pas:1298-1305 SpellFriends: ResolveSpell(spell, RollDice(2,
    /// 4), True, 0, 0, 'is friendly'), the strength rolled first as an
    /// argument; then RecalcAbility(curChar, 5) recalculates the caster's
    /// Charisma.
    /// </summary>
    private CampCastResult CastFriends(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell,
        bool usedItem)
    {
        var strength = checked((byte)Roll(2, 4));
        var result = ResolveSpell(
            caster,
            spell,
            [targets[0]],
            effectStrength: strength,
            onRemove: true,
            message: "is friendly",
            usedItem: usedItem);
        new AbilityRecalculationService()
            .Recalculate(caster, Ability.Charisma);
        return result;
    }

    private CampCastResult CastCureSeriousWounds(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell) =>
        CastHealing(
            caster,
            targets[0],
            spell,
            Roll(2, 8) + 1 + (DeityRules.HealsBonus(caster.Identity.Deity) ? Roll(1, 8) : 0));

    // DECIDED (user, 2026-12-24, MG-1): DKK's Cure Critical Wounds (magic.pas:2227-2236, DKK): 3d8 plus 3, plus 1d8 for deity 4.
    // CoK magic.pas:2052-2057 is empty.
    private CampCastResult CastCureCriticalWounds(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var bonus = DeityRules.HealsBonus(caster.Identity.Deity) ? Roll(1, 8) + 3 : 3;
        return CastHealing(
            caster,
            targets[0],
            spell,
            bonus + Roll(3, 8));
    }

    // DECIDED (user, 2026-12-24, MG-1): DKK's Raise Dead (magic.pas:2265-2284, DKK); CoK magic.pas:2065-2070 is empty. A dead or
    // animated creature with Constitution to spare, and no Silvanesti or Qualinesti elf, gets up with 1 hit point and 1 less base
    // Constitution.
    private static CampCastResult CastRaiseDead(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        var constitution = target.Abilities[Ability.Constitution];
        if (target.Status is not (CreatureStatus.Dead or CreatureStatus.Animated) ||
            constitution.Base == 0 ||
            target.Identity.Race is Race.SilvanestiElf or Race.QualinestiElf)
        {
            return CampCastResult.Success(spell, 0, 0);
        }

        target.RemoveEffect(KnownEffectIds.Poisoned);
        target.Status = CreatureStatus.Okay;
        target.InPlay = true;
        target.Abilities[Ability.Constitution] = constitution.With(edit => edit.Base--);
        new AbilityRecalculationService().Recalculate(target, Ability.Constitution);
        target.CurrentHitPoints = 1;
        return CampCastResult.Success(spell, 1, 1)
            .WithPresentationEvents(TargetMessage(caster, target, spell, "is raised"));
    }

    private static SpellPresentationEvent TargetMessage(
        Character caster,
        Character target,
        SpellId spell,
        string message) =>
        new(
            SpellPresentationEventKind.TargetMessage,
            caster.Identity.Id,
            spell,
            target.Identity.Id,
            Text: $"{target.Identity.Name} {message}");

    private static CampCastResult CastHealing(
        Character caster,
        Character target,
        SpellId spell,
        int healing)
    {
        if (target.Status is not (
                CreatureStatus.Okay or
                CreatureStatus.Animated or
                CreatureStatus.Unconscious or
                CreatureStatus.Dying) ||
            target.CurrentHitPoints >= target.MaximumHitPoints)
        {
            return CampCastResult.Success(spell, healing, 0);
        }

        var missing = target.MaximumHitPoints - target.CurrentHitPoints;
        var applied = Math.Min(missing, healing);
        target.CurrentHitPoints = checked((byte)(target.CurrentHitPoints + applied));
        if (!target.InPlay && target.Status == CreatureStatus.Dying)
        {
            target.Status = CreatureStatus.Unconscious;
        }

        if (!target.InPlay && target.Status == CreatureStatus.Unconscious)
        {
            target.Status = CreatureStatus.Okay;
            target.InPlay = true;
        }

        return CampCastResult.Success(spell, healing, applied)
            .WithPresentationEvents(TargetMessage(
                caster,
                target,
                spell,
                target.CurrentHitPoints == target.MaximumHitPoints
                    ? "is fully healed"
                    : "is partially healed"));
    }

    private static CampCastResult CastSlowPoison(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        if (target.Status == CreatureStatus.Animated ||
            !target.HasEffect(KnownEffectIds.Poisoned))
        {
            return CampCastResult.Success(spell, 0);
        }

        if (target.CurrentHitPoints == 0)
        {
            target.CurrentHitPoints = 1;
        }

        target.Status = CreatureStatus.Okay;
        target.InPlay = true;
        target.RemoveEffect(KnownEffectIds.SlowPoison);
        target.AddEffect(new(KnownEffectIds.SlowPoison, 3_780, 255, 1));
        target.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 255, 1));
        return CampCastResult.Success(
                spell,
                0,
                targetRestored: true)
            .WithPresentationEvents(TargetMessage(
                caster,
                target,
                spell,
                "is affected"));
    }

    private static CampCastResult CastCureBlindness(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        // magic.pas:1560-1564: RemoveEffectWithMessage prints 'is Cured'
        // (fxengine.pas:712) before the spell's own 'can see'; outside
        // combat PrintNameStringAnim is PrintCreatureMessage(.., True)
        // (charhlp.pas:1288).
        var removed =
            targets[0].RemoveEffect(KnownEffectIds.Blind);
        var result = CampCastResult.Success(
            spell,
            removed ? 1 : 0);
        return removed
            ? result.WithPresentationEvents(
                TargetMessage(caster, targets[0], spell, "is Cured"),
                TargetMessage(caster, targets[0], spell, "can see"))
            : result;
    }

    /// <summary>
    /// magic.pas:1589-1595 SpellCureDisease (RemoveDiseaseEffects, lines
    /// 1574-1587).
    /// </summary>
    /// <remarks>
    /// PORT DEFECT: each RemoveEffectWithMessage (fxengine.pas:706-716)
    /// that finds its effect prints 'is Cured', so a target with both
    /// effect 34 and effect 43 prints it twice; the camp port prints it
    /// once. CombatSpellEffectDispatcher.DispatchCureDisease prints each.
    /// </remarks>
    private static CampCastResult CastCureDisease(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        var removed = 0;
        using (target.LockEffects())
        {
            removed += target.RemoveEffect(KnownEffectIds.Diseased) ? 1 : 0;
            if (target.RemoveEffect(KnownEffectIds.DiseaseStrength))
            {
                removed++;
                removed += target.RemoveEffect(KnownEffectIds.DiseaseHitPoints) ? 1 : 0;
                removed += target.RemoveEffect(KnownEffectIds.Helpless) ? 1 : 0;
                new StrengthRecalculationService().Recalculate(target);
            }
        }

        return removed > 0
            ? CampCastResult.Success(spell, removed)
                .WithPresentationEvents(TargetMessage(
                    caster,
                    target,
                    spell,
                    "is Cured"))
            : CampCastResult.Success(spell, 0);
    }

    private static CampCastResult CastNeutralizePoison(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var target = targets[0];
        if (target.Status == CreatureStatus.Animated ||
            !target.HasEffect(KnownEffectIds.Poisoned))
        {
            return CampCastResult.Success(spell, 0);
        }

        var removed = 0;
        removed += target.RemoveEffect(KnownEffectIds.Poisoned) ? 1 : 0;
        removed += target.RemoveEffect(KnownEffectIds.SlowPoison) ? 1 : 0;
        removed += target.RemoveEffect(KnownEffectIds.PoisonDamage) ? 1 : 0;
        if (target.CurrentHitPoints == 0)
        {
            target.CurrentHitPoints = 1;
        }

        target.InPlay = true;
        target.Status = CreatureStatus.Okay;
        return CampCastResult.Success(
                spell,
                removed,
                targetRestored: true)
            .WithPresentationEvents(TargetMessage(
                caster,
                target,
                spell,
                "is unpoisoned"));
    }

    private static CampCastResult CastRemoveCurse(
        Character caster,
        IReadOnlyList<Character> targets,
        SpellId spell)
    {
        var result = new RemoveCurseService().Remove(targets[0]);
        var cast = CampCastResult.Success(
            spell,
            result.EffectRemoved ? 1 : 0,
            itemsUnequipped: result.ItemsUnequipped);
        if (result.ItemsUnequipped > 0)
        {
            return cast.WithPresentationEvents(TargetMessage(
                caster,
                targets[0],
                spell,
                "has an item un-cursed"));
        }
        // magic.pas:1713-1714: RemoveEffectWithMessage prints 'is Cured'
        // (fxengine.pas:712) before the spell's own 'is un-cursed'.
        return result.EffectRemoved
            ? cast.WithPresentationEvents(
                TargetMessage(caster, targets[0], spell, "is Cured"),
                TargetMessage(caster, targets[0], spell, "is un-cursed"))
            : cast;
    }

    /// <summary>
    /// magic.pas:841-874 ResolveSpell for camp casts with no damage: each
    /// target in list order, null entries skipped, rolls its save when
    /// spellTbl's saveEffect is set, then takes the spell's effect through
    /// AddEffectWithMessage with CalcSpellDuration drawn as an argument
    /// (magic.pas:869-871). An effect strength of 0 means the caster level
    /// (magic.pas:851-852).
    /// </summary>
    /// <remarks>
    /// Lines 857-865 (rangeBase 255: an attack roll against the target)
    /// apply to no camp spell; the camp has no attack roll, so this throws
    /// for one.
    /// </remarks>
    private CampCastResult ResolveSpell(
        Character caster,
        SpellId spell,
        IReadOnlyList<Character?> targets,
        byte effectStrength = 0,
        bool onRemove = false,
        string message = "",
        bool usedItem = false)
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);
        if (definition.RangeBase == 255)
        {
            if (definition.SaveEffect != 0)
            {
                throw new InvalidOperationException(
                    $"Spell {spell.ChampionsNumber} needs an attack roll, which camp casting does not model.");
            }
            // magic.pas:857-864 rolls a touch attack here too. With no save effect and no damage a miss changes nothing, so
            // only the draw and AttackRoll's end of the caster's invisibility (fxengine.pas:562-587) remain.
            // Unimplemented: the attack-roll effect conditions (fxengine.pas:562-587) in camp.
            while (caster.RemoveEffect(KnownEffectIds.Invisibility))
            {
            }
            _ = random.Next(1, 20);
        }
        var casterLevel = checked((byte)CasterLevelRules.Calculate(
            caster,
            definition,
            usedItem: usedItem,
            moon: moon));
        var strength = effectStrength == 0 ? casterLevel : effectStrength;
        var messages = new List<SpellPresentationEvent>();
        var applied = 0;
        foreach (var target in targets)
        {
            if (target is null || definition.Effect == EffectKind.None)
            {
                continue;
            }
            var saved = definition.SaveEffect != 0 &&
                new SavingThrowService(random, moon).Roll(
                    target,
                    definition.SaveType,
                    opposingCharacter: caster).Saved;
            var duration = MagicSpellRules.CalculateSpellDuration(
                caster,
                definition,
                random,
                inCombat: false,
                usedItem: usedItem,
            moon: moon);
            if (AddEffectWithMessage(
                    caster,
                    target,
                    spell,
                    definition,
                    new(definition.Effect),
                    duration,
                    strength,
                    onRemove,
                    saved,
                    casterLevel,
                    message,
                    messages))
            {
                applied++;
            }
        }
        return CampCastResult.Success(spell, applied)
            .WithPresentationEvents(messages.ToArray());
    }

    /// <summary>
    /// fxengine.pas:1035-1056 AddEffectWithMessage: condition 9 (magic
    /// resistance, reflection, Cancel Damage, the immunities and Minor
    /// Globe, CombatEffectApplicationConditionService) or a negating save
    /// prints 'is Unaffected'; otherwise a timed first copy is replaced,
    /// the effect is added and a non-empty message prints.
    /// </summary>
    /// <returns>True when the effect was added.</returns>
    private bool AddEffectWithMessage(
        Character caster,
        Character target,
        SpellId spell,
        SpellDefinition definition,
        EffectId effect,
        ushort duration,
        byte strength,
        bool onRemove,
        bool saved,
        byte casterLevel,
        string message,
        List<SpellPresentationEvent> messages)
    {
        var pending = new CombatEffectApplicationConditionService(random)
            .Apply(
                target,
                caster,
                definition,
                effect,
                casterLevel,
                DamageElement.None,
                out var reflected);
        var resolved = reflected ? caster : target;
        if (pending is null || saved && definition.SaveEffect == 1)
        {
            messages.Add(TargetMessage(caster, resolved, spell, "is Unaffected"));
            return false;
        }
        resolved.RemoveFirstCopyIfTimed(effect);
        // PORT DEFECT: fxengine.pas:637-655 AddEffect runs no handler. The
        // camp runs the effect's add handler, as it always has, so what the
        // handler sets (Shield's armor class 57, Friends' Charisma) shows
        // at once instead of at the next recalculation.
        resolved.AddEffectWithLifecycle(new(
            effect,
            duration,
            strength,
            onRemove ? (byte)1 : (byte)0));
        if (message.Length != 0)
        {
            messages.Add(TargetMessage(caster, resolved, spell, message));
        }
        return true;
    }

    private int Roll(int count, int sides)
    {
        var result = 0;
        for (var index = 0; index < count; index++)
        {
            result += random.Next(1, sides);
        }

        return result;
    }
}
