using ModernGoldBox.Core.Characters;
using Krynn.Core.SavingThrows;
using Krynn.Core.Characters;
using Krynn.Core.Deities;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatSpellEffectDispatcher
{
    private readonly CombatSpellCatalog catalog;
    private readonly IRandom random;
    private readonly DiceRoller dice;
    private readonly CombatAdjacencyEffectService adjacency;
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
            // fxengine.pas:636-655 AddEffect only links the node; EffHasted's
            // first-trigger aging and 'ages' wait for condition 18
            // (RateEffectService).
            [KnownEffectIds.Hasted] = AddEffect,
            [KnownEffectIds.Slowed] = AddEffect,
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
        dice = new(random);
        adjacency = new(random);
    }

    /// <summary>
    /// Runs a completed cast's handler. The result's
    /// <see cref="CombatSpellEffectResult.Events"/> holds the session's
    /// undrained events, then the cast's own steps (line, facing, flight),
    /// then everything the handler records, in source order.
    /// </summary>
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

        foreach (var presentation in cast.PresentationEvents ?? [])
        {
            session.RecordEvent(
                new CombatSpellPresentationEvent(presentation));
        }
        var result = DispatchCast(session, cast);
        return result with { Events = session.TakeEvents() };
    }

    private CombatSpellEffectResult DispatchCast(
        CombatSession session,
        CombatSpellCastOutcome cast)
    {
        var profile = catalog.Get(cast.Spell);
        if (profile.EmptySourceHandler)
        {
            // magic.pas:972: spellDispatch runs the handler after the
            // targeting, facing, RemoveSpell and "casts" steps; an empty
            // handler adds nothing, so no Minor Globe, save or roll.
            return WithPresentationEvents(
                cast,
                new(cast, null, 0, 0, null));
        }
        if (profile.TeleportsCaster)
        {
            return WithPresentationEvents(
                cast,
                RecordMessages(
                    session,
                    DispatchDimensionDoor(session, cast)));
        }
        var spell = KnownSpellDefinitions.Find(profile.Spell);
        if (profile.TargetMode == CombatSpellTargetMode.OneSide)
        {
            var caster = session.GetCombatant(cast.Caster);
            var applications = new CastOneSideService(random).Apply(
                session,
                caster,
                cast.Spell,
                cast.Spell.ChampionsNumber == 2 ? "is Cursed" : "is Blessed",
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
        if (profile.TargetMode == CombatSpellTargetMode.EffectToTargets)
        {
            return WithPresentationEvents(
                cast,
                DispatchEffectToTargets(
                    session,
                    cast,
                    profile,
                    cast.AreaTargets ?? [cast.Target]));
        }
        if (profile.TargetMode == CombatSpellTargetMode.Confusion)
        {
            return WithPresentationEvents(
                cast,
                DispatchConfusion(
                    session,
                    cast,
                    profile,
                    cast.AreaTargets ?? [cast.Target]));
        }
        if (profile.TargetMode == CombatSpellTargetMode.Fear)
        {
            return WithPresentationEvents(
                cast,
                DispatchFear(session, cast, profile));
        }
        if (profile.TargetMode == CombatSpellTargetMode.ConeOfCold)
        {
            return WithPresentationEvents(
                cast,
                DispatchConeOfCold(session, cast, profile, spell!));
        }
        if (profile.TargetMode == CombatSpellTargetMode.SlayLiving)
        {
            return WithPresentationEvents(
                cast,
                DispatchSlayLiving(session, cast, spell!));
        }
        if (profile.TargetMode == CombatSpellTargetMode.Feeblemind)
        {
            return WithPresentationEvents(
                cast,
                DispatchFeeblemind(session, cast, spell!));
        }
        if (profile.TargetMode == CombatSpellTargetMode.Entangle)
        {
            return WithPresentationEvents(
                cast,
                DispatchEntangle(session, cast, profile));
        }
        if (profile.TargetMode == CombatSpellTargetMode.Fumble)
        {
            return WithPresentationEvents(
                cast,
                DispatchFumble(session, cast));
        }
        if (profile.TargetMode == CombatSpellTargetMode.SticksToSnakes)
        {
            return WithPresentationEvents(
                cast,
                DispatchSticksToSnakes(session, cast));
        }
        if (profile.TargetMode == CombatSpellTargetMode.CureBlindness)
        {
            return WithPresentationEvents(
                cast,
                DispatchCureBlindness(session, cast));
        }
        // The camp-only handlers (combatOk 0), reached through UseItem. Each
        // runs before the Minor Globe pre-check below: none of them is
        // stopped by a globe except through ResolveSpell's condition 9.
        if (profile.TargetMode == CombatSpellTargetMode.SlowPoison)
        {
            return WithPresentationEvents(
                cast,
                DispatchSlowPoison(session, cast));
        }
        if (profile.TargetMode == CombatSpellTargetMode.Strength)
        {
            return WithPresentationEvents(
                cast,
                DispatchStrength(session, cast));
        }
        if (profile.TargetMode == CombatSpellTargetMode.CureDisease)
        {
            return WithPresentationEvents(
                cast,
                DispatchCureDisease(session, cast));
        }
        if (profile.TargetMode == CombatSpellTargetMode.NeutralizePoison)
        {
            return WithPresentationEvents(
                cast,
                DispatchNeutralizePoison(session, cast));
        }
        if (profile.TargetMode == CombatSpellTargetMode.RemoveCurse)
        {
            return WithPresentationEvents(
                cast,
                DispatchRemoveCurse(session, cast));
        }
        if (profile.TargetMode == CombatSpellTargetMode.Poison)
        {
            return WithPresentationEvents(
                cast,
                DispatchPoison(session, cast));
        }
        if (profile.TargetMode == CombatSpellTargetMode.Fireball)
        {
            return WithPresentationEvents(
                cast,
                DispatchFireball(session, cast, profile, spell!));
        }
        if (profile.TargetMode == CombatSpellTargetMode.LightningBolt)
        {
            return WithPresentationEvents(
                cast,
                DispatchLightningBolt(session, cast, profile, spell!));
        }
        if (profile.TargetMode == CombatSpellTargetMode.JavelinOfLightning)
        {
            return WithPresentationEvents(
                cast,
                DispatchJavelinOfLightning(session, cast, profile, spell!));
        }
        if (profile.TargetMode == CombatSpellTargetMode.StinkingCloud)
        {
            return WithPresentationEvents(
                cast,
                DispatchStinkingCloud(session, cast, spell!));
        }
        if (profile.TargetMode == CombatSpellTargetMode.DispelMagic)
        {
            // Before the generic area branch: the cloud pass runs even
            // when the target list is empty.
            return WithPresentationEvents(
                cast,
                DispatchDispelMagic(session, cast, spell!));
        }
        if (profile.TargetMode == CombatSpellTargetMode.HasteSlow)
        {
            return WithPresentationEvents(
                cast,
                DispatchHasteSlow(session, cast));
        }
        if (profile.TargetMode == CombatSpellTargetMode.FireShield)
        {
            return WithPresentationEvents(
                cast,
                DispatchFireShield(session, cast));
        }
        if (profile.TargetMode == CombatSpellTargetMode.GiantStrength)
        {
            return WithPresentationEvents(
                cast,
                DispatchGiantStrength(session, cast));
        }
        if (profile.TargetMode == CombatSpellTargetMode.SnakeCharm)
        {
            return WithPresentationEvents(
                cast,
                DispatchSnakeCharm(session, cast, profile));
        }
        if (profile.TargetMode == CombatSpellTargetMode.CharmPerson)
        {
            return WithPresentationEvents(
                cast,
                DispatchCharmPerson(session, cast, profile, spell!));
        }
        if (cast.AreaTargets is { } areaTargets)
        {
            if (profile.TargetFilter ==
                CombatSpellTargetFilter.SleepHitDice)
            {
                areaTargets = ApplySleepBudget(session, areaTargets);
            }
            // A ResolveSpell handler evaluates its damage argument before
            // ResolveSpell exits on an empty list (magic.pas:849-850), so a
            // ResolvedSingle area cast still draws its dice: Ice Storm's
            // RollDamageDice(3, 10) (magic.pas:2225) on a ground cell with
            // nobody within 2. Sleep's damage is 0 and draws nothing.
            if (areaTargets.Count == 0 &&
                profile.TargetMode != CombatSpellTargetMode.ResolvedSingle)
            {
                return WithPresentationEvents(
                    cast,
                    new(
                        cast,
                        null,
                        0,
                        0,
                        null));
            }
            if (profile.TargetMode ==
                    CombatSpellTargetMode.ResolvedSingle)
            {
                return WithPresentationEvents(
                    cast,
                    DispatchAreaResolved(
                        session,
                        cast,
                        profile,
                        spell,
                        areaTargets));
            }
            if (profile.EffectKind ==
                CombatSpellEffectKind.Damage)
            {
                return WithPresentationEvents(
                    cast,
                    DispatchAreaDamage(
                        session,
                        cast,
                        profile,
                        spell,
                        areaTargets));
            }
            var results = areaTargets.Select(
                    targetId => DispatchCast(
                        session,
                        cast with
                        {
                            Target = targetId,
                            TargetPosition = null,
                            AreaTargets = null,
                            PresentationEvents = null,
                        }))
                .ToArray();
            return WithPresentationEvents(
                cast,
                new(
                    cast,
                    results.Select(result => result.SavingThrow)
                        .FirstOrDefault(),
                    results.Sum(result =>
                        result.AmountRolled),
                    results.Sum(result =>
                        result.AmountApplied),
                    results
                        .Select(result =>
                            result.EffectApplied)
                        .FirstOrDefault(effect =>
                            effect is not null),
                    MinorGlobeNullified:
                        results.Any(result =>
                            result.MinorGlobeNullified),
                    ReflectedTarget:
                        results
                            .Select(result =>
                                result.ReflectedTarget)
                            .FirstOrDefault(
                                target =>
                                    target is not null),
                    ReflectedCast:
                        results
                            .Select(result =>
                                result.ReflectedCast)
                            .FirstOrDefault(
                                reflected =>
                                    reflected is not null),
                    BerserkApplied:
                        results.Any(result =>
                            result.BerserkApplied),
                    DispelMagicTriggered:
                        results.Any(result =>
                            result.DispelMagicTriggered),
                    DispelledEffectIds:
                        results
                            .SelectMany(result =>
                                result.DispelledEffectIds ?? [])
                            .ToArray(),
                    SideApplications:
                        results
                            .SelectMany(result =>
                                result.SideApplications ?? [])
                            .ToArray(),
                    PresentationEvents:
                        results
                            .SelectMany(result =>
                                result.PresentationEvents ?? [])
                            .ToArray()));
        }
        var target = session.GetCombatant(cast.Target);
        // A ResolvedSingle profile leaves the Minor Globe to ResolveSpell:
        // condition 9 cancels the effect and AddEffectWithMessage prints
        // 'is Unaffected' (fxengine.pas:1042-1045, effhndlr.pas:1402-1406).
        // PORT DEFECT: the source has no Minor Globe check outside
        // condition 9. SpellEnlarge (magic.pas:1255-1280) and SpellReduce
        // (magic.pas:1282-1296) never run condition 9, so a globe does not
        // stop them there; this pre-check stops both (AbilityEffect
        // profiles 12 and 13). The other profiles it covers have not been
        // checked against their handlers.
        if (profile.TargetMode != CombatSpellTargetMode.ResolvedSingle &&
            target.Character.HasEffect(KnownEffectIds.MinorGlobe) &&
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
            var usedItem = IsItemCast(cast);
            var service = new AbilityEffectSpellService(random, session.RobeMoon);
            SavingThrowResult? abilitySave = null;
            var applied = false;
            switch (cast.Spell.ChampionsNumber)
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
                        service.TryApplyReduce(
                            target.Character,
                            session.GetCombatant(cast.Caster).Character);
                    break;
                case 14:
                    applied = service.ApplyFriends(
                        session.GetCombatant(cast.Caster).Character,
                        target.Character,
                        inCombat: true,
                        usedItem) != 0;
                    break;
            }
            var effect = cast.Spell.ChampionsNumber switch
            {
                12 => KnownEffectIds.StrengthBonusTwelve,
                14 => KnownEffectIds.Friends,
                _ => (EffectId?)null,
            };
            // magic.pas:1276-1279 SpellEnlarge and 1293 SpellReduce print
            // through PrintCreatureMessage(tgt, msg, 10, True).
            var targetMessage = cast.Spell.ChampionsNumber switch
            {
                12 => applied ? "is stronger" : "is unaffected",
                13 => applied ? "has been reduced" : null,
                14 => "is friendly",
                _ => null,
            };
            if (targetMessage is not null)
            {
                session.RecordEvent(cast.Spell.ChampionsNumber == 14
                    ? new CombatSpellPresentationEvent(new(
                        SpellPresentationEventKind.TargetMessage,
                        cast.Caster,
                        cast.Spell,
                        cast.Target,
                        Text: $"{target.Character.Identity.Name} {targetMessage}"))
                    : new CombatCreatureMessageEvent(
                        cast.Target,
                        targetMessage,
                        Pause: true));
            }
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
        if (cast.Spell.ChampionsNumber == 57 &&
            target.Character.RemoveEffect(KnownEffectIds.Slowed))
        {
            // magic.pas:1935 and fxengine.pas:706-716: the Potion of Speed
            // first cures Slow ("is Cured") and then stops.
            // RemoveEffectWithMessage prints through
            // PrintCreatureMessage(cr, 'is Cured', 10, True) (line 712).
            session.RecordEvent(new CombatCreatureMessageEvent(cast.Target, "is Cured", Pause: true));
            return WithPresentationEvents(
                cast,
                new(
                    cast,
                    null,
                    0,
                    1,
                    null,
                    PresentationEvents:
                    [
                        TargetMessage(cast, cast.Target, $"{target.Character.Identity.Name} is Cured"),
                    ]));
        }
        if (profile.TargetMode == CombatSpellTargetMode.ResolvedSingle)
        {
            var usedItem = IsItemCast(cast);
            var casterLevel = CasterLevelRules.Calculate(
                session.GetCombatant(cast.Caster).Character,
                spell!,
                usedItem: usedItem,
            moon: session.RobeMoon);
            var damage = RollResolvedDamage(
                session.GetCombatant(cast.Caster).Character,
                profile,
                casterLevel);
            var strength = ResolveStrength(
                session.GetCombatant(cast.Caster).Character,
                profile,
                casterLevel);
            var attackRoll = spell is { RangeBase: 255 }
                ? new CombatAttackCommand(random, session.RobeMoon)
                : null;
            var applications = new ResolveSpellService(
                random,
                session,
                attackRoll is null
                    ? null
                    : (_, defender) =>
                        attackRoll.RollSpellHit(
                            session,
                            session.GetCombatant(cast.Caster),
                            defender))
                .Resolve(
                    session.GetCombatant(cast.Caster),
                    cast.Spell,
                    [target],
                    effectStrength: strength,
                    onRemove: profile.OnRemove != 0,
                    damage: damage,
                    elementMask: profile.ElementMask,
                    targetMessage: profile.EffectMessage,
                    usedItem: usedItem,
                    diceCount: ResolvedDiceCount(
                        profile,
                        casterLevel));
            var application = SingleApplication(
                applications.Applications);
            if (profile.GrantsSpiritualHammer &&
                GrantSpiritualHammer(cast, application.Target) is { } gained)
            {
                session.RecordEvent(
                    new CombatSpellPresentationEvent(gained));
                // magic.pas:1413: the handler runs on spellTargets[1]
                // after ResolveSpell, so its message follows.
                application = application with
                {
                    PresentationEvents =
                    [
                        .. application.PresentationEvents,
                        gained,
                    ],
                };
                applications = applications with
                {
                    Applications = [application],
                };
            }
            return WithPresentationEvents(
                cast,
                new(
                    cast,
                    null,
                    damage,
                    application.EffectApplied
                        ? 1
                        : application.DamageApplied,
                    application.Effect.ChampionsNumber == 0
                        ? null
                        : application.Effect,
                    SideApplications:
                        applications.Applications));
        }
        SavingThrowResult? save = null;
        if (profile.SaveType is { } saveType)
        {
            save = session.EffectsFor(random).RollSave(
                target, saveType, 0, session.GetCombatant(cast.Caster), SaveElementMask(profile));
            if (save.Saved && profile.SaveNegates)
            {
                return WithPresentationEvents(
                    cast,
                    new(cast, save, 0, 0, null));
            }
        }

        // magic.pas:1205-1207, 1944-1948: the deity-4 bonus die is
        // rolled before the spell's own dice.
        var bonus = profile.DeityBonus &&
            DeityRules.HealsBonus(session.GetCombatant(cast.Caster)
                .Character.Identity.Deity)
            ? Roll(1, 8)
            : 0;
        var rolled = Roll(profile.DiceCount, profile.DiceSides) +
            profile.Modifier +
            bonus;
        rolled = Math.Max(0, rolled);
        if (spell is { RangeBase: 255 } &&
            profile.EffectKind == CombatSpellEffectKind.Damage)
        {
            var attack = new CombatAttackCommand(random, session.RobeMoon);
            var applications = new ResolveSpellService(
                random,
                session,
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
                    usedItem: IsItemCast(cast),
                    diceCount: profile.DiceCount);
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
            CombatSpellEffectKind.Heal => RecordMessages(
                session,
                DispatchHealing(cast, target, save, rolled, profile)),
            CombatSpellEffectKind.Damage => DispatchDamage(
                session,
                cast,
                target,
                save,
                rolled,
                profile,
                spell!),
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

    private static bool IsItemCast(CombatSpellCastOutcome cast) =>
        cast.Source?.Kind == SpellCastSourceKind.Item;

    /// <summary>
    /// The caster level of <paramref name="cast"/>, which counts the item's
    /// level when the spell is cast from an item.
    /// </summary>
    private static int CasterLevel(
        Character caster,
        SpellDefinition spell,
        CombatSpellCastOutcome cast,
        CombatSession session) =>
        CasterLevelRules.Calculate(
            caster,
            spell,
            usedItem: IsItemCast(cast),
            moon: session.RobeMoon);

    private static SpellPresentationEvent TargetMessage(
        CombatSpellCastOutcome cast,
        CharacterId target,
        string text,
        bool effectAnimation = false) =>
        new(
            SpellPresentationEventKind.TargetMessage,
            cast.Caster,
            cast.Spell,
            target,
            Text: text,
            EffectAnimation: effectAnimation);

    private CombatSpellEffectResult DispatchAreaResolved(
        CombatSession session,
        CombatSpellCastOutcome cast,
        CombatSpellProfile profile,
        SpellDefinition? spell,
        IReadOnlyList<CharacterId> targetIds)
    {
        var caster = session.GetCombatant(cast.Caster);
        var usedItem = IsItemCast(cast);
        var casterLevel = CasterLevelRules.Calculate(
            caster.Character,
            spell ?? throw new InvalidOperationException(
                "The area spell has no source definition."),
            usedItem: usedItem,
            moon: session.RobeMoon);
        var damage = RollResolvedDamage(
            caster.Character,
            profile,
            casterLevel);
        return ResolveAreaTargets(
            session,
            cast,
            profile,
            spell,
            targetIds,
            casterLevel,
            damage,
            ResolvedDiceCount(profile, casterLevel));
    }

    /// <summary>
    /// magic.pas:1745-1762 SpellFireball, for spell 47 and the item
    /// fireball 64. Line 1748 sets multiTarget. Lines 1749-1752 take the
    /// dice count: RollDice(1, 3) * 2 + 1 for spell 64, else the caster
    /// level. When zone0^.view3dFlag is 0 (lines 1753-1758) the target list
    /// is replaced by BuildTargetList(targetX, targetY, 2, 255, 1, arena):
    /// every creature within 2 cells of the aimed cell, nearest first.
    /// On a 3D map the list SelectCombatTargets built is kept: radius
    /// area and 7 = 3 (cbtacts.pas:1201-1210). Line 1760:
    /// ResolveSpell(currentSpell, 0, False, RollDamageDice(range, 6), 9,
    /// ''); spellTbl saveEffect 2 halves the damage on a save of type 4,
    /// and RollDamageDice leaves diceCount = range for the fire-resistance
    /// handler (effhndlr.pas:1383-1392).
    /// </summary>
    /// <remarks>
    /// targetX/targetY is the ground cell picked (cast.TargetPosition), or
    /// else the cell of the creature chosen (cbtacts.pas:1083-1107). As in
    /// CastSpell (magic.pas:946), the creature and, on a 3D map, the kept
    /// list (cbtacts.pas:1201-1210) are taken when the spell resolves,
    /// after spell 47's cast delay (CombatSpellCommand.Complete). The dice
    /// and the damage are drawn even
    /// when no target is left, as the source evaluates
    /// RollDamageDice before ResolveSpell exits. Line 1759's
    /// CbtMap.ScrollView is presentation only and is not modelled.
    /// </remarks>
    private CombatSpellEffectResult DispatchFireball(
        CombatSession session,
        CombatSpellCastOutcome cast,
        CombatSpellProfile profile,
        SpellDefinition spell)
    {
        var caster = session.GetCombatant(cast.Caster);
        var casterLevel = CasterLevel(caster.Character, spell, cast, session);
        // magic.pas:1749-1752: range is a Byte.
        var diceCount = profile.DamageMode ==
            CombatSpellDamageMode.ItemFireballDice
            ? checked((byte)(Roll(1, 3) * 2 + 1))
            : checked((byte)casterLevel);
        IReadOnlyList<CharacterId> targetIds;
        if (session.View3D)
        {
            targetIds = cast.AreaTargets ?? [cast.Target];
        }
        else
        {
            var aimed = cast.TargetPosition ??
                session.GetCombatant(cast.Target).Position;
            // PORT DEFECT: the source builds the list from the arena
            // arrays (pathing.pas:245-300); the port collects the
            // in-play creatures, as CombatSpellCommand's area list does.
            targetIds = session.CollectSpellTargets(
                    aimed,
                    iconSize: 1,
                    range: 2)
                .Select(entry => entry.Target.Character.Identity.Id)
                .ToArray();
        }
        // magic.pas:1760: RollDamageDice(range, 6) returns a Byte; at most
        // 6 * the caster level.
        var damage = checked((byte)Roll(diceCount, profile.DiceSides));
        return ResolveAreaTargets(
            session,
            cast,
            profile,
            spell,
            targetIds,
            casterLevel,
            damage,
            diceCount);
    }

    /// <summary>
    /// magic.pas:1440-1513 SpellStinkingCloud. Line 1452 sets multiTarget
    /// (read only by EffMirrorImage, effhndlr.pas:1004-1013, during an
    /// attack). Line 1453 takes the caster level. Lines 1454-1466 count
    /// the caster's clouds already in the list and append a node; line
    /// 1468 adds effect 40 to the caster: AddEffect(curChar, 40, lvl,
    /// lvl + ownCnt * 16, True), whose expiry clears the node numbered
    /// strength div 16 (effhndlr.pas:1138-1205). Lines 1469-1503 set the
    /// node at targetX/targetY and put the cloud on its live cells
    /// (CombatSession.CreateStinkingCloud), noting the creature on each of
    /// the four cells. Lines 1504-1507: 'Creates a noxious cloud' on the
    /// caster (no pause), PauseOnly, ClearMessageWindow. Lines 1508-1512:
    /// duplicate creatures are dropped and each one left takes
    /// ConsiderTerrainEffects(creature, 1) in cell order.
    /// </summary>
    /// <remarks>
    /// targetX/targetY is the ground cell picked (cast.TargetPosition), or
    /// else the cell of the creature chosen (cbtacts.pas:1083-1107), both
    /// taken when the spell resolves, after the cast delay, as CastSpell
    /// does (magic.pas:946; CombatSpellCommand.Complete). Line 1505's CbtMap.ScrollView is presentation only and is not
    /// modelled.
    /// </remarks>
    private CombatSpellEffectResult DispatchStinkingCloud(
        CombatSession session,
        CombatSpellCastOutcome cast,
        SpellDefinition spell)
    {
        var caster = session.GetCombatant(cast.Caster);
        var casterId = caster.Character.Identity.Id;
        // magic.pas:1453: lvl is a Byte.
        var level = unchecked((byte)CasterLevel(caster.Character, spell, cast, session));
        // SOURCE DEFECT (magic.pas:1460-1463): the loop tests node^.next
        // before counting node, so the list's last node is never counted.
        // A caster's second cloud while its first is the last node gets
        // number 0 again; effhndlr.pas:1150-1157 then clears the first
        // matching node, so each expiry still clears one of them.
        var clouds = session.Terrain.Clouds;
        byte ownCount = 0;
        for (var index = 0; index < clouds.Count - 1; index++)
        {
            if (clouds[index].Owner == casterId)
            {
                ownCount++;
            }
        }
        // magic.pas:1468. SOURCE DEFECT: the Byte strength lvl + ownCnt *
        // 16 gives back ownCnt as strength div 16 only while the caster
        // level is below 16, and wraps past 255.
        caster.Character.AddEffect(new(
            KnownEffectIds.ClearStinkingCloud,
            level,
            unchecked((byte)(level + ownCount * 16)),
            1));
        var aimed = cast.TargetPosition ??
            session.GetCombatant(cast.Target).Position;
        // magic.pas:1475-1476: GetArenaContents gives the creature on each
        // cell (none off the arena).
        var occupants = new CombatantState?[CloudCellOffsets.Length];
        for (var index = 0; index < occupants.Length; index++)
        {
            occupants[index] = session.GetArenaContents(
                    aimed.X + CloudCellOffsets[index].X,
                    aimed.Y + CloudCellOffsets[index].Y)
                .Occupant;
        }
        var node = session.CreateStinkingCloud(casterId, ownCount, aimed);
        // magic.pas:1504-1507.
        session.RecordEvent(new CombatCreatureMessageEvent(
            casterId,
            "Creates a noxious cloud"));
        session.RecordEvent(new CombatPauseEvent());
        session.RecordEvent(new CombatMessageWindowClearedEvent());
        // magic.pas:1508-1510: entries 2-4 are cleared, in turn, when
        // equal to any other entry, so each creature is kept once: at
        // cell 1 when it is there, else at the last cell it covers.
        for (var i = 1; i < occupants.Length; i++)
        {
            for (var j = 0; j < occupants.Length; j++)
            {
                if (i != j &&
                    occupants[i] is not null &&
                    ReferenceEquals(occupants[i], occupants[j]))
                {
                    occupants[i] = null;
                }
            }
        }
        // magic.pas:1511-1512, inside CastSpell's dispatch, so condition 9
        // reads currentSpell and usingItemFlag of this cast
        // (magic.pas:971-972).
        var terrainEffects = new CombatTerrainEffectService(random);
        var results = occupants
            .OfType<CombatantState>()
            .Select(creature => terrainEffects.Resolve(
                session,
                creature,
                allowCloudEffect: true,
                currentCharacter: caster,
                currentSpell: cast.Spell,
                usingItem: IsItemCast(cast)))
            .ToArray();
        return new(
            cast,
            null,
            0,
            0,
            null,
            StinkingCloud: node,
            TerrainEffects: results);
    }

    /// <summary>
    /// gdconsts.pas:578 cloudDirs (center, east, southeast, south) as cell
    /// offsets from a cloud's corner cell.
    /// </summary>
    private static readonly (int X, int Y)[] CloudCellOffsets =
        [(0, 0), (1, 0), (1, 1), (0, 1)];

    /// <summary>
    /// magic.pas:1658-1669 scratchIndex 0-8: the aimed cell, then north,
    /// northeast, east, southeast, south, southwest, west and northwest.
    /// </summary>
    private static readonly (int X, int Y)[] DispelCellOffsets =
        [(0, 0), (0, -1), (1, -1), (1, 0), (1, 1), (0, 1), (-1, 1), (-1, 0), (-1, -1)];

    /// <summary>
    /// magic.pas:1602-1698 SpellDispelMagic. Line 1633 sets multiTarget
    /// (read only by EffMirrorImage during an attack). Line 1634 takes the
    /// caster level. Lines 1635-1657 run once per entry of spellTargets:
    /// each effect of spellTargets[1] with strength below 255 is removed
    /// (RemoveEffect, handler included) on RollDice(1, 100) &lt;= 50 + 5 per
    /// caster level above the effect level (strength and $0F), or 50 - 2
    /// per level below; a pass that removed any flashes 'is affected'.
    /// Lines 1658-1697: for each of the nine cells around targetX/targetY
    /// whose terrain is a stinking cloud, every unspent cloud node with
    /// one of its four cells there rolls the same way against its owner's
    /// magic-user level (CloudDispelled, lines 1618-1630). A dispelled
    /// cloud loses its owner's first effect 40 numbered for it, whose
    /// handler clears the cloud (effhndlr.pas:1138-1205); a cloud that
    /// resists is marked spent.
    /// </summary>
    /// <remarks>
    /// targetX/targetY is the ground cell picked (cast.TargetPosition), or
    /// else the cell of the creature chosen (cbtacts.pas:1083-1107). The
    /// target list and that creature are taken when the spell resolves,
    /// after the cast delay, as CastSpell does (magic.pas:946,
    /// cbtacts.pas:1201-1210; CombatSpellCommand.Complete). Line 1695's CbtMap.ScrollView, run after each cloud
    /// cell, is presentation only and is not modelled.
    /// </remarks>
    private CombatSpellEffectResult DispatchDispelMagic(
        CombatSession session,
        CombatSpellCastOutcome cast,
        SpellDefinition spell)
    {
        var caster = session.GetCombatant(cast.Caster);
        // magic.pas:1635: casterLevel is a Byte.
        var casterLevel = unchecked((byte)CasterLevel(caster.Character, spell, cast, session));
        var targets = cast.AreaTargets ?? [cast.Target];
        var dispelled = new List<EffectId>();
        var presentation = new List<SpellPresentationEvent>();
        // SOURCE DEFECT (magic.pas:1635-1637): every pass reads
        // spellTargets[1], so the first target is dispelled once per
        // target in the list and the others keep their effects.
        for (var pass = 0; pass < targets.Count; pass++)
        {
            var target = session.GetCombatant(targets[0]);
            var removed = false;
            // Line 1640 keeps eff^.next before the removal. An effect
            // already gone when the walk reaches it (taken by an earlier
            // removal's handler) is skipped; the source would read the
            // freed record, which C# cannot do.
            foreach (var effect in target.Character.Effects.ToArray())
            {
                if (effect.Strength >= 255 ||
                    !target.Character.Effects.Any(candidate =>
                        ReferenceEquals(candidate, effect)))
                {
                    continue;
                }
                if (random.Next(1, 100) <= DispelMagicRules.Chance(
                        casterLevel,
                        effect.Strength & 0x0F))
                {
                    target.Character.RemoveEffect(effect.Id, effect);
                    dispelled.Add(effect.Id);
                    removed = true;
                }
            }
            if (removed)
            {
                // Line 1656: PrintNameStringAnim(tgt, 1, 'is affected').
                session.RecordEvent(new CombatEffectMessageEvent(
                    target.Character.Identity.Id,
                    "is affected"));
                presentation.Add(new(
                    SpellPresentationEventKind.TargetMessage,
                    cast.Caster,
                    cast.Spell,
                    target.Character.Identity.Id,
                    Text: $"{target.Character.Identity.Name} is affected",
                    EffectAnimation: true));
            }
        }

        var aimed = cast.TargetPosition ??
            session.GetCombatant(cast.Target).Position;
        foreach (var (dx, dy) in DispelCellOffsets)
        {
            var x = aimed.X + dx;
            var y = aimed.Y + dy;
            // Line 1670: GetArenaContents gives terrain 0 off the arena.
            if (session.GetArenaTerrainId(x, y) != StinkingCloudTerrainId)
            {
                continue;
            }
            // Lines 1672-1694 walk the list from cloudHead. A dispelled
            // node is freed by EffClearStinkingCloud while the walk still
            // holds it, and `node := node^.next` then reads the freed
            // record. SOURCE DEFECT: C# cannot read freed memory, so the
            // walk goes on with the node that followed it when the cell's
            // walk began; nodes already cleared are skipped.
            foreach (var node in session.Terrain.Clouds.ToArray())
            {
                if (!session.Terrain.Clouds.Contains(node))
                {
                    continue;
                }
                // Lines 1676-1678 test all four cells of the node, live or
                // not.
                foreach (var (cx, cy) in CloudCellOffsets)
                {
                    if (x != node.Origin.X + cx ||
                        y != node.Origin.Y + cy ||
                        node.Spent)
                    {
                        continue;
                    }
                    var owner = session.GetCombatant(node.Owner);
                    if (!CloudDispelled(caster, owner, casterLevel))
                    {
                        node.Spent = true;
                        continue;
                    }
                    // Lines 1679-1690: the owner's first effect 40 whose
                    // strength div 16 is the node's number. With none,
                    // nothing is removed and the cloud stays unspent.
                    var effect = owner.Character.Effects.FirstOrDefault(
                        candidate =>
                            candidate.Id == KnownEffectIds.ClearStinkingCloud &&
                            candidate.Strength / 16 == node.InstanceId);
                    if (effect is not null)
                    {
                        owner.Character.RemoveEffect(effect.Id, effect);
                        dispelled.Add(effect.Id);
                    }
                }
            }
        }

        return new(
            cast,
            null,
            0,
            dispelled.Count,
            null,
            DispelledEffectIds: dispelled,
            PresentationEvents: presentation);
    }

    /// <summary>
    /// magic.pas:1618-1630 CloudDispelled: the cloud owner's magic-user
    /// level against the caster level, with the effect formula.
    /// </summary>
    private bool CloudDispelled(
        CombatantState caster,
        CombatantState owner,
        byte casterLevel)
    {
        var progression = owner.Character.Progression;
        // DECIDED (user decision 2026-12-23): magic.pas:1620-1622 add the owner's earlier-class mage levels
        // when EarlierClassActive(curChar) is true; no CoK code ever sets them (dual classing never occurs), so
        // they are not counted. spellTemp2 is a Byte.
        var ownerLevel = unchecked((byte)progression.ClassLevels[(int)CharacterClass.Mage]);
        return random.Next(1, 100) <=
            DispelMagicRules.Chance(casterLevel, ownerLevel);
    }

    /// <summary>
    /// magic.pas:1771-1791 HasteSlowLogic, for SpellHaste (magic.pas:
    /// 1793-1796: SLOWED, the caster's own hostile byte, 'is Hasted') and
    /// SpellSlow (magic.pas:1924-1927: HASTED, EnemyTeam(curChar), 'is
    /// Slowed'). Line 1778 sets multiTarget; line 1779 takes the caster
    /// level as the budget. Lines 1780-1786, in list order: a target whose
    /// Byte(hostile) is the team and while the budget is above 0 spends
    /// one; RemoveEffectWithMessage (fxengine.pas:706-716) then cures its
    /// first opposing effect with 'is Cured' and drops it. Every other
    /// target is dropped. Line 1787: ResolveSpell(currentSpell, 0, False,
    /// 0, 0, msg) on the targets left. Lines 1788-1790: each of them then
    /// takes condition 18 (fxengine.pas:459-461): EffHasted
    /// (effhndlr.pas:1124-1132) on its first Hasted effect, then EffSlow.
    /// </summary>
    /// <remarks>
    /// The target list is built when the spell resolves, after the cast
    /// delay, as CastSpell does (magic.pas:946, cbtacts.pas:1201-1210;
    /// CombatSpellCommand.Complete).
    /// </remarks>
    private CombatSpellEffectResult DispatchHasteSlow(
        CombatSession session,
        CombatSpellCastOutcome cast)
    {
        var caster = session.GetCombatant(cast.Caster);
        var haste = cast.Spell.ChampionsNumber == 48;
        var opposing = haste ? KnownEffectIds.Slowed : KnownEffectIds.Hasted;
        // SpellHaste passes curChar^.hostile; SpellSlow EnemyTeam(curChar)
        // (charhlp.pas:1353-1360): ENEMY for a PLAYER caster, else PLAYER
        // (c_side.pas:7-8).
        var casterHostile = unchecked((byte)caster.Character.Runtime.Hostile);
        var team = haste
            ? casterHostile
            : casterHostile == 0 ? (byte)1 : (byte)0;
        var definition = KnownSpellDefinitions.All.Single(candidate =>
            candidate.Id == cast.Spell);
        var usedItem = IsItemCast(cast);
        // magic.pas:1779: casterLevel is a Byte.
        var budget = unchecked((byte)CasterLevelRules.Calculate(
            caster.Character,
            definition,
            usedItem: usedItem,
            moon: session.RobeMoon));
        var picks = cast.AreaTargets ?? [cast.Target];
        var kept = new CombatantState?[picks.Count];
        var cured = 0;
        var curedMessages = new List<SpellPresentationEvent>();
        var agesMessages = new List<SpellPresentationEvent>();
        for (var index = 0; index < picks.Count; index++)
        {
            var target = session.GetCombatant(picks[index]);
            if (unchecked((byte)target.Character.Runtime.Hostile) != team ||
                budget == 0)
            {
                continue;
            }
            budget--;
            // fxengine.pas:709-713: HasEffect finds the first node; the
            // message is recorded before the removal, in source order.
            var first = target.Character.Effects.FirstOrDefault(effect =>
                effect.Id == opposing);
            if (first is null)
            {
                kept[index] = target;
                continue;
            }
            session.RecordEvent(new CombatCreatureMessageEvent(picks[index], "is Cured", Pause: true));
            curedMessages.Add(TargetMessage(cast, picks[index], $"{target.Character.Identity.Name} is Cured"));
            target.Character.RemoveEffectWithResult(opposing, first);
            cured++;
        }

        // Line 1787. ResolveSpell exits only when spellTargetCount is 0
        // (magic.pas:850); dropped entries are skipped (line 854).
        var resolved = new ResolveSpellService(random, session)
            .Resolve(
                caster,
                cast.Spell,
                kept,
                effectStrength: 0,
                onRemove: false,
                damage: 0,
                elementMask: 0,
                targetMessage: haste ? "is Hasted" : "is Slowed",
                usedItem: usedItem,
                multiTarget: true,
                // fxengine.pas:637-655 AddEffect runs no handler; condition
                // 18 runs below.
                callHandlerOnAdd: false);

        // Lines 1788-1790.
        foreach (var target in kept.OfType<CombatantState>())
        {
            // EffHasted (effhndlr.pas:1124-1132) on HasEffect's first node:
            // a strength without $10 gains it, 'ages' prints through
            // PrintCreatureMessage(creature, 'ages', 10, True) and age
            // rises by one. Its moveAttackMultiplier doubling, and
            // EffSlow's halving (effhndlr.pas:1240-1243), change a scratch
            // global that cbtacts.pas:223, 252 and 573 reload before every
            // use, so nothing lasting is left to port.
            if (target.Character.TryMarkEffectStrengthBit(
                    KnownEffectIds.Hasted,
                    0x10))
            {
                session.RecordEvent(new CombatCreatureMessageEvent(
                    target.Character.Identity.Id,
                    "ages",
                    Pause: true));
                agesMessages.Add(new(
                    SpellPresentationEventKind.TargetMessage,
                    cast.Caster,
                    cast.Spell,
                    target.Character.Identity.Id,
                    Text: $"{target.Character.Identity.Name} ages"));
                target.Character.Identity.Age = unchecked((ushort)(
                    target.Character.Identity.Age + 1));
            }
        }

        var applied = resolved.Applications.Count(application =>
            application.EffectApplied);
        return new(
            cast,
            null,
            0,
            cured + applied,
            applied > 0 ? new EffectId(definition.Effect) : null,
            PresentationEvents:
            [
                .. curedMessages,
                .. resolved.Applications.SelectMany(
                    application => application.PresentationEvents),
                .. agesMessages,
            ],
            SideApplications: resolved.Applications);
    }

    /// <summary>
    /// magic.pas:2171-2202 SpellFireShield on curChar, the caster
    /// (spellTargets is not read). Line 2179: a caster with quickfight set
    /// rolls RollDice(1, 10), above 5 being 'H'; any other caster answers
    /// MenuHorizontal('flame type: ', 'Hot Cold'), and any other key asks
    /// 'Abort spell? ' (lines 2197-2199), whose Y ends the handler with no
    /// effect. The presentation runs those menus and passes the answer in
    /// <see cref="CombatSpellCastOutcome.FireShieldChoice"/>.
    /// </summary>
    /// <remarks>
    /// PORT DEFECT: a caster with quickfight 0 and no answer (only the
    /// all-computer demo shell reaches this) flips the coin as a
    /// quick-fight caster would; the source shows it the menu
    /// (magic.pas:2182).
    /// </remarks>
    private CombatSpellEffectResult DispatchFireShield(
        CombatSession session,
        CombatSpellCastOutcome cast)
    {
        var caster = session.GetCombatant(cast.Caster);
        var choice = cast.FireShieldChoice ??
            (random.Next(1, 10) > 5
                ? FireShieldChoice.Hot
                : FireShieldChoice.Cold);
        if (choice == FireShieldChoice.Abort)
        {
            return new(cast, null, 0, 0, null);
        }
        var applications = new CombatSpellEffectApplicationService(
                random,
                session)
            .ApplyFireShield(
                caster,
                cast.Spell,
                hot: choice == FireShieldChoice.Hot,
                usedItem: IsItemCast(cast))
            .Select(application => new ResolveSpellApplication(
                application.Target,
                application.Saved,
                AttackHit: true,
                DamageApplied: 0,
                application.Applied,
                application.Effect,
                application.Duration,
                application.Strength,
                application.PresentationEvents ?? []))
            .ToArray();
        return new(
            cast,
            null,
            0,
            applications.Count(application => application.EffectApplied),
            applications
                .Where(application => application.EffectApplied)
                .Select(application => (EffectId?)application.Effect)
                .FirstOrDefault(),
            SideApplications: applications);
    }

    /// <summary>
    /// magic.pas:1952-1962 SpellGiantStrength on spellTargets[1]. Area 0
    /// makes that the caster (cbtacts.pas:1131-1135), so the profile's
    /// caster is the target. Line 1958 prints PrintCreatureMessage(target,
    /// 'is stronger', 10, True) only when AdjustForNewStrength says 21
    /// beats its base Strength; the effect is added and the Strength
    /// recalculated either way (see
    /// <see cref="AbilityEffectSpellService.ApplyGiantStrength"/>).
    /// </summary>
    private CombatSpellEffectResult DispatchGiantStrength(
        CombatSession session,
        CombatSpellCastOutcome cast)
    {
        var target = session.GetCombatant(cast.Caster);
        // The message (line 1958) is printed before the duration roll
        // (line 1959); neither the answer nor the message draws a random
        // number, so applying first and recording the message after keeps
        // the dice and the event order.
        var stronger = new AbilityEffectSpellService(random, session.RobeMoon)
            .ApplyGiantStrength(target.Character);
        if (!stronger)
        {
            return new(cast, null, 0, 1, KnownEffectIds.GiantStrength);
        }
        session.RecordEvent(new CombatCreatureMessageEvent(
            cast.Caster,
            "is stronger",
            Pause: true));
        return new(
            cast,
            null,
            0,
            1,
            KnownEffectIds.GiantStrength,
            PresentationEvents:
            [
                new(
                    SpellPresentationEventKind.TargetMessage,
                    cast.Caster,
                    cast.Spell,
                    cast.Caster,
                    Text: $"{target.Character.Identity.Name} is stronger"),
            ]);
    }

    /// <summary>c_terr.pas:10 TERRAIN_STINKING_CLOUD.</summary>
    private const byte StinkingCloudTerrainId = 30;

    /// <summary>
    /// magic.pas:1913-1922 SpellLightningBolt. Line 1918: RollDice(caster
    /// level, 6), kept in a Byte. Line 1919: elementMask $0C (electrical,
    /// magical). Line 1920: LightningAttackAt on the aimed cell, sparing
    /// nobody. Line 1921: LightningPath(7, dmg, 4, True) carries the same
    /// damage on from that cell. Each creature struck saves (type 4) for
    /// half. The handler ignores the spellTargets list SelectCombatTargets
    /// built (cbtacts.pas:1201-1210).
    /// </summary>
    private CombatSpellEffectResult DispatchLightningBolt(
        CombatSession session,
        CombatSpellCastOutcome cast,
        CombatSpellProfile profile,
        SpellDefinition spell)
    {
        var caster = session.GetCombatant(cast.Caster);
        var casterLevel = CasterLevel(caster.Character, spell, cast, session);
        // RollDice(a, b: Byte) wraps its Byte total (fxengine.pas:619-628).
        var damage = unchecked((byte)Roll(
            checked((byte)casterLevel),
            profile.DiceSides));
        // multiTarget is 1: SelectCombatTargets' area 8-14 branch sets it
        // (cbtacts.pas:1209).
        return DispatchLightning(
            session,
            cast,
            profile,
            spell,
            casterLevel,
            damage,
            pathDamage: damage,
            boltLength: 7,
            bounce: true,
            firstMultiTarget: true);
    }

    /// <summary>
    /// magic.pas:1964-1971 SpellJavelinOfLightning (spell 60, the item).
    /// Line 1968: elementMask $04 (electrical, not magical). Line 1969:
    /// LightningAttackAt on targetX/targetY with RollDice(1, 6) + 20.
    /// Line 1970: LightningPath(3, 20, 4, False): a flat 20 for every
    /// creature on the path, and no extra cost for the first bounce (walls
    /// on a 3D map still turn it). Each creature struck saves (type 4) for
    /// half.
    /// </summary>
    /// <remarks>
    /// spellTbl[60] has area 4: SelectCombatTargets' default branch picks
    /// one creature and sets targetX/targetY to its cell
    /// (cbtacts.pas:1213-1247), leaving multiTarget 0 (line 1128), so
    /// Mirror Image (effhndlr.pas:1004-1013) can absorb the first strike;
    /// on the path it is 1. Area 4 is below 8, so EffReflectSpell can turn
    /// the first strike back (d10 = 1): the caster takes it and targetX/
    /// targetY become the caster's cell (effhndlr.pas:1585-1586), so
    /// LightningPath exits at once (magic.pas:1861). The first strike's sum
    /// is evaluated as an Integer (at most 26) and passed as a Byte.
    /// </remarks>
    private CombatSpellEffectResult DispatchJavelinOfLightning(
        CombatSession session,
        CombatSpellCastOutcome cast,
        CombatSpellProfile profile,
        SpellDefinition spell)
    {
        var caster = session.GetCombatant(cast.Caster);
        var casterLevel = CasterLevel(caster.Character, spell, cast, session);
        var damage = checked((byte)(
            Roll(profile.DiceCount, profile.DiceSides) + profile.Modifier));
        return DispatchLightning(
            session,
            cast,
            profile,
            spell,
            casterLevel,
            damage,
            pathDamage: 20,
            boltLength: 3,
            bounce: false,
            firstMultiTarget: false);
    }

    /// <summary>
    /// The shared body of the lightning handlers: LightningAttackAt on
    /// targetX/targetY sparing nobody (magic.pas:1807-1826), then
    /// LightningPath (magic.pas:1835-1911) from that cell, or from the
    /// caster's cell, where it ends at once, when the first strike was
    /// reflected. Both pass save type 4 themselves (magic.pas:1920-1921,
    /// 1969-1970).
    /// </summary>
    /// <remarks>
    /// targetX/targetY is the ground cell picked (cast.TargetPosition), or
    /// else the chosen creature's cell, taken when the spell resolves,
    /// after any cast delay, as CastSpell does (magic.pas:946,
    /// cbtacts.pas:1068-1113; CombatSpellCommand.Complete). The handlers pass their uninitialised local
    /// blocked; LightningAttackAt's result for it is discarded, so it has
    /// no effect, and false is passed. Sound and the icon flights
    /// (magic.pas:957-961) are presentation only.
    /// </remarks>
    private CombatSpellEffectResult DispatchLightning(
        CombatSession session,
        CombatSpellCastOutcome cast,
        CombatSpellProfile profile,
        SpellDefinition spell,
        int casterLevel,
        byte damage,
        byte pathDamage,
        byte boltLength,
        bool bounce,
        bool firstMultiTarget)
    {
        var caster = session.GetCombatant(cast.Caster);
        var aimed = cast.TargetPosition ??
            session.GetCombatant(cast.Target).Position;
        const int saveType = 4;
        var first = new LightningAttackService(random).AttackAt(
            session,
            caster,
            spell,
            aimed.X,
            aimed.Y,
            damage,
            saveType,
            profile.ElementMask,
            excluded: null,
            previouslyBlocked: false,
            firstMultiTarget);
        var path = new LightningPathService(random).Execute(
            session,
            caster,
            spell,
            first.Reflected ? caster.Position : aimed,
            boltLength,
            pathDamage,
            saveType,
            profile.ElementMask,
            bounce);
        var applications = (first.Target is null
                ? path.Hits
                : [first, .. path.Hits])
            .Select(hit => new ResolveSpellApplication(
                hit.Target!,
                hit.Saved,
                AttackHit: true,
                hit.Damage,
                EffectApplied: false,
                new EffectId(0),
                Duration: 0,
                Strength: 0,
                PresentationEvents: []))
            .ToArray();
        return new(
            cast,
            null,
            damage,
            applications.Sum(application => application.DamageApplied),
            null,
            ReflectedTarget: first.Reflected
                ? caster.Character.Identity.Id
                : null,
            SideApplications: applications);
    }

    /// <summary>
    /// magic.pas:841-874 ResolveSpell over an area target list, first to
    /// last, with one damage value and one eff value for every target.
    /// </summary>
    private CombatSpellEffectResult ResolveAreaTargets(
        CombatSession session,
        CombatSpellCastOutcome cast,
        CombatSpellProfile profile,
        SpellDefinition spell,
        IReadOnlyList<CharacterId> targetIds,
        int casterLevel,
        byte damage,
        byte diceCount)
    {
        var caster = session.GetCombatant(cast.Caster);
        var usedItem = IsItemCast(cast);
        // magic.pas:851: one eff value serves every target of the cast.
        var strength = ResolveStrength(
            caster.Character,
            profile,
            casterLevel);
        var attackRoll = spell.RangeBase == 255
            ? new CombatAttackCommand(random, session.RobeMoon)
            : null;
        var resolver = new ResolveSpellService(
            random,
            session,
            attackRoll is null
                ? null
                : (_, defender) =>
                    attackRoll.RollSpellHit(
                        session,
                        caster,
                        defender));
        // cbtacts.pas:1209 sets multiTarget for an area of 8-14 (and
        // magic.pas:1331 SpellSleep sets it again); area 5 picks leave it
        // 0 (line 1128). EffMirrorImage (effhndlr.pas:1005-1013) does not
        // absorb a spell while it is set. The port resolves each target
        // on its own, so the flag is passed rather than taken from the
        // target count.
        // Area type 15's no-creature fallback, a cast at a cell, sets it
        // too (cbtacts.pas:1196); its creature pick leaves it 0.
        var multiTarget = (spell.Area & 0x0F) is >= 8 and <= 14 ||
            (spell.Area & 0x0F) == 15 && cast.TargetPosition is not null;
        var applications = targetIds
            .SelectMany(targetId =>
                resolver
                    .Resolve(
                        caster,
                        cast.Spell,
                        [
                            session.GetCombatant(
                                targetId),
                        ],
                        effectStrength: strength,
                        onRemove: profile.OnRemove != 0,
                        damage: damage,
                        elementMask:
                            profile.ElementMask,
                        targetMessage:
                            profile.EffectMessage,
                        usedItem: usedItem,
                        diceCount: diceCount,
                        multiTarget: multiTarget)
                    .Applications)
            .ToArray();
        return new(
            cast,
            null,
            damage,
            applications.Sum(application =>
                application.EffectApplied
                    ? 1
                    : application.DamageApplied),
            applications
                .Select(application =>
                    application.Effect.ChampionsNumber == 0
                        ? null
                        : (EffectId?)application.Effect)
                .FirstOrDefault(effect =>
                    effect is not null),
            SideApplications: applications);
    }

    /// <summary>
    /// magic.pas:1237-1251 SpellCharmPerson. spellTargets[1] (area 4 takes
    /// one pick) of charType above 1 or iconDimensions above 1 prints
    /// "is unaffected" through PrintCreatureMessage(tgt, msg, 10, True)
    /// and nothing else happens. Otherwise ResolveSpell (magic.pas:841-874)
    /// adds effect 11 at strength hostile * 128 + caster level with
    /// onRemove True and "is charmed"; then, if the target has any Charm
    /// effect, EffCharm (effhndlr.pas:835-856) runs on the first one with
    /// removed False.
    /// </summary>
    /// <remarks>
    /// EffCharm's first call moves the target to the side in strength bit 7;
    /// <see cref="RunCharmHandler"/> is its combat adapter.
    /// </remarks>
    private CombatSpellEffectResult DispatchCharmPerson(
        CombatSession session,
        CombatSpellCastOutcome cast,
        CombatSpellProfile profile,
        SpellDefinition spell)
    {
        // magic.pas:1241-1242: spellTargets[1] only; a nil target does
        // nothing. Area 4 takes (4 and 3) + 1 = 1 pick, so there is at most
        // one target.
        var targetId = cast.AreaTargets is { } picks
            ? picks.Count == 0 ? (CharacterId?)null : picks[0]
            : cast.Target;
        if (targetId is not { } id)
        {
            return new(cast, null, 0, 0, null);
        }

        var target = session.GetCombatant(id);
        // magic.pas:1243-1244: only charType 0 or 1 and iconDimensions 0
        // or 1 can be charmed. The message is lower case "is unaffected",
        // unlike AddEffectWithMessage's "is Unaffected".
        if (target.Character.Identity.CharacterType > 1 ||
            target.Character.Appearance.IconDimensions > 1)
        {
            session.RecordEvent(new CombatCreatureMessageEvent(
                id,
                "is unaffected",
                Pause: true));
            return new(
                cast,
                null,
                0,
                0,
                null,
                PresentationEvents:
                [
                    new(
                        SpellPresentationEventKind.TargetMessage,
                        cast.Caster,
                        cast.Spell,
                        id,
                        Text: $"{target.Character.Identity.Name} is unaffected"),
                ]);
        }

        var caster = session.GetCombatant(cast.Caster);
        var usedItem = IsItemCast(cast);
        var casterLevel = CasterLevelRules.Calculate(
            caster.Character,
            spell,
            usedItem: usedItem,
            moon: session.RobeMoon);
        var strength = ResolveStrength(
            caster.Character,
            profile,
            casterLevel);
        var applications = new ResolveSpellService(random, session)
            .Resolve(
                caster,
                cast.Spell,
                [target],
                effectStrength: strength,
                onRemove: profile.OnRemove != 0,
                targetMessage: profile.EffectMessage,
                usedItem: usedItem,
                // AddEffect (fxengine.pas:637-655) runs no handler; the
                // handler runs below on the first Charm node.
                callHandlerOnAdd: false);
        var application = SingleApplication(applications.Applications);
        // magic.pas:1247-1248: spellTargets[1], the target picked, whatever
        // condition 9 did with the effect.
        RunCharmHandler(target);

        return new(
            cast,
            null,
            0,
            application.EffectApplied ? 1 : 0,
            application.EffectApplied ? application.Effect : null,
            SideApplications: applications.Applications);
    }

    /// <summary>
    /// magic.pas:1247-1248 and 2104-2106: if the creature has any Charm
    /// effect, EffCharm (effhndlr.pas:835-856) runs on the first one with
    /// removed False.
    /// </summary>
    /// <remarks>
    /// EffCharm's first call on a node (bit 5 clear) also clears the
    /// creature's combat target (combatAddr^.target := nil) and calls
    /// CountTeams (charhlp.pas:1363-1375). The portable handler
    /// (<see cref="EffectHandlerDispatcher"/>) changes only the character;
    /// this is its combat adapter: it clears
    /// <see cref="CombatantState.Target"/> and moves
    /// <see cref="CombatantState.Side"/> to the new hostile byte. The
    /// session's team counts are counted live from the sides, which is
    /// what CountTeams recomputes.
    /// </remarks>
    private static void RunCharmHandler(CombatantState creature)
    {
        if (creature.Character.Effects.FirstOrDefault(effect =>
                effect.Id == KnownEffectIds.Charm) is { } first)
        {
            CombatEffectLifecycleService.RunCharmHandler(creature, first);
        }
    }

    /// <summary>
    /// A handler that calls ApplyEffectToTargets (magic.pas:1137-1168)
    /// with the profile's save modifier and message, over spellTargets in
    /// pick order. ApplyEffectToTargets sets no multiTarget and calls no
    /// damage condition, so Mirror Image does not take part.
    /// </summary>
    /// <remarks>
    /// The picks are made when the spell resolves, after the cast delay,
    /// as CastSpell does (magic.pas:946; CombatSpellCommand.Complete).
    /// Hold Person 23 and 49 and Hold Monsters 94 all have a cast delay
    /// (castTime 5, 3, 5).
    /// </remarks>
    private CombatSpellEffectResult DispatchEffectToTargets(
        CombatSession session,
        CombatSpellCastOutcome cast,
        CombatSpellProfile profile,
        IReadOnlyList<CharacterId> targetIds)
    {
        var caster = session.GetCombatant(cast.Caster);
        var saveModifier = profile.SaveModifier switch
        {
            CombatSpellSaveModifier.HoldByTargetCount =>
                HoldSaveModifier(cast.Spell, targetIds.Count),
            _ => (sbyte)0,
        };
        var applications = new CombatSpellEffectApplicationService(
                random,
                session)
            .Apply(
                caster,
                cast.Spell,
                targetIds.Select(session.GetCombatant).ToArray(),
                saveModifier,
                targetMessage: profile.EffectMessage,
                usedItem: IsItemCast(cast),
                callHandlerOnAdd: !profile.RunsCharmHandler)
            .Select(application => new ResolveSpellApplication(
                application.Target,
                application.Saved,
                AttackHit: true,
                DamageApplied: 0,
                application.Applied,
                application.Effect,
                application.Duration,
                application.Strength,
                application.PresentationEvents ?? []))
            .ToArray();
        if (profile.RunsCharmHandler)
        {
            // magic.pas:2104-2106 SpellCharmMonsters: after
            // ApplyEffectToTargets, spellTargets 1 to spellTargetCount in
            // pick order, each picked creature (not a reflected one).
            foreach (var targetId in targetIds)
            {
                RunCharmHandler(session.GetCombatant(targetId));
            }
        }
        return new(
            cast,
            null,
            0,
            applications.Count(application => application.EffectApplied),
            applications
                .Where(application => application.EffectApplied)
                .Select(application => (EffectId?)application.Effect)
                .FirstOrDefault(),
            SideApplications: applications);
    }

    /// <summary>
    /// magic.pas:2109-2126 SpellConfusion. RollDice(2, 8) is drawn first,
    /// even with no targets (line 2118), and cuts spellTargetCount to it,
    /// so only the first that many listed targets are kept (line 2119).
    /// Then each kept target, first to last, rolls RollSavingThrow(tgt, 4,
    /// 0) and AddEffectWithMessage adds effect 35 for
    /// CalcSpellDuration(82) at strength 0 and onRemove 0, with save
    /// negating and "is confused" (lines 2120-2125). No bolt is drawn.
    /// </summary>
    /// <remarks>
    /// The area list is the radius-3 BuildTargetList around the aimed
    /// cell (cbtacts.pas:1201-1210), in its order, and can hold the
    /// caster and its own side.
    /// The list is built when the spell resolves, after the castTime 4
    /// delay, as CastSpell does (magic.pas:946;
    /// CombatSpellCommand.Complete).
    /// </remarks>
    private CombatSpellEffectResult DispatchConfusion(
        CombatSession session,
        CombatSpellCastOutcome cast,
        CombatSpellProfile profile,
        IReadOnlyList<CharacterId> targetIds)
    {
        var maxTargets = Roll(2, 8);
        var kept = targetIds.Take(maxTargets)
            .Select(session.GetCombatant)
            .ToArray();
        var applications = new CombatSpellEffectApplicationService(
                random,
                session)
            .ApplyInPickOrder(
                session.GetCombatant(cast.Caster),
                cast.Spell,
                kept,
                effectStrength: 0,
                targetMessage: profile.EffectMessage,
                usedItem: IsItemCast(cast))
            .Select(application => new ResolveSpellApplication(
                application.Target,
                application.Saved,
                AttackHit: true,
                DamageApplied: 0,
                application.Applied,
                application.Effect,
                application.Duration,
                application.Strength,
                application.PresentationEvents ?? []))
            .ToArray();
        return new(
            cast,
            null,
            maxTargets,
            applications.Count(application => application.EffectApplied),
            applications
                .Where(application => application.EffectApplied)
                .Select(application => (EffectId?)application.Effect)
                .FirstOrDefault(),
            SideApplications: applications);
    }

    /// <summary>
    /// magic.pas:2040-2049 SpellSticksToSnakes on spellTargets[1]. Line
    /// 2044: with levelHighest (ShortInt) below 6, ResolveSpell(
    /// currentSpell, GetCasterLevel(currentSpell), False, 0, 8, '')
    /// (magic.pas:841-874), then lines 2045-2046: if the target has effect
    /// 3, CallEffectHandler(3, target, eff, False) runs EffSticksToSnakes
    /// (effhndlr.pas:767-781) on the first one at once. Otherwise line
    /// 2048: PrintCreatureMessage(target, 'smashes them flat', 10, True).
    /// </summary>
    /// <remarks>
    /// spellTbl[70] saveEffect 0: no save is rolled. Duration is 0 + 2 a
    /// level (CalcSpellDuration); onRemove 0; damage 0, so elementMask is
    /// cleared (magic.pas:849) and the 8 is unused. The message is empty,
    /// so AddEffectWithMessage prints nothing (fxengine.pas:1051) unless
    /// the creature is unaffected ('is Unaffected', line 1045). The
    /// handler call depends only on HasEffect, so a creature that was
    /// unaffected but already had effect 3 still runs it.
    /// ResolveSpell has damage 0, so condition 6 is skipped
    /// (magic.pas:866-867, ResolveSpellService).
    /// </remarks>
    private CombatSpellEffectResult DispatchSticksToSnakes(
        CombatSession session,
        CombatSpellCastOutcome cast)
    {
        var targetId = cast.AreaTargets is { } picks
            ? picks.Count == 0 ? (CharacterId?)null : picks[0]
            : cast.Target;
        if (targetId is not { } id)
        {
            // magic.pas:2044 reads spellTargets[1] unchecked; with no pick
            // SelectCombatTargets cancels the cast before the handler runs
            // (cbtacts.pas:1244-1245), so nothing is done here.
            return new(cast, null, 0, 0, null);
        }

        var target = session.GetCombatant(id);
        // magic.pas:2044: levelHighest is a ShortInt; HighestLevel is sbyte.
        if (target.Character.Progression.HighestLevel >= 6)
        {
            session.RecordEvent(new CombatCreatureMessageEvent(
                id,
                "smashes them flat",
                Pause: true));
            return new(cast, null, 0, 0, null);
        }

        var caster = session.GetCombatant(cast.Caster);
        // eff GetCasterLevel(currentSpell): ResolveSpell's eff 0 gives the
        // same value (magic.pas:852-853).
        var resolved = new ResolveSpellService(random, session)
            .Resolve(
                caster,
                cast.Spell,
                [target],
                effectStrength: 0,
                onRemove: false,
                targetMessage: null,
                usedItem: IsItemCast(cast),
                // fxengine.pas:637-655 AddEffect runs no handler; the
                // spell calls it itself below.
                callHandlerOnAdd: false);
        if (target.Character.HasEffect(KnownEffectIds.SticksToSnakes))
        {
            session.RunSticksToSnakesHandler(target);
        }

        var applied = resolved.Applications
            .Where(application => application.EffectApplied)
            .ToArray();
        return new(
            cast,
            null,
            0,
            applied.Length,
            applied.Length == 0 ? null : applied[^1].Effect,
            SideApplications: resolved.Applications);
    }

    /// <summary>
    /// magic.pas:1560-1564 SpellCureBlindness on spellTargets[1]:
    /// RemoveEffectWithMessage(target, BLIND) (fxengine.pas:706-716) finds
    /// the first Blind effect, prints PrintCreatureMessage(cr, 'is Cured',
    /// 10, True) (line 712) and removes it; only then does line 1563 run
    /// PrintNameStringAnim(target, 1, 'can see') (charhlp.pas:1245-1288),
    /// the effect-flash message. A target that is not blind gets nothing,
    /// and the spell is still spent.
    /// </summary>
    /// <summary>
    /// spellTargets[1]: the one pick, or the caster for an area of 0
    /// (cbtacts.pas:1131-1135); null when a pick list is empty.
    /// </summary>
    private static CharacterId? FirstSpellTarget(
        CombatSpellCastOutcome cast) =>
        cast.AreaTargets is { } picks
            ? picks.Count == 0 ? null : picks[0]
            : cast.Target;

    /// <summary>
    /// magic.pas:1374-1388 SpellSlowPoison in combat.
    /// </summary>
    private CombatSpellEffectResult DispatchSlowPoison(
        CombatSession session,
        CombatSpellCastOutcome cast)
    {
        if (FirstSpellTarget(cast) is not { } id)
        {
            return new(cast, null, 0, 0, null);
        }
        var target = session.GetCombatant(id);
        var character = target.Character;
        // Line 1380: an animated target is taken off the list
        // (spellTargets[1] := nil) and nothing else runs; line 1381: a
        // target that is not poisoned is left alone.
        if (character.Status == CreatureStatus.Animated ||
            !character.HasEffect(KnownEffectIds.Poisoned))
        {
            return new(cast, null, 0, 0, null);
        }
        // Lines 1382-1384. The source sets inPlay and status only: no
        // IsValidCreatureLoc, so a downed target's icon is not put back
        // on the map, and the port leaves it removed too.
        if (character.CurrentHitPoints == 0)
        {
            character.CurrentHitPoints = 1;
        }
        character.Status = CreatureStatus.Okay;
        character.InPlay = true;
        // Line 1385: ResolveSpell(currentSpell, 255, True, 0, 0,
        // 'is affected'): effect 22 for CalcSpellDuration(26) = 3780 at
        // strength 255 through AddEffectWithMessage and its condition 9.
        var application = new ResolveSpellService(random, session)
            .Resolve(
                session.GetCombatant(cast.Caster),
                cast.Spell,
                [target],
                effectStrength: 255,
                onRemove: true,
                targetMessage: "is affected",
                usedItem: IsItemCast(cast))
            .Applications
            .Single();
        // Line 1386: AddEffect(tgt, POISON_DAMAGE, 10, 255, True), the
        // plain AddEffect (fxengine.pas:636-655: no handler).
        character.AddEffect(new(KnownEffectIds.PoisonDamage, 10, 255, 1));
        return new(
            cast,
            null,
            0,
            application.EffectApplied ? 1 : 0,
            application.EffectApplied ? KnownEffectIds.SlowPoison : null,
            PresentationEvents: application.PresentationEvents);
    }

    /// <summary>
    /// magic.pas:1515-1554 SpellStrength in combat, on spellTargets[1]
    /// (area 0: the caster); see
    /// <see cref="AbilityEffectSpellService.ApplyStrength"/>. No message.
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT: magic.pas:1526-1537 leaves the die unassigned for a
    /// target with no mage, cleric, thief or fighter level, and the effect
    /// takes whatever the uninitialized local held. C# requires a defined
    /// value: the port adds nothing (the spell is still spent).
    /// </remarks>
    private CombatSpellEffectResult DispatchStrength(
        CombatSession session,
        CombatSpellCastOutcome cast)
    {
        if (FirstSpellTarget(cast) is not { } id)
        {
            return new(cast, null, 0, 0, null);
        }
        var applied = new AbilityEffectSpellService(random, session.RobeMoon)
            .ApplyStrength(
                session.GetCombatant(cast.Caster).Character,
                session.GetCombatant(id).Character,
                inCombat: true,
                usedItem: IsItemCast(cast)) ==
            StrengthSpellOutcome.Applied;
        return new(
            cast,
            null,
            0,
            applied ? 1 : 0,
            applied ? KnownEffectIds.StrengthBonus : null);
    }

    /// <summary>
    /// magic.pas:1589-1595 SpellCureDisease, which is
    /// RemoveDiseaseEffects (lines 1574-1587) on spellTargets[1] (area 0:
    /// the caster) with effectBusy set: RemoveEffectWithMessage
    /// (fxengine.pas:706-716) of effect 34, then of 43 followed by the
    /// plain removal of 44 and 31 and RecalcAbility(target, 0). Each
    /// RemoveEffectWithMessage that finds its effect prints 'is Cured'
    /// through PrintCreatureMessage(cr, msg, 10, True) before removing it.
    /// </summary>
    private static CombatSpellEffectResult DispatchCureDisease(
        CombatSession session,
        CombatSpellCastOutcome cast)
    {
        if (FirstSpellTarget(cast) is not { } id)
        {
            return new(cast, null, 0, 0, null);
        }
        var character = session.GetCombatant(id).Character;
        var removed = 0;
        var presentation = new List<SpellPresentationEvent>();
        void Cured()
        {
            session.RecordEvent(new CombatCreatureMessageEvent(id, "is Cured", Pause: true));
            presentation.Add(TargetMessage(cast, id, $"{character.Identity.Name} is Cured"));
        }
        using (character.LockEffects())
        {
            if (character.HasEffect(KnownEffectIds.Diseased))
            {
                Cured();
                DiseaseEffectHandler.Remove(
                    character,
                    KnownEffectIds.Diseased,
                    effectLocked: true);
                removed++;
            }
            if (character.HasEffect(KnownEffectIds.DiseaseStrength))
            {
                Cured();
                DiseaseEffectHandler.Remove(
                    character,
                    KnownEffectIds.DiseaseStrength,
                    effectLocked: true);
                removed++;
                removed += DiseaseEffectHandler.Remove(
                    character,
                    KnownEffectIds.DiseaseHitPoints,
                    effectLocked: true)
                    ? 1
                    : 0;
                removed += character.RemoveEffect(KnownEffectIds.Helpless)
                    ? 1
                    : 0;
                new StrengthRecalculationService().Recalculate(character);
            }
        }
        return new(
            cast,
            null,
            0,
            removed,
            null,
            PresentationEvents: presentation.Count == 0
                ? null
                : presentation);
    }

    /// <summary>
    /// magic.pas:2005-2025 SpellNeutralizePoison in combat, on
    /// spellTargets[1] (area 0: the caster).
    /// </summary>
    private static CombatSpellEffectResult DispatchNeutralizePoison(
        CombatSession session,
        CombatSpellCastOutcome cast)
    {
        if (FirstSpellTarget(cast) is not { } id)
        {
            return new(cast, null, 0, 0, null);
        }
        var character = session.GetCombatant(id).Character;
        // Lines 2011-2012: an animated target is taken off the list and
        // nothing prints.
        if (character.Status == CreatureStatus.Animated)
        {
            return new(cast, null, 0, 0, null);
        }
        var poisoned = character.HasEffect(KnownEffectIds.Poisoned);
        var removed = 0;
        if (poisoned)
        {
            // Lines 2014-2019, with effectBusy set around the removals.
            // Removal handlers: 55 EffPoisoned is empty (effhndlr.pas:1324).
            // 22 EffSlowPoisonEnd (924-934) ignores the removed flag but
            // finds effect 55 already gone, so nobody dies; it removes the
            // first effect 15 under the lock. 15 EffSlowPoisonHit (879-888)
            // ignores it too, but AddEffectIfNoLock fails under the lock, so
            // it adds and damages nothing.
            // PORT DEFECT (effhndlr.pas:933): when effect 22 is present, its
            // handler removes the first effect 15 and line 2018 then removes
            // a second one, if the target has two (Slow Poison cast twice
            // adds a plain 15 each time, magic.pas:1386). The port removes
            // one of each.
            if (character.CurrentHitPoints == 0)
            {
                character.CurrentHitPoints = 1;
            }
            using (character.LockEffects())
            {
                removed += character.RemoveEffect(KnownEffectIds.Poisoned) ? 1 : 0;
                removed += character.RemoveEffect(KnownEffectIds.SlowPoison) ? 1 : 0;
                removed += character.RemoveEffect(KnownEffectIds.PoisonDamage) ? 1 : 0;
            }
        }
        // Lines 2020 and 2024: PrintCreatureMessage(tgt, msg, 10, True).
        var message = poisoned ? "is unpoisoned" : "is unaffected";
        session.RecordEvent(new CombatCreatureMessageEvent(
            id,
            message,
            Pause: true));
        if (poisoned)
        {
            // Lines 2021-2022, after the message; as with Slow Poison no
            // icon is put back on the map.
            character.InPlay = true;
            character.Status = CreatureStatus.Okay;
        }
        return new(
            cast,
            null,
            0,
            removed,
            null,
            PresentationEvents:
            [
                new(
                    SpellPresentationEventKind.TargetMessage,
                    cast.Caster,
                    cast.Spell,
                    id,
                    Text: $"{character.Identity.Name} {message}"),
            ]);
    }

    private static CombatSpellEffectResult DispatchCureBlindness(
        CombatSession session,
        CombatSpellCastOutcome cast)
    {
        var targetId = cast.AreaTargets is { } picks
            ? picks.Count == 0 ? (CharacterId?)null : picks[0]
            : cast.Target;
        if (targetId is not { } id)
        {
            // magic.pas:1562 reads spellTargets[1] unchecked; with no pick
            // SelectCombatTargets cancels the cast before the handler runs
            // (cbtacts.pas:1244-1245), so nothing is done here.
            return new(cast, null, 0, 0, null);
        }

        var target = session.GetCombatant(id);
        // fxengine.pas:710-714: HasEffect, the message, then RemoveEffect
        // of the node found. The message is recorded before the removal
        // so the stream keeps the source order.
        if (!target.Character.HasEffect(KnownEffectIds.Blind))
        {
            return new(cast, null, 0, 0, null);
        }
        session.RecordEvent(new CombatCreatureMessageEvent(id, "is Cured", Pause: true));
        target.Character.RemoveEffect(KnownEffectIds.Blind);
        session.RecordEvent(new CombatEffectMessageEvent(id, "can see"));
        return new(
            cast,
            null,
            0,
            1,
            null,
            PresentationEvents:
            [
                TargetMessage(cast, id, $"{target.Character.Identity.Name} is Cured"),
                TargetMessage(
                    cast,
                    id,
                    $"{target.Character.Identity.Name} can see",
                    effectAnimation: true),
            ]);
    }

    /// <summary>
    /// magic.pas:1707-1733 SpellRemoveCurse on spellTargets[1]. Line 1713:
    /// RemoveEffectWithMessage(target, CURSED) (fxengine.pas:706-716)
    /// prints PrintCreatureMessage(cr, 'is Cured', 10, True) and removes
    /// the first Cursed effect; line 1714 then flashes 'is un-cursed'.
    /// Otherwise lines 1716-1729 walk the whole item list (equipped or not)
    /// for the first item with cursed <> 0, clear its equipped flag and,
    /// for special > $7F, run its effect handler with removed = True and
    /// recalculate all six abilities; line 1731 flashes 'has an item
    /// un-cursed'. Nothing prints when neither is found; the spell is
    /// still spent.
    /// </summary>
    private static CombatSpellEffectResult DispatchRemoveCurse(
        CombatSession session,
        CombatSpellCastOutcome cast)
    {
        var targetId = cast.AreaTargets is { } picks
            ? picks.Count == 0 ? (CharacterId?)null : picks[0]
            : cast.Target;
        if (targetId is not { } id)
        {
            // magic.pas:1713 reads spellTargets[1] unchecked; with no pick
            // SelectCombatTargets cancels the cast before the handler runs
            // (cbtacts.pas:1244-1245), so nothing is done here.
            return new(cast, null, 0, 0, null);
        }

        var target = session.GetCombatant(id);
        var name = target.Character.Identity.Name;
        // fxengine.pas:711-713: the message is recorded before the removal
        // so the stream keeps the source order.
        var cursed = target.Character.HasEffect(KnownEffectIds.Cursed);
        if (cursed)
        {
            session.RecordEvent(new CombatCreatureMessageEvent(id, "is Cured", Pause: true));
        }
        // The item list is not touched when the effect was found, so the
        // shared service matches lines 1713-1729 either way. Clearing the
        // equipped flag leaves Runtime.Equipped (the cached equipped
        // pointers) alone, as the source does not rerun CalcEquipped.
        var removal = new RemoveCurseService().Remove(target.Character);
        if (!removal.EffectRemoved && removal.ItemsUnequipped == 0)
        {
            return new(cast, null, 0, 0, null);
        }

        var message = removal.EffectRemoved
            ? "is un-cursed"
            : "has an item un-cursed";
        session.RecordEvent(new CombatEffectMessageEvent(id, message));
        SpellPresentationEvent Flash(string text, bool animation) =>
            new(
                SpellPresentationEventKind.TargetMessage,
                cast.Caster,
                cast.Spell,
                id,
                Text: $"{name} {text}",
                EffectAnimation: animation);
        return new(
            cast,
            null,
            0,
            removal.EffectRemoved ? 1 : removal.ItemsUnequipped,
            null,
            PresentationEvents: removal.EffectRemoved
                ? [Flash("is Cured", false), Flash(message, true)]
                : [Flash(message, true)]);
    }

    /// <summary>
    /// magic.pas:2027-2038 SpellPoison. Line 2032 runs
    /// ResolveSpell(currentSpell, 0, False, 0, 8, '') (magic.pas:841-874)
    /// on the target list. Lines 2033-2035 take p, the caster's
    /// combatAddr^.target, set currentEffectId to 64 and run condition 9
    /// on p. If currentEffectId is still 64, line 2037 runs effect 64's
    /// handler, EffPoisonAttack (effhndlr.pas:1430-1433), on the caster:
    /// PoisonTarget(caster, 0) (effhndlr.pas:1412-1428).
    /// </summary>
    /// <remarks>
    /// spellTbl[68] (gdconsts.pas:807-809) has saveEffect 1 and save type
    /// 0 but effect 0, and the damage is 0. So ResolveSpell rolls a save
    /// for each target, then deals no damage and adds no effect; the save
    /// decides nothing. The kill is decided by PoisonTarget's own save.
    /// PoisonTarget reads the caster's combat target again
    /// (effhndlr.pas:1418), not spellTargets[1]. Area 4 takes one pick
    /// (cbtacts.pas:1214-1216), and SelectSpellTarget sets the combat
    /// target to the creature chosen (cbtacts.pas:1073, and AcquireTarget
    /// for the AI), so the two are normally the same creature.
    /// SOURCE DEFECT (magic.pas:2029, 2037): the local source is never
    /// set before it is passed as the handler's data. EffPoisonAttack
    /// does not read it, so nothing depends on it.
    /// SOURCE DEFECT (magic.pas:2035, effhndlr.pas:1582-1589): when
    /// effect 71 reflects the spell, it rewrites spellTargets, not p or
    /// the caster's combat target, so the combat target is still the one
    /// poisoned. Kept as in the source: the reflected target that
    /// CombatEffectApplicationConditionService returns is not used.
    /// Effect 71's message and icon flight (effhndlr.pas:1584, 1590-1594)
    /// are recorded by condition 9 (ReflectSpellEffect).
    /// PORT DEFECT (fxengine.pas:355-356): CheckSpellResistance skips the
    /// magic-resistance roll when the global currentDamage is not 0 and
    /// elementMask has no bit $08. ResolveSpell leaves elementMask 0
    /// (magic.pas:873) and SpellPoison does not set currentDamage, so the
    /// source skips the roll whenever an earlier attack or spell left
    /// currentDamage above 0. The port keeps no currentDamage and always
    /// rolls.
    /// ResolveSpell has damage 0, so condition 6 is skipped
    /// (magic.pas:866-867, ResolveSpellService).
    /// The pick is made when the spell resolves, after the castTime 7
    /// delay, as CastSpell does (magic.pas:946;
    /// CombatSpellCommand.Complete).
    /// </remarks>
    private CombatSpellEffectResult DispatchPoison(
        CombatSession session,
        CombatSpellCastOutcome cast)
    {
        var caster = session.GetCombatant(cast.Caster);
        var usedItem = IsItemCast(cast);
        var picks = cast.AreaTargets ?? [cast.Target];
        // magic.pas:2032: ResolveSpell(currentSpell, 0, False, 0, 8, '').
        var resolved = new ResolveSpellService(random, session)
            .Resolve(
                caster,
                cast.Spell,
                picks.Select(id => (CombatantState?)session.GetCombatant(id))
                    .ToArray(),
                effectStrength: 0,
                onRemove: false,
                damage: 0,
                elementMask: 8,
                targetMessage: null,
                usedItem: usedItem);

        // magic.pas:2033: p := curChar^.combatAddr^.target.
        if (caster.TargetId is not { } targetId)
        {
            // SOURCE DEFECT (magic.pas:2033-2035, effhndlr.pas:1418): a nil
            // combat target is read through in condition 9 and
            // PoisonTarget. C# cannot read through null, so the port stops
            // here. SelectCombatTargets cancels a cast with no pick
            // (cbtacts.pas:1244-1245), so this is not normally reached.
            return new(
                cast,
                null,
                0,
                0,
                null,
                SideApplications: resolved.Applications);
        }

        var target = session.GetCombatant(targetId);
        var definition = KnownSpellDefinitions.All.Single(candidate =>
            candidate.Id == cast.Spell);
        // magic.pas:2034-2035: currentEffectId := 64, then condition 9 on
        // p. CheckSpellResistance reads GetCasterLevel(currentSpell)
        // (fxengine.pas:357); elementMask is 0 after ResolveSpell.
        var engine = session.EffectsFor(random);
        bool accepted;
        using (engine.Casting(caster, definition, 0, usedItem))
        {
            (_, accepted) = engine.OfferEffect(target, (byte)KnownEffectIds.PoisonAttack.Kind);
        }
        // magic.pas:2036: the handler runs only when condition 9 left
        // currentEffectId at 64.
        var poisoned = accepted && PoisonTarget(session, caster, target, 0);
        return new(
            cast,
            null,
            0,
            poisoned ? 1 : 0,
            poisoned ? KnownEffectIds.Poisoned : null,
            SideApplications: resolved.Applications);
    }

    /// <summary>
    /// effhndlr.pas:1412-1428 PoisonTarget, called with the caster's
    /// combat target. The weapon effects share it (CombatPoisonTarget).
    /// </summary>
    /// <returns>True when the target failed the save.</returns>
    private bool PoisonTarget(
        CombatSession session,
        CombatantState attacker,
        CombatantState target,
        sbyte saveModifier) =>
        CombatPoisonTarget.Apply(
            session,
            random,
            attacker,
            target,
            saveModifier);

    /// <summary>
    /// magic.pas:1390-1407 SpellSnakeCharm. spellTemp1 starts at the
    /// caster's hpCur (line 1395). Lines 1397-1405 walk every creature
    /// from partyHead and take, in list order, each one with charType bit
    /// $10, inPlay set, no effect 51 and hpCur no more than what is left of
    /// spellTemp1, which then loses that hpCur. Line 1406 runs
    /// ResolveSpell(currentSpell, 0, False, 0, 0, 'is charmed')
    /// (magic.pas:841-874) on that list.
    /// </summary>
    /// <remarks>
    /// The list replaces SelectCombatTargets' (area 240, low nibble 0: the
    /// caster), so the cast's own target is not read. The walk checks no
    /// side, range or line of sight: a snake on the caster's side, or the
    /// caster itself, counts if it qualifies. A snake whose hpCur is above
    /// what is left is skipped and the walk goes on, so a later, smaller
    /// snake can still be taken.
    /// spellTbl[27] saveEffect 0: ResolveSpell rolls no save. Duration is
    /// 0 + 0 a level (CalcSpellDuration, magic.pas:826). Strength is the
    /// caster level (eff 0); onRemove 0. AddEffect (fxengine.pas:637-655)
    /// runs no handler, so EffHelpless does not run when the effect is
    /// added.
    /// SelectCombatTargets sets multiTarget 0 for area type 0
    /// (cbtacts.pas:1128) and the handler leaves it, so Mirror Image
    /// (effhndlr.pas:1007) sees a single-target spell even with several
    /// snakes.
    /// ResolveSpell has damage 0, so condition 6 is skipped
    /// (magic.pas:866-867, ResolveSpellService).
    /// </remarks>
    private CombatSpellEffectResult DispatchSnakeCharm(
        CombatSession session,
        CombatSpellCastOutcome cast,
        CombatSpellProfile profile)
    {
        var caster = session.GetCombatant(cast.Caster);
        // magic.pas:1395: spellTemp1 (Byte) := curChar^.hpCur.
        var budget = caster.Character.CurrentHitPoints;
        var targets = new List<CombatantState?>();
        // magic.pas:1397-1405: the whole creature list from partyHead.
        foreach (var candidate in session.Combatants)
        {
            var hitPoints = candidate.Character.CurrentHitPoints;
            if ((candidate.Character.Identity.CharacterType & 0x10) != 0 &&
                candidate.Character.InPlay &&
                !candidate.Character.HasEffect(KnownEffectIds.SnakeCharmed) &&
                budget >= hitPoints)
            {
                budget = (byte)(budget - hitPoints);
                targets.Add(candidate);
            }
        }

        // magic.pas:851: with spellTargetCount 0, ResolveSpell exits.
        if (targets.Count == 0)
        {
            return new(cast, null, 0, 0, null, SideApplications: []);
        }

        var resolved = new ResolveSpellService(random, session)
            .Resolve(
                caster,
                cast.Spell,
                targets,
                effectStrength: 0,
                onRemove: false,
                targetMessage: profile.EffectMessage,
                usedItem: IsItemCast(cast),
                multiTarget: false,
                // fxengine.pas:637-655 AddEffect runs no handler.
                callHandlerOnAdd: false);
        var applied = resolved.Applications
            .Where(application => application.EffectApplied)
            .ToArray();
        return new(
            cast,
            null,
            0,
            applied.Length,
            applied.Length == 0 ? null : applied[^1].Effect,
            SideApplications: resolved.Applications);
    }

    /// <summary>
    /// magic.pas:2204-2221 SpellFumble on spellTargets[1]: the first save
    /// makes the target clumsy (effect 27) or slowed (effect 42)
    /// (CombatSpellEffectApplicationService.ApplyFumble), then line 2220
    /// runs ResolveSpell(currentSpell, 0, True, 0, 0, 'is clumsy')
    /// (magic.pas:841-874) on the same target list.
    /// </summary>
    /// <remarks>
    /// Area 4 takes (4 and 3) + 1 = 1 pick (cbtacts.pas:1214-1216), so
    /// there is one target.
    /// SOURCE DEFECT (magic.pas:2220): the closing ResolveSpell rolls a
    /// second save (spellTbl[86] saveEffect 1, type 4) and, if it fails,
    /// adds effect 27 again at caster-level strength with onRemove 1 and
    /// "is clumsy", replacing the first node (fxengine.pas:1047-1049). So a
    /// target that saved the first roll and was slowed can still become
    /// clumsy, and one that failed the first roll but saves the second
    /// keeps the first node and also prints "is Unaffected". Kept as in
    /// the source.
    /// The pick is made when the spell resolves, after the castTime 4
    /// delay, as CastSpell does (magic.pas:946;
    /// CombatSpellCommand.Complete).
    /// ResolveSpell has damage 0, so condition 6 is skipped
    /// (magic.pas:866-867, ResolveSpellService).
    /// </remarks>
    private CombatSpellEffectResult DispatchFumble(
        CombatSession session,
        CombatSpellCastOutcome cast)
    {
        var targetId = cast.AreaTargets is { } picks
            ? picks.Count == 0 ? (CharacterId?)null : picks[0]
            : cast.Target;
        if (targetId is not { } id)
        {
            // magic.pas:2208 reads spellTargets[1] unchecked; with no pick
            // SelectCombatTargets cancels the cast before the handler runs
            // (cbtacts.pas:1244-1245), so nothing is done here.
            return new(cast, null, 0, 0, null);
        }

        var caster = session.GetCombatant(cast.Caster);
        var usedItem = IsItemCast(cast);
        var first = new CombatSpellEffectApplicationService(random, session)
            .ApplyFumble(
                caster,
                cast.Spell,
                session.GetCombatant(id),
                usedItem);
        // magic.pas:2220: ResolveSpell runs on spellTargets[1], the
        // creature picked, whatever condition 9 did above. eff 0 gives
        // GetCasterLevel strength; damage 0 clears elementMask
        // (magic.pas:849).
        var resolved = new ResolveSpellService(random, session)
            .Resolve(
                caster,
                cast.Spell,
                [session.GetCombatant(id)],
                effectStrength: 0,
                onRemove: true,
                targetMessage: "is clumsy",
                usedItem: usedItem,
                // fxengine.pas:637-655 AddEffect runs no handler.
                callHandlerOnAdd: false);
        ResolveSpellApplication[] applications =
        [
            new(
                first.Target,
                first.Saved,
                AttackHit: true,
                DamageApplied: 0,
                first.Applied,
                first.Effect,
                first.Duration,
                first.Strength,
                first.PresentationEvents ?? []),
            .. resolved.Applications,
        ];
        return new(
            cast,
            null,
            0,
            applications.Count(application => application.EffectApplied),
            applications
                .Where(application => application.EffectApplied)
                .Select(application => (EffectId?)application.Effect)
                .LastOrDefault(),
            SideApplications: applications);
    }

    /// <summary>
    /// magic.pas:2479-2491 (DKK) SpellConeOfCold: a cone of two rays and (level + 1) / 2 reach, then ResolveSpell with a d4 and
    /// one point a level of magical cold damage.
    /// </summary>
    private CombatSpellEffectResult DispatchConeOfCold(
        CombatSession session,
        CombatSpellCastOutcome cast,
        CombatSpellProfile profile,
        SpellDefinition spell)
    {
        var caster = session.GetCombatant(cast.Caster);
        var aimed = cast.TargetPosition ??
            session.GetCombatant(cast.Target).Position;
        var level = (byte)CasterLevel(caster.Character, spell, cast, session);
        var targets = new CombatSpellConeTargetCollector()
            .Collect(session, caster, aimed, rays: 2, reach: (byte)Math.Max(1, (level + 1) / 2))
            .Targets;
        var damage = unchecked((byte)(Roll(level, 4) + level));
        var applications = new ResolveSpellService(random, session)
            .Resolve(
                caster,
                cast.Spell,
                targets,
                damage: damage,
                elementMask: profile.ElementMask,
                usedItem: IsItemCast(cast),
                diceCount: level,
                multiTarget: true)
            .Applications;
        return new(
            cast,
            null,
            damage,
            applications.Sum(application => application.DamageApplied),
            null,
            SideApplications: applications);
    }

    /// <summary>
    /// magic.pas:2286-2303 (DKK) SpellSlayLiving. Condition 9 runs with currentDamage 67, which a resistance or an immunity
    /// zeroes. Else a failed type 4 save kills, unless the target has immunity flag $08; otherwise it takes 2d8+1.
    /// </summary>
    private CombatSpellEffectResult DispatchSlayLiving(
        CombatSession session,
        CombatSpellCastOutcome cast,
        SpellDefinition spell)
    {
        var caster = session.GetCombatant(cast.Caster);
        var engine = session.EffectsFor(random);
        using var casting = engine.Casting(caster, spell, 0x40, IsItemCast(cast));
        engine.State.CurrentDamage = 67;
        var target = engine.Trigger(EffectCondition.EffectAdded, session.GetCombatant(cast.Target));
        if (engine.State.CurrentDamage == 0)
        {
            session.RecordEvent(new CombatCreatureMessageEvent(
                target.Character.Identity.Id,
                "is unaffected",
                Pause: true));
            return new(cast, null, 0, 0, null);
        }

        var save = engine.RollSave(target, 4, 0, caster);
        if (!save.Saved && (target.Character.Runtime.TargetFlags & 0x08) == 0)
        {
            session.KillCreature(target, CreatureStatus.Dead, "is slain", caster);
            return new(cast, save, 0, 1, null);
        }

        engine.State.ElementMask = 0x08;
        var damage = unchecked((byte)(engine.RollDamageDice(2, 8) + 1));
        var (_, dealt) = engine.InflictNonWeaponDamage(target, damage, 0, false);
        return new(cast, save, damage, dealt, null);
    }

    /// <summary>
    /// spellfx.c:1224-1251 (DQK) SpellFeeblemind: the target saves (type 4) 1 better if a cleric, 4 worse if a mage and 2 worse
    /// otherwise; if the effect takes hold, its handler runs at once.
    /// </summary>
    private CombatSpellEffectResult DispatchFeeblemind(
        CombatSession session,
        CombatSpellCastOutcome cast,
        SpellDefinition spell)
    {
        var caster = session.GetCombatant(cast.Caster);
        var target = session.GetCombatant(cast.Target);
        var saveModifier = target.Character.Identity.CharacterClass switch
        {
            CharacterClass.Cleric => (sbyte)1,
            CharacterClass.Mage => (sbyte)-4,
            _ => (sbyte)-2,
        };
        var application = new CombatSpellEffectApplicationService(random, session)
            .ApplyInPickOrder(
                caster,
                cast.Spell,
                [target],
                effectStrength: unchecked((byte)CasterLevel(caster.Character, spell, cast, session)),
                usedItem: IsItemCast(cast),
                saveModifier: saveModifier)
            .Single();
        if (application.Applied)
        {
            session.EffectsFor(random).CallHandler(
                (byte)EffectKind.Feebleminded,
                application.Target,
                null,
                false);
        }

        return new(cast, null, 0, application.Applied ? 1 : 0, application.Applied ? application.Effect : null);
    }

    /// <summary>
    /// magic.pas:2305-2318 (DKK) SpellEntangle: outside a dungeon each picked creature saves (type 4) or is entangled.
    /// </summary>
    private CombatSpellEffectResult DispatchEntangle(
        CombatSession session,
        CombatSpellCastOutcome cast,
        CombatSpellProfile profile)
    {
        if (session.View3D)
        {
            return new(cast, null, 0, 0, null);
        }

        var applications = new CombatSpellEffectApplicationService(random, session)
            .ApplyInPickOrder(
                session.GetCombatant(cast.Caster),
                cast.Spell,
                (cast.AreaTargets ?? [cast.Target]).Select(session.GetCombatant).ToArray(),
                effectStrength: 0,
                profile.EffectMessage,
                usedItem: IsItemCast(cast),
                namedEffect: new EffectId(EffectKind.Entangled))
            .Select(application => new ResolveSpellApplication(
                application.Target,
                application.Saved,
                AttackHit: true,
                DamageApplied: 0,
                application.Applied,
                application.Effect,
                application.Duration,
                application.Strength,
                application.PresentationEvents ?? []))
            .ToArray();
        var applied = applications.Count(application => application.EffectApplied);
        return new(
            cast,
            null,
            0,
            applied,
            applied > 0 ? new EffectId(EffectKind.Entangled) : null,
            SideApplications: applications);
    }

    /// <summary>
    /// magic.pas:2147-2169 SpellFear. Lines 2155-2156 replace the target
    /// list with CollectConeTargets (magic.pas:1000-1128) from the
    /// caster's cell toward targetX/targetY, 3 rays and reach 6; the cone
    /// leaves out the caster. Then each target, first to last, saves or
    /// runs in terror (CombatSpellEffectApplicationService.ApplyFear).
    /// </summary>
    /// <remarks>
    /// targetX/targetY is the ground cell picked for area 8
    /// (cast.TargetPosition), or else the cell of the creature chosen
    /// (cbtacts.pas:1094-1107). The cone is collected here, when the spell
    /// resolves, as the source does; the radius-0 area list built when the
    /// cast began is not used.
    /// </remarks>
    private CombatSpellEffectResult DispatchFear(
        CombatSession session,
        CombatSpellCastOutcome cast,
        CombatSpellProfile profile)
    {
        var caster = session.GetCombatant(cast.Caster);
        var aimed = cast.TargetPosition ??
            session.GetCombatant(cast.Target).Position;
        var targets = new CombatSpellConeTargetCollector()
            .Collect(session, caster, aimed, rays: 3, reach: 6)
            .Targets;
        var applications = new CombatSpellEffectApplicationService(
                random,
                session)
            .ApplyFear(
                caster,
                cast.Spell,
                targets,
                profile.EffectMessage,
                usedItem: IsItemCast(cast))
            .Select(application => new ResolveSpellApplication(
                application.Target,
                application.Saved,
                AttackHit: true,
                DamageApplied: 0,
                application.Applied,
                application.Effect,
                application.Duration,
                application.Strength,
                application.PresentationEvents ?? []))
            .ToArray();
        return new(
            cast,
            null,
            0,
            applications.Count(application => application.EffectApplied),
            applications
                .Where(application => application.EffectApplied)
                .Select(application => (EffectId?)application.Effect)
                .FirstOrDefault(),
            SideApplications: applications);
    }

    /// <summary>
    /// magic.pas:1352-1362 SpellHold's saveMod by spellTargetCount: one
    /// target -2 for spell 23 (the first Hold Person) and -3 for 49 and
    /// 94, two targets -1, three or four targets 0.
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT: magic.pas:1356-1360 has no else branch, so for any
    /// other count smod is an uninitialized local. SelectCombatTargets
    /// gives SpellHold 1 to 4 targets ((area and 3) + 1 picks, and no cast
    /// with none, cbtacts.pas:1216-1244), so it is not reached in combat;
    /// C# requires a value, and the port uses 0.
    /// SOURCE DEFECT: RollSavingThrow keeps the total in the Byte saveRoll
    /// (gdvars.pas:392, fxengine.pas:607), so with smod -3 and no save
    /// bonus a d20 of 2 wraps to 255 and saves. SavingThrowConditionService
    /// keeps the wrap.
    /// </remarks>
    private static sbyte HoldSaveModifier(SpellId spell, int targetCount) =>
        targetCount switch
        {
            1 => spell.ChampionsNumber == 23 ? (sbyte)-2 : (sbyte)-3,
            2 => -1,
            _ => 0,
        };

    /// <summary>
    /// magic.pas:1326-1349 SpellSleep: rolls a 4d4 budget (line 1332,
    /// before the loop, so even with no target), then walks spellTargets
    /// in order. A target's cost comes from its levelHighest: 0-1 cost 1,
    /// 2 cost 2, 3 cost 4, 4 cost 6, 5 cost 10 for a monster and 20
    /// otherwise, and anything else (above 5, or negative) 20. A target
    /// that is not animated, has no effect 53 and costs no more than what
    /// is left is kept and its cost spent; any other is cleared to nil,
    /// which ResolveSpell skips without a roll (magic.pas:853-854).
    /// </summary>
    private IReadOnlyList<CharacterId> ApplySleepBudget(
        CombatSession session,
        IReadOnlyList<CharacterId> targetIds)
    {
        var budget = Roll(4, 4);
        var kept = new List<CharacterId>(targetIds.Count);
        foreach (var targetId in targetIds)
        {
            var character = session.GetCombatant(targetId).Character;
            var cost = character.Progression.HighestLevel switch
            {
                0 or 1 => 1,
                2 => 2,
                3 => 4,
                4 => 6,
                5 => character.Identity.Race == Race.Monster ? 10 : 20,
                _ => 20,
            };
            if (character.Status != CreatureStatus.Animated &&
                !character.HasEffect(KnownEffectIds.HelplessFiftyThree) &&
                budget >= cost)
            {
                budget -= cost;
                kept.Add(targetId);
            }
        }
        return kept;
    }

    private CombatSpellEffectResult DispatchAreaDamage(
        CombatSession session,
        CombatSpellCastOutcome cast,
        CombatSpellProfile profile,
        SpellDefinition? spell,
        IReadOnlyList<CharacterId> targetIds)
    {
        var rolled = Math.Max(
            0,
            Roll(
                profile.DiceCount,
                profile.DiceSides) +
            profile.Modifier);
        var results = targetIds.Select(targetId =>
        {
            var target =
                session.GetCombatant(targetId);
            SavingThrowResult? save = null;
            if (profile.SaveType is { } saveType)
            {
                save = session.EffectsFor(random).RollSave(
                    target, saveType, 0, session.GetCombatant(cast.Caster), SaveElementMask(profile));
            }
            return DispatchDamage(
                session,
                cast with { Target = targetId },
                target,
                save,
                rolled,
                profile,
                spell!,
                multiTarget: true);
        }).ToArray();
        return new(
            cast,
            results
                .Select(result => result.SavingThrow)
                .FirstOrDefault(),
            rolled,
            results.Sum(result =>
                result.AmountApplied),
            null,
            PresentationEvents:
                results
                    .SelectMany(result =>
                        result.PresentationEvents ?? [])
                    .ToArray());
    }

    /// <summary>
    /// The eff argument the source handler passes to ResolveSpell; 0 lets
    /// ResolveSpell use the caster level itself (magic.pas:851-852).
    /// </summary>
    private byte ResolveStrength(
        Character caster,
        CombatSpellProfile profile,
        int casterLevel) =>
        profile.StrengthMode switch
        {
            CombatSpellStrengthMode.CasterLevel => 0,
            // magic.pas:1430-1431: Byte arithmetic; 1d4 shl 4 is at most
            // 64, ORed with the caster level.
            CombatSpellStrengthMode.MirrorImage => unchecked((byte)(
                (Roll(1, 4) << 4) | casterLevel)),
            // magic.pas:1702-1703: GetCasterLevel + curChar^.hostile * 16.
            CombatSpellStrengthMode.CasterLevelPlusSide => checked((byte)(
                casterLevel + caster.Runtime.Hostile * 16)),
            // magic.pas:1244-1245: Byte parameter, so the sum wraps.
            CombatSpellStrengthMode.CasterSideTimes128PlusLevel =>
                unchecked((byte)(
                    caster.Runtime.Hostile * 128 + casterLevel)),
            _ => throw new InvalidOperationException(
                "Unsupported combat spell strength mode."),
        };

    /// <summary>
    /// effhndlr.pas:937-983 EffSpiritualHammer, called with removed False
    /// (magic.pas:1413): a target without the hammer and with fewer than
    /// 16 items gains it and prints 'Gains an item' through
    /// PrintCreatureMessage (no effect flash). The item itself is built
    /// by SpiritualHammerService.
    /// </summary>
    private static SpellPresentationEvent? GrantSpiritualHammer(
        CombatSpellCastOutcome cast,
        CombatantState target)
    {
        return !SpiritualHammerService.Grant(
                target.Character,
                target.StatsRecalculation)
            ? null
            : new(
                SpellPresentationEventKind.TargetMessage,
                cast.Caster,
                cast.Spell,
                target.Character.Identity.Id,
                Text: $"{target.Character.Identity.Name} Gains an item");
    }

    /// <summary>
    /// magic.pas:2128-2145 SpellDimensionDoor: line 2142 calls
    /// IsValidCreatureLoc(caster, targetX, targetY, False)
    /// (CombatSession.TryRestoreToArena with moving False), so on success
    /// the caster moves to the target cell; line 2144 then prints
    /// 'teleports' through PrintCreatureMessage (no effect flash). Lines
    /// 2141 and 2143 only redraw the old cell and scroll the view. No
    /// target, save, roll or Minor Globe check is involved.
    /// </summary>
    /// <remarks>
    /// The target cell is cbtacts.pas:1201-1210's ground pick
    /// (cast.TargetPosition). Without one, as for a computer caster, it is
    /// the cell of the creature SelectSpellTarget chose (cbtacts.pas:1094-
    /// 1107), so the probe meets that creature and fails.
    /// </remarks>
    private static CombatSpellEffectResult DispatchDimensionDoor(
        CombatSession session,
        CombatSpellCastOutcome cast)
    {
        var caster = session.GetCombatant(cast.Caster);
        var destination = cast.TargetPosition ??
            session.GetCombatant(cast.Target).Position;
        // SOURCE DEFECT: line 2142's locOk is never checked, so a rejected
        // cell still prints 'teleports'. The caster's position stays at
        // that cell (cbtmap.pas:590-591).
        // PORT DEFECT: on failure cbtmap.pas:594 zeroes the icon size, so
        // the next BuildArenaArrays leaves the caster in play but off the
        // grid; the port keeps it on the grid at the rejected cell (see
        // CombatSession.TryRestoreToArena), where it can share cells with
        // the creature that blocked it.
        _ = session.TryRestoreToArena(caster, destination, moving: false);
        return new(
            cast,
            null,
            0,
            0,
            null,
            PresentationEvents:
            [
                new(
                    SpellPresentationEventKind.TargetMessage,
                    cast.Caster,
                    cast.Spell,
                    cast.Caster,
                    Text: $"{caster.Character.Identity.Name} teleports"),
            ]);
    }

    /// <summary>
    /// The damage a ResolvedSingle handler passes to ResolveSpell
    /// (magic.pas:841), rolled before any target is resolved.
    /// </summary>
    private byte RollResolvedDamage(
        Character caster,
        CombatSpellProfile profile,
        int casterLevel) =>
        profile.DamageMode switch
        {
            CombatSpellDamageMode.CasterLevel =>
                checked((byte)casterLevel),
            CombatSpellDamageMode.CasterLevelDice =>
                checked((byte)Math.Max(
                    0,
                    Roll(
                        checked((byte)casterLevel),
                        profile.DiceSides) +
                    profile.Modifier)),
            // magic.pas:1319-1323 SpellShockingGrasp: RollDamageDice(1, 8)
            // + GetCasterLevel, a Byte sum that wraps as in the source.
            CombatSpellDamageMode.CasterLevelBonus =>
                unchecked((byte)(
                    (byte)Roll(profile.DiceCount, profile.DiceSides) +
                    (byte)casterLevel +
                    profile.Modifier)),
            CombatSpellDamageMode.MagicMissiles =>
                RollMagicMissiles(casterLevel),
            // magic.pas:1998-2002: Byte(curChar^.deity) = 4 gives bonus 3,
            // else 1, with no draw; then RollDamageDice(2, 8) + bonus. The
            // Byte sum is at most 19, so it cannot wrap.
            CombatSpellDamageMode.DeityFourBonus =>
                checked((byte)(
                    Roll(profile.DiceCount, profile.DiceSides) +
                    (DeityRules.HealsBonus(caster.Identity.Deity) ? 3 : 1))),
            _ => checked((byte)Math.Max(
                0,
                Roll(profile.DiceCount, profile.DiceSides) +
                profile.Modifier)),
        };

    /// <summary>
    /// magic.pas:1305-1310 SpellMagicMissile: cl := GetCasterLevel + 1
    /// (Byte), then one ResolveSpell with cl div 2 + RollDamageDice(cl div
    /// 2, 4). The source rolls every missile into one damage value for one
    /// ResolveSpell call; there is no per-missile resolution, save, or
    /// animation (magic.pas:963 animates the cast once).
    /// </summary>
    private byte RollMagicMissiles(int casterLevel)
    {
        var missileDice = MagicMissileDice(casterLevel);
        // fxengine.pas:619-629 RollDice sums into a Byte, and the handler's
        // Byte sum wraps the same way; neither overflow is reachable at
        // ordinary caster levels.
        return unchecked((byte)(
            (byte)Roll(missileDice, 4) + missileDice));
    }

    /// <summary>
    /// magic.pas:1308-1309: (Byte(GetCasterLevel) + 1) div 2, with the
    /// Byte addition wrapping at 255 as in the source.
    /// </summary>
    private static byte MagicMissileDice(int casterLevel) =>
        unchecked((byte)((byte)((byte)casterLevel + 1) / 2));

    /// <summary>
    /// The diceCount RollDamageDice leaves for the fire-resistance ring
    /// (fxengine.pas:631-635, effhndlr.pas:1383-1393). Magic Missile's
    /// RollDamageDice(cl div 2, 4) sets it to the missile count
    /// (magic.pas:1309); the other ResolvedSingle profiles carry it.
    /// </summary>
    private static byte ResolvedDiceCount(
        CombatSpellProfile profile,
        int casterLevel) =>
        profile.DamageMode == CombatSpellDamageMode.MagicMissiles
            ? MagicMissileDice(casterLevel)
            : profile.DiceCount;

    /// <summary>
    /// Records a handler's target messages in the ordered stream after
    /// the events its rules recorded.
    /// </summary>
    private static CombatSpellEffectResult RecordMessages(
        CombatSession session,
        CombatSpellEffectResult result)
    {
        foreach (var presentation in result.PresentationEvents ?? [])
        {
            session.RecordEvent(
                new CombatSpellPresentationEvent(presentation));
        }
        return result;
    }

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

    /// <summary>
    /// fxengine.pas:1058-1082 RestoreHitPoints with flag False, as the
    /// healing potions call it: an okay, animated, unconscious or dying
    /// target gains the hit points up to its maximum, even when already at
    /// it; a dying target out of play becomes unconscious, and in combat
    /// an unconscious one stays out of play.
    /// </summary>
    private static CombatSpellEffectResult DispatchHealing(
        CombatSpellCastOutcome cast,
        CombatantState target,
        SavingThrowResult? save,
        int rolled,
        CombatSpellProfile profile)
    {
        var character = target.Character;
        if (character.Status is not (
                CreatureStatus.Okay or
                CreatureStatus.Animated or
                CreatureStatus.Unconscious or
                CreatureStatus.Dying))
        {
            return new(cast, save, rolled, 0, null);
        }

        var before = character.CurrentHitPoints;
        // SOURCE DEFECT: fxengine.pas:1067 keeps hpCur + hp in a Byte, so
        // a sum above 255 wraps before the maximum caps it.
        var restored = unchecked((byte)(before + rolled));
        character.CurrentHitPoints = restored > character.MaximumHitPoints
            ? character.MaximumHitPoints
            : restored;
        if (!character.InPlay &&
            character.Status == CreatureStatus.Dying)
        {
            character.Status = CreatureStatus.Unconscious;
        }

        return new(
            cast,
            save,
            rolled,
            Math.Max(0, character.CurrentHitPoints - before),
            null,
            PresentationEvents: profile.AnnounceHealStatus
                // charhlp.pas:1341-1352 AnnounceHealStatus: PrintCreatureMessage
                // with no effect flash.
                ? [
                    new(
                        SpellPresentationEventKind.TargetMessage,
                        cast.Caster,
                        cast.Spell,
                        cast.Target,
                        Text: character.CurrentHitPoints ==
                                character.MaximumHitPoints
                            ? $"{character.Identity.Name} is fully healed"
                            : $"{character.Identity.Name} is partially healed"),
                ]
                : profile.EffectMessage is { } message
                ? [
                    new(
                        SpellPresentationEventKind.TargetMessage,
                        cast.Caster,
                        cast.Spell,
                        cast.Target,
                        Text: $"{character.Identity.Name} {message}",
                        // magic.pas:1980-1981: PrintNameStringAnim with the
                        // effect flash.
                        EffectAnimation: true),
                ]
                : null);
    }

    // The elementMask a handler sets before the save, where the profile gives only its element.
    private static byte SaveElementMask(CombatSpellProfile profile) =>
        profile.ElementMask != 0
            ? profile.ElementMask
            : (byte)(profile.Element switch
            {
                DamageElement.Fire => 0x01,
                DamageElement.Cold => 0x02,
                _ => 0,
            });

    private CombatSpellEffectResult DispatchDamage(
        CombatSession session,
        CombatSpellCastOutcome cast,
        CombatantState target,
        SavingThrowResult? save,
        int rolled,
        CombatSpellProfile profile,
        SpellDefinition spell,
        bool multiTarget = false)
    {
        var engine = session.EffectsFor(random);
        using var casting = engine.Casting(
            session.GetCombatant(cast.Caster),
            spell,
            profile.ElementMask,
            IsItemCast(cast),
            multiTarget);
        if (profile.DiceCount != 0)
        {
            engine.State.CurrentDiceCount = profile.DiceCount;
        }
        // fxengine.pas:974-1033 InflictNonWeaponDamage.
        var (damaged, dealt) = engine.InflictNonWeaponDamage(
            target,
            checked((byte)rolled),
            2,
            save is { Saved: true });
        if (dealt == 0)
        {
            // Port guard kept from before the events: a target left out of
            // play without damage is still resolved.
            session.ResolveHitPointZeroEffects(damaged);
        }
        return new(cast, save, rolled, dealt, null);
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

        var caster = session.GetCombatant(cast.Caster);
        var definition = KnownSpellDefinitions.Find(cast.Spell);
        if (definition is not null)
        {
            var engine = session.EffectsFor(random);
            var elementMask = profile.Element switch
            {
                DamageElement.Fire => (byte)0x01,
                DamageElement.Cold => (byte)0x02,
                _ => (byte)0,
            };
            using var casting = engine.Casting(caster, definition, elementMask, IsItemCast(cast));
            var (recipient, accepted) = engine.OfferEffect(target, (byte)effect.Kind);
            if (!accepted)
            {
                return new(cast, save, 0, 0, null);
            }
            target = recipient;
        }

        if (effect == KnownEffectIds.Confusion)
        {
            AddEffect(target, profile);
            return new(
                cast,
                save,
                0,
                1,
                effect,
                BerserkApplied: false);
        }

        if (effect == KnownEffectIds.Berserk)
        {
            AddEffect(target, profile);
            BerserkEffectService.Apply(
                session,
                target);
            return new(
                cast,
                save,
                0,
                1,
                effect,
                BerserkApplied: true);
        }

        if (effect == KnownEffectIds.DragonFear)
        {
            // currentSpell is the spell being cast (magic.pas:971-972);
            // condition 9 reads it inside AddEffectWithMessage.
            var affected = new DragonFearEffectService(random)
                .Apply(
                    session,
                    target,
                    KnownSpellDefinitions.Find(cast.Spell));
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
            if (reflects)
            {
                ReflectSpellEffect.Record(
                    session,
                    target,
                    session.GetCombatant(cast.Caster));
            }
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
            var gated =
                new CombatConditionFifteenTargetService(random)
                    .GateInDeadAllies(session, target);
            return new(cast, save, 0, 1, effect,
                GatedInCharacterIds: gated);
        }

        if (effect == KnownEffectIds.EvilStench)
        {
            var affected =
                new CombatConditionFifteenTargetService(random)
                    .ApplyEvilStench(session, target);
            return new(cast, save, 0, 1, effect,
                StenchAffectedCharacterIds: affected);
        }

        if (effect == KnownEffectIds.FrightenAllEnemies)
        {
            var affected =
                new FrightenAllEnemiesEffectService(random)
                    .Apply(
                        session,
                        target,
                        KnownSpellDefinitions.Find(cast.Spell));
            return new(cast, save, 0, 1, effect,
                FrightenedCharacterIds: affected);
        }

        if (effect == KnownEffectIds.Immolate)
        {
            var damage = adjacency.ApplyImmolate(
                session,
                target);
            return new(cast, save, 0, 1, effect,
                ImmolateDamage: damage);
        }

        if (effect == KnownEffectIds.ZapNearbyEnemy)
        {
            var (nearby, damage) =
                adjacency.ApplyZapNearbyEnemy(
                    session,
                    target);
            return new(cast, save, 0, 1, effect,
                ZapNearbyTarget: nearby,
                ZapNearbyDamage: damage);
        }

        if (effect == KnownEffectIds.CreateAcidPool)
        {
            var pool =
                new CombatHitPointZeroEffectService(random)
                    .ApplyCreateAcidPool(session, target);
            return new(cast, save, 0, 1, effect,
                AcidPoolPosition: pool.Position,
                AcidPoolDuration: pool.Duration);
        }

        if (effect == KnownEffectIds.ReviveAsMad)
        {
            CombatHitPointZeroEffectService.ApplyReviveAsMad(
                session,
                target);
            return new(cast, save, 0, 1, effect);
        }

        if (!handlers.TryGetValue(effect, out var handler))
        {
            throw new InvalidOperationException(
                $"Combat effect handler {effect.ChampionsNumber} is not implemented.");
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
        => dice.Roll(count, sides);

    private static void ApplyHelpless(
        CombatantState target,
        CombatSpellProfile profile)
    {
        // magic.pas:870-872 ResolveSpell adds the effect through
        // AddEffectWithMessage (fxengine.pas:1035-1052), which calls
        // AddEffect (fxengine.pas:637-655) and runs no handler. EffHelpless
        // (effhndlr.pas:734-740, EndActions) therefore runs at the target's
        // next turn start (combat.pas:200, condition 7, fxengine.pas:405-406),
        // see CombatEffectConditionService. Only SpellFumble calls the handler
        // itself (magic.pas:2211-2214).
        AddEffect(target, profile);
    }

    private static void ApplySpiritualHammer(
        CombatantState target,
        CombatSpellProfile profile)
    {
        AddEffect(target, profile);
        SpiritualHammerService.EnsureItem(
            target.Character,
            target.StatsRecalculation);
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

    // PORT DEFECT: effhndlr.pas:1632-1634 EffRandomDispelMagic runs
    // spellDispatch[41], the whole of SpellDispelMagic (magic.pas:
    // 1602-1698). This copy does only the target pass, once, with no
    // 'is affected' message and no 3x3 cloud pass
    // (CombatSpellEffectDispatcher.DispatchDispelMagic).
    private IReadOnlyList<EffectId> DispelMagic(
        CombatSession session,
        CharacterId casterId,
        CombatantState target)
    {
        var caster = session.GetCombatant(casterId);
        var spell = KnownSpellDefinitions.All.First(
            definition => definition.Id == new SpellId(SpellKind.DispelMagic));
        var casterLevel = CasterLevelRules.Calculate(
            caster.Character,
            spell,
            moon: session.RobeMoon);
        var removed = new List<EffectId>();
        foreach (var effect in target.Character.Effects.ToArray())
        {
            if (effect.Strength >= 255)
            {
                continue;
            }

            var effectLevel = effect.Strength & 0x0f;
            var chance =
                DispelMagicRules.Chance(
                    casterLevel,
                    effectLevel);
            if (random.Next(1, 100) <= chance &&
                target.Character.RemoveEffectNode(effect))
            {
                removed.Add(effect.Id);
            }
        }

        return removed;
    }

    private static void ApplyCoughing(
        CombatantState target,
        CombatSpellProfile profile)
    {
        // magic.pas:870-872 ResolveSpell adds the effect through
        // AddEffectWithMessage (fxengine.pas:1035-1052), which runs no
        // handler (fxengine.pas:637-655); no spell calls EffCoughing
        // itself. The handler runs at condition 11 or 15
        // (fxengine.pas:427, 450) and from the cloud (fxengine.pas:527-530).
        AddEffect(target, profile);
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
