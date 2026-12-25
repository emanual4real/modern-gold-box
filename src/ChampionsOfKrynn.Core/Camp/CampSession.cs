using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Game;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Camp;

public sealed class CampSession : IGameTime
{
    private const int NaturalHealingMinutes = 1_440;
    private const int RestStepMinutes = 5;
    // GDConsts.unitScale (gdconsts.pas:932), the modulus of each clock
    // component, tick to year.
    private static readonly ushort[] UnitScale = [10, 10, 6, 24, 30, 12, 256];
    private int naturalHealingElapsedMinutes;
    private HashSet<Character>? restEffectFlags;
    private GameClock clock;
    private readonly CombatTerrainState terrain;
    private readonly NoncombatAcidPoolList noncombatAcidPools = new();
    // GDConsts.soundIds[1] (gdconsts.pas:465-466), CreatureDowned's sound.
    private const ushort CreatureDownedSound = 5;

    public CampSession(Party party, CombatTerrainState? terrain = null)
    {
        Party = party ?? throw new ArgumentNullException(nameof(party));
        this.terrain = terrain ?? new();
        clock = new();
        RestTime = new(
            () => WorldState?.AdvanceTopJunctions());
    }

    public Party Party { get; }
    public CampOptions Options { get; } = new();
    public GameClock Clock => clock;
    public IKrynnWorld? WorldState { get; private set; }
    public CombatTerrainState Terrain => terrain;

    /// <summary>
    /// The acid pools EffCreateAcidPool links in outside combat
    /// (effhndlr.pas:1529-1546), until <see cref="BeginCombat"/>.
    /// </summary>
    public NoncombatAcidPoolList NoncombatAcidPools => noncombatAcidPools;

    /// <summary>
    /// combatst.pas:839 at combat start: GDVars.acidPoolHead := nil, which
    /// drops the pools created outside combat. A host calls this when a
    /// battle begins.
    /// </summary>
    public void BeginCombat() => noncombatAcidPools.Clear();
    public int SaveCountSinceChallenge { get; private set; }
    public int NaturalHealingElapsedMinutes => naturalHealingElapsedMinutes;
    public RestTime RestTime { get; }
    public ushort RestTicks { get; private set; }
    public bool IsActive { get; private set; }

    /// <summary>
    /// CharHlp.RecalcStats for expiry handlers that call it, such as
    /// EffSpiritualHammer (effhndlr.pas:982). Set by a host that has the
    /// item catalog; null without one.
    /// </summary>
    public Action<Character>? StatsRecalculation { get; set; }

    /// <summary>
    /// FxEngine.RollDice for expiry handlers that roll outside combat: the
    /// condition-13 handlers a death during aging runs (EffDisarmAttacker's
    /// d20, effhndlr.pas:1477; EffCreateAcidPool's 1d6, effhndlr.pas:1538).
    /// Null leaves those handlers' parts unrun and the expiry incomplete.
    /// </summary>
    public IRandom? EffectRandom { get; set; }

    /// <summary>
    /// GDVars.recentlySaved (gdvars.pas:312), one flag for the whole game:
    /// saveload.pas:SaveGame sets it once the files are written (line
    /// 829), from the main menu or camp. The main menu clears it for any
    /// choice but Exit and Save (chargen.pas:184) and reads it before
    /// quitting (line 231). eclvm.pas:EnterCamp clears it after camp and
    /// the camp-interrupted script (line 1783). A new game and a loaded
    /// game start with it clear (gameinit.pas:180, 290). SaveGame does not
    /// write it, so it is not part of any save.
    /// </summary>
    public bool RecentlySaved { get; set; }

    /// <summary>
    /// Gives a camp with no world yet the world of a new game, which the
    /// caller creates (gameinit.pas:118-124). It binds the clock to the
    /// world's clock words and, unlike <see cref="RestoreWorldState"/>,
    /// keeps the options as they are.
    /// </summary>
    public IKrynnWorld AdoptNewGameWorld(IKrynnWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);
        if (WorldState is not null)
        {
            throw new InvalidOperationException(
                "The camp already has a world.");
        }
        WorldState = world;
        clock.Bind(world.ClockStorage);
        return world;
    }

    // The source has no clock apart from the Zone 0 words
    // (gametime.pas:201-208), so the session clock is bound to them: the
    // current clock is written there, and scripts, saves and time
    // advances then share one copy.
    public void RestoreWorldState(
        IKrynnWorld worldState)
    {
        WorldState = worldState ??
            throw new ArgumentNullException(nameof(worldState));
        clock.Bind(WorldState.ClockStorage);
        Options.SetGameDelay(WorldState.GameDelay);
        if (WorldState.Difficulty is >= 1 and <= 5)
        {
            Options.SetDifficulty(
                (Difficulty)WorldState.Difficulty);
        }
    }

    public void SetDifficulty(Difficulty difficulty)
    {
        Options.SetDifficulty(difficulty);
        WorldState?.SetDifficulty((byte)difficulty);
    }

    public void SpeedUp()
    {
        Options.SpeedUp();
        WorldState?.SetGameDelay(Options.GameDelay);
    }

    public void SlowDown()
    {
        Options.SlowDown();
        WorldState?.SetGameDelay(Options.GameDelay);
    }

    public void Enter()
    {
        if (IsActive)
        {
            throw new InvalidOperationException("Camp is already active.");
        }

        naturalHealingElapsedMinutes = 0;
        RestTime.Clear();
        IsActive = true;
        CampSpellActivities.ResetParty(Party.Members);
    }

    public void Exit()
    {
        if (!IsActive)
        {
            throw new InvalidOperationException("Camp is not active.");
        }

        CampSpellActivities.ResetParty(Party.Members);
        IsActive = false;
    }

    public bool RegisterSave()
    {
        SaveCountSinceChallenge++;
        if (SaveCountSinceChallenge < 10)
        {
            return false;
        }

        SaveCountSinceChallenge = 0;
        return true;
    }

    /// <summary>
    /// GameTime.AdvanceTime (gametime.pas:195-210), the time step used by
    /// exploration moves, Look and the ECL CLOCK opcode: the clock first,
    /// with its year aging and day ornaments, then TimeOutEffects. It does
    /// not heal or advance spell preparation; camp rest does that.
    /// </summary>
    public CampTimeAdvance AdvanceTime(byte amount, GameClockUnit unit)
    {
        // gametime.pas:201-208 adds one unit at a time and normalizes
        // after each; normalizing the sum once gives the same clock and
        // the same number of day and year carries.
        var advance = AdvanceClock(unit, amount);
        var messages = new List<CreatureMessage>();
        var expiredEffects = TimeOutEffects(amount, unit, messages);
        return new(advance, expiredEffects, [], messages);
    }

    // TimeOutEffects (gametime.pas:85-159).
    private List<AgedEffect> TimeOutEffects(
        byte count,
        GameClockUnit unit,
        List<CreatureMessage> messages)
    {
        var expiredEffects = new List<AgedEffect>();
        if (!IsActive)
        {
            // gametime.pas:99-100: outside camp every member is flagged.
            restEffectFlags = [.. Party.Members];
        }
        else if (restEffectFlags is not { Count: > 0 })
        {
            // gametime.pas:101-108: in camp, nothing is aged when no
            // member is flagged.
            return expiredEffects;
        }
        var flagged = restEffectFlags!;
        // gametime.pas:110-115 converts the span to minutes in a Word,
        // which wraps.
        // SOURCE DEFECT: gametime.pas:112 converts only units above
        // minutes, so a span of ticks (unit 0) ages effects as that many
        // minutes, not tenths of a minute.
        var total = (ushort)count;
        for (var u = (int)unit; u > 1; u--)
        {
            total = unchecked((ushort)(UnitScale[u - 1] * total));
        }
        // gametime.pas:116-158: steps of at most ten minutes; a member
        // whose last timed effect is gone is skipped from the next step.
        while (total > 0)
        {
            var step = total > 10 ? 10 : total;
            foreach (var member in Party.Members)
            {
                if (!flagged.Contains(member))
                {
                    continue;
                }
                expiredEffects.AddRange(
                    AdvanceMemberEffects(
                        member,
                        step,
                        messages,
                        out var hasTimedEffects));
                if (!hasTimedEffects)
                {
                    flagged.Remove(member);
                }
            }
            total = (ushort)(total - step);
        }
        return expiredEffects;
    }

    public void BeginRest() =>
        restEffectFlags = [.. Party.Members];

    public CampTimeAdvance AdvanceRestStep()
    {
        var flagged = restEffectFlags ??
            throw new InvalidOperationException(
                "A rest must begin before its time advances.");
        var advance = AdvanceClock(RestStepMinutes);
        var expiredEffects = new List<AgedEffect>();
        var messages = new List<CreatureMessage>();
        foreach (var member in Party.Members)
        {
            if (!flagged.Contains(member))
            {
                continue;
            }
            expiredEffects.AddRange(
                AdvanceMemberEffects(
                    member,
                    RestStepMinutes,
                    messages,
                    out var hasTimedEffects));
            if (!hasTimedEffects)
            {
                flagged.Remove(member);
            }
        }
        return new(advance, expiredEffects, [], messages);
    }

    public bool? CheckRestingHeal()
    {
        naturalHealingElapsedMinutes = checked(
            naturalHealingElapsedMinutes + RestStepMinutes);
        if (naturalHealingElapsedMinutes < NaturalHealingMinutes)
        {
            return null;
        }

        var healed = false;
        foreach (var member in Party.Members)
        {
            if (NoncombatHitPointRestoration.Restore(member, 1))
            {
                healed = true;
            }
        }
        naturalHealingElapsedMinutes = 0;
        return healed;
    }

    public bool CheckRestInterruption(IRandom random)
    {
        ArgumentNullException.ThrowIfNull(random);
        var period = WorldState?.RestPeriod ?? 0;
        if (period == 0)
        {
            return false;
        }
        RestTicks = unchecked((ushort)(RestTicks + 1));
        if (RestTicks < period)
        {
            return false;
        }
        RestTicks = 0;
        return random.Next(1, 100) <=
            WorldState!.RestInterruptChance;
    }

    public CampTimeAdvance AdvanceTime(int minutes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        var expiredEffects = new List<AgedEffect>();
        var naturalHealing = new List<NaturalHealing>();
        var messages = new List<CreatureMessage>();
        var remainingMinutes = minutes;
        while (remainingMinutes > 0)
        {
            var step = Math.Min(10, remainingMinutes);
            foreach (var member in Party.Members)
            {
                expiredEffects.AddRange(AdvanceMemberEffects(member, step, messages, out _));
            }
            remainingMinutes -= step;
        }
        var advance = AdvanceClock(minutes);
        AdvanceNaturalHealing(minutes, naturalHealing);
        return new(advance, expiredEffects, naturalHealing, messages);
    }

    private GameClockAdvance AdvanceClock(int minutes) =>
        AdvanceClock(GameClockUnit.Minute, minutes);

    // ValidateClock (gametime.pas:164-182): a year carry ages the party,
    // a day carry steps the top-border ornaments (ClockDisplay).
    private GameClockAdvance AdvanceClock(GameClockUnit unit, long amount)
    {
        var advance = Clock.Advance(unit, amount);
        if (advance.YearBoundaryCrossings > 0)
        {
            foreach (var member in Party.Members)
            {
                member.Identity.Age = checked(
                    (ushort)(member.Identity.Age + advance.YearBoundaryCrossings));
            }
        }
        for (long carry = 0; carry < advance.HourCarries; carry++)
        {
            WorldState?.AdvanceTopJunctions();
        }
        return advance;
    }

    private IReadOnlyList<AgedEffect> AdvanceMemberEffects(
        Character member,
        int step,
        List<CreatureMessage> messages,
        out bool hasTimedEffects)
    {
        return member.TimeOutEffects(step, expired =>
        {
            if (expired.OnRemove != 0 && expired.Id == KnownEffectIds.SlowPoison)
            {
                var incomplete = ApplySlowPoisonEnd(member, messages);
                return expired with { HandlerApplied = true, HandlerIncomplete = incomplete };
            }
            else if (expired.OnRemove != 0 && expired.Id == KnownEffectIds.PoisonDamage)
            {
                var damage = ApplyPoisonDamageEnd(member, expired, messages);
                return expired with
                {
                    HandlerApplied = true,
                    DamageApplied = damage,
                };
            }
            else if (expired.OnRemove != 0 &&
                (expired.Id == KnownEffectIds.Diseased ||
                 expired.Id == KnownEffectIds.DiseaseStrength ||
                 expired.Id == KnownEffectIds.DiseaseHitPoints))
            {
                var damage = DiseaseEffectHandler.Apply(
                    member,
                    expired.Id,
                    expired.Strength,
                    effectLocked: false,
                    messages);
                return expired with
                {
                    HandlerApplied = true,
                    DamageApplied = damage,
                };
            }
            else if (expired.OnRemove != 0 && expired.Id == KnownEffectIds.Regeneration)
            {
                if (ApplyRegeneration(member, expired.Strength))
                {
                    // effhndlr.pas:1398-1399 announces the heal;
                    // charhlp.pas:1341-1352 AnnounceHealStatus.
                    messages.Add(new(
                        member.Identity.Id,
                        member.CurrentHitPoints == member.MaximumHitPoints
                            ? "is fully healed"
                            : "is partially healed",
                        member.InPlay));
                }
                return expired with { HandlerApplied = true };
            }
            else if (expired.OnRemove != 0 &&
                     expired.Id == KnownEffectIds.RemoveAcidPool)
            {
                // effhndlr.pas:1767-1787 EffRemoveAcidPool: the owner's node
                // with the strength as its instance id; with none the
                // handler exits silently (line 1784), else it prints its
                // bottom line. Outside combat only a node EffCreateAcidPool
                // linked in after the last battle can be there.
                // SOURCE DEFECT (effhndlr.pas:1788-1797, 1806-1832): the
                // corpse check and the arena writes read and write the freed
                // combat arena; C# cannot, so nothing else is done.
                var drained =
                    terrain.DrainAcidPool(member.Identity.Id, expired.Strength) |
                    noncombatAcidPools.TryDrain(
                        member.Identity.Id,
                        expired.Strength);
                if (drained)
                {
                    messages.Add(CreatureMessage.BottomLine(
                        member.Identity.Id,
                        "The acid drains away.."));
                }
                return expired with { HandlerApplied = true };
            }
            else if (expired.OnRemove != 0 &&
                     expired.Id == KnownEffectIds.ClearStinkingCloud)
            {
                terrain.ClearStinkingCloud(
                    member.Identity.Id,
                    (byte)(expired.Strength / 16));
                SideEffectRemovalHandler.TryApply(member, expired.Id, expired.Strength);
                return expired with { HandlerApplied = true };
            }
            else if (expired.OnRemove != 0 &&
                     expired.Id == KnownEffectIds.SpiritualHammer)
            {
                // effhndlr.pas:951-952 removes the hammer, then line 982
                // runs RecalcStats.
                // PORT DEFECT: skipped without an item catalog, which
                // leaves the removal incomplete.
                var handlerApplied = EffectHandlerDispatcher.Call(
                    member,
                    expired.Id,
                    new(
                        expired.Id,
                        0,
                        expired.Strength,
                        expired.OnRemove),
                    removed: true);
                var recalculated = ApplyNoncombatRemovalLayer(member, expired.Id);
                return expired with
                {
                    HandlerApplied = handlerApplied,
                    HandlerIncomplete = !handlerApplied || !recalculated,
                };
            }
            else if (expired.OnRemove != 0 &&
                     expired.Id == KnownEffectIds.Coughing)
            {
                // effhndlr.pas:1021-1035 EffCoughing ignores the removed
                // flag. SideEffectRemovalHandler covers the combatAddr^
                // half; the RecalcStats and armor class half runs here.
                var handlerApplied = EffectHandlerDispatcher.Call(
                    member,
                    expired.Id,
                    new(
                        expired.Id,
                        0,
                        expired.Strength,
                        expired.OnRemove),
                    removed: true);
                var recalculated = ApplyNoncombatRemovalLayer(member, expired.Id);
                return expired with
                {
                    HandlerApplied = handlerApplied,
                    HandlerIncomplete = !handlerApplied || !recalculated,
                };
            }
            else if (expired.OnRemove != 0 &&
                     expired.Id == KnownEffectIds.EndTransformation &&
                     SideEffectRemovalHandler.TryApply(member, expired.Id, expired.Strength))
            {
                return expired with { HandlerApplied = true };
            }
            else if (expired.OnRemove != 0 &&
                     expired.Id == KnownEffectIds.ExplodeOnRemoval)
            {
                // effhndlr.pas:1356-1380 EffExplodeOnRemoval, as it runs
                // when effect 60 times out outside combat (the end of a
                // transformation, effhndlr.pas:1342, outlasting the battle).
                // SOURCE DEFECT: effhndlr.pas:1362-1364 builds the target
                // list from the combat arena, which CombatDoneCleanup
                // (combat.pas:64-96) has freed; the neighbour damage and
                // 'is stunned' of lines 1366-1377 read that freed memory.
                // C# cannot read it, so outside combat no neighbour is hit.
                // effhndlr.pas:1365 KillCreature(..., GONE, 'explodes!').
                var incomplete = KillOutsideCombat(
                    member,
                    CreatureStatus.Gone,
                    "explodes!",
                    messages);
                return expired with
                {
                    HandlerApplied = true,
                    HandlerIncomplete = incomplete,
                };
            }
            else if (expired.OnRemove != 0)
            {
                // No removal handler that reaches this branch outside combat
                // prints. The timed effects the source adds with onRemove
                // set are 11, 12, 14, 15, 22, 27, 34, 38, 40, 43, 44, 58,
                // 60, 62, 77, 80, 111, 113 and 23 (the Spiritual Hammer)
                // (effhndlr.pas:730, 870, 1085, 1095, 1342, 1546;
                // fxengine.pas:956; the ResolveSpell calls of magic.pas with
                // onRemove True, and magic.pas:1277, 1386, 1468, 1551,
                // 1960, 2161). Those that print outside combat are handled
                // above. 11, 14, 27, 77 and 111 print nothing when removed
                // (effhndlr.pas:734-740, 1738-1744, 2039-2045). 40 and 80,
                // handled above, print their bottom-line texts
                // (effhndlr.pas:1159, 1787) only for a cloud or pool still
                // listed. CombatDoneCleanup (combat.pas:71-80) empties both
                // lists when a battle ends; outside combat only
                // EffCreateAcidPool adds to one (NoncombatAcidPoolList).
                var handlerApplied = EffectHandlerDispatcher.Call(
                    member,
                    expired.Id,
                    new(
                        expired.Id,
                        0,
                        expired.Strength,
                        expired.OnRemove),
                    removed: true);
                // The combat-only half of 11, 21, 27, 31, 51-53, 106, 107
                // and 111 has nothing to act on here
                // (EffectHandlerDispatcher.NoncombatRemovalNeedsOuterLayer).
                return expired with
                {
                    HandlerApplied = handlerApplied,
                    HandlerIncomplete =
                        !handlerApplied ||
                        EffectHandlerDispatcher
                            .NoncombatRemovalNeedsOuterLayer(expired.Id),
                };
            }

            return expired;
        }, out hasTimedEffects);
    }

    public void RestoreModernState(
        IReadOnlyList<long> clockComponents,
        int healingElapsedMinutes,
        int saveCountSinceChallenge)
    {
        ArgumentNullException.ThrowIfNull(clockComponents);
        ArgumentOutOfRangeException.ThrowIfNegative(healingElapsedMinutes);
        ArgumentOutOfRangeException.ThrowIfNegative(saveCountSinceChallenge);
        if (healingElapsedMinutes >= NaturalHealingMinutes)
        {
            throw new ArgumentOutOfRangeException(
                nameof(healingElapsedMinutes),
                $"Healing carry must be below {NaturalHealingMinutes} minutes.");
        }

        clock = new(clockComponents);
        if (WorldState is not null)
        {
            clock.Bind(WorldState.ClockStorage);
        }
        naturalHealingElapsedMinutes = healingElapsedMinutes;
        SaveCountSinceChallenge = saveCountSinceChallenge;
    }

    // fxengine.pas:245-264 KillCreature outside combat. The message comes
    // first, whatever the status (fxengine.pas:247); a creature already
    // stoned, dead or gone is left as it is (lines 248-249). Then
    // RemoveEffectsHp0 (fxengine.pas:254, 687-697) and the condition-13
    // triggers (fxengine.pas:255) run. Returns true when part of that could
    // not run: a RecalcStats without an item catalog, or a condition-13
    // die without EffectRandom.
    // PORT DEFECT: for a creature already dead, stoned or gone,
    // fxengine.pas:248-249 skips the pause and the window clear of
    // fxengine.pas:258-259; here every message is shown for the same pause.
    // CreatureDowned outside combat (fxengine.pas:256-257,
    // cbtmap.pas:529-531) plays soundIds[1] and pauses, for a creature
    // still out of play and not exploded; it is reported as a Sound
    // message.
    // Unimplemented: DisplayParty (fxengine.pas:260-261); the host redraws
    // the party after the messages.
    private bool KillOutsideCombat(
        Character member,
        CreatureStatus status,
        string text,
        List<CreatureMessage> messages)
    {
        messages.Add(new(member.Identity.Id, text, member.InPlay));
        if (member.Status is CreatureStatus.Dead or
            CreatureStatus.Stoned or
            CreatureStatus.Gone)
        {
            return false;
        }

        member.Status = status;
        member.CurrentHitPoints = 0;
        member.InPlay = false;
        // RemoveEffectsHp0 removes 23 and 30, whose handlers call
        // RecalcStats (effhndlr.pas:982, 1026).
        // PORT DEFECT (fxengine.pas:692-693): the port runs those
        // recalculations after the whole list is removed, in list order,
        // where the source runs each inside its own RemoveEffect. The later
        // removals (31-119 in gdconsts.pas:311) change no value RecalcStats
        // reads, so the result is the same.
        var recalculations = new List<EffectId>();
        member.RemoveHitPointZeroEffects(effect =>
        {
            if (effect.Id == KnownEffectIds.SpiritualHammer ||
                effect.Id == KnownEffectIds.Coughing)
            {
                recalculations.Add(effect.Id);
            }
        });
        var incomplete = false;
        foreach (var id in recalculations)
        {
            incomplete |= !ApplyNoncombatRemovalLayer(member, id);
        }
        incomplete |= NoncombatHitPointZeroEffects.Trigger(
            member,
            EffectRandom,
            noncombatAcidPools,
            messages);
        if (!member.InPlay && member.Status != CreatureStatus.Exploded)
        {
            messages.Add(CreatureMessage.SoundCommand(
                member.Identity.Id,
                CreatureDownedSound));
        }
        return incomplete;
    }

    // NoncombatRemovalLayer with this session's item catalog.
    private bool ApplyNoncombatRemovalLayer(Character member, EffectId id) =>
        NoncombatRemovalLayer.Apply(member, id, StatsRecalculation);

    // effhndlr.pas:924-935 EffSlowPoisonEnd.
    // DECIDED (user, 2026-12-25, EH-11): a member still poisoned collapses
    // unconscious and stays poisoned, as in DKK (effhndlr.pas:864-872, DKK).
    // CoK's kills it ("dies from poison") and takes the poison away.
    private bool ApplySlowPoisonEnd(
        Character member,
        List<CreatureMessage> messages)
    {
        var incomplete = false;
        if (member.HasEffect(KnownEffectIds.Poisoned))
        {
            incomplete = KillOutsideCombat(
                member,
                CreatureStatus.Unconscious,
                "collapses from poison",
                messages);
        }

        member.RemoveEffect(KnownEffectIds.PoisonDamage);
        return incomplete;
    }

    private void AdvanceNaturalHealing(int minutes, List<NaturalHealing> restored)
    {
        naturalHealingElapsedMinutes = checked(naturalHealingElapsedMinutes + minutes);
        var days = naturalHealingElapsedMinutes / NaturalHealingMinutes;
        naturalHealingElapsedMinutes %= NaturalHealingMinutes;
        for (var day = 0; day < days; day++)
        {
            foreach (var member in Party.Members)
            {
                var before = member.CurrentHitPoints;
                if (member.Status == CreatureStatus.Okay &&
                    member.CurrentHitPoints < member.MaximumHitPoints)
                {
                    member.CurrentHitPoints++;
                }

                var amount = member.CurrentHitPoints - before;
                if (amount > 0)
                {
                    var existing = restored.FindIndex(
                        healing => healing.Character == member.Identity.Id);
                    if (existing >= 0)
                    {
                        restored[existing] = restored[existing] with
                        {
                            HitPointsRestored =
                                restored[existing].HitPointsRestored + amount,
                        };
                    }
                    else
                    {
                        restored.Add(new(member.Identity.Id, amount));
                    }
                }
            }
        }
    }

    // effhndlr.pas:879-888 EffSlowPoisonHit, the effect 15 handler.
    private static int ApplyPoisonDamageEnd(
        Character member,
        AgedEffect expired,
        List<CreatureMessage> messages)
    {
        member.AddEffectIfNoLock(new(
            KnownEffectIds.PoisonDamage, 10, expired.Strength, 1));
        var damage = RecurringNoncombatDamage.Apply(member);
        NoncombatDamageMessages.Add(messages, member, damage);
        return damage;
    }

    // effhndlr.pas:1395-1400 EffConRegeneration. Returns whether
    // fxengine.pas:1058 RestoreHitPoints healed the member.
    private static bool ApplyRegeneration(Character member, byte strength)
    {
        if (member.Abilities[Ability.Constitution].Current < 20)
        {
            return false;
        }
        member.AddEffectIfNoLock(
            new(KnownEffectIds.Regeneration, 60, strength, 1));
        if (member.Status is not (
                CreatureStatus.Okay or
                CreatureStatus.Animated or
                CreatureStatus.Unconscious or
                CreatureStatus.Dying) ||
            member.CurrentHitPoints >= member.MaximumHitPoints)
        {
            return false;
        }

        member.CurrentHitPoints = (byte)Math.Min(
            member.MaximumHitPoints,
            member.CurrentHitPoints + 1);
        if (!member.InPlay && member.Status == CreatureStatus.Dying)
        {
            member.Status = CreatureStatus.Unconscious;
        }

        if (!member.InPlay && member.Status == CreatureStatus.Unconscious)
        {
            member.Status = CreatureStatus.Okay;
            member.InPlay = true;
        }
        return true;
    }

}
