using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// magic.pas:2027-2038 SpellPoison (spellDispatch 68, magic.pas:2696):
/// ResolveSpell(68, 0, False, 0, 8, '') (magic.pas:841-874) rolls a type-0
/// save that decides nothing (spellTbl[68] has effect 0 and the damage is
/// 0). Then condition 9 runs on the caster's combat target with effect 64
/// pending and, if it is still pending, EffPoisonAttack
/// (effhndlr.pas:1430-1433) runs PoisonTarget(caster, 0)
/// (effhndlr.pas:1412-1428): a failed type-0 save poisons and kills the
/// caster's combat target.
/// </summary>
public sealed class PoisonSpellTests
{
    private static readonly SpellId Poison = new(68);
    private const byte SaveTarget = 10;
    private const int Fails = 5;
    private const int Saves = 15;

    [Fact]
    public void ProfileUsesTheSpellTableValues()
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == Poison);

        var profile = SourceCombatSpellCatalog.Create().Get(Poison);

        Assert.True(profile.CombatAllowed);
        Assert.Equal(definition.CastTime, profile.CastTime);
        Assert.Equal(7, profile.CastTime);
        Assert.Equal(definition.RangeBase, profile.Range);
        Assert.Equal(0, profile.Range);
        // cbtacts.pas:1284: castTime div 3.
        Assert.Equal(2, profile.InitiativeDelay);
        Assert.Equal(CombatSpellTargetMode.Poison, profile.TargetMode);
        // gdconsts.pas:807-809: area 4 (one pick), saveEffect 1, save
        // type 0, no effect, cleric level 4.
        Assert.Equal(4, definition.Area);
        Assert.Equal(1, definition.SaveEffect);
        Assert.Equal(0, definition.SaveType);
        Assert.Equal(0, definition.Effect);
        Assert.Equal(4, definition.Level);
    }

    [Fact]
    public void AFailedSaveLeavesTheTargetPoisonedAndDead()
    {
        var target = Target(2, "Orc");
        var (session, caster) = CreateEncounter([target], level: 7);
        // ResolveSpell's save (saved, but nothing reads it), then
        // PoisonTarget's save.
        var random = new SequenceRandom(Saves, Fails);

        var result = Dispatch(session, caster, target, random);

        // effhndlr.pas:1427: AddEffect(other, 55, 0, 255, False).
        var poisoned = Assert.Single(
            target.Character.Effects,
            effect => effect.Id == KnownEffectIds.Poisoned);
        Assert.Equal(0, poisoned.Duration);
        Assert.Equal(255, poisoned.Strength);
        Assert.Equal(0, poisoned.OnRemove);
        // effhndlr.pas:1428: KillCreature(other, DEAD_STATUS, 'is killed').
        Assert.Equal(CreatureStatus.Dead, target.Character.Status);
        Assert.False(target.IsInPlay);
        Assert.Equal(0, target.Character.CurrentHitPoints);
        var messages = CreatureMessages(result, target);
        Assert.Equal(["is Poisoned", "is killed"], messages);
        // effhndlr.pas:1425-1426: no pause on the message, then PauseOnly.
        var poisonedIndex = IndexOf(result, target, "is Poisoned");
        Assert.False(
            ((CombatCreatureMessageEvent)result.Events[poisonedIndex]).Pause);
        Assert.IsType<CombatPauseEvent>(result.Events[poisonedIndex + 1]);
        Assert.Equal(1, result.AmountApplied);
        Assert.Equal(KnownEffectIds.Poisoned, result.EffectApplied);
        // spellTbl[68] effect 0: ResolveSpell prints nothing.
        Assert.Empty(TargetMessages(result));
        random.AssertExhausted();
    }

    [Fact]
    public void ASavedPoisonSaveLeavesTheTargetUnharmed()
    {
        var target = Target(2, "Orc");
        var (session, caster) = CreateEncounter([target], level: 7);
        // ResolveSpell's save fails, but it decides nothing.
        var random = new SequenceRandom(Fails, Saves);

        var result = Dispatch(session, caster, target, random);

        Assert.False(target.Character.HasEffect(KnownEffectIds.Poisoned));
        Assert.True(target.IsInPlay);
        Assert.Equal(20, target.Character.CurrentHitPoints);
        Assert.Empty(CreatureMessages(result, target));
        Assert.Equal(0, result.AmountApplied);
        Assert.Null(result.EffectApplied);
        random.AssertExhausted();
    }

    [Fact]
    public void PoisonResistanceStrengthIsAddedToTheSave()
    {
        var target = Target(2, "Orc");
        // effhndlr.pas:1419-1423: saveMod 0 is not negative, so the
        // strength is added: 5 + 6 = 11 against 10.
        target.Character.AddEffect(new(KnownEffectIds.PoisonResistance, 0, 6, 0));
        var (session, caster) = CreateEncounter([target], level: 7);
        var random = new SequenceRandom(Saves, Fails);

        Dispatch(session, caster, target, random);

        Assert.False(target.Character.HasEffect(KnownEffectIds.Poisoned));
        Assert.True(target.IsInPlay);
        random.AssertExhausted();
    }

    [Fact]
    public void ThePoisonedTargetIsTheCastersCombatTarget()
    {
        // effhndlr.pas:1418 reads curChar^.combatAddr^.target, not
        // spellTargets[1]; ResolveSpell's save is still rolled for the pick.
        var picked = Target(2, "Orc");
        var combatTarget = Target(3, "Kobold");
        var (session, caster) = CreateEncounter([picked, combatTarget], level: 7);
        var random = new SequenceRandom(Saves, Fails);
        var cast = new CombatSpellCastOutcome(
            Poison,
            caster.Character.Identity.Id,
            picked.Character.Identity.Id,
            Delayed: false,
            Completed: true);
        caster.Target = combatTarget.Character.Identity.Id;

        var result = new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                random)
            .Dispatch(session, cast);

        Assert.False(picked.Character.HasEffect(KnownEffectIds.Poisoned));
        Assert.True(picked.IsInPlay);
        Assert.True(combatTarget.Character.HasEffect(KnownEffectIds.Poisoned));
        Assert.False(combatTarget.IsInPlay);
        var application = Assert.Single(result.SideApplications!);
        Assert.Same(picked, application.Target);
        random.AssertExhausted();
    }

    [Theory]
    // CheckSpellResistance (fxengine.pas:348-365): chance is the
    // resistance plus (11 - GetCasterLevel) * 5 = 10 + 8 * 5 = 50.
    [InlineData(50, false)]
    [InlineData(51, true)]
    public void MagicResistanceCanKeepThePoisonOff(int d100, bool poisoned)
    {
        var target = Target(2, "Orc");
        target.Character.Runtime.MagicResistance = 10;
        var (session, caster) = CreateEncounter([target], level: 3);
        // ResolveSpell's save; with damage 0 and effect 0 it draws no
        // d100 (magic.pas:866-867). Then condition 9's d100
        // (magic.pas:2035), then PoisonTarget's save only when the effect
        // is still pending.
        int[] draws = poisoned
            ? [Saves, d100, Fails]
            : [Saves, d100];
        var random = new SequenceRandom(draws);

        Dispatch(session, caster, target, random);

        Assert.Equal(
            poisoned,
            target.Character.HasEffect(KnownEffectIds.Poisoned));
        Assert.Equal(!poisoned, target.IsInPlay);
        random.AssertExhausted();
    }

    [Fact]
    public void AReflectedSpellStillPoisonsTheCombatTarget()
    {
        // SOURCE DEFECT (effhndlr.pas:1582-1589): EffReflectSpell's d10 of
        // 1 (area 4 is below 8) rewrites spellTargets, but SpellPoison
        // holds the combat target in p, and PoisonTarget reads the combat
        // target again (effhndlr.pas:1418).
        var target = Target(2, "Orc");
        target.Character.AddEffect(new(KnownEffectIds.ReflectSpell, 0, 0, 0));
        var (session, caster) = CreateEncounter([target], level: 7);
        caster.Character.SavingThrows.Set(0, SaveTarget);
        // ResolveSpell's save; the shared condition 6 PORT DEFECT's d10
        // (CombatIncomingDamageEffectService runs condition 6 with damage
        // 0, magic.pas:866-867 does not); condition 9's d10 of 1; then
        // PoisonTarget's save.
        var random = new SequenceRandom(Saves, 2, 1, Fails);

        Dispatch(session, caster, target, random);

        Assert.True(target.Character.HasEffect(KnownEffectIds.Poisoned));
        Assert.False(target.IsInPlay);
        Assert.False(caster.Character.HasEffect(KnownEffectIds.Poisoned));
        Assert.True(caster.IsInPlay);
        random.AssertExhausted();
    }

    [Fact]
    public void CancelDamageKeepsThePoisonOff()
    {
        // Condition 9 runs EffCancelDamage (effhndlr.pas:1350-1354), whose
        // NullifyAttack(0) clears currentEffectId, so line 2036 skips the
        // handler and no second save is rolled.
        var target = Target(2, "Orc");
        target.Character.AddEffect(new(KnownEffectIds.CancelDamage, 0, 0, 0));
        var (session, caster) = CreateEncounter([target], level: 7);
        var random = new SequenceRandom(Saves);

        var result = Dispatch(session, caster, target, random);

        Assert.False(target.Character.HasEffect(KnownEffectIds.Poisoned));
        Assert.True(target.IsInPlay);
        Assert.Equal(0, result.AmountApplied);
        random.AssertExhausted();
    }

    private static CombatSpellEffectResult Dispatch(
        CombatSession session,
        CombatantState caster,
        CombatantState target,
        IRandom random)
    {
        var cast = new CombatSpellCastOutcome(
            Poison,
            caster.Character.Identity.Id,
            target.Character.Identity.Id,
            Delayed: false,
            Completed: true);
        // cbtacts.pas:1073: SelectSpellTarget sets the combat target to the
        // creature picked.
        caster.Target = target.Character.Identity.Id;
        return new CombatSpellEffectDispatcher(
                SourceCombatSpellCatalog.Create(),
                random)
            .Dispatch(session, cast);
    }

    private static string[] CreatureMessages(
        CombatSpellEffectResult result,
        CombatantState creature) =>
        result.Events
            .OfType<CombatCreatureMessageEvent>()
            .Where(step => step.Creature == creature.Character.Identity.Id)
            .Select(step => step.Text)
            .ToArray();

    private static int IndexOf(
        CombatSpellEffectResult result,
        CombatantState creature,
        string text)
    {
        for (var index = 0; index < result.Events.Count; index++)
        {
            if (result.Events[index] is CombatCreatureMessageEvent message &&
                message.Creature == creature.Character.Identity.Id &&
                message.Text == text)
            {
                return index;
            }
        }
        throw new InvalidOperationException($"No '{text}' message.");
    }

    private static string[] TargetMessages(CombatSpellEffectResult result) =>
        (result.SideApplications ?? [])
            .SelectMany(application => application.PresentationEvents)
            .Where(step => step.Kind == SpellPresentationEventKind.TargetMessage)
            .Select(step => step.Text ?? string.Empty)
            .ToArray();

    private static (CombatSession Session, CombatantState Caster) CreateEncounter(
        IReadOnlyList<CombatantState> targets,
        int level)
    {
        var caster = Combatant(1, "Caster", new(1, 5), CombatSide.Player);
        // spellTbl[68] castClass 0 (cleric).
        caster.Character.Progression.SetClassLevel(0, (sbyte)level);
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
        return (session, caster);
    }

    private static CombatantState Target(int id, string name)
    {
        var target = Combatant(id, name, new(1 + id, 5), CombatSide.Enemy);
        target.Character.SavingThrows.Set(0, SaveTarget);
        return target;
    }

    private static CombatantState Combatant(
        int id,
        string name,
        CombatPosition position,
        CombatSide side)
    {
        var character = new Character(
            new CharacterIdentity(
                new(id),
                name,
                Race.Human,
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
        character.Runtime.Hostile = side == CombatSide.Player ? (sbyte)0 : (sbyte)1;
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
