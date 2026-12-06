using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Game;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Camp;

public sealed class CampSession
{
    private const int NaturalHealingMinutes = 1_440;
    private int naturalHealingElapsedMinutes;
    private GameClock clock;
    private readonly CombatTerrainState terrain;

    public CampSession(Party party, CombatTerrainState? terrain = null)
    {
        Party = party ?? throw new ArgumentNullException(nameof(party));
        this.terrain = terrain ?? new();
        clock = new();
    }

    public Party Party { get; }
    public CampOptions Options { get; } = new();
    public GameClock Clock => clock;
    public KrynnWorldState? WorldState { get; private set; }
    public CombatTerrainState Terrain => terrain;
    public int SaveCountSinceChallenge { get; private set; }
    public int NaturalHealingElapsedMinutes => naturalHealingElapsedMinutes;
    public bool IsActive { get; private set; }

    public KrynnWorldState GetOrCreateWorldState() =>
        WorldState ??= new();

    public void RestoreWorldState(
        KrynnWorldState worldState) =>
        WorldState =
            worldState ??
            throw new ArgumentNullException(
                nameof(worldState));

    public void Enter()
    {
        if (IsActive)
        {
            throw new InvalidOperationException("Camp is already active.");
        }

        naturalHealingElapsedMinutes = 0;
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

    public CampTimeAdvance AdvanceRestTime(int minutes) => AdvanceTime(minutes, rest: true);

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
        var advance = Clock.Advance(GameClockUnit.Minute, minutes);
        if (advance.YearBoundaryCrossings > 0)
        {
            foreach (var member in Party.Members)
            {
                member.Identity.Age = checked(
                    (ushort)(member.Identity.Age + advance.YearBoundaryCrossings));
            }
        }

        if (!rest)
            AdvanceNaturalHealing(minutes, naturalHealing, rest: false);
        return new(advance, expiredEffects, naturalHealing);

        IReadOnlyList<AgedEffect> AdvanceMemberEffects(Character member, int step, out bool hasTimedEffects)
        {
            return member.AdvanceCampEffects(step, expired =>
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
