using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Audio;
using ChampionsOfKrynn.Presentation.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CombatMissilePresentationResolverTests
{
    private readonly CombatMissilePresentationResolver resolver =
        new();

    [Fact]
    public void MapsSourceDirectionalMissileGroup()
    {
        var result = resolver.Resolve(
            Weapon(7),
            direction: 5);

        Assert.Equal(14, result.PictureId);
        Assert.Equal(
            KrynnSoundCommands.Missile,
            result.SoundCommand);
        Assert.True(result.MirrorHorizontally);
        Assert.Equal(1, result.FrameCount);
        Assert.Equal(10, result.PaceMilliseconds);
    }

    // cbtacts.pas:1365-1374: the picture, icon half and mirroring that
    // point an arrow (7) or quarrel along each direction of flight.
    [Theory]
    [InlineData(0, 13, 0, false)] // north
    [InlineData(1, 14, 0, false)] // northeast
    [InlineData(2, 15, 0, false)] // east
    [InlineData(3, 14, 1, false)] // southeast
    [InlineData(4, 13, 1, false)] // south
    [InlineData(5, 14, 1, true)] // southwest
    [InlineData(6, 15, 1, false)] // west
    [InlineData(7, 14, 0, true)] // northwest
    public void PointsDirectionalMissilesAlongTheFlight(
        byte direction,
        byte picture,
        byte half,
        bool mirror)
    {
        var result = resolver.Resolve(Weapon(7), direction);
        var drawn = CombatMovingIconFacing.Resolve(
            result.FrameCount,
            frame: 0,
            result.MirrorHorizontally,
            result.Half);

        Assert.Equal(picture, result.PictureId);
        Assert.Equal((half, mirror), drawn);
    }

    [Theory]
    [InlineData(2, 16, 4, KrynnSoundCommands.Miss, 50)]
    [InlineData(28, 21, 2, KrynnSoundCommands.ThrownMissile, 10)]
    [InlineData(99, 20, 2, KrynnSoundCommands.Miss, 20)]
    public void MapsSourceMissileBranches(
        byte type,
        byte picture,
        byte frames,
        ushort sound,
        byte pace)
    {
        var result = resolver.Resolve(
            Weapon(type),
            direction: 0);

        Assert.Equal(picture, result.PictureId);
        Assert.Equal(frames, result.FrameCount);
        Assert.Equal(sound, result.SoundCommand);
        Assert.Equal(pace, result.PaceMilliseconds);
    }

    [Fact]
    public void HolyWaterUsesThrownBranch()
    {
        var result = resolver.Resolve(
            Weapon(KnownItemTypes.HolyWaterVial.Value),
            0);

        Assert.Equal(17, result.PictureId);
        Assert.Equal(4, result.FrameCount);
        Assert.Equal(
            KrynnSoundCommands.ThrownMissile,
            result.SoundCommand);
    }

    private static CombatWeaponProfile Weapon(byte type) =>
        new(
            2,
            1,
            4,
            Range: 6,
            Ranged: true,
            ItemType: new(type));
}
