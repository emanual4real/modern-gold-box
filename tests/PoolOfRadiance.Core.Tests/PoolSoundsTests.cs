namespace PoolOfRadiance.Core.Tests;

public sealed class PoolSoundsTests
{
    // OVL22.PAS:568-573.
    [Theory]
    [InlineData(0x2F, 11)]
    [InlineData(0x33, 8)]
    [InlineData(23, 2)]
    public void ACastSoundsByItsSpell(byte spell, int sound) =>
        Assert.Equal(sound, PoolSounds.OfSpell(spell));

    // OVL13.PAS:1492-1497 and OVL31.PAS:467-502 start the sound driver for good; a step (OVL13.PAS:393), and any sound
    // outside a fight, is cut short (RES03.PAS:110-116).
    [Theory]
    [InlineData(PoolSounds.CombatantDies, true, true)]
    [InlineData(PoolSounds.AttackLeaves, true, true)]
    [InlineData(PoolSounds.Step, true, false)]
    [InlineData(PoolSounds.NoAction, true, false)]
    [InlineData(PoolSounds.Fireball, false, false)]
    public void OnlyAFightsAnimationsHoldASound(ushort command, bool inFight, bool held) =>
        Assert.Equal(held, PoolSounds.Held(command, inFight));
}
