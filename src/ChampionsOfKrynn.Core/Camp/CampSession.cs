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
    private readonly CampEffects effects;

    public CampSession(Party party, CombatTerrainState? terrain = null)
    {
        Party = party ?? throw new ArgumentNullException(nameof(party));
        this.terrain = terrain ?? new();
        effects = new(this);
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
        return member.TimeOutEffects(
            step,
            (record, aged) => aged.OnRemove != 0 ? effects.Expire(member, record, aged, messages) : aged,
            out hasTimedEffects);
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

}
