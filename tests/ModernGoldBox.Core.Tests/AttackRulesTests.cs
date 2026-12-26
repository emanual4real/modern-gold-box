using ModernGoldBox.Core.Combat;
using Xunit;

namespace ModernGoldBox.Core.Tests;

// cbtacts.pas RollAttacks (CoK 773-873, DKK 781-873), CalcWeaponDamage (272-287, 307-321), IsBackstab (1319-1345, 1255-1280),
// ApplyRangePenalty (967-985, 967-990), NoteAttackDirection (875-888, 873-885); fxengine.pas AttackRoll (562-587, 604-629).
public sealed class AttackRulesTests
{
    private sealed class Body : ICombatCharacter
    {
        public ModernGoldBox.Core.Characters.CreatureStatus Status { get; set; }

        public string Name => "Body";
        public bool InPlay { get; set; } = true;
        public int CurrentHitPoints { get; set; } = 20;
        public int MaximumHitPoints => 20;
        public byte Dexterity => 10;
        public byte SecondaryAttackRate => 0;
        public byte AttackLevel => 0;
        public byte IconDimensions { get; set; } = 1;
    }

    private sealed class Script(params int[] values) : IRandom
    {
        private readonly Queue<int> values = new(values);

        public int Next(int minimumInclusive, int maximumInclusive) => values.Dequeue();
    }

    private sealed class Host : IAttackHost<CombatCreature>
    {
        public List<string> Log { get; } = [];
        public bool Helpless { get; set; }
        public int Thief { get; set; }
        public byte? Range { get; set; }
        public int Bonus { get; set; } = 40;
        public Action<CombatCreature, CombatCreature>? OnDamage { get; set; }
        public Action? OnRoll { get; set; }

        public int AttackRoll { get; set; }
        public int Damage { get; set; }
        public bool IsHelpless(CombatCreature creature) => Helpless;
        public int Distance(CombatCreature from, CombatCreature to) => Math.Max(Math.Abs(from.X - to.X), Math.Abs(from.Y - to.Y));
        public byte? ReadiedRange(CombatCreature creature) => Range;
        public int BackstabLevel(CombatCreature attacker) => Thief;
        public void PrepareAttack(CombatCreature attacker, CombatCreature defender) => Log.Add("prepare");
        public byte FrontDefense(CombatCreature defender) => 50;
        public byte RearDefense(CombatCreature defender) => 48;
        public void RemoveInvisibility(CombatCreature creature) => Log.Add("visible");
        public void ApplyAttackRollEffects(CombatCreature attacker, CombatCreature defender) => OnRoll?.Invoke();
        public int AttackBonus(CombatCreature attacker) => Bonus;
        public AttackDice Dice(CombatCreature attacker, CombatCreature defender, int form) => new(1, 8, (sbyte)form);
        public void ApplyDamageEffects(CombatCreature attacker, CombatCreature defender) => OnDamage?.Invoke(attacker, defender);
        public void HitLanded(CombatCreature attacker, CombatCreature defender)
        {
        }

        public void ProcessResult(
            CombatCreature attacker, CombatCreature defender, AttackManner manner, byte damage, byte shownDamage, bool hit)
        {
            Log.Add($"{manner} {damage} {hit}");
            var body = (Body)defender.Character;
            body.CurrentHitPoints -= damage;
            body.InPlay &= body.CurrentHitPoints > 0;
        }

        public void TriggerHitEffects(CombatCreature attacker, CombatCreature defender, int form) => Log.Add($"effects {form}");
        public void EndActions(CombatCreature creature) => Log.Add("end");
    }

    private static CombatCreature At(int x, byte first = 1, byte second = 0) =>
        new(new Body()) { X = x, Y = 5, AttacksLeft1 = first, AttacksLeft2 = second, AttackForm = 2, SweepTargets = 3 };

    private static AttackSummary Roll(
        Host host, CombatCreature attacker, CombatCreature defender, bool fromBehind = false, params int[] rolls) =>
        new AttackRules<CombatCreature>(host, new Script(rolls)).RollAttacks(attacker, defender, fromBehind);

    [Fact]
    public void TheSecondFormSwingsFirstAndEachHitRunsItsEffects()
    {
        var host = new Host();
        var attacker = At(10, first: 1, second: 1);

        var done = Roll(host, attacker, At(11), rolls: [15, 3, 15, 4]);

        Assert.Equal(new AttackSummary(true, AttackManner.Normal, 1, 1, 1, 1), done);
        Assert.Equal(["prepare", "visible", "Normal 5 True", "effects 2", "visible", "Normal 5 True", "effects 1", "end"], host.Log);
        Assert.Equal(0, attacker.SweepTargets);
        Assert.True(attacker.Attacked);
    }

    [Fact]
    public void OnlyMissesGiveOneMissLine()
    {
        var host = new Host();

        var done = Roll(host, At(10, first: 2), At(11), rolls: [1, 1]);

        Assert.Equal(2, done.PrimaryAttacks);
        Assert.Equal(["Normal 0 False"], host.Log.Where(line => line.StartsWith("Normal", StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData(9, false)]
    [InlineData(10, true)]
    [InlineData(20, true)]
    public void TheRollAndBonusMustReachTheDefense(int roll, bool hit) =>
        Assert.Equal(
            hit,
            new AttackRules<CombatCreature>(new Host(), new Script(roll)).RollToHit(At(10), At(11), 50));

    [Fact]
    public void ANegativeRollMissesWhateverTheBonus()
    {
        var host = new Host { Bonus = 200 };
        host.OnRoll = () => host.AttackRoll = -1;

        Assert.False(new AttackRules<CombatCreature>(host, new Script(20)).RollToHit(At(10), At(11), 0));
    }

    [Fact]
    public void AFallenDefenderLeavesTheOtherAttacks()
    {
        var host = new Host();
        var defender = At(11);
        ((Body)defender.Character).CurrentHitPoints = 1;
        var attacker = At(10, first: 2);

        var done = Roll(host, attacker, defender, rolls: [15, 3]);

        Assert.False(done.Done);
        Assert.Equal(1, attacker.AttacksLeft1);
        Assert.DoesNotContain("end", host.Log);
    }

    [Fact]
    public void AFallenAttackerLosesThatFormOnly()
    {
        // CoK cbtacts.pas:852-856, DKK 857-861: a SOURCE DEFECT, the next form still swings.
        var host = new Host { OnDamage = (attacker, _) => ((Body)attacker.Character).InPlay = false };

        var done = Roll(host, At(10, first: 1, second: 3), At(11), rolls: [15, 1, 15, 1]);

        Assert.True(done.Done);
        Assert.Equal(1, done.SecondaryAttacks);
        Assert.Equal(1, done.PrimaryAttacks);
    }

    [Fact]
    public void AHelplessDefenderIsSlain()
    {
        var host = new Host { Helpless = true };
        var attacker = At(10, first: 2);

        var done = Roll(host, attacker, At(11));

        Assert.Equal(AttackManner.SlayHelpless, done.Manner);
        Assert.Equal(["SlayHelpless 25 True", "visible", "end"], host.Log);
        Assert.Equal(0, attacker.AttacksLeft1);
    }

    [Theory]
    [InlineData(1, 2)]
    [InlineData(4, 2)]
    [InlineData(5, 3)]
    [InlineData(9, 4)]
    public void ABackstabUsesTheRearClassAndMultipliesTheDamage(int level, int multiplier)
    {
        var host = new Host { Thief = level };
        var defender = At(11);
        defender.AttacksTaken = 2;
        defender.Facing = GridDirection.East;

        // The rear class 48 less 4 is 44, which 4 + 40 reaches.
        var done = Roll(host, At(10), defender, rolls: [4, 1]);

        Assert.Equal(AttackManner.Backstab, done.Manner);
        Assert.Contains($"Backstab {2 * multiplier} True", host.Log);
    }

    [Theory]
    [InlineData(5, AttackManner.FromBehind)]
    [InlineData(4, AttackManner.Normal)]
    public void WideAnglesTurnTheAttackToTheBack(byte angles, AttackManner manner)
    {
        var defender = At(11);
        defender.AttacksTaken = 2;
        defender.AttackAngles = angles;
        defender.Facing = GridDirection.East;

        Assert.Equal(manner, Roll(new Host(), At(10), defender, rolls: [1]).Manner);
    }

    // Range 3 and below has a band of 0, so any distance adds both parts, beside the target too.
    [Theory]
    [InlineData(1, 3, 5)]
    [InlineData(1, 6, 0)]
    [InlineData(2, 6, 2)]
    [InlineData(3, 6, 5)]
    [InlineData(9, 1, 0)]
    public void ARangedWeaponLosesAccuracyByBands(int distance, byte range, int penalty)
    {
        var host = new Host { Range = range };

        Assert.Equal(10 + penalty, new AttackRules<CombatCreature>(host, new Script()).AddRangePenalty(At(0), At(distance), 10));
    }

    [Fact]
    public void NotingAnAttackAddsItsAngle()
    {
        var defender = At(10);
        defender.Facing = GridDirection.North;

        AttackFacing.Note(At(12), defender);
        AttackFacing.Note(At(8), defender);

        Assert.Equal(2, defender.AttacksTaken);
        Assert.Equal(4, defender.AttackAngles);
    }

    [Theory]
    [InlineData(1, false, true, GridDirection.West)]
    [InlineData(1, false, false, GridDirection.East)]
    [InlineData(2, false, true, GridDirection.North)]
    [InlineData(1, true, true, GridDirection.North)]
    public void TheDefenderTurnsToItsFirstAttacker(byte taken, bool behind, bool visible, GridDirection facing)
    {
        var attacker = At(10);
        var defender = At(11);
        defender.AttacksTaken = taken;
        defender.Facing = GridDirection.North;

        AttackFacing.Turn(attacker, defender, behind, visible);

        Assert.Equal(facing, defender.Facing);
        Assert.Equal(GridDirection.East, attacker.Facing);
    }
}
