using DeathKnightsOfKrynn.Core.Audio;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// Expectations come from gdconsts.pas:13-14 (soundCueTable) and 1422-1448, cbtacts.pas:803, 849, 864 and cbtmap.pas:549-561.
public sealed class CombatSoundTests
{
    [Theory]
    [InlineData(1, 12)]
    [InlineData(2, 9)]
    [InlineData(3, 4)]
    [InlineData(4, 7)]
    [InlineData(5, 10)]
    [InlineData(6, 11)]
    [InlineData(0, 0)]
    [InlineData(7, 0)]
    public void ASoundCueMapsThroughTheCueTable(int cue, int sound) => Assert.Equal(sound, SoundCommands.ForCue(cue));

    [Theory]
    [InlineData(true, SoundCommands.Hit)]
    [InlineData(false, SoundCommands.Damage)]
    public void AnAttackSoundsAsAHitOrAsDamage(bool hit, ushort sound)
    {
        var attacker = ResistanceEffectTests.Creature(0, 5);
        var defender = ResistanceEffectTests.Creature(1, 12);
        var services = new FightAiServices(
            [attacker, defender], new CombatState(new CombatArena(new byte[CombatArena.Width * CombatArena.Height]), [], [], [], []),
            null, 0, 0, 0, new CombatRollsTests.Scripted([1]));

        ((IAttackServices)services).ShowAttack(attacker, defender, 0, 3, hit);

        Assert.Equal(new CombatCue(null, string.Empty, false, false, false, sound), Assert.Single(services.Cues.Cues));
    }
}
