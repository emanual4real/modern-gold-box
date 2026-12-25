using ModernGoldBox.Core.Magic;
using Krynn.Core.Combat;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatSpellCommand
{
    private readonly CombatSpellCatalog catalog;
    private readonly IRandom random;
    private readonly ItemUseService? itemUse;

    public CombatSpellCommand(
        CombatSpellCatalog catalog,
        IRandom? random = null,
        ItemUseService? itemUse = null)
    {
        this.catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        this.random = random ?? new SystemRandom();
        this.itemUse = itemUse;
    }

    /// <summary>
    /// Whether <paramref name="spell"/> waits for a cast delay:
    /// cbtacts.pas:1284 CastSpellCombat delays a spell whose castTime
    /// div 3 is above 0 (the profile's InitiativeDelay). A delayed spell
    /// is aimed only when it resolves, so a caller begins it with
    /// <see cref="BeginDelayed"/> and no target, and finishes it with
    /// <see cref="ResumeQueued"/> then <see cref="Complete"/> or
    /// <see cref="CompleteAtPosition"/>. False for a spell with no combat
    /// profile, and for a camp-only spell (see <see cref="Delays"/>).
    /// </summary>
    public bool IsDelayed(SpellId spell) =>
        catalog.TryGet(spell, out var profile) &&
        Delays(profile);

    /// <summary>
    /// cbtacts.pas:1284: CastSpellCombat delays a spell whose castTime div
    /// 3 is above 0. A camp-only spell (combatOk 0) never gets there:
    /// CastSpellCombat refuses it (lines 1271-1275), and the only way it
    /// is cast in combat is viewchar.pas:795-806 UseItem, which calls
    /// Magic.CastSpell at once.
    /// </summary>
    private static bool Delays(CombatSpellProfile profile) =>
        profile.CombatAllowed &&
        profile.InitiativeDelay > 0;

    public CombatSpellCastOutcome Begin(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        SpellId spell,
        SpellCastSource? source = null,
        IReadOnlyList<CombatantState>? pickedTargets = null,
        bool computerCaster = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(target);
        source ??= SpellCastSource.Memorized;
        var profile = ValidateCast(
            session,
            caster,
            spell,
            source,
            // The source checks ClassCanCastSpell only when it builds the
            // player's spell menu (magic.pas:733-737 GenerateSpellList, via
            // cbtacts.pas:1269-1270 SpellMenu when spell = 0). A computer
            // cast (combatai.pas:266-272 gathers every memorized spell,
            // line 294 CastSpellCombat(chosenItem, 1) -> cbtacts.pas:1252
            // -> magic.pas:907 CastSpell) never checks the class, so it
            // casts. For a player cast this is a port guard: the menu
            // already filters.
            checkClass: !computerCaster);
        // cbtacts.pas:1288-1300: a delayed spell is not aimed here; the
        // target the caller gave is not used.
        if (Delays(profile))
        {
            return Queue(session, caster, spell, source, profile);
        }

        // cbtacts.pas:1131-1135 SelectCombatTargets: an area (and $F) of 0
        // makes curChar the only target, with no pick, whatever creature
        // the caller aimed at (the AI passes its locked enemy).
        if (TargetsCaster(spell))
        {
            target = caster;
        }

        if (RollMiscast(caster, spell, source, target.Character.Identity.Id) is
            { } miscast)
        {
            return miscast;
        }

        var areaTargets = ResolveCreatureTargets(
            session,
            caster,
            target,
            spell,
            source,
            profile,
            pickedTargets);
        SetCombatTarget(caster, target, spell);
        return Finish(
            session,
            caster,
            spell,
            source,
            target,
            null,
            areaTargets,
            delayed: false,
            fireShieldChoice: null);
    }

    public CombatSpellCastOutcome BeginAtPosition(
        CombatSession session,
        CombatantState caster,
        CombatPosition targetPosition,
        SpellId spell,
        SpellCastSource? source = null,
        bool computerCaster = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        source ??= SpellCastSource.Memorized;
        var profile = ValidateCast(
            session,
            caster,
            spell,
            source,
            checkClass: !computerCaster && source.Kind == SpellCastSourceKind.Memorized);
        var definition = RequireGroundDefinition(spell);
        // cbtacts.pas:1288-1300: a delayed spell is not aimed here.
        if (Delays(profile))
        {
            return Queue(session, caster, spell, source, profile);
        }

        var targetIds = GroundTargets(
            session,
            targetPosition,
            definition);
        var fallbackTarget = targetIds.FirstOrDefault(
            caster.Character.Identity.Id);
        if (RollMiscast(caster, spell, source, fallbackTarget) is
            { } miscast)
        {
            return miscast with
            {
                TargetPosition = targetPosition,
                AreaTargets = targetIds,
            };
        }
        // The computer's aim already walked the line, from the cell to the caster (cbtacts.pas:2161, DKK).
        if (!computerCaster)
        {
            RequireGroundRange(
                session,
                caster,
                targetPosition,
                definition,
                source);
        }
        return Finish(
            session,
            caster,
            spell,
            source,
            session.GetCombatant(fallbackTarget),
            targetPosition,
            targetIds,
            delayed: false,
            fireShieldChoice: null);
    }

    /// <summary>
    /// cbtacts.pas:1288-1300 CastSpellCombat for a spell with a cast delay:
    /// 'Begins Casting', spellCast set and the caster moved back in the
    /// order. No target is picked: CastSpell picks it when the spell
    /// resolves (magic.pas:946). Equivalent to <see cref="Begin"/> for a
    /// delayed spell.
    /// </summary>
    public CombatSpellCastOutcome BeginDelayed(
        CombatSession session,
        CombatantState caster,
        SpellId spell,
        SpellCastSource? source = null,
        bool computerCaster = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        source ??= SpellCastSource.Memorized;
        var profile = ValidateCast(
            session,
            caster,
            spell,
            source,
            checkClass: !computerCaster);
        if (!Delays(profile))
        {
            throw new InvalidOperationException(
                "That spell has no cast delay.");
        }
        return Queue(session, caster, spell, source, profile);
    }

    /// <summary>
    /// The start of magic.pas:907-990 CastSpell for a queued spell, called
    /// when the caster's turn comes back (combat.pas:238-242 for the
    /// player, combatai.pas:95-98 for the computer), before any aim:
    /// lines 935-941, the effect-74 miscast. On a miscast the spell is
    /// not used up (RemoveSpell runs only once a target is picked) and the
    /// caller's EndActions ends the turn and clears spellCast. Returns the
    /// miscast, or null when the caster goes on to aim.
    /// </summary>
    public CombatSpellCastOutcome? ResumeQueued(
        CombatSession session,
        CombatantState caster)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        var (spell, source) = RequireQueued(session, caster);
        var miscast = RollMiscast(
            caster,
            spell,
            source,
            caster.Character.Identity.Id);
        if (miscast is not null)
        {
            caster.EndActions();
            caster.Movement = 0;
        }
        return miscast is null
            ? null
            : miscast with { Delayed = true };
    }

    /// <summary>
    /// The rest of CastSpell for a queued spell, aimed at a creature now
    /// that the delay is over: SelectCombatTargets (cbtacts.pas:1114-1248)
    /// with the given aim and picks, then the facing, RemoveInvisibility,
    /// RemoveSpell (magic.pas:946-966), and the caller's EndActions.
    /// <see cref="ResumeQueued"/> must run first for the miscast.
    /// </summary>
    public CombatSpellCastOutcome Complete(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        IReadOnlyList<CombatantState>? pickedTargets = null,
        FireShieldChoice? fireShieldChoice = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(target);
        var (spell, source) = RequireQueued(session, caster);
        // cbtacts.pas:1131-1135: a caster-only spell targets curChar.
        if (TargetsCaster(spell))
        {
            target = caster;
        }
        var areaTargets = ResolveCreatureTargets(
            session,
            caster,
            target,
            spell,
            source,
            catalog.Get(spell),
            pickedTargets);
        SetCombatTarget(caster, target, spell);
        return Finish(
            session,
            caster,
            spell,
            source,
            target,
            null,
            areaTargets,
            delayed: true,
            fireShieldChoice);
    }

    /// <summary>
    /// <see cref="Complete"/> for a queued spell aimed at a cell
    /// (cbtacts.pas:1189-1210, as <see cref="BeginAtPosition"/>).
    /// </summary>
    public CombatSpellCastOutcome CompleteAtPosition(
        CombatSession session,
        CombatantState caster,
        CombatPosition targetPosition,
        bool computerCaster = false)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        var (spell, source) = RequireQueued(session, caster);
        var definition = RequireGroundDefinition(spell);
        var targetIds = GroundTargets(
            session,
            targetPosition,
            definition);
        if (!computerCaster)
        {
            RequireGroundRange(
                session,
                caster,
                targetPosition,
                definition,
                source);
        }
        return Finish(
            session,
            caster,
            spell,
            source,
            session.GetCombatant(targetIds.FirstOrDefault(
                caster.Character.Identity.Id)),
            targetPosition,
            targetIds,
            delayed: true,
            fireShieldChoice: null);
    }

    /// <summary>
    /// magic.pas:983-988: a queued spell whose target pick failed. A
    /// computer caster (b nonzero), or a player who answers Yes to 'Abort
    /// Spell? ', prints 'Spell Aborted' on the bottom line and loses the
    /// memorized spell or the item's charge; the caller's EndActions ends
    /// the turn.
    /// </summary>
    public CombatSpellCastOutcome AbortQueued(
        CombatSession session,
        CombatantState caster)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        var (spell, source) = RequireQueued(session, caster);
        return Abort(session, caster, spell, source);
    }

    /// <summary>
    /// magic.pas:907-990 CastSpell for a computer caster's spell or item
    /// with no cast delay whose target pick failed: 'casts' (not for an item), the
    /// effect-74 miscast roll (lines 935-941), then 'Spell Aborted'
    /// (lines 983-988).
    /// </summary>
    public CombatSpellCastOutcome AbortImmediate(
        CombatSession session,
        CombatantState caster,
        SpellId spell,
        SpellCastSource? source = null)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(caster);
        source ??= SpellCastSource.Memorized;
        ValidateCast(
            session,
            caster,
            spell,
            source,
            checkClass: false);
        if (RollMiscast(caster, spell, source, caster.Character.Identity.Id) is
            { } miscast)
        {
            return miscast;
        }

        foreach (var step in ForSource(
                     CreatePresentationEvents(caster, caster, spell),
                     source)
                     .Where(step =>
                         step.Kind == SpellPresentationEventKind.CastMessage))
        {
            session.RecordEvent(new CombatSpellPresentationEvent(step));
        }
        return Abort(session, caster, spell, source);
    }

    private CombatSpellCastOutcome Abort(
        CombatSession session,
        CombatantState caster,
        SpellId spell,
        SpellCastSource source)
    {
        session.RecordEvent(new CombatBottomLineEvent("Spell Aborted"));
        // An aborted item cast leaves CastSpell's done flag False, but
        // UseItem then takes EndActions' True for a combat spell
        // (viewchar.pas:807-815) and uses up the charge or scroll spell.
        if (source.Kind == SpellCastSourceKind.Memorized ||
            catalog.Get(spell).CombatAllowed)
        {
            ConsumeSpell(caster.Character, spell, source);
        }
        caster.EndActions();
        caster.Movement = 0;
        return new(
            spell,
            caster.Character.Identity.Id,
            caster.Character.Identity.Id,
            true,
            false,
            Source: source,
            Succeeded: false,
            Aborted: true,
            FailureReason: "The spell was aborted.");
    }

    /// <summary>
    /// cbtacts.pas:1131-1135: spellTbl's area (and $F) is 0, so
    /// SelectCombatTargets takes curChar as the only target.
    /// </summary>
    private static bool TargetsCaster(SpellId spell) =>
        KnownSpellDefinitions.Find(spell) is { Area: var area } &&
        (area & 0x0F) == 0;

    public CombatSpellCastOutcome ResolveCanceledTarget(
        CombatantState caster,
        SpellId spell,
        SpellCastSource source,
        bool forceAbort = false,
        bool abortConfirmed = false)
    {
        ArgumentNullException.ThrowIfNull(caster);
        ArgumentNullException.ThrowIfNull(source);
        if (!forceAbort && !abortConfirmed)
        {
            return new(
                spell,
                caster.Character.Identity.Id,
                caster.Character.Identity.Id,
                false,
                false,
                Source: source,
                Succeeded: false,
                RetryTargetSelection: true,
                FailureReason: "The target selection was canceled.");
        }

        if (source.Kind == SpellCastSourceKind.Memorized)
        {
            ConsumeSpell(caster.Character, spell, source);
        }

        caster.QueuedSpell = null;
        caster.QueuedSpellSource = null;
        caster.Initiative = 0;
        caster.Movement = 0;
        return new(
            spell,
            caster.Character.Identity.Id,
            caster.Character.Identity.Id,
            false,
            false,
            Source: source,
            Succeeded: false,
            Aborted: true,
            FailureReason: "The spell was aborted.");
    }

    /// <summary>
    /// The checks every cast makes before it is begun: the caster's turn,
    /// CanCast, the spell-activity policy, the source, the class (see
    /// <see cref="Begin"/>) and combatOk. combatOk is checked only for a
    /// memorized spell: cbtacts.pas:1271-1275 CastSpellCombat refuses a
    /// camp-only one, but viewchar.pas:760-824 UseItem never reads
    /// combatOk, so a scroll or item casts it.
    /// </summary>
    private CombatSpellProfile ValidateCast(
        CombatSession session,
        CombatantState caster,
        SpellId spell,
        SpellCastSource source,
        bool checkClass)
    {
        if (!ReferenceEquals(session.Current, caster))
        {
            throw new InvalidOperationException("Only the current combatant can cast.");
        }

        if (!CombatActionPolicy.CanCast(caster))
        {
            throw new InvalidOperationException("The combatant cannot cast right now.");
        }

        var policy = SpellActivityPolicy.Check(caster.Character, SpellActivity.Cast);
        if (!policy.Allowed)
        {
            throw new InvalidOperationException(policy.FailureReason);
        }

        ValidateSource(caster.Character, source, spell);
        if (checkClass &&
            source.Kind == SpellCastSourceKind.Memorized &&
            !MagicSpellRules.ClassCanCastSpell(
                caster.Character,
                spell,
                inCombat: true))
        {
            throw new InvalidOperationException(
                "This character cannot cast that spell in combat.");
        }

        var profile = catalog.Get(spell);
        if (!profile.CombatAllowed &&
            source.Kind != SpellCastSourceKind.Item)
        {
            throw new InvalidOperationException("That is a camp-only spell.");
        }
        return profile;
    }

    /// <summary>
    /// cbtacts.pas:1288-1300: 'Begins Casting', spellCast and the cast
    /// delay. The combat target is left as it is: CastSpellCombat keeps
    /// only spellCast, and SelectSpellTarget sets the target when the
    /// spell resolves.
    /// </summary>
    /// <remarks>
    /// PORT DEFECT: an item or scroll cast is delayed here too. The source
    /// delays only CastSpellCombat's casts (cbtacts.pas:1284-1300);
    /// UseItem calls Magic.CastSpell at once (viewchar.pas:795-806,
    /// combatai.pas:240), so an item's spell never "Begins Casting".
    /// </remarks>
    private static CombatSpellCastOutcome Queue(
        CombatSession session,
        CombatantState caster,
        SpellId spell,
        SpellCastSource source,
        CombatSpellProfile profile)
    {
        RecordBeginsCasting(session, caster);
        caster.QueuedSpell = spell;
        caster.QueuedSpellSource = source;
        caster.Initiative = (sbyte)Math.Max(
            1,
            caster.Initiative - profile.InitiativeDelay);
        session.ReorderCurrentAfterCastDelay();
        return new(
            spell,
            caster.Character.Identity.Id,
            caster.Character.Identity.Id,
            true,
            false,
            Source: source);
    }

    private static (SpellId Spell, SpellCastSource Source) RequireQueued(
        CombatSession session,
        CombatantState caster)
    {
        if (!ReferenceEquals(session.Current, caster) ||
            caster.QueuedSpell is not { } spell)
        {
            throw new InvalidOperationException(
                "The combatant has no pending spell to complete.");
        }
        return (spell, caster.QueuedSpellSource ?? SpellCastSource.Memorized);
    }

    /// <summary>
    /// magic.pas:935-941: with effect 74, RollDice(1, 2) = 1 prints
    /// PrintCastSpellMsg(p, 'miscasts', spell) and CastSpell ends without
    /// a target pick or the handler.
    /// </summary>
    /// <remarks>
    /// PORT DEFECT: an item or scroll cast that miscasts keeps its charge or
    /// scroll spell. In combat UseItem uses it up for a combat spell
    /// (viewchar.pas:807-825).
    /// </remarks>
    private CombatSpellCastOutcome? RollMiscast(
        CombatantState caster,
        SpellId spell,
        SpellCastSource source,
        CharacterId target)
    {
        if (!caster.Character.HasEffect(KnownEffectIds.RandomDispelMagic) ||
            random.Next(1, 2) != 1)
        {
            return null;
        }
        return new(
            spell,
            caster.Character.Identity.Id,
            target,
            false,
            false,
            [
                new(
                    SpellPresentationEventKind.CastMessage,
                    caster.Character.Identity.Id,
                    spell,
                    Text: $"{caster.Character.Identity.Name} miscasts " +
                        (KnownSpellNames.Get(spell) ?? $"spell {spell.ChampionsNumber}"))
            ],
            source,
            Succeeded: false,
            FailureReason: "The spell miscasts.");
    }

    /// <summary>
    /// SelectCombatTargets (cbtacts.pas:1114-1248) for a creature aim: the
    /// range and line to the aim, the picks, and an area of 8-14's
    /// radius list. Returns the area list, or null for a single target.
    /// </summary>
    private IReadOnlyList<CharacterId>? ResolveCreatureTargets(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        SpellId spell,
        SpellCastSource source,
        CombatSpellProfile profile,
        IReadOnlyList<CombatantState>? pickedTargets)
    {
        var definition = KnownSpellDefinitions.Find(spell);
        var spellRange = definition is null
            ? profile.Range
            : MagicSpellRules.CalculateSpellRange(
                caster.Character,
                definition,
                castByItem:
                    source.Kind == SpellCastSourceKind.Item,
            moon: session.RobeMoon);
        var line = session.WalkLine(
            caster.Character.Identity.Id,
            target.Position,
            spellRange);
        if (!line.Reached)
        {
            throw new InvalidOperationException("The spell target is out of range or line of sight.");
        }

        // cbtacts.pas:1069-1072: the player's spell aim may pick a downed
        // body with the manual cursor (lines 1646-1653), so a body passes.
        if (!session.CanTarget(
                caster.Character.Identity.Id,
                target.Character.Identity.Id,
                allowSameSide: true,
                allowDownedBody: true))
        {
            throw new InvalidOperationException("The spell target is unavailable.");
        }

        // cbtacts.pas:1114-1248 SelectCombatTargets: a spell taking several
        // picks (CombatSpellTargetSelection) casts on all of them in pick
        // order, aimed at target (the last pick, or the caster's cell).
        if (pickedTargets is not null)
        {
            foreach (var picked in pickedTargets)
            {
                if (!session.WalkLine(
                        caster.Character.Identity.Id,
                        picked.Position,
                        spellRange).Reached ||
                    !session.CanTarget(
                        caster.Character.Identity.Id,
                        picked.Character.Identity.Id,
                        allowSameSide: true,
                        allowDownedBody: true))
                {
                    throw new InvalidOperationException(
                        "A picked spell target is unavailable.");
                }
            }
            return pickedTargets
                .Select(picked => picked.Character.Identity.Id)
                .ToArray();
        }
        if (definition is { Area: var area } &&
            (area & 0x0F) is >= 8 and <= 14)
        {
            // cbtacts.pas:1201-1210: an area of 8-14 aimed at a creature
            // (SelectSpellTarget's computer branch, lines 1083-1101, sets
            // targetX/Y to its cell) builds the radius (area and 7)
            // target list there, as GroundTargets does for a cell. For a
            // delayed spell this runs when it resolves, after the delay,
            // as in the source (magic.pas:946).
            return session.CollectSpellTargets(
                    target.Position,
                    iconSize: 1,
                    area & 7)
                .Select(entry => entry.Target.Character.Identity.Id)
                .ToArray();
        }
        return null;
    }

    /// <summary>
    /// SelectSpellTarget leaves the pick in the caster's combat target: the
    /// player's aim at cbtacts.pas:1072, the computer's through
    /// AcquireTarget (line 1087). With several picks the last one stays.
    /// An area of 0 takes no pick (lines 1131-1135), so the combat target
    /// is left as it was. Handlers such as SpellPoison read it.
    /// </summary>
    private static void SetCombatTarget(
        CombatantState caster,
        CombatantState target,
        SpellId spell)
    {
        if (!TargetsCaster(spell))
        {
            caster.Target = target;
        }
    }

    private static SpellDefinition RequireGroundDefinition(SpellId spell)
    {
        var definition =
            KnownSpellDefinitions.All.SingleOrDefault(
                candidate => candidate.Id == spell);
        if (definition is null ||
            definition.Area % 16 is < 8)
        {
            throw new InvalidOperationException(
                "That spell does not support a ground area target.");
        }
        return definition;
    }

    /// <summary>
    /// cbtacts.pas:1201-1210: an area of 8-14 builds the radius (area and
    /// 7) list at the aimed cell. Area type 15 reaches a cell only through
    /// its no-creature fallback (lines 1189-1197): the aim confirmed with
    /// no creature (combatAddr^.target nil), so BuildTargetList runs at
    /// targetX/Y with radius (area and $F) shr 4, which the port reads as
    /// area shr 4 (see the remarks).
    /// </summary>
    /// <remarks>
    /// SOURCE DEFECT: cbtacts.pas:1190 masks the low nibble before the
    /// shift, so the CoK radius is always 0; Silence's area 31 holds radius
    /// 1 in its high nibble ("15' Radius") and never uses it.
    /// DECIDED: user override (2026-12-21), Death Knights of Krynn
    /// cbtacts.pas:1137 (targeting shr 4): the radius is 1, for CoK and DKK,
    /// so a cast at a cell with no creature reaches the cells around it.
    /// </remarks>
    private static CharacterId[] GroundTargets(
        CombatSession session,
        CombatPosition targetPosition,
        SpellDefinition definition)
    {
        var radius = definition.Area % 16 == 15
            ? definition.Area >> 4
            : definition.Area & 7;
        return session.CollectSpellTargets(
                targetPosition,
                iconSize: 1,
                radius)
            .Select(entry =>
                entry.Target.Character.Identity.Id)
            .ToArray();
    }

    private static void RequireGroundRange(
        CombatSession session,
        CombatantState caster,
        CombatPosition targetPosition,
        SpellDefinition definition,
        SpellCastSource source)
    {
        var range = MagicSpellRules.CalculateSpellRange(
            caster.Character,
            definition,
            castByItem:
                source.Kind == SpellCastSourceKind.Item,
            moon: session.RobeMoon);
        if (!session.WalkLine(
                caster.Character.Identity.Id,
                targetPosition,
                range)
            .Reached)
        {
            throw new InvalidOperationException(
                "The spell target is out of range or line of sight.");
        }
    }

    /// <summary>
    /// magic.pas:946-966 once a target is picked: the facing and icon
    /// flight (presentation), RemoveInvisibility (line 963), RemoveSpell
    /// unless an item casts it (line 964), and the caller's EndActions.
    /// The handler is dispatched by <see cref="CombatSpellEffectDispatcher"/>.
    /// A camp-only spell, which only UseItem casts in combat, skips
    /// EndActions: viewchar.pas:807-809 calls it only when spellTbl's
    /// combatOk is set. UseItem still returns done True, so the turn ends
    /// (combat.pas:257-261 leaves ManualControl's loop) with the caster's
    /// initiative and movement left as they were; for the rest of the
    /// round a positive initiative lets it strike at a foe moving away
    /// whatever its facing (cbtacts.pas:503).
    /// </summary>
    /// <remarks>
    /// PORT DEFECT: magic.pas:943-944 prints 'casts' before the target pick
    /// (line 946); the port returns that line with the facing and flight,
    /// after the pick.
    /// </remarks>
    private CombatSpellCastOutcome Finish(
        CombatSession session,
        CombatantState caster,
        SpellId spell,
        SpellCastSource source,
        CombatantState target,
        CombatPosition? targetPosition,
        IReadOnlyList<CharacterId>? areaTargets,
        bool delayed,
        FireShieldChoice? fireShieldChoice)
    {
        while (caster.Character.RemoveEffect(
                   KnownEffectIds.Invisibility))
        {
        }
        ConsumeSpell(caster.Character, spell, source);
        caster.QueuedSpell = null;
        caster.QueuedSpellSource = null;
        if (catalog.Get(spell).CombatAllowed)
        {
            caster.Initiative = 0;
            caster.Movement = 0;
        }
        var presentation = targetPosition is { } position
            ? CreateGroundPresentationEvents(
                caster,
                position,
                spell)
            : CreatePresentationEvents(
                caster,
                target,
                spell);
        // DECIDED (user, 2026-12-24, MG-11): DKK's magic.pas:1045-1058 bursts where the bolt landed; CoK (magic.pas:946-966)
        // shows the bolt only.
        if (BurstRadius(spell, session.View3D) is var radius and > 0)
        {
            presentation =
            [
                .. presentation,
                new(
                    SpellPresentationEventKind.Burst,
                    caster.Character.Identity.Id,
                    spell,
                    Destination: targetPosition ?? target.Position,
                    BurstRadius: radius),
            ];
        }
        return new(
            spell,
            caster.Character.Identity.Id,
            target.Character.Identity.Id,
            delayed,
            true,
            // An immediate ground cast by an item showed no steps before
            // 2026-12-16; ForSource now treats it as every other item cast.
            ForSource(presentation, source),
            source,
            TargetPosition: targetPosition,
            AreaTargets: areaTargets,
            FireShieldChoice: fireShieldChoice);
    }

    // magic.pas:1048-1058 (DKK): the radius of each area spell's burst; 0 for a spell without one. A fireball bursts wider
    // in a dungeon (3) than outdoors (2), as the source has it; the item spell 64 is always 2.
    private static int BurstRadius(SpellId spell, bool inDungeon) => spell.Kind switch
    {
        SpellKind.StinkingCloud or SpellKind.Cloudkill => 1,
        SpellKind.IceStorm => 2,
        SpellKind.Fireball => inDungeon ? 3 : 2,
        SpellKind.Spell64 => 2,
        _ => 0,
    };

    private void ConsumeSpell(
        Character caster,
        SpellId spell,
        SpellCastSource source)
    {
        var consumed = source.Kind == SpellCastSourceKind.Memorized
            ? caster.Spells.ExpendMemorized(spell)
            : CompleteItemUse(caster, source.Item!, spell);
        if (!consumed)
        {
            throw new InvalidOperationException(
                "The pending spell source could not be consumed.");
        }
    }

    private bool CompleteItemUse(
        Character caster,
        Item item,
        SpellId spell)
    {
        if (item.Type.Value is 39 or 40)
        {
            return ItemUseService.CompleteScrollUse(
                caster,
                item,
                spell) != ItemUseResult.Unchanged;
        }
        if (itemUse is null)
        {
            throw new InvalidOperationException(
                "Non-scroll item spells require an item-use service.");
        }

        return itemUse.CompleteSuccessfulUse(
            caster,
            item,
            spell) != ItemUseResult.Unchanged;
    }

    private void ValidateSource(
        Character caster,
        SpellCastSource source,
        SpellId spell)
    {
        if (source.Kind == SpellCastSourceKind.Memorized)
        {
            if (!caster.Spells.Memorized.Any(slot =>
                    slot is { Pending: false } && slot.Spell == spell))
            {
                throw new InvalidOperationException(
                    "That spell is not currently memorized.");
            }

            return;
        }

        var item = source.Item ??
            throw new InvalidOperationException(
                "The item spell source has no item.");
        if (!caster.Inventory.Contains(item))
        {
            throw new InvalidOperationException(
                "The item spell source is not in the caster inventory.");
        }
        if (ScrollCastingRules.IsReadable(item))
        {
            if (!ScrollCastingRules.ContainsSpell(item, spell))
            {
                throw new InvalidOperationException(
                    "That scroll does not contain the selected spell.");
            }
            if (!ScrollCastingRules.CanUse(caster, random))
            {
                throw new InvalidOperationException(
                    "The character could not read the scroll.");
            }
            return;
        }

        var itemSpell = item.Variant is StandardItemData standard &&
            standard.Effect > 0
                // viewchar.pas:772 UseItem casts effect and $7F.
                ? (SpellId?)SpellId.FromChampions(
                    checked((byte)(standard.Effect & 0x7F)))
                : null;
        if (itemSpell != spell || !item.Equipped)
        {
            throw new InvalidOperationException(
                "That item cannot cast the selected spell.");
        }
    }

    /// <summary>
    /// magic.pas:943-944 prints "casts" only while usingItemFlag is 0, so
    /// an item (wand, potion or scroll; viewchar.pas:791 sets the flag)
    /// casts silently; the facing and moving icon (lines 946-962) run for
    /// both. CombatAnimateMovingIcon exits before drawing when its path has
    /// fewer than two steps (charhlp.pas, CombatAnimateMovingIcon), so a
    /// spell on the caster's own cell shows no projectile.
    /// </summary>
    private static IReadOnlyList<SpellPresentationEvent> ForSource(
        IReadOnlyList<SpellPresentationEvent> events,
        SpellCastSource source) =>
        events
            .Where(presentation =>
                !(presentation.Kind ==
                      SpellPresentationEventKind.CastMessage &&
                  source.Kind == SpellCastSourceKind.Item) &&
                !(presentation.Kind ==
                      SpellPresentationEventKind.ProjectileAnimation &&
                  presentation.Origin == presentation.Destination))
            .ToArray();

    private static IReadOnlyList<SpellPresentationEvent> CreatePresentationEvents(
        CombatantState caster,
        CombatantState target,
        SpellId spell)
    {
        var facing = (byte)CombatPositionGeometry.DirectionToward(
            caster.Position,
            target.Position);
        return
        [
            new(
                SpellPresentationEventKind.CastMessage,
                caster.Character.Identity.Id,
                spell,
                Text: $"{caster.Character.Identity.Name} Casts a Spell: " +
                    (KnownSpellNames.Get(spell) ?? $"spell {spell.ChampionsNumber}")),
            new(
                SpellPresentationEventKind.CasterFacesTarget,
                caster.Character.Identity.Id,
                spell,
                target.Character.Identity.Id,
                Origin: caster.Position,
                Destination: target.Position,
                IconFacing: facing),
            new(
                SpellPresentationEventKind.ProjectileAnimation,
                caster.Character.Identity.Id,
                spell,
                target.Character.Identity.Id,
                Origin: caster.Position,
                Destination: target.Position,
                IconFacing: facing),
        ];
    }

    private static IReadOnlyList<SpellPresentationEvent> CreateGroundPresentationEvents(
        CombatantState caster,
        CombatPosition targetPosition,
        SpellId spell)
    {
        var facing = (byte)CombatPositionGeometry.DirectionToward(
            caster.Position,
            targetPosition);
        return
        [
            new(
                SpellPresentationEventKind.CastMessage,
                caster.Character.Identity.Id,
                spell,
                Text: $"{caster.Character.Identity.Name} Casts a Spell: " +
                    (KnownSpellNames.Get(spell) ??
                     $"spell {spell.ChampionsNumber}")),
            new(
                SpellPresentationEventKind.CasterFacesTarget,
                caster.Character.Identity.Id,
                spell,
                Origin: caster.Position,
                Destination: targetPosition,
                IconFacing: facing),
            new(
                SpellPresentationEventKind.ProjectileAnimation,
                caster.Character.Identity.Id,
                spell,
                Origin: caster.Position,
                Destination: targetPosition,
                IconFacing: facing),
        ];
    }

    /// <summary>
    /// cbtacts.pas:1288-1291 CastSpellCombat: a spell with a casting time
    /// prints PrintCreatureMessage(caster, 'Begins Casting', 10, True),
    /// which pauses and clears (charhlp.pas:990-993).
    /// </summary>
    private static void RecordBeginsCasting(
        CombatSession session,
        CombatantState caster) =>
        session.RecordEvent(new CombatCreatureMessageEvent(
            caster.Character.Identity.Id,
            "Begins Casting",
            Pause: true));
}
