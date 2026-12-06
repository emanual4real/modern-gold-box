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

    [Fact]
    public void StoresCombatEncounterRegisters()
    {
        var state = new KrynnWorldState();

        state.SetEncounterDistance(7);
        state.SetEncounterMorale(73);
        state.SetCombatResult(0x81);
        state.SetMonstersDefeated(12);
        state.SetMoveLocked(255);
        state.SetSearchFlags(3);
        state.SetSurpriseMask(2);
        state.SetPartyMovementModifier(6);
        state.SetPreviousEclId(27);

        Assert.Equal(7, state.EncounterDistance);
        Assert.Equal(73, state.EncounterMorale);
        Assert.Equal(0x81, state.CombatResult);
        Assert.Equal(12, state.MonstersDefeated);
        Assert.Equal(255, state.MoveLocked);
        Assert.Equal(3, state.SearchFlags);
        Assert.Equal(2, state.SurpriseMask);
        Assert.Equal(6, state.PartyMovementModifier);
        Assert.Equal(27, state.PreviousEclId);
    }
}
