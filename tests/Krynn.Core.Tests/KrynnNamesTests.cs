using Krynn.Core.Characters;

namespace Krynn.Core.Tests;

public sealed class KrynnNamesTests
{
    [Fact]
    public void ListsHaveTheSourcesLengths()
    {
        Assert.Equal(17, KrynnNames.Classes.Count);
        Assert.Equal(8, KrynnNames.Races.Count);
        Assert.Equal(9, KrynnNames.Alignments.Count);
        Assert.Equal(8, KrynnNames.ClassMaskBits.Count);
    }

    [Fact]
    public void AlignmentChoicesAreTheSixThatAreNotEvil()
    {
        Assert.Equal(
            ["Lawful Good", "Lawful Neutral", "Neutral Good", "True Neutral", "Chaotic Good", "Chaotic Neutral"],
            KrynnNames.AlignmentChoices.Select(id => KrynnNames.Alignments[id]));
    }

    [Fact]
    public void ClassNamesFollowTheIds()
    {
        Assert.Equal("Knight", KrynnNames.ClassName(7));
        Assert.Equal("Mage/Thief", KrynnNames.ClassName(16));
        Assert.Null(KrynnNames.ClassName(17));
    }
}
