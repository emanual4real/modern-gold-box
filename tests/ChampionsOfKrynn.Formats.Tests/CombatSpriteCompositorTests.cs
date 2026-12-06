using ChampionsOfKrynn.Formats.Presentation;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class CombatSpriteCompositorTests
{
    [Fact]
    public void CompositesShortHeadOntoFullHeightBody()
    {
        var body = new DaxPicture(
            3,
            1,
            0,
            0,
            [[1, 1, 1, 1, 1, 1, 1, 1,
              1, 1, 1, 1, 1, 1, 1, 1,
              1, 1, 1, 1, 1, 1, 1, 1]]);
        var head = new DaxPicture(
            1,
            1,
            0,
            0,
            [[0, 2, 0, 2, 0, 2, 0, 2]]);

        var composed = CombatSpriteCompositor.Compose(
            body,
            head);

        Assert.Equal(24, composed.Length);
        Assert.Equal(1, composed[0]);
        Assert.Equal(2, composed[1]);
        Assert.All(
            composed.Skip(8),
            color => Assert.Equal(1, color));
    }
}
