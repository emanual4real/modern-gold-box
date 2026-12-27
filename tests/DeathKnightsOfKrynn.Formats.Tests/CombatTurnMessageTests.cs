using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;

namespace DeathKnightsOfKrynn.Formats.Tests;

public sealed class CombatTurnMessageTests
{
    // combatai.pas:64 and 553 name the creature; charhlp.pas:1460 writes "guarding" on the bottom line (gdconsts.pas:1019-1055).
    [Fact]
    public void TheComputersTurnSaysWhatTheCreatureDoes()
    {
        var creature = ResistanceEffectTests.Creature(1, 5);
        var state = new CombatState(
            new CombatArena(Enumerable.Repeat((byte)22, CombatArena.Width * CombatArena.Height).ToArray()), [], [], [], []);
        var services = new FightAiServices(
            [creature], state, ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted([1]));

        services.PrintPanic(creature);
        services.PrintForcedToFlee(creature);
        services.PrintGuarding();

        Assert.Equal(["flees in panic", "is forced to flee", "guarding"], services.Cues.Cues.Select(cue => cue.Text));
        Assert.True(services.Cues.Cues[2].BottomLine);
    }
}
