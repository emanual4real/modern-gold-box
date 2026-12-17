using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Game;
using ModernGoldBox.Engine;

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
    public KrynnWorldState? WorldState { get; private set; }
    public CombatTerrainState Terrain => terrain;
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

    public KrynnWorldState GetOrCreateWorldState()
    {
        if (WorldState is null)
        {
            WorldState = KrynnWorldState.CreateNewGame();
            clock.Bind(WorldState.ClockStorage);
        }
        return WorldState;
    }

    // The source has no clock apart from the Zone 0 words
    // (gametime.pas:201-208), so the session clock is bound to them: the
    // current clock is written there, and scripts, saves and time
    // advances then share one copy.
    public void RestoreWorldState(
        KrynnWorldState worldState)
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

    public CampTimeAdvance AdvanceTime(int minutes) => AdvanceTime(minutes, rest: false);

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
        var expiredEffects = TimeOutEffects(amount, unit);
        return new(advance, expiredEffects, []);
    }

    // TimeOutEffects (gametime.pas:85-159).
    private List<AgedEffect> TimeOutEffects(byte count, GameClockUnit unit)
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
                    AdvanceMemberEffects(member, step, out var hasTimedEffects));
                if (!hasTimedEffects)
                {
                    flagged.Remove(member);
                }
            }
            total = (ushort)(total - step);
        }
        return expiredEffects;
    }

    public CampTimeAdvance AdvanceRestTime(int minutes) => AdvanceTime(minutes, rest: true);

    public void BeginRest() =>
        restEffectFlags = [.. Party.Members];

    public CampTimeAdvance AdvanceRestStep()
    {
        var flagged = restEffectFlags ??
            throw new InvalidOperationException(
                "A rest must begin before its time advances.");
        var advance = AdvanceClock(RestStepMinutes);
        var expiredEffects = new List<AgedEffect>();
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
                    out var hasTimedEffects));
            if (!hasTimedEffects)
            {
                flagged.Remove(member);
            }
        }
        return new(advance, expiredEffects, []);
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

    private CampTimeAdvance AdvanceTime(int minutes, bool rest)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        var expiredEffects = new List<AgedEffect>();
        var naturalHealing = new List<NaturalHealing>();
        var flagged = rest ? new HashSet<Character>(Party.Members) : null;
        var remainingMinutes = minutes;
        while (remainingMinutes > 0)
        {
            var step = Math.Min(rest ? 5 : 10, remainingMinutes);
            foreach (var member in Party.Members)
            {
                if (flagged is not null && !flagged.Contains(member))
                    continue;

                expiredEffects.AddRange(AdvanceMemberEffects(member, step, out var hasTimedEffects));
                if (!hasTimedEffects)
                    flagged?.Remove(member);
            }
            if (rest)
                AdvanceNaturalHealing(step, naturalHealing, rest: true);
            remainingMinutes -= step;
        }
        var advance = AdvanceClock(minutes);
        if (!rest)
            AdvanceNaturalHealing(minutes, naturalHealing, rest: false);
        return new(advance, expiredEffects, naturalHealing);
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

    private IReadOnlyList<AgedEffect> AdvanceMemberEffects(Character member, int step, out bool hasTimedEffects)
    {
        return member.TimeOutEffects(step, expired =>
        {
            if (expired.OnRemove != 0 && expired.Id == KnownEffectIds.SlowPoison)
            {
                var incomplete = ApplySlowPoisonEnd(member);
                return expired with { HandlerApplied = true, HandlerIncomplete = incomplete };
            }
            else if (expired.OnRemove != 0 && expired.Id == KnownEffectIds.PoisonDamage)
            {
                var damage = ApplyPoisonDamageEnd(member, expired);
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
                var damage = DiseaseEffectHandler.Apply(member, expired.Id, expired.Strength, effectLocked: false);
                return expired with
                {
                    HandlerApplied = true,
                    DamageApplied = damage,
                };
            }
            else if (expired.OnRemove != 0 && expired.Id == KnownEffectIds.Regeneration)
            {
                ApplyRegeneration(member, expired.Strength);
                return expired with { HandlerApplied = true };
            }
            else if (expired.OnRemove != 0 &&
                     expired.Id == KnownEffectIds.RemoveAcidPool)
            {
                terrain.DrainAcidPool(member.Identity.Id, expired.Strength);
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
                StatsRecalculation?.Invoke(member);
                return expired with
                {
                    HandlerApplied = handlerApplied,
                    HandlerIncomplete =
                        !handlerApplied || StatsRecalculation is null,
                };
            }
            else if (expired.OnRemove != 0 &&
                     expired.Id == KnownEffectIds.EndTransformation &&
                     SideEffectRemovalHandler.TryApply(member, expired.Id, expired.Strength))
            {
                return expired with { HandlerApplied = true };
            }
            else if (expired.OnRemove != 0 &&
                     expired.Id == KnownEffectIds.ExplodeOnRemoval &&
                     SideEffectRemovalHandler.TryApply(member, expired.Id, expired.Strength))
            {
                return expired with
                {
                    HandlerApplied = true,
                    HandlerIncomplete = true,
                };
            }
            else if (expired.OnRemove != 0)
            {
                var handlerApplied = EffectHandlerDispatcher.Call(
                    member,
                    expired.Id,
                    new(
                        expired.Id,
                        0,
                        expired.Strength,
                        expired.OnRemove),
                    removed: true);
                return expired with
                {
                    HandlerApplied = handlerApplied,
                    HandlerIncomplete =
                        !handlerApplied ||
                        EffectHandlerDispatcher.RemovalNeedsOuterLayer(
                            expired.Id),
                };
            }

            return expired;
        }, out hasTimedEffects);
    }

    public void RestoreModernState(
        IReadOnlyList<long> clockComponents,
        int healingElapsedMinutes,
        int saveCountSinceChallenge,
        IReadOnlyDictionary<int, int> preparationElapsedMinutes)
    {
        ArgumentNullException.ThrowIfNull(clockComponents);
        ArgumentNullException.ThrowIfNull(preparationElapsedMinutes);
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
        foreach (var member in Party.Members)
        {
            member.Spells.SetPreparationElapsedMinutes(
                preparationElapsedMinutes.GetValueOrDefault(member.Identity.Id.Value));
        }
    }

    private static bool ApplySlowPoisonEnd(Character member)
    {
        var incomplete = false;
        if (member.HasEffect(KnownEffectIds.Poisoned))
        {
            if (member.Status is not (
                CreatureStatus.Dead or CreatureStatus.Stoned or CreatureStatus.Gone))
            {
                member.Status = CreatureStatus.Dead;
                member.CurrentHitPoints = 0;
                member.InPlay = false;
                member.RemoveHitPointZeroEffects();
                incomplete = true;
            }
            member.RemoveEffect(KnownEffectIds.Poisoned);
        }

        member.RemoveEffect(KnownEffectIds.PoisonDamage);
        return incomplete;
    }

    private void AdvanceNaturalHealing(int minutes, List<NaturalHealing> restored, bool rest)
    {
        naturalHealingElapsedMinutes = checked(naturalHealingElapsedMinutes + minutes);
        var days = naturalHealingElapsedMinutes / NaturalHealingMinutes;
        naturalHealingElapsedMinutes %= NaturalHealingMinutes;
        for (var day = 0; day < days; day++)
        {
            foreach (var member in Party.Members)
            {
                var before = member.CurrentHitPoints;
                if (rest)
                {
                    NoncombatHitPointRestoration.Restore(member, 1);
                }
                else if (member.Status == CreatureStatus.Okay &&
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

    private static int ApplyPoisonDamageEnd(Character member, AgedEffect expired)
    {
        member.AddEffectIfNoLock(new(
            KnownEffectIds.PoisonDamage, 10, expired.Strength, 1));
        return RecurringNoncombatDamage.Apply(member);
    }

    private static void ApplyRegeneration(Character member, byte strength)
    {
        if (member.Abilities[Ability.Constitution].Current < 20)
        {
            return;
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
            return;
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
    }

}
