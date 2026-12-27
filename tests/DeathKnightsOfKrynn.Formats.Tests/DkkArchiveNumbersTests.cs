using DeathKnightsOfKrynn.Formats.Graphics;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

public sealed class DkkArchiveNumbersTests
{
    // portrait.pas:LoadAnimation (91-97).
    [Theory]
    [InlineData(59, 4)]
    [InlineData(60, 4)]
    [InlineData(78, 4)]
    [InlineData(5, 5)]
    [InlineData(96, 5)]
    [InlineData(74, 6)]
    [InlineData(83, 7)]
    [InlineData(10, 2)]
    public void TheArchiveFollowsThePictureId(byte id, int expected) =>
        Assert.Equal(expected, DkkArchiveNumbers.Picture(id, 2));
}
