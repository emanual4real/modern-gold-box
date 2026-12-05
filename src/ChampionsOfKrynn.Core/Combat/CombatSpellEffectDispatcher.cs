using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatSpellEffectDispatcher
{
    private readonly CombatSpellCatalog catalog;
    private readonly SavingThrowService savingThrows;
    private readonly IRandom random;
    private readonly EffectModifierService effects = new();
    private readonly IReadOnlyDictionary<EffectId, Action<CombatantState, CombatSpellProfile>> handlers =
        new Dictionary<EffectId, Action<CombatantState, CombatSpellProfile>>
        {
            [KnownEffectIds.Bless] = AddEffect,
            [KnownEffectIds.Curse] = AddEffect,
            [KnownEffectIds.SpiritualHammer] = ApplySpiritualHammer,
            [KnownEffectIds.Charm] = AddEffect,
            [KnownEffectIds.PoisonDamage] = AddEffect,
            [KnownEffectIds.SlowPoison] = AddSlowPoison,
            [KnownEffectIds.Invisibility] = AddEffect,
            [KnownEffectIds.Blinking] = AddEffect,
            [KnownEffectIds.Helpless] = ApplyHelpless,
            [KnownEffectIds.Animated] = AddEffect,
            [KnownEffectIds.Blind] = AddEffect,
            [KnownEffectIds.Diseased] = AddEffect,
            [KnownEffectIds.Coughing] = ApplyCoughing,
            [KnownEffectIds.Cursed] = AddEffect,
            [KnownEffectIds.HelplessFiftyThree] = ApplyHelpless,
            [KnownEffectIds.Hasted] = ApplyHaste,
            [KnownEffectIds.Slowed] = AddEffect,
            [KnownEffectIds.Berserk] = ApplyBerserk,
            [KnownEffectIds.ConfusedBerserk] = AddEffect,
            [KnownEffectIds.RenewInvisibility] = RenewInvisibility,
            [KnownEffectIds.LastingInvisibility] = AddLastingInvisibility,
        };

    public CombatSpellEffectDispatcher(
        CombatSpellCatalog catalog,
        IRandom random)
    {
        this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        this.random = random ?? throw new ArgumentNullException(nameof(random));
        savingThrows = new(random);
    }

    public CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatSpellCastOutcome cast)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(cast);
        if (!cast.Completed)
        {
            throw new InvalidOperationException("Only completed casts can dispatch effects.");
        }

        var target = session.GetCombatant(cast.Target);
        var profile = catalog.Get(cast.Spell);
        var spell = KnownSpellDefinitions.All.FirstOrDefault(definition =>
            definition.Id == profile.Spell);
        if (profile.TargetMode == CombatSpellTargetMode.OneSide)
        {
            var caster = session.GetCombatant(cast.Caster);
            var applications = new CastOneSideService(random).Apply(
                session,
                caster,
                cast.Spell,
                cast.Spell.Value == 2 ? "is Cursed" : "is Blessed",
                cast.Source);
            return WithPresentationEvents(
                cast,
                new(
                    cast,
                    null,
                    0,
                    applications.Count,
                    KnownSpellDefinitions.All
                        .Single(definition => definition.Id == cast.Spell)
                        .Effect is { } effect
                        ? new EffectId(effect)
                        : null,
                    SideApplications: applications));
        }
        if (target.Character.HasEffect(KnownEffectIds.MinorGlobe) &&
            spell is { Level: < 4 })
        {
            return WithPresentationEvents(
                cast,
                new(
                    cast,
                    null,
                    0,
                    0,
                    null,
                    MinorGlobeNullified: true));
        }
        if (profile.TargetMode == CombatSpellTargetMode.AbilityEffect)
        {
            var usedItem = cast.Source?.Kind ==
                SpellCastSourceKind.Item;
            var service = new AbilityEffectSpellService(random);
            SavingThrowResult? abilitySave = null;
            var applied = false;
            switch (cast.Spell.Value)
            {
                case 12:
                    applied = service.ApplyEnlarge(
                        session.GetCombatant(cast.Caster).Character,
                        target.Character,
                        inCombat: true,
                        usedItem);
                    break;
                case 13:
                    (applied, abilitySave) =
                        service.TryApplyReduce(target.Character);
                    break;
                case 14:
                    applied = service.ApplyFriends(
                        session.GetCombatant(cast.Caster).Character,
                        target.Character,
                        inCombat: true,
                        usedItem) != 0;
                    break;
            }
            var effect = cast.Spell.Value switch
            {
                12 => KnownEffectIds.StrengthBonusTwelve,
                14 => KnownEffectIds.Friends,
                _ => (EffectId?)null,
            };
            var targetMessage = cast.Spell.Value switch
            {
                12 => applied ? "is stronger" : "is Unaffected",
                13 => applied ? "has been reduced" : null,
                14 => "is friendly",
                _ => null,
            };
            return WithPresentationEvents(
                cast,
                new(
                    cast,
                    abilitySave,
                    0,
                    applied ? 1 : 0,
                    applied ? effect : null,
                    PresentationEvents: targetMessage is null
                        ? null
                        : [
                            new(
                                SpellPresentationEventKind.TargetMessage,
                                cast.Caster,
                                cast.Spell,
                                cast.Target,
                                Text: $"{target.Character.Identity.Name} {targetMessage}"),
                        ]));
        }
        if (profile.TargetMode == CombatSpellTargetMode.ResolvedSingle)
        {
            var usedItem =
                cast.Source?.Kind == SpellCastSourceKind.Item;
            var damage = profile.DamageMode ==
                         CombatSpellDamageMode.CasterLevel
                ? checked((byte)CasterLevelRules.Calculate(
                    session.GetCombatant(cast.Caster).Character,
                    spell!,
                    usedItem: usedItem))
                : checked((byte)Math.Max(
                    0,
                    Roll(profile.DiceCount, profile.DiceSides) +
                    profile.Modifier));
            var applications = new ResolveSpellService(random)
                .Resolve(
                    session.GetCombatant(cast.Caster),
                    cast.Spell,
                    [target],
                    damage: damage,
                    elementMask: profile.ElementMask,
                    targetMessage: profile.EffectMessage,
                    usedItem: usedItem);
            var application = SingleApplication(
                applications.Applications);
            return WithPresentationEvents(
                cast,
                new(
                    cast,
                    null,
                    damage,
                    application.EffectApplied
                        ? 1
                        : application.DamageApplied,
                    application.Effect.Value == 0
                        ? null
                        : application.Effect,
                    SideApplications:
                        applications.Applications));
        }
        SavingThrowResult? save = null;
        if (profile.SaveType is { } saveType)
        {
            save = savingThrows.Roll(
                target.Character,
                saveType,
                (sbyte)Math.Clamp(
                    effects.GetElementalSaveModifier(target.Character, profile.Element),
                    sbyte.MinValue,
                    sbyte.MaxValue),
                session.GetCombatant(cast.Caster).Character);
            if (save.Saved && profile.SaveNegates)
            {
                return WithPresentationEvents(
                    cast,
                    new(cast, save, 0, 0, null));
            }
        }

        var rolled = Roll(profile.DiceCount, profile.DiceSides) + profile.Modifier;
        rolled = Math.Max(0, rolled);
        if (spell is { RangeBase: 255 } &&
            profile.EffectKind == CombatSpellEffectKind.Damage)
        {
            var attack = new CombatAttackCommand(random);
            var applications = new ResolveSpellService(
                random,
                (_, defender) => attack.RollSpellHit(
                    session,
                    session.GetCombatant(cast.Caster),
                    defender))
                .Resolve(
                    session.GetCombatant(cast.Caster),
                    cast.Spell,
                    [target],
                    damage: checked((byte)rolled),
                    elementMask: profile.ElementMask,
                    usedItem:
                        cast.Source?.Kind ==
                        SpellCastSourceKind.Item);
            var application = SingleApplication(applications.Applications);
            return WithPresentationEvents(
                cast,
                new(
                    cast,
                    null,
                    rolled,
                    application.DamageApplied,
                    null,
                    SideApplications:
                        applications.Applications));
        }

        var result = profile.EffectKind switch
        {
            CombatSpellEffectKind.None => new(cast, save, 0, 0, null),
            CombatSpellEffectKind.Heal => DispatchHealing(cast, target, save, rolled),
            CombatSpellEffectKind.Damage => DispatchDamage(
                cast,
                target,
                save,
                effects.ModifyDamage(
                    target.Character,
                    rolled,
                    profile.DiceCount,
                    profile.Element,
                    save is { Saved: true })),
            CombatSpellEffectKind.AddEffect => DispatchEffect(session, cast, target, save, profile),
            _ => throw new InvalidOperationException("Unsupported combat spell effect kind."),
        };
        return WithPresentationEvents(cast, result);
    }

    private static ResolveSpellApplication SingleApplication(
        IReadOnlyList<ResolveSpellApplication> applications) =>
        applications.Count == 1
            ? applications[0]
            : throw new InvalidOperationException(
                "A single-target spell produced an invalid application count.");

    private static CombatSpellEffectResult WithPresentationEvents(
        CombatSpellCastOutcome cast,
        CombatSpellEffectResult result) =>
        result with
        {
            PresentationEvents = result.PresentationEvents is { Count: > 0 }
                ? [
                    .. cast.PresentationEvents ?? [],
                    .. result.PresentationEvents,
                ]
                : cast.PresentationEvents,
        };

    private static CombatSpellEffectResult DispatchHealing(
        CombatSpellCastOutcome cast,
        CombatantState target,
        SavingThrowResult? save,
        int rolled)
    {
        var missing = target.Character.MaximumHitPoints -
            target.Character.CurrentHitPoints;
        var applied = Math.Max(0, Math.Min(rolled, missing));
        target.Character.CurrentHitPoints = checked(
            (byte)(target.Character.CurrentHitPoints + applied));
        return new(cast, save, rolled, applied, null);
    }

    private static CombatSpellEffectResult DispatchDamage(
        CombatSpellCastOutcome cast,
        CombatantState target,
        SavingThrowResult? save,
        int rolled)
    {
        var damage = save is { Saved: true } ? rolled / 2 : rolled;
        var applied = Math.Min(damage, target.Character.CurrentHitPoints);
        target.Character.CurrentHitPoints = checked(
            (byte)(target.Character.CurrentHitPoints - applied));
        if (target.Character.CurrentHitPoints == 0)
        {
            target.Character.Status = CreatureStatus.Unconscious;
            target.Character.InPlay = false;
        }

        return new(cast, save, rolled, applied, null);
    }

    private CombatSpellEffectResult DispatchEffect(
        CombatSession session,
        CombatSpellCastOutcome cast,
        CombatantState target,
        SavingThrowResult? save,
        CombatSpellProfile profile)
    {
        if (profile.Effect is not { } effect)
        {
            throw new InvalidOperationException("Add-effect spells require an effect ID.");
        }

        if ((effect.Value is 11 or 31 or 53 &&
            target.Character.HasEffect(KnownEffectIds.ImmuneSleepCharm)) ||
            (effect.Value == 52 &&
            target.Character.HasEffect(KnownEffectIds.ImmuneParalysis)) ||
            (effect.Value is 52 or 55 &&
            target.Character.HasEffect(KnownEffectIds.ImmuneParalysisPoison)) ||
            (effect.Value is 11 or 31 or 53 &&
            target.Character.Identity.Race is
                Race.SilvanestiElf or Race.QualinestiElf or Race.HalfElf &&
            target.Character.HasEffect(KnownEffectIds.ElfResistance) &&
            random.Next(1, 100) <= 90) ||
            (effect.Value is 11 or 31 or 53 &&
            target.Character.Identity.Race == Race.HalfElf &&
            target.Character.HasEffect(KnownEffectIds.HalfElfResistance) &&
            random.Next(1, 100) <= 30))
        {
            return new(cast, save, 0, 0, null);
        }

        if (effect == KnownEffectIds.Confusion)
        {
            var berserkApplied = ApplyConfusion(target, profile);
            return new(
                cast,
                save,
                0,
                1,
                effect,
                BerserkApplied: berserkApplied);
        }

        if (effect == KnownEffectIds.DragonFear)
        {
            var affected = ApplyDragonFear(session, target);
            return new(cast, save, 0, 1, effect,
                DragonFearAffectedCharacterIds: affected);
        }

        if (effect == KnownEffectIds.ReflectSpell)
        {
            var reflects = profile.Area > 14 ||
                (profile.Area < 8 && random.Next(1, 10) == 1);
            var reflectedCast = reflects
                ? cast with { Target = cast.Caster }
                : null;
            return new(
                cast,
                save,
                0,
                1,
                effect,
                ReflectedTarget: reflects ? cast.Caster : null,
                ReflectedCast: reflectedCast);
        }

        if (effect == KnownEffectIds.RandomDispelMagic)
        {
            var triggered = random.Next(1, 20) == 1;
            var dispelled = triggered
                ? DispelMagic(session, cast.Caster, target)
                : [];
            return new(cast, save, 0, 1, effect,
                DispelMagicTriggered: triggered,
                DispelledEffectIds: dispelled);
        }

        if (effect == KnownEffectIds.GateInDeadAllies)
        {
            var gated = GateInDeadAllies(session, target);
            return new(cast, save, 0, 1, effect,
                GatedInCharacterIds: gated);
        }

        if (effect == KnownEffectIds.EvilStench)
        {
            var affected = ApplyEvilStench(session, target);
            return new(cast, save, 0, 1, effect,
                StenchAffectedCharacterIds: affected);
        }

        if (effect == KnownEffectIds.FrightenAllEnemies)
        {
            var affected = ApplyFrightenAllEnemies(session, target);
            return new(cast, save, 0, 1, effect,
                FrightenedCharacterIds: affected);
        }

        if (effect == KnownEffectIds.Immolate)
        {
            var damage = ApplyImmolate(session, target);
            return new(cast, save, 0, 1, effect,
                ImmolateDamage: damage);
        }

        if (effect == KnownEffectIds.ZapNearbyEnemy)
        {
            var (nearby, damage) = ApplyZapNearbyEnemy(session, target);
            return new(cast, save, 0, 1, effect,
                ZapNearbyTarget: nearby,
                ZapNearbyDamage: damage);
        }

        if (effect == KnownEffectIds.CreateAcidPool)
        {
            var pool = ApplyCreateAcidPool(session, target);
            return new(cast, save, 0, 1, effect,
                AcidPoolPosition: pool.Position,
                AcidPoolDuration: pool.Duration);
        }

        if (effect == KnownEffectIds.ReviveAsMad)
        {
            ApplyReviveAsMad(target);
            return new(cast, save, 0, 1, effect);
        }

        if (!handlers.TryGetValue(effect, out var handler))
        {
            throw new InvalidOperationException(
                $"Combat effect handler {effect.Value} is not implemented.");
        }

        handler(target, profile);
        return new(
            cast,
            save,
            0,
            1,
            effect,
            BerserkApplied: effect == KnownEffectIds.Berserk);
    }

    private int Roll(byte count, byte sides)
    {
        if (count == 0)
        {
            return 0;
        }

        ArgumentOutOfRangeException.ThrowIfZero(sides);
        var total = 0;
        for (var die = 0; die < count; die++)
        {
            total += random.Next(1, sides);
        }

        return total;
    }

    private static void ApplyHelpless(
        CombatantState target,
        CombatSpellProfile profile)
    {
        // effhndlr.pas:734-740 ends the creature's actions.
        target.EndActions();
        AddEffect(target, profile);
    }

    private (CombatPosition? Position, byte? Duration) ApplyCreateAcidPool(
        CombatSession session,
        CombatantState creature)
    {
        // effhndlr.pas:1522-1569 creates a pool only for a down/out-of-play
        // creature, counts owned pools, and adds effect 80 for 1d6 minutes.
        if (creature.Character.CurrentHitPoints > 0 &&
            creature.IsInPlay)
        {
            return (null, null);
        }

        var ownedCount = (byte)creature.Character.Effects.Count(effect =>
            effect.Id == KnownEffectIds.RemoveAcidPool);
        var duration = (byte)Math.Clamp(Roll(1, 6), 1, 6);
        creature.Character.AddEffect(new(
            KnownEffectIds.RemoveAcidPool,
            duration,
            ownedCount,
            1));
        var node = session.CreateAcidPool(creature, ownedCount);
        return (node?.Position, duration);
    }

    private (CharacterId? Target, int Damage) ApplyZapNearbyEnemy(
        CombatSession session,
        CombatantState emitter)
    {
        // effhndlr.pas:1440-1469 finds the first opposing adjacent creature,
        // deals 2d6, and ends the emitter's actions.
        var target = session
            .GetAdjacentEnemyTargets(emitter.Character.Identity.Id)
            .FirstOrDefault()
            ?.Target;
        target ??= session.Combatants.FirstOrDefault(candidate =>
            candidate.IsInPlay &&
            !ReferenceEquals(candidate, emitter) &&
            candidate.Side != emitter.Side &&
            CombatGeometry.ChebyshevDistance(
                emitter.Position,
                candidate.Position) <= 1);
        if (target is null)
        {
            return (null, 0);
        }

        var damage = Roll(2, 6);
        var result = CombatDamageService.Apply(target, damage);
        emitter.EndActions();
        return (target.Character.Identity.Id, result.Applied);
    }

    private IReadOnlyDictionary<CharacterId, int> ApplyImmolate(
        CombatSession session,
        CombatantState emitter)
    {
        // effhndlr.pas:1278-1293 applies 1d6 to every in-play adjacent creature.
        var damageById = new Dictionary<CharacterId, int>();
        foreach (var nearby in session.Combatants.Where(candidate =>
            candidate.IsInPlay &&
            !ReferenceEquals(candidate, emitter) &&
            CombatGeometry.ChebyshevDistance(
                emitter.Position,
                candidate.Position) <= 1))
        {
            var rolled = Roll(1, 6);
            var result = CombatDamageService.Apply(nearby, rolled);
            damageById[nearby.Character.Identity.Id] = result.Applied;
        }
        return damageById;
    }

    private static void ApplySpiritualHammer(
        CombatantState target,
        CombatSpellProfile profile)
    {
        AddEffect(target, profile);
        if (target.Character.Inventory.Count >= 16)
        {
            return;
        }

        var existing = target.Character.Inventory.FirstOrDefault(item =>
            item.Type == KnownItemTypes.SpiritualHammer &&
            item.ThirdNameId == 121);
        if (existing is not null)
        {
            return;
        }

        var allocatedId = 0;
        for (var candidate = 1; candidate <= byte.MaxValue; candidate++)
        {
            if (!target.Character.Inventory.Any(item => item.Id.Value == candidate))
            {
                allocatedId = candidate;
                break;
            }
        }
        if (allocatedId == 0)
        {
            return;
        }
        var hammer = new Item(
            new(allocatedId),
            "Spiritual Hammer",
            KnownItemTypes.SpiritualHammer,
            new StandardItemData(0, KnownEffectIds.SpiritualHammer, 0x80),
            secondNameId: 6,
            thirdNameId: 121)
        {
            Plus = 1,
            Quantity = 1,
        };
        target.Character.AddItem(hammer);
    }

    private static void ApplyReviveAsMad(CombatantState target)
    {
        if (target.Character.Status == CreatureStatus.Okay)
        {
            return;
        }

        // effhndlr.pas:860-873 revives the down creature at 20 HP,
        // adds the animated transformation effects, and clears memorized spells.
        target.Character.Status = CreatureStatus.Okay;
        target.Character.InPlay = true;
        target.Character.CurrentHitPoints = 20;
        target.Character.AddEffect(new(
            KnownEffectIds.Animated,
            0,
            255,
            0));
        target.Character.AddEffect(new(
            KnownEffectIds.Immolate,
            0,
            255,
            0));
        target.Character.AddEffect(new(
            KnownEffectIds.CombatBonus,
            0,
            255,
            0));
        target.Character.AddEffect(new(
            KnownEffectIds.EndTransformation,
            6,
            255,
            1));
        target.Character.RemoveEffect(KnownEffectIds.ReviveAsMad);
        target.Character.Spells.ClearMemorized();
    }

    private static void AddEffect(
        CombatantState target,
        CombatSpellProfile profile)
    {
        target.Character.AddEffectWithLifecycle(new(
            profile.Effect!.Value,
            profile.EffectDuration,
            profile.EffectStrength,
            profile.OnRemove));
    }

    private IReadOnlyList<CharacterId> ApplyFrightenAllEnemies(
        CombatSession session,
        CombatantState emitter)
    {
        // effhndlr.pas:1839-1867 frightens opposing creatures
        // without effects 92, 111, or 119.
        var affected = new List<CharacterId>();
        foreach (var target in session.Combatants.Where(candidate =>
            candidate.IsInPlay &&
            candidate.Side != emitter.Side))
        {
            if (target.Character.HasEffect(KnownEffectIds.GenericNoOpNinetyTwo) ||
                target.Character.HasEffect(KnownEffectIds.Fear) ||
                target.Character.HasEffect(KnownEffectIds.AttackPenaltyOne))
            {
                continue;
            }

            if (target.Character.Progression.HighestLevel <= 3)
            {
                target.Character.AddEffect(new(
                    KnownEffectIds.Fear,
                    0,
                    255,
                    1));
                target.Turned = true;
                target.Target = null;
                target.Character.Runtime.QuickFight = 1;
                if (target.Character.Identity.Npc <= 0x7f)
                {
                    target.Character.Identity.SetNpc(0xb3);
                }
                affected.Add(target.Character.Identity.Id);
            }
            else
            {
                var save = savingThrows.Roll(
                    target.Character,
                    4,
                    0,
                    emitter.Character);
                if (!save.Saved)
                {
                    target.Character.AddEffect(new(
                        KnownEffectIds.AttackPenaltyOne,
                        0,
                        255,
                        1));
                    affected.Add(target.Character.Identity.Id);
                }
            }
        }
        return affected;
    }

    private IReadOnlyList<CharacterId> ApplyEvilStench(
        CombatSession session,
        CombatantState emitter)
    {
        // effhndlr.pas:1747-1764 applies effect 118 to the emitter,
        // not the affected enemy, after a failed type-4 save.
        var affected = new List<CharacterId>();
        var adjacent = session
            .GetAdjacentEnemyTargets(emitter.Character.Identity.Id)
            .Select(entry => entry.Target)
            .ToList();
        if (adjacent.Count == 0)
        {
            adjacent = session.Combatants
                .Where(candidate =>
                    candidate.IsInPlay &&
                    candidate.Side != emitter.Side &&
                    CombatGeometry.ChebyshevDistance(
                        emitter.Position,
                        candidate.Position) <= 1)
                .ToList();
        }

        foreach (var target in adjacent)
        {
            if (target.Character.HasEffect(KnownEffectIds.AttackPenaltyTwo))
            {
                continue;
            }

            var save = savingThrows.Roll(
                target.Character,
                4,
                0,
                emitter.Character);
            if (save.Saved)
            {
                continue;
            }

            if (!emitter.Character.HasEffect(KnownEffectIds.AttackPenaltyTwo))
            {
                emitter.Character.AddEffect(new(
                    KnownEffectIds.AttackPenaltyTwo,
                    0,
                    255,
                    0));
            }
            affected.Add(target.Character.Identity.Id);
        }

        return affected;
    }

    private IReadOnlyList<EffectId> DispelMagic(
        CombatSession session,
        CharacterId casterId,
        CombatantState target)
    {
        var caster = session.GetCombatant(casterId);
        var spell = KnownSpellDefinitions.All.First(
            definition => definition.Id == new SpellId(41));
        var casterLevel = CasterLevelRules.Calculate(
            caster.Character,
            spell);
        var removed = new List<EffectId>();
        foreach (var effect in target.Character.Effects.ToArray())
        {
            if (effect.Strength >= 255)
            {
                continue;
            }

            var effectLevel = effect.Strength & 0x0f;
            var chance = casterLevel > effectLevel
                ? 50 + (casterLevel - effectLevel) * 5
                : casterLevel < effectLevel
                    ? 50 - (effectLevel - casterLevel) * 2
                    : 50;
            if (random.Next(1, 100) <= chance &&
                target.Character.RemoveEffectNode(effect))
            {
                removed.Add(effect.Id);
            }
        }

        return removed;
    }

    private static IReadOnlyList<CharacterId> GateInDeadAllies(
        CombatSession session,
        CombatantState creature)
    {
        if (creature.Character.CurrentHitPoints >=
            creature.Character.MaximumHitPoints / 2)
        {
            return [];
        }

        var gated = new List<CharacterId>();
        foreach (var candidate in session.Combatants
            .Where(candidate =>
                candidate.Side != creature.Side &&
                !candidate.IsInPlay &&
                candidate.Character.Status == CreatureStatus.Removed))
        {
            var position = FindGatePlacement(session, creature.Position);
            if (position is null)
            {
                continue;
            }

            candidate.Character.Status = CreatureStatus.Okay;
            candidate.Character.InPlay = true;
            candidate.Character.CurrentHitPoints =
                candidate.Character.MaximumHitPoints;
            candidate.MoveTo(position.Value);
            gated.Add(candidate.Character.Identity.Id);
            creature.Character.RemoveEffect(KnownEffectIds.GateInDeadAllies);
            break;
        }

        return gated;
    }

    private static CombatPosition? FindGatePlacement(
        CombatSession session,
        CombatPosition origin)
    {
        var offsets = new[]
        {
            (1, 0), (1, 1), (0, 1), (-1, 1),
            (-1, 0), (-1, -1), (0, -1), (1, -1),
        };
        foreach (var (dx, dy) in offsets)
        {
            var position = new CombatPosition(origin.X + dx, origin.Y + dy);
            if (position.X is < 0 or > 49 ||
                position.Y is < 0 or > 24)
            {
                continue;
            }

            if (session.Combatants.Any(candidate =>
                candidate.IsInPlay &&
                candidate.Position == position))
            {
                continue;
            }

            return position;
        }

        return null;
    }

    private IReadOnlyList<CharacterId> ApplyDragonFear(
        CombatSession session,
        CombatantState dragon)
    {
        // effhndlr.pas:409-415 frightens adjacent opposing creatures.
        var affected = new List<CharacterId>();
        var adjacent = session
            .GetAdjacentEnemyTargets(dragon.Character.Identity.Id)
            .Select(entry => entry.Target)
            .ToList();
        if (adjacent.Count == 0)
        {
            adjacent = session.Combatants
                .Where(candidate =>
                    candidate.IsInPlay &&
                    candidate.Side != dragon.Side &&
                    CombatGeometry.ChebyshevDistance(
                        dragon.Position,
                        candidate.Position) <= 1)
                .ToList();
        }

        foreach (var target in adjacent)
        {
            if (target.Character.HasEffect(KnownEffectIds.GenericNoOpNinetyTwo))
            {
                continue;
            }

            var save = savingThrows.Roll(
                target.Character,
                4,
                0,
                dragon.Character);
            if (save.Saved)
            {
                continue;
            }

            target.Character.AddEffect(new(
                KnownEffectIds.Fear,
                0,
                0,
                1));
            target.Turned = true;
            target.Target = null;
            target.Character.Runtime.QuickFight = 1;
            if (target.Character.Identity.Npc <= 0x7f)
            {
                target.Character.Identity.SetNpc(0xb3);
            }
            affected.Add(target.Character.Identity.Id);
        }
        return affected;
    }

    private static void ApplyCoughing(
        CombatantState target,
        CombatSpellProfile profile)
    {
        AddEffect(target, profile);
        target.CanCast = false;
        target.ItemUseAllowed = false;
        target.Character.Runtime.FrontArmorClass = 50;
        target.Character.Runtime.RearArmorClass = 50;
        target.RearArmorClass = 50;
    }

    private bool ApplyConfusion(
        CombatantState target,
        CombatSpellProfile profile)
    {
        target.Character.AddEffect(new(
            KnownEffectIds.Confusion,
            profile.EffectDuration,
            profile.EffectStrength,
            profile.OnRemove));
        var roll = random.Next(1, 100);
        if (roll <= 10)
        {
            target.Turned = true;
            target.Target = null;
            target.Character.Runtime.QuickFight = 1;
            if (target.Character.Identity.Npc <= 0x7f)
            {
                target.Character.Identity.SetNpc(0xb3);
            }
            target.Character.AddEffect(new(
                KnownEffectIds.Fear,
                profile.EffectDuration,
                255,
                1));
        }
        else if (roll <= 60)
        {
            target.Character.AddEffect(new(
                KnownEffectIds.Helpless,
                profile.EffectDuration,
                0,
                0));
        }
        else if (roll <= 80)
        {
            ApplyBerserk(target, profile);
            return true;
        }
        return false;
    }

    private static void ApplyBerserk(
        CombatantState target,
        CombatSpellProfile profile)
    {
        target.Character.AddEffect(new(
            KnownEffectIds.Berserk,
            profile.EffectDuration,
            profile.EffectStrength,
            profile.OnRemove));
        target.Character.Runtime.QuickFight = 1;
        target.Target = null;
        if (target.Character.Identity.Npc <= 0x7f ||
            target.Character.Identity.Npc == 0xb3)
        {
            target.Character.Identity.SetNpc(0xb3);
        }
        else
        {
            target.Character.Identity.SetNpc(0xb2);
        }
        target.Character.Runtime.Hostile =
            unchecked((sbyte)(target.Character.Runtime.Hostile ^ 1));
    }

    private static void ApplyHaste(
        CombatantState target,
        CombatSpellProfile profile)
    {
        var first = target.Character.Effects.FirstOrDefault(effect =>
            effect.Id == KnownEffectIds.Hasted);
        if (first is null)
        {
            target.Character.AddEffect(new(
                KnownEffectIds.Hasted,
                profile.EffectDuration,
                (byte)(profile.EffectStrength | 0x10),
                profile.OnRemove));
            target.Character.Identity.Age =
                checked((ushort)(target.Character.Identity.Age + 1));
        }
        else
        {
            target.Character.AddEffect(new(
                KnownEffectIds.Hasted,
                profile.EffectDuration,
                (byte)(profile.EffectStrength | 0x10),
                profile.OnRemove));
        }
    }

    private static void RenewInvisibility(
        CombatantState target,
        CombatSpellProfile profile)
    {
        target.Character.AddEffect(new(
            KnownEffectIds.Invisibility,
            12,
            1,
            0));
    }

    private static void AddLastingInvisibility(
        CombatantState target,
        CombatSpellProfile profile)
    {
        // effhndlr.pas:2021-2024 adds Invisibility with 255 duration/strength.
        target.Character.AddEffect(new(
            KnownEffectIds.Invisibility,
            255,
            255,
            0));
    }

    private static void AddSlowPoison(
        CombatantState target,
        CombatSpellProfile profile)
    {
        AddEffect(target, profile);
        if (!target.Character.HasEffect(KnownEffectIds.PoisonDamage))
        {
            target.Character.AddEffect(new(
                KnownEffectIds.PoisonDamage,
                10,
                profile.EffectStrength,
                1));
        }
    }
}
