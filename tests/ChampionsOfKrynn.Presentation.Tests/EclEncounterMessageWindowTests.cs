using ChampionsOfKrynn.Presentation.Exploration;

namespace ChampionsOfKrynn.Presentation.Tests;

// Expectations come from eclvm.pas:EclEncounter, lines 1276-1309, and
// textrend.pas:DisplayMessageWindow, lines 331-414: the window runs from
// column 1, row 17 to column 38, row 22.
public sealed class EclEncounterMessageWindowTests
{
    [Fact]
    public void The3DViewClearsTheWindowForTheMessage()
    {
        // Line 1277: clearW is true in the 3D view.
        Assert.Equal(
            "FAR",
            EclEncounterMessageWindow.Compose("FAR", "Both sides wait.", true));
    }

    [Fact]
    public void OverlandTheMessageIsTypedOverTheWindowFromItsTopLeft()
    {
        // Lines 1277-1279, 1309: no clear, typed from column 1, row 17.
        Assert.Equal(
            "FARh sides wait.",
            EclEncounterMessageWindow.Compose("FAR", "Both sides wait.", false));
    }

    [Fact]
    public void OverlandALongerMessageCoversTheShorterText()
    {
        Assert.Equal(
            "THE OGRES ARE NEAR.",
            EclEncounterMessageWindow.Compose(
                "THE OGRES ARE NEAR.",
                "Both sides wait.",
                false));
    }

    [Fact]
    public void OverlandRowsTheMessageDoesNotReachStay()
    {
        // The earlier text's second row is left as it was.
        var previous =
            "AAAA BBBB CCCC DDDD EEEE FFFF GGGG HHHH IIII JJJJ";

        Assert.Equal(
            "XYZA BBBB CCCC DDDD EEEE FFFF GGGG\nHHHH IIII JJJJ",
            EclEncounterMessageWindow.Compose("XYZ", previous, false));
    }

    [Fact]
    public void OverlandAMessageWrapsAsTheWindowDoes()
    {
        // textrend.pas, lines 377-393: a word that passes column 38 moves
        // to the next row, leaving the rest of the row as it was.
        var message = new string('M', 35) + " WORD";
        var previous = new string('p', 38);

        Assert.Equal(
            new string('M', 35) + " pp\nWORD",
            EclEncounterMessageWindow.Compose(message, previous, false));
    }

    [Fact]
    public void AnEmptyMessageLeavesTheWindow()
    {
        // Line 1308: an empty message draws nothing.
        Assert.Equal(
            "Both sides wait.",
            EclEncounterMessageWindow.Compose("", "Both sides wait.", false));
        Assert.Equal(
            "Both sides wait.",
            EclEncounterMessageWindow.Compose("", "Both sides wait.", true));
    }
}
