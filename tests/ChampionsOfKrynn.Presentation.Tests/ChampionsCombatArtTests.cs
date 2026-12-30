using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Presentation.Combat;
using ModernGoldBox.Core.Magic;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ChampionsCombatArtTests
{
    // gameinit.pas:213-215: COMSPR 0 to 11 in slots 13 to 24, picture 25 in slot 25, the second pose 128 on.
    [Theory]
    [InlineData(13, 0, 0)]
    [InlineData(23, 1, 139)]
    [InlineData(24, 0, 10)]
    [InlineData(28, 0, 25)]
    public void ASlotsPictureComesFromItsComsprEntry(int cell, int half, int entry)
    {
        var asked = -1;
        var art = new ChampionsCombatArt(new()
        {
            Sprite = id =>
            {
                asked = id;
                throw new KeyNotFoundException();
            },
        });

        Assert.Null(art.LoadCombatPose((byte)cell, (byte)half));
        Assert.Equal(entry, asked);
    }

    // CoK saveload.pas:265-290: color 8 of a party icon turns black; maptiles.pas:107-117 leaves COMSPR's.
    [Fact]
    public void ColorEightStaysInAComsprPictureOnly()
    {
        var picture = new DaxPicture(1, 1, 0, 0, [[0, 8, 7, 0, 0, 0, 0, 0]]);
        var art = new ChampionsCombatArt(new() { Sprite = _ => picture });

        Assert.Equal([IconImage.Transparent, 8, 7], art.LoadCombatPose(13, 0)!.Pixels.Take(3));
        Assert.Equal([IconImage.Transparent, 0, 7], HeadAndBodyIconArt.Merge(picture, null, null).Pixels.Take(3));
    }

    // magic.pas:1048-1058 (DKK, MG-11): a fireball to the aimed cell ends with its burst, wider in a dungeon.
    [Fact]
    public void AFireballsBoltEndsWithItsBurst()
    {
        var bolt = new SpellBolt((byte)SpellKind.Fireball, 5, 5, 10, 5, Burst: true);

        var path = ChampionsFlightPaths.For(new SpellBoltFlight(bolt, InDungeon: true));

        Assert.NotEmpty(path!.Positions);
        Assert.Equal(3, path.Burst!.Radius);
        Assert.Equal(24, path.Burst.Cell);
    }
}
