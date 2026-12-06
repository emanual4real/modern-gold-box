using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Presentation.Audio;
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
        Assert.Equal(0.01, result.PaceSeconds);
    }

    [Theory]
    [InlineData(2, 16, 4, KrynnSoundCommands.Miss, 0.05)]
    [InlineData(28, 21, 2, KrynnSoundCommands.ThrownMissile, 0.01)]
    [InlineData(99, 20, 2, KrynnSoundCommands.Miss, 0.02)]
    public void MapsSourceMissileBranches(
        byte type,
        byte picture,
        byte frames,
        ushort sound,
        double pace)
    {
        var result = resolver.Resolve(
            Weapon(type),
            direction: 0);

        Assert.Equal(picture, result.PictureId);
        Assert.Equal(frames, result.FrameCount);
        Assert.Equal(sound, result.SoundCommand);
        Assert.Equal(pace, result.PaceSeconds);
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
