using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Core.Tests;

// OVL16.PAS:1510-1551 and the tables at POOLVARS.PAS:1649 (DS:286F, DS:287D).
public sealed class PortraitRulesTests
{
    [Fact]
    public void HeadsAndBodiesGoRound()
    {
        var character = new PoolCharacter { Head = 13, Body = 11 };

        PortraitRules.NextHead(character);
        PortraitRules.NextBody(character);
        Assert.Equal((14, 12), (character.Head, character.Body));
        PortraitRules.NextHead(character);
        PortraitRules.NextBody(character);
        Assert.Equal((1, 1), (character.Head, character.Body));
    }

    // Head 14 reads past its table into the body table's first byte, 68.
    [Fact]
    public void TheBanksNameTheirPictureBlocks()
    {
        Assert.Equal((14, 12), (PortraitRules.HeadCount, PortraitRules.BodyCount));
        Assert.Equal((0, 67, 68), (PortraitRules.HeadBlock(1), PortraitRules.HeadBlock(13), PortraitRules.HeadBlock(14)));
        Assert.Equal((1, 37), (PortraitRules.BodyBlock(1), PortraitRules.BodyBlock(12)));
    }
}
