using ChampionsOfKrynn.Core.Characters;

using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Camp;

public sealed class CampSession
{
    private const int NaturalHealingMinutes = 1_440;
    private int naturalHealingElapsedMinutes;
    private GameClock clock;

    public CampSession(Party party)
    {
        Party = party ?? throw new ArgumentNullException(nameof(party));
        clock = new();
    }

    public Party Party { get; }
    public CampOptions Options { get; } = new();
    public GameClock Clock => clock;
    public int SaveCountSinceChallenge { get; private set; }
    public int NaturalHealingElapsedMinutes => naturalHealingElapsedMinutes;
    public bool IsActive { get; private set; }

    public void Enter()
    {
        if (IsActive)
        {
            throw new InvalidOperationException("Camp is already active.");
        }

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

    public CampTimeAdvance AdvanceTime(int minutes)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(minutes);
        var expiredEffects = new List<AgedEffect>();
        var remainingMinutes = minutes;
        while (remainingMinutes > 0)
        {
            var step = Math.Min(10, remainingMinutes);
            expiredEffects.AddRange(
                Party.Members.SelectMany(member => AdvanceMemberEffects(member, step)));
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

        naturalHealingElapsedMinutes = checked(
            naturalHealingElapsedMinutes + minutes);
        var healingDays = naturalHealingElapsedMinutes / NaturalHealingMinutes;
        naturalHealingElapsedMinutes %= NaturalHealingMinutes;
        var naturalHealing = ApplyNaturalHealing(healingDays);
        return new(advance, expiredEffects, naturalHealing);

        IEnumerable<AgedEffect> AdvanceMemberEffects(Character member, int step)
        {
            var expiredEffects = member.AdvanceEffects(step).ToArray();
            var slowPoisonEnded = expiredEffects.Any(effect =>
                effect.OnRemove != 0 && effect.Id == KnownEffectIds.SlowPoison);
            foreach (var expired in expiredEffects)
            {
                if (expired.OnRemove != 0 && expired.Id == KnownEffectIds.SlowPoison)
                {
                    ApplySlowPoisonEnd(member);
                    yield return expired with { HandlerApplied = true };
                }
                else if (expired.OnRemove != 0 && expired.Id == KnownEffectIds.PoisonDamage)
                {
                    if (slowPoisonEnded)
                    {
                        yield return expired with { HandlerApplied = true };
                        continue;
                    }

                    var damage = ApplyPoisonDamageEnd(member, expired);
                    yield return expired with
                    {
                        HandlerApplied = true,
                        DamageApplied = damage,
                    };
                }
                else if (expired.OnRemove != 0 && expired.Id == KnownEffectIds.Diseased)
                {
                    ApplyDiseaseStrength(member, expired.Strength);
                    ApplyDiseaseHitPoints(member, expired.Strength);
                    yield return expired with { HandlerApplied = true };
                }
                else if (expired.OnRemove != 0 && expired.Id == KnownEffectIds.DiseaseStrength)
                {
                    ApplyDiseaseStrength(member, expired.Strength);
                    yield return expired with { HandlerApplied = true };
                }
                else if (expired.OnRemove != 0 && expired.Id == KnownEffectIds.DiseaseHitPoints)
                {
                    var damage = ApplyDiseaseHitPoints(member, expired.Strength);
                    yield return expired with
                    {
                        HandlerApplied = true,
                        DamageApplied = damage,
                    };
                }
                else if (expired.OnRemove != 0 && expired.Id == KnownEffectIds.RenewInvisibility)
                {
                    member.AddEffect(new(KnownEffectIds.Invisibility, 1, 12, 0));
                    yield return expired with { HandlerApplied = true };
                }
                else if (expired.OnRemove != 0 && expired.Id == KnownEffectIds.Regeneration)
                {
                    ApplyRegeneration(member, expired.Strength);
                    yield return expired with { HandlerApplied = true };
                }
                else
                {
                    yield return expired;
                }
            }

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

    private static void ApplySlowPoisonEnd(Character member)
    {
        if (member.HasEffect(KnownEffectIds.Poisoned))
        {
            member.Status = CreatureStatus.Dead;
            member.CurrentHitPoints = 0;
            member.InPlay = false;
            member.RemoveEffect(KnownEffectIds.Poisoned);
        }

        member.RemoveEffect(KnownEffectIds.PoisonDamage);
    }

    private IReadOnlyList<NaturalHealing> ApplyNaturalHealing(int days)
    {
        var restored = new List<NaturalHealing>();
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

        return restored;
    }

    private static int ApplyPoisonDamageEnd(Character member, AgedEffect expired)
    {
        member.AddEffect(new(
            KnownEffectIds.PoisonDamage,
            10,
            expired.Strength,
            expired.OnRemove));
        if (member.CurrentHitPoints <= 1)
        {
            return 0;
        }

        member.CurrentHitPoints--;
        return 1;
    }

    private static void ApplyDiseaseStrength(Character member, byte strength)
    {
        member.AddEffect(new(KnownEffectIds.DiseaseStrength, 60, strength, 1));
        var ability = member.Abilities[Ability.Strength];
        if (ability.Current > 3)
        {
            member.Abilities[Ability.Strength] = ability with
            {
                Current = checked((byte)(ability.Current - 1)),
            };
        }
        else
        {
            AddEffectOnce(member, new(KnownEffectIds.Helpless, 0, 255, 0));
        }
    }

    private static int ApplyDiseaseHitPoints(Character member, byte strength)
    {
        member.AddEffect(new(KnownEffectIds.DiseaseHitPoints, 10, strength, 1));
        if (member.CurrentHitPoints <= 1)
        {
            AddEffectOnce(member, new(KnownEffectIds.Helpless, 0, 255, 0));
            return 0;
        }

        member.CurrentHitPoints--;
        return 1;
    }

    private static void ApplyRegeneration(Character member, byte strength)
    {
        member.AddEffect(new(KnownEffectIds.Regeneration, 60, strength, 1));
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

    private static void AddEffectOnce(Character member, ActiveEffect effect)
    {
        if (!member.HasEffect(effect.Id))
        {
            member.AddEffect(effect);
        }
    }

}
