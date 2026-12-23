using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// cbtacts.pas:1114-1248 SelectCombatTargets, the type-5 and separate-pick
/// branches.
/// </summary>
public sealed class CombatSpellTargetSelectionTests
{
    // Lines 1127-1215: the case is on area and $F; 0, 8..14 and 15 have
    // their own branches, 5 is weighted, every other low nibble takes
    // (area and 3) + 1 separate picks. Whole byte domain.
    [Fact]
    public void AreaLowNibbleSelectsTheBranchForEveryAreaByte()
    {
        for (var area = 0; area <= 255; area++)
        {
            var definition = Spell(40, (byte)area);
            var nibble = area & 0x0F;
            var picks = nibble is not (0 or 5 or >= 8);
            Assert.Equal(
                nibble is not (0 or >= 8),
                CombatSpellTargetSelection.UsesPicks(definition));
            Assert.Equal(
                picks ? (area & 3) + 1 : null,
                CombatSpellTargetSelection.SeparatePickCount(definition));
        }
    }

    // Hold Person 23 (area 6) and 49 (area 7): 3 and 4 picks
    // (KnownSpellDefinitions; line 1216).
    [Theory]
    [InlineData(23, 3)]
    [InlineData(49, 4)]
    [InlineData(94, 4)]
    public void HoldSpellsTakeTheirSourcePickCount(byte spell, int picks)
    {
        var definition = KnownSpellDefinitions.All.Single(
            candidate => candidate.Id == SpellId.FromChampions(spell));
        Assert.Equal(
            picks,
            CombatSpellTargetSelection.SeparatePickCount(definition));
    }

    // Lines 1216-1247: each new pick is kept and counts down; the last
    // pick is the aim cell (lines 1228-1229); cast when any pick was made.
    [Fact]
    public void SeparatePicksEndAfterTheirCount()
    {
        var (caster, a, b, c) = Creatures();
        var selection = CombatSpellTargetSelection.Begin(
            Spell(40, 6), caster, computer: false, new FixedRandom(1));

        Assert.Equal(3, selection.Remaining);
        Assert.Equal(CombatSpellPickResult.Added, selection.Offer(a));
        Assert.Equal(CombatSpellPickResult.Added, selection.Offer(b));
        Assert.False(selection.Complete);
        Assert.Equal(CombatSpellPickResult.Added, selection.Offer(c));

        Assert.True(selection.Complete);
        Assert.True(selection.Cast);
        Assert.Equal([a, b, c], selection.Targets);
        Assert.Same(c, selection.AimTarget);
    }

    // Lines 1231-1234: the player's repeat prints and costs nothing.
    [Fact]
    public void PlayersRepeatedPickIsRefusedWithoutUsingAPick()
    {
        var (caster, a, _, _) = Creatures();
        var selection = CombatSpellTargetSelection.Begin(
            Spell(40, 5 + 1), caster, computer: false, new FixedRandom(1));

        selection.Offer(a);
        Assert.Equal(
            CombatSpellPickResult.AlreadyTargeted,
            selection.Offer(a));
        Assert.Equal(2, selection.Remaining);
        Assert.Equal([a], selection.Targets);
    }

    // Line 1236: the computer's repeat uses a pick up silently.
    [Fact]
    public void ComputersRepeatedPickUsesAPick()
    {
        var (caster, a, _, _) = Creatures();
        var selection = CombatSpellTargetSelection.Begin(
            Spell(40, 6), caster, computer: true, new FixedRandom(1));

        selection.Offer(a);
        Assert.Equal(CombatSpellPickResult.Repeated, selection.Offer(a));
        Assert.Equal(1, selection.Remaining);
        Assert.Equal(CombatSpellPickResult.Repeated, selection.Offer(a));
        Assert.True(selection.Complete);
        Assert.Equal([a], selection.Targets);
    }

    // Lines 1222-1224 and 1232: Hold Person refuses the caster with
    // 'Cannot target yourself'; another spell takes the caster.
    [Theory]
    [InlineData(23, false)]
    [InlineData(49, false)]
    [InlineData(94, true)]
    public void HoldPersonRefusesTheCaster(byte spell, bool accepted)
    {
        var (caster, _, _, _) = Creatures();
        var selection = CombatSpellTargetSelection.Begin(
            Spell(spell, 6), caster, computer: false, new FixedRandom(1));

        Assert.Equal(
            accepted
                ? CombatSpellPickResult.Added
                : CombatSpellPickResult.CannotTargetSelf,
            selection.Offer(caster));
    }

    // SOURCE DEFECT (lines 1231-1234): the caster picked twice for a spell
    // that accepts it gets 'Cannot target yourself', not 'Already been
    // targeted'.
    [Fact]
    public void CasterPickedTwiceGetsTheSelfMessage()
    {
        var (caster, _, _, _) = Creatures();
        var selection = CombatSpellTargetSelection.Begin(
            Spell(40, 6), caster, computer: false, new FixedRandom(1));

        selection.Offer(caster);
        Assert.Equal(
            CombatSpellPickResult.CannotTargetSelf,
            selection.Offer(caster));
    }

    // Lines 1238-1245: leaving the aim menu ends the picks; no pick means
    // no cast, and the aim stays on the caster's cell (line 1126).
    [Fact]
    public void CancellingSeparatePicksCastsOnlyWithPicks()
    {
        var (caster, a, _, _) = Creatures();
        var empty = CombatSpellTargetSelection.Begin(
            Spell(40, 6), caster, computer: false, new FixedRandom(1));
        empty.Cancel();
        Assert.True(empty.Complete);
        Assert.False(empty.Cast);
        Assert.Same(caster, empty.AimTarget);

        var one = CombatSpellTargetSelection.Begin(
            Spell(40, 6), caster, computer: false, new FixedRandom(1));
        one.Offer(a);
        one.Cancel();
        Assert.True(one.Cast);
        Assert.Equal([a], one.Targets);
    }

    // Line 1144: limit := RollDice(2, 4), two rolls of 1..4.
    [Theory]
    [InlineData(1, 2)]
    [InlineData(3, 6)]
    [InlineData(4, 8)]
    public void WeightedBudgetIsTwoD4(int roll, int budget)
    {
        var (caster, _, _, _) = Creatures();
        var selection = CombatSpellTargetSelection.Begin(
            Spell(81, 5), caster, computer: false, new FixedRandom(roll));
        Assert.Equal(budget, selection.Limit);
    }

    // Lines 1141-1142: Faerie Fire's budget is GetCasterLevel(79).
    [Fact]
    public void FaerieFireBudgetIsTheCasterLevel()
    {
        var (caster, _, _, _) = Creatures();
        var selection = CombatSpellTargetSelection.Begin(
            Spell(79, 5),
            caster,
            computer: false,
            new FixedRandom(1),
            casterLevel: 7);
        Assert.Equal(7, selection.Limit);
    }

    // Lines 1158-1163, every levelHighest byte: 0 and 1 weigh 1, 2 weighs
    // 2, 3 weighs 4, the rest 8.
    [Fact]
    public void WeightByHighestLevelForEveryLevelByte()
    {
        for (var level = 0; level <= 255; level++)
        {
            var (caster, a, _, _) = Creatures();
            a.Character.Progression.HighestLevel = unchecked((sbyte)level);
            var selection = CombatSpellTargetSelection.Begin(
                Spell(81, 5), caster, computer: false, new FixedRandom(4));
            selection.Offer(a);
            Assert.Equal(
                level switch { 0 or 1 => 1, 2 => 2, 3 => 4, _ => 8 },
                selection.Total);
        }
    }

    // Lines 1164-1168, every iconDimensions byte: 1 weighs 1, 2 and 3
    // weigh 2, 4 weighs 4; the case has no else, so the rest weigh 0.
    [Fact]
    public void FaerieFireWeightByIconForEveryIconByte()
    {
        for (var icon = 0; icon <= 255; icon++)
        {
            var (caster, _, _, _) = Creatures();
            var target = Creature(9, CombatSide.Enemy, new(9, 9), (byte)icon);
            var selection = CombatSpellTargetSelection.Begin(
                Spell(79, 5),
                caster,
                computer: false,
                new FixedRandom(1),
                casterLevel: 200);
            selection.Offer(target);
            Assert.Equal(
                icon switch { 1 => 1, 2 or 3 => 2, 4 => 4, _ => 0 },
                selection.Total);
        }
    }

    // Lines 1170-1171: only a second or later pick past the budget stops;
    // the pick that crosses it is kept.
    [Fact]
    public void WeightedPicksStopOnTheSecondPickPastTheBudget()
    {
        var (caster, a, b, c) = Creatures();
        a.Character.Progression.HighestLevel = 9;
        b.Character.Progression.HighestLevel = 1;
        c.Character.Progression.HighestLevel = 1;
        var selection = CombatSpellTargetSelection.Begin(
            Spell(81, 5), caster, computer: false, new FixedRandom(1));

        Assert.Equal(2, selection.Limit);
        selection.Offer(a);
        Assert.False(selection.Complete);
        selection.Offer(b);

        Assert.True(selection.Complete);
        Assert.Equal([a, b], selection.Targets);
    }

    [Fact]
    public void WeightedPicksContinueWhileWithinTheBudget()
    {
        var (caster, a, b, c) = Creatures();
        var selection = CombatSpellTargetSelection.Begin(
            Spell(81, 5), caster, computer: false, new FixedRandom(2));

        selection.Offer(a);
        selection.Offer(b);
        Assert.False(selection.Complete);
        selection.Offer(c);
        Assert.False(selection.Complete);
        Assert.Equal(3, selection.Total);
    }

    // Lines 1172-1175 and 1179: the computer's repeat costs a point of
    // budget and ends the loop at 0; the player's repeat only prints.
    [Fact]
    public void WeightedRepeatsCostTheComputerBudget()
    {
        var (caster, a, _, _) = Creatures();
        var computer = CombatSpellTargetSelection.Begin(
            Spell(81, 5), caster, computer: true, new FixedRandom(1));
        computer.Offer(a);
        Assert.Equal(CombatSpellPickResult.Repeated, computer.Offer(a));
        Assert.Equal(1, computer.Limit);
        computer.Offer(a);
        Assert.True(computer.Complete);

        var player = CombatSpellTargetSelection.Begin(
            Spell(81, 5), caster, computer: false, new FixedRandom(1));
        player.Offer(a);
        Assert.Equal(
            CombatSpellPickResult.AlreadyTargeted,
            player.Offer(a));
        Assert.Equal(2, player.Limit);
        Assert.False(player.Complete);
    }

    // Lines 1124 and 1178: type 5 keeps cast True even when the first
    // pick fails.
    [Fact]
    public void WeightedCancelStillCasts()
    {
        var (caster, _, _, _) = Creatures();
        var selection = CombatSpellTargetSelection.Begin(
            Spell(81, 5), caster, computer: false, new FixedRandom(1));
        selection.Cancel();

        Assert.True(selection.Complete);
        Assert.True(selection.Cast);
        Assert.Empty(selection.Targets);
        Assert.Same(caster, selection.AimTarget);
    }

    [Fact]
    public void AreasWithTheirOwnBranchesAreRejected()
    {
        var (caster, _, _, _) = Creatures();
        Assert.Throws<ArgumentException>(() =>
            CombatSpellTargetSelection.Begin(
                Spell(40, 9), caster, computer: false, new FixedRandom(1)));
    }

    private static SpellDefinition Spell(byte id, byte area) =>
        new(SpellId.FromChampions(id), 1, Area: area);

    private static (CombatantState, CombatantState, CombatantState, CombatantState)
        Creatures() =>
        (Creature(1, CombatSide.Player, new(1, 1)),
         Creature(2, CombatSide.Enemy, new(3, 1)),
         Creature(3, CombatSide.Enemy, new(4, 1)),
         Creature(4, CombatSide.Enemy, new(5, 1)));

    private static CombatantState Creature(
        int id,
        CombatSide side,
        CombatPosition position,
        byte iconDimensions = 1) =>
        new(
            new Character(
                new CharacterIdentity(
                    new(id),
                    $"Creature {id}",
                    Race.Human,
                    CharacterClass.Fighter,
                    0,
                    0),
                new(),
                new())
            {
                Appearance = new() { IconDimensions = iconDimensions },
            },
            side,
            position,
            side == CombatSide.Player);

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) =>
            Math.Clamp(value, minimumInclusive, maximumInclusive);
    }
}
