using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:1352-1362 SpellHold (spellDispatch 23, 49 and 94,
/// magic.pas:2651, 2677, 2722): saveMod by spellTargetCount, then
/// ApplyEffectToTargets(smod, 'is held') (magic.pas:1137-1168), which
/// adds effect 52 through AddEffectWithMessage (fxengine.pas:1035-1055).
/// </summary>
public sealed class HoldSpellTests
{
    private const int SaveTarget = 10;

    [Theory]
    [InlineData(23, 5, 6, 6)]
    [InlineData(49, 3, 12, 7)]
    [InlineData(94, 5, 0, 7)]
    public void ProfileUsesTheSpellTableValues(
        byte spellId,
        byte castTime,
        byte range,
        byte area)
    {
        var spell = SpellId.FromChampions(spellId);
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == spell);

        var profile = SourceCombatSpellCatalog.Create().Get(spell);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(castTime, profile.CastTime);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(range, profile.Range);
        Assert.Equal(definition.RangeBase, profile.Range);
        // cbtacts.pas:1284: castTime div 3 = 1 for all three.
        Assert.Equal(1, profile.InitiativeDelay);
        Assert.Equal(CombatSpellTargetMode.EffectToTargets, profile.TargetMode);
        Assert.Equal(
            CombatSpellSaveModifier.HoldByTargetCount,
            profile.SaveModifier);
        Assert.Equal("is held", profile.EffectMessage);
        Assert.Equal(area, definition.Area);
        Assert.Equal(1, definition.SaveEffect);
        Assert.Equal(4, definition.SaveType);
        Assert.Equal(EffectKind.Held, definition.Effect);
    }

    [Theory]
    // magic.pas:1356-1360: one target -2 for 23 and -3 for 49 and 94,
    // two targets -1, three or four 0. The roll that just saves against a
    // save of 10 is 10 - smod.
    [InlineData(23, 1, 12)]
    [InlineData(49, 1, 13)]
    [InlineData(94, 1, 13)]
    [InlineData(23, 2, 11)]
    [InlineData(49, 2, 11)]
    [InlineData(23, 3, 10)]
    [InlineData(49, 4, 10)]
    [InlineData(94, 4, 10)]
    public void SaveModifierDependsOnTheTargetCount(
        byte spellId,
        int count,
        int savingRoll)
    {
        // Every target rolls the same; the roll one below saving fails.
        Assert.All(
            HoldWithRoll(spellId, count, savingRoll),
            held => Assert.False(held));
        Assert.All(
            HoldWithRoll(spellId, count, savingRoll - 1),
            held => Assert.True(held));
    }

    [Theory]
    [InlineData(49, 2, false)]
    [InlineData(94, 2, false)]
    [InlineData(49, 3, true)]
    [InlineData(23, 2, true)]
    public void LowRollAtMinusThreeWrapsToASave(
        byte spellId,
        int roll,
        bool held)
    {
        // SOURCE DEFECT: saveRoll is a Byte (gdvars.pas:392) and
        // fxengine.pas:607 adds ShortInt(b), so one target of 49 or 94
        // (smod -3) turns a roll of 2 into 255, which saves. A roll of 3
        // makes 0 and fails; 23's -2 never wraps (a 1 is a natural fail).
        Assert.Equal([held], HoldWithRoll(spellId, 1, roll));
    }

    [Fact]
    public void TargetsAreTakenLastToFirstWithABoltToAllButTheLastPicked()
    {
        // magic.pas:1144 walks spellTargetCount down to 1; lines
        // 1147-1153 draw the bolt when i < spellTargetCount.
        var (session, caster, targets) = CreateEncounter(
            Target(2, "First", new(5, 5)),
            Target(3, "Second", new(6, 5)),
            Target(4, "Third", new(5, 6)));
        var random = new SequenceRandom(2, 2, 2);

        var result = Dispatch(session, caster, new(SpellKind.HoldPersonCleric), targets, random);

        var applications = result.SideApplications!;
        Assert.Equal(
            ["Third", "Second", "First"],
            applications.Select(application =>
                application.Target.Character.Identity.Name));
        Assert.Empty(Bolts(applications[0]));
        Assert.Equal(
            [targets[1].Position],
            Bolts(applications[1]).Select(bolt => bolt.Destination!.Value));
        Assert.Equal(
            [targets[0].Position],
            Bolts(applications[2]).Select(bolt => bolt.Destination!.Value));
        Assert.Equal(
            ["Third is held", "Second is held", "First is held"],
            TargetMessages(result));
        Assert.Equal(3, result.AmountApplied);
        Assert.Equal(KnownEffectIds.Paralyzed, result.EffectApplied);
        random.AssertExhausted();
    }

    [Theory]
    [InlineData(23, false)]
    [InlineData(49, false)]
    [InlineData(94, true)]
    public void MonstersAlwaysSaveAgainstHoldPersonButNotHoldMonsters(
        byte spellId,
        bool held)
    {
        // magic.pas:1160-1161: the save is still rolled (line 1157), then
        // a MONSTER target of 23 or 49 is saved. The roll of 5 fails at
        // any smod.
        var monster = Target(2, "Ogre", new(5, 5), Race.Monster);
        var (session, caster, targets) = CreateEncounter(monster);
        var random = new SequenceRandom(5);

        var result = Dispatch(session, caster, SpellId.FromChampions(spellId), targets, random);

        Assert.Equal(held, Held(monster));
        Assert.Equal(
            [held ? "Ogre is held" : "Ogre is Unaffected"],
            TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void ASavedTargetStillRollsItsMagicResistance()
    {
        // fxengine.pas:1042-1044: condition 9 (CheckSpellResistance,
        // fxengine.pas:348-365) runs before the saved test, so a saved
        // target draws its d100 as well.
        var resistant = Target(2, "Wizard", new(5, 5));
        resistant.Character.Runtime.MagicResistance = 10;
        var (session, caster, targets) = CreateEncounter(resistant);
        // Save roll 20 (saved), then the d100.
        var random = new SequenceRandom(20, 100);

        var result = Dispatch(session, caster, new(SpellKind.HoldPersonCleric), targets, random);

        Assert.False(Held(resistant));
        Assert.Equal(["Wizard is Unaffected"], TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void MagicResistanceStopsAFailedSave()
    {
        // fxengine.pas:356-364: d100 <= resistance + (11 - level) * 5
        // clears the pending effect; level 1 gives 10 + 50 = 60.
        var resistant = Target(2, "Wizard", new(5, 5));
        resistant.Character.Runtime.MagicResistance = 10;
        var (session, caster, targets) = CreateEncounter(resistant);
        var random = new SequenceRandom(1, 60);

        var result = Dispatch(session, caster, new(SpellKind.HoldPersonCleric), targets, random);

        Assert.False(Held(resistant));
        Assert.Equal(["Wizard is Unaffected"], TargetMessages(result));
        random.AssertExhausted();
    }

    [Theory]
    // CalcSpellDuration (magic.pas:823-824): durBase + durPerLevel * level.
    // spellTbl: 23 is 4 + 1 a level, 49 is 2 a level, 94 is 1 a level.
    [InlineData(23, 5, 9)]
    [InlineData(49, 5, 10)]
    [InlineData(94, 9, 9)]
    public void EffectLastsBySpellTableAtCasterLevelStrength(
        byte spellId,
        int level,
        int duration)
    {
        var target = Target(2, "Guard", new(5, 5));
        var (session, caster, targets) = CreateEncounter(target);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            (sbyte)level);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Mage,
            (sbyte)level);

        // A roll of 5 fails at any smod; a roll of 2 at -3 would wrap
        // to a save (see LowRollAtMinusThreeWrapsToASave).
        Dispatch(session, caster, SpellId.FromChampions(spellId), targets, new SequenceRandom(5));

        var effect = Assert.Single(
            target.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.Paralyzed);
        Assert.Equal(duration, effect.Duration);
        Assert.Equal(level, effect.Strength);
        // magic.pas:1166: onRemove 0.
        Assert.Equal(0, effect.OnRemove);
    }

    [Fact]
    public void AHeldTargetHasItsTimedHoldReplaced()
    {
        // fxengine.pas:1047-1049: an existing effect 52 with a duration is
        // removed before the new one is added.
        var target = Target(2, "Guard", new(5, 5));
        target.Character.AddEffect(new(KnownEffectIds.Paralyzed, 1, 9, 0));
        var (session, caster, targets) = CreateEncounter(target);

        Dispatch(session, caster, new(SpellKind.HoldPersonCleric), targets, new SequenceRandom(2));

        var effect = Assert.Single(
            target.Character.Effects,
            candidate => candidate.Id == KnownEffectIds.Paralyzed);
        Assert.Equal(5, effect.Duration);
        Assert.Equal(1, effect.Strength);
    }

    [Fact]
    public void MirrorImageTakesNoPartInApplyEffectToTargets()
    {
        // ApplyEffectToTargets calls no damage condition, so
        // EffMirrorImage (effhndlr.pas:1004-1013) rolls nothing.
        var target = Target(2, "Mage", new(5, 5));
        target.Character.AddEffect(
            new(KnownEffectIds.MirrorImage, 10, 0x31, 0));
        var (session, caster, targets) = CreateEncounter(target);
        var random = new SequenceRandom(2);

        var result = Dispatch(session, caster, new(SpellKind.HoldPersonCleric), targets, random);

        Assert.True(Held(target));
        Assert.Equal(["Mage is held"], TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void PickedTargetsAreCastOnAfterTheCastDelay()
    {
        // cbtacts.pas:1216-1244 takes the picks; castTime 5 div 3 = 1
        // delays the cast (line 1284), which completes on a later turn.
        var first = Target(2, "First", new(3, 1));
        var second = Target(3, "Second", new(4, 1));
        var (session, caster, _) = CreateEncounter(first, second);
        caster.Character.Abilities[Ability.Wisdom] = new(18, 18);
        caster.Character.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            3);
        caster.Character.Spells.SetMemorized(0, new(SpellKind.HoldPersonCleric));
        var command = new CombatSpellCommand(
            SourceCombatSpellCatalog.Create(),
            new SequenceRandom());

        var begun = command.Begin(
            session,
            caster,
            second,
            new(SpellKind.HoldPersonCleric),
            pickedTargets: [first, second]);

        Assert.True(begun.Delayed);
        Assert.False(begun.Completed);
        while (!ReferenceEquals(session.Current, caster))
        {
            Assert.True(session.AdvanceTurn());
        }
        // magic.pas:946: the picks are made when the spell resolves.
        var completed = command.Complete(
            session,
            caster,
            second,
            [first, second]);
        Assert.Equal(
            [first.Character.Identity.Id, second.Character.Identity.Id],
            completed.AreaTargets);
        var result = new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                new SequenceRandom(9, 9))
            .Dispatch(session, completed);
        // Two targets: smod -1, so 9 - 1 = 8 fails against 10.
        Assert.True(Held(first));
        Assert.True(Held(second));
        Assert.Equal(
            ["Second is held", "First is held"],
            TargetMessages(result));
    }

    /// <summary>
    /// Casts <paramref name="spellId"/> on <paramref name="count"/> targets
    /// that all roll <paramref name="roll"/> on their save, and reports
    /// which were held.
    /// </summary>
    private static bool[] HoldWithRoll(byte spellId, int count, int roll)
    {
        var targets = Enumerable.Range(0, count)
            .Select(index => Target(
                2 + index,
                $"Target{index}",
                new((byte)(5 + index), 5)))
            .ToArray();
        var (session, caster, _) = CreateEncounter(targets);
        var random = new SequenceRandom(Enumerable.Repeat(roll, count).ToArray());
        Dispatch(session, caster, SpellId.FromChampions(spellId), targets, random);
        random.AssertExhausted();
        return targets.Select(Held).ToArray();
    }

    private static bool Held(CombatantState combatant) =>
        combatant.Character.HasEffect(KnownEffectIds.Paralyzed);

    private static IEnumerable<SpellPresentationEvent> Bolts(
        ResolveSpellApplication application) =>
        application.PresentationEvents.Where(step =>
            step.Kind == SpellPresentationEventKind.ProjectileAnimation);

    private static string[] TargetMessages(CombatSpellEffectResult result) =>
        (result.SideApplications ?? [])
            .SelectMany(application => application.PresentationEvents)
            .Where(step => step.Kind == SpellPresentationEventKind.TargetMessage)
            .Select(step => step.Text ?? string.Empty)
            .ToArray();

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        SpellId spell,
        IReadOnlyList<CombatantState> targets,
        IRandom random)
    {
        var cast = new CombatSpellCastOutcome(
            spell,
            caster.Character.Identity.Id,
            targets[^1].Character.Identity.Id,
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
            (int)CharacterClass.Cleric,
            1);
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
        Race race = Race.Human)
    {
        var target = Combatant(id, name, position, CombatSide.Enemy, race);
        target.Character.SavingThrows.Set(4, SaveTarget);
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
                CharacterClass.Fighter,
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
