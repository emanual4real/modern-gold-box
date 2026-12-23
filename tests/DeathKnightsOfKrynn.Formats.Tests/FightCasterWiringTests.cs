using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Formats.Scripting;
using Xunit;

namespace DeathKnightsOfKrynn.Formats.Tests;

// magic.pas:SpellStinkingCloud needs the combat map and ConsiderTerrainEffects; the fight's caster must have both
// (a Stinking Cloud cast in a fight threw "A cloud needs the combat map" without them).
public sealed class FightCasterWiringTests
{
    [Fact]
    public void TheFightsCasterHasTheMapAndTheTerrainEffectsACloudNeeds()
    {
        var creature = ResistanceEffectTests.WithEffect(57);
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        var services = new FightAiServices([creature], new CombatState(arena, [], [], [], []) { InCombat = true },
            ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted([1]));

        Assert.NotNull(services.Caster.Map);
        Assert.NotNull(services.Caster.ConsiderTerrainEffects);
    }
}
