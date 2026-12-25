using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;
using Krynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// The computer's spell choice. DECIDED (user, 2026-12-24, CB-8b to CB-8f and CH-12): DKK's cbtacts.pas:1005 and 1921-2054 and
/// combatai.pas:148-249 over CoK's table, with CoK's FindCureTarget (cbtacts.pas:1001-1047).
/// </summary>
public sealed class ChampionsComputerSpellsTests
{
    [Theory]
    // cbtacts.pas:1039-1042: a body beside the caster is preferred unless
    // the most wounded creature found is below 8 hit points.
    [InlineData(8, CreatureStatus.Dying, true)]
    [InlineData(7, CreatureStatus.Dying, false)]
    [InlineData(9, CreatureStatus.Unconscious, true)]
    // Lines 1033-1034: dead bodies are passed over.
    [InlineData(8, CreatureStatus.Dead, false)]
    public void CureLightWoundsWeighsAnAdjacentBodyAgainstTheWounded(
        int allyHitPoints,
        CreatureStatus bodyStatus,
        bool picksBody)
    {
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var ally = Combatant(2, CombatSide.Player, new(2, 1));
        var fallen = Combatant(3, CombatSide.Player, new(1, 2));
        ally.Character.CurrentHitPoints = (byte)allyHitPoints;
        fallen.Character.CurrentHitPoints = 0;
        fallen.Character.Status = bodyStatus;
        fallen.Character.InPlay = false;
        var session = Session(caster, ally, fallen);
        session.RecordStartingBodies();

        var target = ChampionsComputerSpells.FindCureTarget(session, caster);

        Assert.Same(picksBody ? fallen : ally, target);
    }

    [Fact]
    public void CureLightWoundsPrefersTheCasterBelowHalf()
    {
        // cbtacts.pas:1024-1028: the scan ends on the caster's own cell
        // (direction 8), which wins below half its maximum even when an
        // ally has fewer hit points.
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var ally = Combatant(2, CombatSide.Player, new(2, 1));
        caster.Character.CurrentHitPoints = 4;
        ally.Character.CurrentHitPoints = 2;
        var session = Session(caster, ally);

        Assert.Same(
            caster,
            ChampionsComputerSpells.FindCureTarget(session, caster));
    }

    [Theory]
    // cbtacts.pas:2054 (DKK) RateSpell judges every creature in range; charhlp.pas:1389-1390 measures from the whole caster icon.
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(4, true)]
    public void RangeIsMeasuredFromTheWholeCasterIcon(byte iconSize, bool expected)
    {
        var caster = Combatant(1, CombatSide.Enemy, new(1, 1));
        caster.Character.Appearance = new() { IconDimensions = iconSize };
        var enemy = Combatant(2, CombatSide.Player, new(3, 1));
        var spells = Spells(Session(caster, enemy));

        Assert.Equal(expected, ComputerSpells.WorthCasting(spells, caster, (byte)SpellKind.CauseSeriousWounds));
    }

    [Theory]
    // cbtacts.pas:1996 (DKK): Sleep is for a creature below level 5 that is neither immune nor asleep already.
    [InlineData(1, EffectKind.None, true)]
    [InlineData(5, EffectKind.None, false)]
    [InlineData(1, EffectKind.Sleep, false)]
    public void SleepIsNotWastedOnOneItCannotTake(sbyte level, EffectKind effect, bool expected)
    {
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var enemy = Combatant(2, CombatSide.Enemy, new(3, 1));
        enemy.Character.Progression.HighestLevel = level;
        if (effect != EffectKind.None)
        {
            enemy.Character.AddEffect(new(new(effect), 1, 0, 0));
        }

        var spells = Spells(Session(caster, enemy));

        Assert.Equal(expected, ComputerSpells.WorthCasting(spells, caster, (byte)SpellKind.Sleep));
    }

    [Fact]
    public void AFriendlySpellPicksAnAllyAndAHostileOneAnEnemy()
    {
        // CH-12: AcquireTarget lists the caster's own side for a non-offensive spell.
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var enemy = Combatant(2, CombatSide.Enemy, new(3, 1));
        var spells = Spells(Session(caster, enemy));

        var friendly = ComputerSpells.PickTarget(spells, caster, (byte)SpellKind.ProtectionFromEvil);
        Assert.Same(caster, friendly);
        var hostile = ComputerSpells.PickTarget(spells, caster, (byte)SpellKind.CauseSeriousWounds);
        Assert.Null(hostile); // range 1, and the enemy is two cells off
    }

    [Fact]
    public void TheBestPrioritySpellWorthCastingIsPickedAndSlotZeroNever()
    {
        // combatai.pas:148-217: sorted by priority from slot 1; Cure Light Wounds has no one to heal here.
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        var enemy = Combatant(2, CombatSide.Enemy, new(3, 1));
        caster.Character.Spells.SetMemorized(0, new(SpellKind.Fireball));
        caster.Character.Spells.SetMemorized(1, new(SpellKind.ProtectionFromEvil));
        caster.Character.Spells.SetMemorized(2, new(SpellKind.CureLightWounds));
        var spells = Spells(Session(caster, enemy));

        Assert.Equal((byte)SpellKind.ProtectionFromEvil, spells.Pick(caster));
    }

    [Theory]
    // combatai.pas:238-245: d100 above 4 x (Fighter + Knight + Paladin + Ranger levels), then the priority at least a d5.
    [InlineData(21, 3, true)]
    [InlineData(20, 3, false)]
    [InlineData(21, 4, false)]
    public void TheSpellIsCastWhenBothDiceAllow(int percentile, int priorityRoll, bool expected)
    {
        var caster = Combatant(1, CombatSide.Player, new(1, 1));
        caster.Character.Progression.SetClassLevel((int)CharacterClass.Fighter, 5);

        Assert.Equal(
            expected,
            ComputerSpells.Casts(caster, (byte)SpellKind.BlessCleric, 3, new SequenceRandom(percentile, priorityRoll)));
    }

    // cbtacts.pas:2063-2170 (DKK) AimAreaSpell, decision CB-8e. Outdoors a fireball's radius is 2; an ally in the area counts -10.
    [Fact]
    public void AnAreaSpellIsAimedWhereItCoversEnemiesAndNoAlly()
    {
        var caster = Combatant(1, CombatSide.Player, new(2, 5));
        var ally = Combatant(2, CombatSide.Player, new(5, 5));
        var near = Combatant(3, CombatSide.Enemy, new(10, 5));
        var far = Combatant(4, CombatSide.Enemy, new(11, 5));
        var session = OpenSession(caster, ally, near, far);
        session.Combatants[0].Character.Progression.SetClassLevel((int)CharacterClass.Mage, 5);

        var cell = Spells(session).AimArea(caster, new(SpellKind.Fireball));

        Assert.NotNull(cell);
        var covered = session.CollectSpellTargets(cell.Value, iconSize: 1, 3).Select(entry => entry.Target).ToArray();
        Assert.Contains(near, covered);
        Assert.Contains(far, covered);
        Assert.DoesNotContain(ally, covered);
    }

    [Fact]
    public void AnAreaSpellWithNoCellWorthItHasNoAim()
    {
        // The one enemy stands beyond the nine cells the aim looks over.
        var caster = Combatant(1, CombatSide.Player, new(10, 6));
        var session = OpenSession(caster, Combatant(2, CombatSide.Enemy, new(30, 6)));

        Assert.Null(Spells(session).AimArea(caster, new(SpellKind.Fireball)));
    }

    [Theory]
    // cbtacts.pas:1069-1076 (DKK): a cell for an area of 8-14 other than 8 itself (Lightning Bolt); a creature otherwise.
    [InlineData(11, true)]
    [InlineData(9, true)]
    [InlineData(8, false)]
    [InlineData(15, false)]
    [InlineData(7, false)]
    public void OnlyAnAreaSpellIsAimedAtACell(byte targeting, bool expected) =>
        Assert.Equal(expected, ComputerSpells.AimsAtCell(targeting));

    private static CombatSession OpenSession(params CombatantState[] combatants) =>
        new(combatants, new FixedRandom(1), arenaMap: new OpenArena());

    private sealed class OpenArena : ICombatArenaMap
    {
        public int? GetMovementCost(CombatPosition position) => 1;

        public int GetBlockingLevel(CombatPosition position) => 0;

        public int GetClearance(CombatPosition position) => 1;

        public bool IsStinkingCloud(CombatPosition position) => false;
    }

    private static ChampionsComputerSpells Spells(CombatSession session) => new(session, new FixedRandom(1));

    private static CombatSession Session(
        params CombatantState[] combatants) =>
        new(combatants, new FixedRandom(1));

    private static CombatantState Combatant(
        int id,
        CombatSide side,
        CombatPosition position) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Target {id}",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                CurrentHitPoints = 10,
                MaximumHitPoints = 10,
                Progression = new()
                {
                    MovementBase = 12,
                },
            },
            side,
            position,
            side == CombatSide.Player);

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }

    private sealed class SequenceRandom(params int[] values) : IRandom
    {
        private int index;

        public int Next(int minimumInclusive, int maximumInclusive) => values[index++];
    }
}
