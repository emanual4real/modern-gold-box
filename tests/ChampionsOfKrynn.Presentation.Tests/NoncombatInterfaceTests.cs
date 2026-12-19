using ChampionsOfKrynn.Presentation.Status;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class NoncombatInterfaceTests
{
    [Fact]
    public void ThreeDViewDrawsTheFrameViewPartyAndPositionLine()
    {
        // charhlp.pas:DisplayNoncombatInterface, lines 1544-1551.
        var layout = NoncombatInterface.Describe(InterfaceState.View3D);

        Assert.Equal(NoncombatFrame.View, layout.Frame);
        Assert.Equal(NoncombatBackdrop.MapView, layout.Backdrop);
        Assert.True(layout.Party);
        Assert.True(layout.PositionAndTime);
        Assert.True(layout.ClearsEnteringLoop);
    }

    [Fact]
    public void ThreeDViewWithAnAreaViewLeavesTheInsetAlone()
    {
        // Line 1546: DisplayMapView only while zone0^.areaView is 0.
        var layout = NoncombatInterface.Describe(
            InterfaceState.View3D,
            areaView: true);

        Assert.Equal(NoncombatFrame.View, layout.Frame);
        Assert.Equal(NoncombatBackdrop.None, layout.Backdrop);
        Assert.True(layout.Party);
        Assert.True(layout.PositionAndTime);
    }

    [Theory]
    [InlineData(false, false, NoncombatBackdrop.MapView)]
    [InlineData(true, false, NoncombatBackdrop.None)]
    [InlineData(false, true, NoncombatBackdrop.None)]
    public void OverlandDrawsOnlyTheMap(
        bool areaView,
        bool pictureNine,
        NoncombatBackdrop expected)
    {
        // Lines 1552-1553: the map unless picture 9 is loaded or an area
        // view is up; no frame, party or position line.
        var layout = NoncombatInterface.Describe(
            InterfaceState.Overland,
            areaView: areaView,
            pictureNineLoaded: pictureNine);

        Assert.Equal(NoncombatFrame.None, layout.Frame);
        Assert.Equal(expected, layout.Backdrop);
        Assert.False(layout.Party);
        Assert.False(layout.PositionAndTime);
        Assert.False(layout.ClearsEnteringLoop);
    }

    [Theory]
    [InlineData(false, false, NoncombatFrame.None, NoncombatBackdrop.Picture)]
    [InlineData(true, false, NoncombatFrame.View, NoncombatBackdrop.Picture)]
    [InlineData(true, true, NoncombatFrame.View, NoncombatBackdrop.Portrait)]
    public void ShopOrTempleFrameAndPictureFollowTheFlags(
        bool drawFlag,
        bool view3d,
        NoncombatFrame frame,
        NoncombatBackdrop backdrop)
    {
        // Lines 1526-1537: the frame only with drawFlag; the picture
        // overland, the staged portrait in a 3D area.
        var layout = NoncombatInterface.Describe(
            InterfaceState.ShopTemple,
            drawFlag: drawFlag,
            view3dFlag: view3d);

        Assert.Equal(frame, layout.Frame);
        Assert.Equal(backdrop, layout.Backdrop);
        Assert.True(layout.Party);
        Assert.True(layout.PositionAndTime);
    }

    [Fact]
    public void CampingAndLootShowTheirPictures()
    {
        // Lines 1538-1543 (PIC 59 with the position line) and 1554-1558
        // (PIC 60 without it).
        var camp = NoncombatInterface.Describe(InterfaceState.Camping);
        var loot = NoncombatInterface.Describe(InterfaceState.Loot);

        Assert.Equal(
            (NoncombatFrame.View, NoncombatBackdrop.CampPicture, true, true),
            (camp.Frame, camp.Backdrop, camp.Party, camp.PositionAndTime));
        Assert.Equal(
            (NoncombatFrame.View, NoncombatBackdrop.LootPicture, true, false),
            (loot.Frame, loot.Backdrop, loot.Party, loot.PositionAndTime));
        Assert.Equal(59, NoncombatInterfaceLayout.CampPictureId);
        Assert.Equal(60, NoncombatInterfaceLayout.LootPictureId);
    }

    [Fact]
    public void MainMenuDrawsTheWindowFrameAndCombatNothing()
    {
        // Line 1525; IN_COMBAT has no case.
        var mainMenu = NoncombatInterface.Describe(InterfaceState.MainMenu);

        Assert.Equal(NoncombatFrame.Window, mainMenu.Frame);
        Assert.False(mainMenu.Party);
        Assert.False(mainMenu.PositionAndTime);
        Assert.Same(
            NoncombatInterfaceLayout.Nothing,
            NoncombatInterface.Describe(InterfaceState.InCombat));
    }

    [Theory]
    [InlineData(InterfaceState.MainMenu, false, false, 1)]
    [InlineData(InterfaceState.View3D, false, false, 17)]
    [InlineData(InterfaceState.Camping, false, false, 17)]
    [InlineData(InterfaceState.Overland, false, false, null)]
    [InlineData(InterfaceState.Overland, true, false, 17)]
    [InlineData(InterfaceState.View3D, false, true, null)]
    [InlineData(InterfaceState.MainMenu, false, true, null)]
    public void PartyPanelColumnFollowsDisplayPartysGuards(
        InterfaceState state,
        bool areaView,
        bool specialView,
        int? expected)
    {
        // charhlp.pas:DisplayParty, lines 530-535.
        Assert.Equal(
            expected,
            NoncombatInterface.PartyPanelColumn(state, areaView, specialView));
    }
}
