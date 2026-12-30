using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Tests;

public sealed class PartyAdditionRulesTests
{
    private const sbyte Good = 0;
    private const sbyte Evil = 2;

    private static PartyCandidate Who(string name, sbyte alignment = Good, bool paladin = false, bool ranger = false, byte npc = 0) =>
        new(name, 0, npc, alignment, paladin, ranger);

    [Fact]
    public void PaladinsAndEvilCharactersDoNotMix()
    {
        // chargen.pas:1219-1235 (CoK); both games by the user's decision of 2026-12-26.
        Assert.Equal(PartyAdditionFailure.PaladinWithEvil, PartyAdditionRules.Check(Who("P", paladin: true), [Who("E", Evil)], 1));
        Assert.Equal(PartyAdditionFailure.EvilWithPaladin, PartyAdditionRules.Check(Who("E", Evil), [Who("P", paladin: true)], 1));
    }

    [Fact]
    public void AnEvilNpcAndAPaladinDoNotRefuseEachOther()
    {
        // User decision 2026-12-26, for both games.
        var evil = Who("E", Evil, npc: 0x81);
        var paladin = Who("P", paladin: true);

        Assert.Equal(PartyAdditionFailure.None, PartyAdditionRules.Check(paladin, [evil], 1));
        Assert.Equal(PartyAdditionFailure.None, PartyAdditionRules.Check(evil, [paladin], 1));
    }

    [Fact]
    public void ARefusalWithAMessageComesBeforeTheSilentLimits()
    {
        var full = Enumerable.Range(0, 6).Select(i => Who($"R{i}", ranger: i < 3)).ToArray();

        Assert.Equal(PartyAdditionFailure.RangerLimit, PartyAdditionRules.Check(Who("X", ranger: true), full, 6));
        Assert.Equal(PartyAdditionFailure.PlayerLimit, PartyAdditionRules.Check(Who("X"), full, 6));
        Assert.Equal(PartyAdditionFailure.None, PartyAdditionRules.Check(Who("N", npc: 0x80), full, 7));
        Assert.Equal(PartyAdditionFailure.PartyLimit, PartyAdditionRules.Check(Who("N", npc: 0x80), full, 8));
    }
}
