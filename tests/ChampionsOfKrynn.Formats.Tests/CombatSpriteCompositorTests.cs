using ChampionsOfKrynn.Formats.Presentation;

namespace ChampionsOfKrynn.Formats.Tests;

public sealed class CombatSpriteCompositorTests
{
    [Fact]
    public void CreatureIconTurnsDarkGrayIntoOpaqueBlack()
    {
        var picture = new DaxPicture(
            1,
            1,
            0,
            0,
            [[0, 8, 7, 9, 0, 8, 15, 1]]);

        var (pixels, opacity) =
            CombatSpriteCompositor.ComposeCreatureIcon(picture);

        Assert.Equal(new byte[] { 0, 0, 7, 9, 0, 0, 15, 1 }, pixels);
        Assert.Equal(
            new[] { false, true, true, true, false, true, true, true },
            opacity);
    }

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

    [Fact]
    public void RemapsSixSourceIconColorPairs()
    {
        var body = new DaxPicture(
            1,
            1,
            0,
            0,
            [[1, 9, 2, 10, 3, 11, 4, 12]]);
        byte[] colors = [0xF5, 0xE6, 0xD7, 0xC8, 0xB9, 0xAA];

        var composed = CombatSpriteCompositor.Compose(
            body,
            null,
            colors);

        Assert.Equal([5, 15, 6, 14, 7, 13, 8, 12], composed);
    }

    [Fact]
    public void PreservesSourceOpacityWhenRemappedToBlack()
    {
        var body = new DaxPicture(
            1,
            1,
            0,
            0,
            [[0, 1, 9, 0, 0, 0, 0, 0]]);

        var (pixels, opacity) =
            CombatSpriteCompositor.ComposeWithOpacity(
                body,
                null,
                new byte[6]);

        Assert.Equal(
            [0, 0, 0, 0, 0, 0, 0, 0],
            pixels);
        Assert.Equal(
            [false, true, true, false, false, false, false, false],
            opacity);
    }

    [Fact]
    public void CompositesRequestedReadyOrActionFrame()
    {
        var body = new DaxPicture(
            1,
            1,
            0,
            0,
            [
                [1, 1, 1, 1, 1, 1, 1, 1],
                [2, 2, 2, 2, 2, 2, 2, 2],
            ]);
        var head = new DaxPicture(
            1,
            1,
            0,
            0,
            [
                [0, 3, 0, 0, 0, 0, 0, 0],
                [4, 0, 0, 0, 0, 0, 0, 0],
            ]);

        var ready = CombatSpriteCompositor
            .ComposeWithOpacity(body, head, null, 0);
        var action = CombatSpriteCompositor
            .ComposeWithOpacity(body, head, null, 1);

        Assert.Equal(3, ready.Pixels[1]);
        Assert.All(
            ready.Pixels,
            color => Assert.NotEqual(4, color));
        Assert.Equal(4, action.Pixels[0]);
        Assert.All(
            action.Pixels,
            color => Assert.NotEqual(3, color));
    }

    // Optional one-pixel black outline, off by default.
    [Fact]
    public void OutlineSurroundsTheIconWithoutWrappingRows()
    {
        byte[] pixels =
        [
            0, 0, 0,
            0, 0, 5,
            0, 0, 0,
        ];
        var opacity = pixels.Select(color => color != 0).ToArray();

        CombatSpriteCompositor.Outline(pixels, opacity, 3);

        Assert.Equal(
            [
                false, false, true,
                false, true, true,
                false, false, true,
            ],
            opacity);
        Assert.Equal([0, 0, 0, 0, 0, 5, 0, 0, 0], pixels);
    }
}
