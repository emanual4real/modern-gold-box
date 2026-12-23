using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;

namespace ChampionsOfKrynn.Core.Tests;

/// <summary>
/// charhlp.pas:573-583 PrintArmorClass reads the stored acCur[0]; the port
/// keeps armor class decoded as 60 - acCur[0], so the snapshot encodes it
/// back.
/// </summary>
public sealed class CombatCreatureInfoSnapshotTests
{
    [Theory]
    [InlineData(10, 50)]
    [InlineData(4, 56)]
    [InlineData(0, 60)]
    [InlineData(-2, 62)]
    public void ArmorClassIsCapturedAsTheStoredValue(int armorClass, int stored)
    {
        var character = new Character(
            new CharacterIdentity(
                new(1),
                "Caramon",
                Race.Human,
                CharacterClass.Fighter,
                0,
                0),
            new(),
            new())
        {
            Progression = new() { BaseArmorClass = 10 },
        };
        character.Runtime.FrontArmorClass = armorClass;
        var combatant = new CombatantState(
            character,
            CombatSide.Player,
            new(1, 1),
            true);

        var info = CombatCreatureInfoSnapshot.Capture(combatant);

        Assert.Equal(stored, info.ArmorClass);
    }
}
