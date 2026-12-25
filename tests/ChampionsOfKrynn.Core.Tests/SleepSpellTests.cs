using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:1326-1349 SpellSleep (spellDispatch 21, magic.pas:2649):
/// a 4d4 hit-dice budget spent over spellTargets in order, then
/// ResolveSpell(21, 0, False, 0, 0, 'falls asleep'). spellTbl[21]
/// (gdconsts.pas:666-668): area 9, no save, effect 53, 5 rounds a level.
/// </summary>
public sealed class SleepSpellTests
{
    private static readonly SpellId Sleep = new(SpellKind.Sleep);

    [Fact]
    public void ProfileUsesTheSpellTableValues()
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == Sleep);

        var profile = SourceCombatSpellCatalog.Create().Get(Sleep);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(definition.RangeBase, profile.Range);
        // cbtacts.pas:1284: castTime div 3 = 0, so the cast is immediate.
        Assert.Equal(0, profile.InitiativeDelay);
        Assert.Equal(CombatSpellTargetMode.ResolvedSingle, profile.TargetMode);
        Assert.Equal(CombatSpellTargetFilter.SleepHitDice, profile.TargetFilter);
        Assert.Equal("falls asleep", profile.EffectMessage);
        Assert.Equal(9, definition.Area);
        Assert.Equal(0, definition.SaveEffect);
        Assert.Equal(EffectKind.Sleep, definition.Effect);
    }

    [Fact]
    public void BudgetIsSpentInTargetOrderAndSkipsATargetItCannotAfford()
    {
        // 4d4 = 4 (lines 1332). Level 2 costs 2 (left 2), level 3 costs 4
        // and is cleared (line 1347), level 1 costs 1 (left 1).
        var (session, caster, targets) = CreateEncounter(
            Target(2, "Two", new(5, 5), level: 2),
            Target(3, "Three", new(6, 5), level: 3),
            Target(4, "One", new(5, 6), level: 1));
        var random = new SequenceRandom(1, 1, 1, 1);

        var result = Dispatch(session, caster, targets, random);

        Assert.True(Asleep(targets[0]));
        Assert.False(Asleep(targets[1]));
        Assert.True(Asleep(targets[2]));
        Assert.Equal(2, result.AmountApplied);
        Assert.Equal(KnownEffectIds.HelplessFiftyThree, result.EffectApplied);
        Assert.Equal(
            ["Two falls asleep", "One falls asleep"],
            TargetMessages(result));
        random.AssertExhausted();
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 1)]
    [InlineData(2, 2)]
    [InlineData(3, 4)]
    [InlineData(4, 6)]
    public void LevelCostMatchesTheCaseTable(sbyte level, int cost)
    {
        // magic.pas:1334-1338: with a budget of exactly the cost the
        // target sleeps; one less and it does not.
        Assert.True(SleepsWithBudget(level, Race.Human, cost));
        Assert.False(SleepsWithBudget(level, Race.Human, cost - 1));
    }

    [Theory]
    [InlineData(6)]
    [InlineData(-1)]
    public void ALevelOutsideTheCaseTableCostsTwentyAndNeverSleeps(sbyte level)
    {
        // magic.pas:1341-1342: the else branch costs 20, above the 16 a
        // 4d4 can reach. levelHighest is a ShortInt, so a negative level
        // falls to the else branch too.
        Assert.False(SleepsWithBudget(level, Race.Monster, 16));
    }

    [Fact]
    public void LevelFiveCostsTenForAMonsterAndTwentyOtherwise()
    {
        // magic.pas:1339-1340: 20 is above the 16 a 4d4 can reach, so a
        // level-5 non-monster never sleeps.
        Assert.True(SleepsWithBudget(5, Race.Monster, 10));
        Assert.False(SleepsWithBudget(5, Race.Monster, 9));
        Assert.False(SleepsWithBudget(5, Race.Human, 16));
    }

    [Fact]
    public void AnimatedAndSleepingTargetsAreSkippedWithoutSpendingTheBudget()
    {
        // magic.pas:1344-1345: an ANIMATED target, or one with effect 53,
        // is cleared and costs nothing, so the next target can still use
        // the budget.
        var animated = Target(2, "Zombie", new(5, 5), level: 1);
        animated.Character.Status = CreatureStatus.Animated;
        var sleeping = Target(3, "Dozer", new(6, 5), level: 1);
        sleeping.Character.AddEffect(
            new(KnownEffectIds.HelplessFiftyThree, 5, 1, 0));
        var awake = Target(4, "Guard", new(5, 6), level: 3);
        var (session, caster, targets) = CreateEncounter(
            animated,
            sleeping,
            awake);
        var random = new SequenceRandom(1, 1, 1, 1);

        var result = Dispatch(session, caster, targets, random);

        Assert.False(Asleep(animated));
        Assert.Single(
            sleeping.Character.Effects,
            effect => effect.Id == KnownEffectIds.HelplessFiftyThree);
        Assert.True(Asleep(awake));
        Assert.Equal(["Guard falls asleep"], TargetMessages(result));
    }

    [Fact]
    public void TheBudgetIsRolledEvenWithNoTargets()
    {
        // magic.pas:1332 rolls 4d4 before the loop; ResolveSpell then exits
        // with spellTargetCount 0 (line 850).
        var (session, caster, _) = CreateEncounter();
        var random = new SequenceRandom(1, 1, 1, 1);

        var result = Dispatch(session, caster, [], random);

        Assert.Equal(0, result.AmountApplied);
        Assert.Null(result.EffectApplied);
        random.AssertExhausted();
    }

    [Fact]
    public void EffectLastsFiveRoundsPerLevelAtCasterLevelStrength()
    {
        // ResolveSpell with eff 0 uses the caster level (magic.pas:851);
        // CalcSpellDuration is durBase 0 + durPerLevel 5 * level
        // (lines 823-824).
        var (session, caster, targets) = CreateEncounter(
            Target(2, "Orc", new(5, 5), level: 1));
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            3);

        Dispatch(session, caster, targets, new SequenceRandom(1, 1, 1, 1));

        var effect = Assert.Single(
            targets[0].Character.Effects,
            candidate => candidate.Id == KnownEffectIds.HelplessFiftyThree);
        Assert.Equal(15, effect.Duration);
        Assert.Equal(3, effect.Strength);
        Assert.Equal(0, effect.OnRemove);
    }

    [Fact]
    public void MirrorImageDoesNotTakePartInSleep()
    {
        // magic.pas:1349: SpellSleep's ResolveSpell has damage 0, so
        // InflictNonWeaponDamage and its condition 6 do not run
        // (magic.pas:866-867). EffMirrorImage is reached only through
        // condition 6 here (fxengine.pas:398-402), so it rolls no die and
        // loses no image; condition 9 does not list effect 28.
        var target = Target(2, "Mage", new(5, 5), level: 1);
        target.Character.AddEffect(
            new(KnownEffectIds.MirrorImage, 10, 0x31, 0));
        var (session, caster, targets) = CreateEncounter(target);
        // 4d4 only.
        var random = new SequenceRandom(1, 1, 1, 1);

        var result = Dispatch(session, caster, targets, random);

        Assert.True(Asleep(target));
        Assert.Equal(
            0x31,
            target.Character.Effects
                .Single(effect => effect.Id == KnownEffectIds.MirrorImage)
                .Strength);
        Assert.Equal(["Mage falls asleep"], TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void ACreatureAimedCastTargetsEveryCreatureWithinOneCell()
    {
        // cbtacts.pas:1201-1210: a computer caster's SelectSpellTarget
        // aims at its chosen creature's cell (lines 1094-1107), then
        // BuildTargetList(targetX, targetY, area and 7 = 1, ...).
        var chosen = Target(2, "Chosen", new(6, 5), level: 1);
        var adjacent = Target(3, "Adjacent", new(7, 6), level: 1);
        var distant = Target(4, "Distant", new(9, 5), level: 1);
        var (session, caster, _) = CreateEncounter(chosen, adjacent, distant);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        caster.Character.Abilities[Ability.Intelligence] = new(18, 18);
        caster.Character.Spells.SetMemorized(0, Sleep);

        var cast = new CombatSpellCommand(
                SourceCombatSpellCatalog.Create(),
                new SequenceRandom())
            .Begin(session, caster, chosen, Sleep, computerCaster: true);

        Assert.True(cast.Completed);
        Assert.NotNull(cast.AreaTargets);
        Assert.Contains(chosen.Character.Identity.Id, cast.AreaTargets!);
        Assert.Contains(adjacent.Character.Identity.Id, cast.AreaTargets!);
        Assert.DoesNotContain(distant.Character.Identity.Id, cast.AreaTargets!);
        Assert.DoesNotContain(
            caster.Character.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == Sleep);
    }

    /// <summary>
    /// Sleeps a target of the given level when the budget left for it is
    /// <paramref name="budget"/>. 4d4 is at least 4, so a smaller budget is
    /// made by level-1 targets (cost 1 each) ahead of it in the order.
    /// </summary>
    private static bool SleepsWithBudget(sbyte level, Race race, int budget)
    {
        var fillers = Enumerable.Range(0, Math.Max(0, 4 - budget))
            .Select(index => Target(
                10 + index,
                $"Filler{index}",
                new((byte)(10 + index), 10),
                level: 1))
            .ToArray();
        var target = Target(2, "Target", new(5, 5), level, race);
        var (session, caster, targets) = CreateEncounter(
            [.. fillers, target]);
        Dispatch(
            session,
            caster,
            targets,
            new SequenceRandom(SplitIntoDice(Math.Max(4, budget))));
        Assert.All(fillers, filler => Assert.True(Asleep(filler)));
        return Asleep(target);
    }

    private static int[] SplitIntoDice(int total)
    {
        var dice = new int[4];
        for (var die = 0; die < 4; die++)
        {
            var left = 4 - die - 1;
            dice[die] = Math.Min(4, total - left);
            total -= dice[die];
        }
        return dice;
    }

    private static bool Asleep(CombatantState combatant) =>
        combatant.Character.HasEffect(KnownEffectIds.HelplessFiftyThree);

    // The area path carries each target's message on its application, as
    // CombatResolveSpellProfileTests reads them.
    private static string?[] TargetMessages(CombatSpellEffectResult result) =>
        (result.PresentationEvents ?? [])
            .Concat((result.SideApplications ?? [])
                .SelectMany(application => application.PresentationEvents))
            .Where(step => step.Kind == SpellPresentationEventKind.TargetMessage)
            .Select(step => step.Text)
            .ToArray();

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        IReadOnlyList<CombatantState> targets,
        IRandom random)
    {
        var cast = new CombatSpellCastOutcome(
            Sleep,
            caster.Character.Identity.Id,
            targets.Count == 0
                ? caster.Character.Identity.Id
                : targets[0].Character.Identity.Id,
            Delayed: false,
            Completed: true,
            AreaTargets: targets
                .Select(target => target.Character.Identity.Id)
                .ToArray());
        return new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                random)
            .Dispatch(session, cast);
    }

    private static (
        CombatSession Session,
        CombatantState Caster,
        IReadOnlyList<CombatantState> Targets) CreateEncounter(
        params CombatantState[] targets)
    {
        var caster = Combatant(1, "Caster", new(1, 1), CombatSide.Player);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            1);
        var session = new CombatSession(
            [caster, .. targets],
            new SequenceRandom(Enumerable.Repeat(1, 64).ToArray()),
            arenaMap: new CombatArenaState(26));
        session.Start();
        session.BeginRound();
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        return (session, caster, targets);
    }

    private static CombatantState Target(
        int id,
        string name,
        CombatPosition position,
        sbyte level,
        Race race = Race.Human)
    {
        var target = Combatant(id, name, position, CombatSide.Enemy, race);
        target.Character.Progression.HighestLevel = level;
        return target;
    }

    private static CombatantState Combatant(
        int id,
        string name,
        CombatPosition position,
        CombatSide side,
        Race race = Race.Human)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                name,
                race,
                CharacterClass.Mage,
                0,
                0),
            new(),
            new())
        {
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
            Appearance = new() { IconDimensions = 1 },
        };
        return new(
            character,
            side,
            position,
            side == CombatSide.Player);
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive)
        {
            if (index >= values.Length)
            {
                throw new InvalidOperationException(
                    $"Unexpected draw {index + 1} ({minimumInclusive}-{maximumInclusive}).");
            }
            var value = values[index++];
            Assert.InRange(value, minimumInclusive, maximumInclusive);
            return value;
        }

        public void AssertExhausted() =>
            Assert.Equal(values.Length, index);
    }
}
