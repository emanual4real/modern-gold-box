using ChampionsOfKrynn.Core.Game;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class KrynnWorldStateTests
{
    [Fact]
    public void StoresSourceGameDelayWord()
    {
        var state = new KrynnWorldState();

        state.SetGameDelay(9);

        Assert.Equal(9, state.GameDelay);
        Assert.Equal(0x09, state.Zone0[0x1F8]);
        Assert.Equal(0, state.Zone0[0x1F9]);
    }

    [Fact]
    public void RejectsGameDelayAboveSourceRange()
    {
        var state = new KrynnWorldState();

        Assert.Throws<ArgumentOutOfRangeException>(
            () => state.SetGameDelay(10));
    }

    [Fact]
    public void StoresSourceAttackedAllyWord()
    {
        var state = new KrynnWorldState();

        state.SetAttackedAlly(true);

        Assert.True(state.AttackedAlly);
        Assert.Equal(1, state.Zone1[0x666]);
        state.SetAttackedAlly(false);
        Assert.False(state.AttackedAlly);
    }
}
