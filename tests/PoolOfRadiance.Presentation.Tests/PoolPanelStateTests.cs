using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Combat;

namespace PoolOfRadiance.Presentation.Tests;

public sealed class PoolPanelStateTests
{
    // RES12.PAS:598-603 and 610-619 with POOLVARS.PAS, HelplessAffects.
    [Theory]
    [InlineData(EffectKind.Sleep)]
    [InlineData(EffectKind.Held)]
    [InlineData(EffectKind.Helpless)]
    public void ASleepingOrHeldCreatureIsShownAsHelpless(EffectKind effect)
    {
        var character = new PoolCharacter { Name = "orc" };
        var creature = new PoolCreature(character);
        Assert.Null(PoolCombatControl.PanelState(creature));

        character.Effects.Add(new Effect((byte)effect, 0, 0, 0));

        Assert.Equal("(Helpless)", PoolCombatControl.PanelState(creature));
    }
}
