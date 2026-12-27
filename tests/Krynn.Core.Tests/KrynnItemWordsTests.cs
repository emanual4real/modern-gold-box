using Krynn.Core.Items;

namespace Krynn.Core.Tests;

// Expectations come from CoK gdconsts.pas:nameParts (403) and DKK gdconsts.pas:itemNameParts (1292).
public sealed class KrynnItemWordsTests
{
    [Fact]
    public void AGamesOwnWordsFillTheThreeIdsTheGamesDoNotShare()
    {
        var words = KrynnItemWords.ForGame("Dust", "Disappearance", "Opening");

        Assert.Equal(123, words.Count);
        Assert.Equal("Battle Axe", words[0]);
        Assert.Equal(["Proof vs Poison", "Dust", "Disappearance", "Disruption"], words.Skip(73).Take(4));
        Assert.Equal("Opening", words[95]);
        Assert.Equal("Jewelry", words[122]);
        Assert.DoesNotContain("", words);
    }

    [Fact]
    public void WordsAGameAddsFollowTheSharedOnes()
    {
        var words = KrynnItemWords.ForGame("Elixir Of Youth", "Eyes Of Charming", "Olin's", "Blank", "Item");

        Assert.Equal(125, words.Count);
        Assert.Equal(["Blank", "Item"], words.Skip(123));
    }
}
