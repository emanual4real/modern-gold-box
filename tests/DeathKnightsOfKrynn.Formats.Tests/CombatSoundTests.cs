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

        Assert.Equal(new CombatCue(null, string.Empty, false, false, false, sound), services.Cues.Cues[0]);
    }

    // cbtacts.pas:330-362: the attacker's name and "attacks", then the defender's name on row 12 and what happened in the box under it.
    [Theory]
    [InlineData(0, true, 1, "Hitting for 1 point  of damage")]
    [InlineData(0, true, 7, "Hitting for 7 points  of damage")]
    [InlineData(1, true, 4, "(from behind)Hitting for 4 points  of damage")]
    [InlineData(3, true, 9, "with one cruel blow")]
    [InlineData(0, false, 0, "and misses")]
    [InlineData(1, false, 0, "(from behind)and misses")]
    public void AnAttackIsReportedInThePanel(int manner, bool hit, int damage, string expected)
    {
        var attacker = ResistanceEffectTests.Creature(0, 5);
        var defender = ResistanceEffectTests.Creature(1, 12);
        var services = new FightAiServices(
            [attacker, defender], new CombatState(new CombatArena(new byte[CombatArena.Width * CombatArena.Height]), [], [], [], []),
            null, 0, 0, 0, new CombatRollsTests.Scripted([1]));

        ((IAttackServices)services).ShowAttack(attacker, defender, manner, (byte)damage, hit);

        var cues = services.Cues.Cues;
        Assert.Equal(manner == 3 ? "slays helpless" : "attacks", cues[1].Text);
        Assert.Same(attacker, cues[1].Creature);
        Assert.Equal(expected, cues[2].Text);
        Assert.Same(defender, cues[2].Creature);
        Assert.Equal(((byte)12, (byte)16, false, true), (cues[2].Row, cues[2].LastRow, cues[2].ClearFirst, cues[2].Pause));
    }
}
