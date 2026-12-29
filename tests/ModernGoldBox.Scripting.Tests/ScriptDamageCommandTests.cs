using ModernGoldBox.Scripting;

namespace ModernGoldBox.Scripting.Tests;

// Expectations come from PoR OVL03.PAS:1768-1860 and DKK eclvm.pas:1155-1246.
public sealed class ScriptDamageCommandTests
{
    private sealed class Host(bool saves = false, bool hits = true) : IScriptDamageHost
    {
        public List<(int Member, int Amount)> Hurts { get; } = [];

        public List<(int Member, int Kind, int Modifier)> Throws { get; } = [];

        public int Count => 3;

        public int Selected => 2;

        public ushort RollAmount() => 8;

        public int RollPlace() => 2;

        public bool Saves(int member, byte kind, byte modifier)
        {
            Throws.Add((member, kind, modifier));
            return saves;
        }

        public bool Hits(int member, byte level) => hits;

        public void Hurt(int member, ushort amount) => Hurts.Add((member, amount));
    }

    [Fact]
    public void WithoutTheSaveBitTheFirstOperandCountsAttacks()
    {
        var host = new Host();

        ScriptDamageCommand.Run(3, 5, host, modifierMask: 0x1F, halfFlag: 0);

        Assert.Equal([(1, 8), (1, 8), (1, 8)], host.Hurts);
    }

    [Fact]
    public void TheWholePartySavesEachForItself()
    {
        var host = new Host(saves: true);

        ScriptDamageCommand.Run(0x80 | 0x40 | 0x12, 3, host, modifierMask: 0x1F, halfFlag: 0);

        Assert.Empty(host.Hurts);
        Assert.Equal([(0, 3, 0x12), (1, 3, 0x12), (2, 3, 0x12)], host.Throws);
    }

    [Fact]
    public void ASaveHalvesWhereTheGameHasTheBit()
    {
        var host = new Host(saves: true);

        ScriptDamageCommand.Run(0x80 | 0x10, 1, host, modifierMask: 0x0F, halfFlag: 0x10);

        Assert.Equal([(1, 4)], host.Hurts);
        Assert.Equal([(1, 1, 0)], host.Throws);
    }

    [Theory]
    [InlineData(0x80, 0)]
    [InlineData(0x82, 1)]
    public void TheSelectedMemberSavesByTheKindLessOne(byte variable, int throws)
    {
        var host = new Host();

        ScriptDamageCommand.Run(0x80, variable, host, modifierMask: 0x1F, halfFlag: 0);

        Assert.Equal([(2, 8)], host.Hurts);
        Assert.Equal(throws, host.Throws.Count);
        Assert.All(host.Throws, thrown => Assert.Equal(1, thrown.Kind));
    }

    [Theory]
    [InlineData(5, 15, "  A is hit FOR 15 points of Damage.")]
    [InlineData(5, 16, "  A dies. ")]
    public void TheLineSaysDiesTenPastTheHitPoints(int hitPoints, int amount, string expected) =>
        Assert.Equal(expected, ScriptDamageCommand.HitText("A", hitPoints, (ushort)amount).Text);
}
