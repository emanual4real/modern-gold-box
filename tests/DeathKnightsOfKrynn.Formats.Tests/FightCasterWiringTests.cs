using ModernGoldBox.Core.Combat.Spells;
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

    // magic.pas:InitSpellFns: every spell id the source gives a handler has one here (36, SpellNoEffect, does nothing and is left out).
    [Fact]
    public void EverySpellTheSourceGivesAHandlerHasOne()
    {
        var creature = ResistanceEffectTests.WithEffect(57);
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        var services = new FightAiServices([creature], new CombatState(arena, [], [], [], []) { InCombat = true },
            ResistanceEffectTests.Table(), 0, 0, 0, new CombatRollsTests.Scripted([1]));
        var handlers = (Dictionary<byte, Action>)typeof(ModernGoldBox.Core.Combat.Spells.SpellCaster<RoundCreature>)
            .GetField("handlers", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance)!.GetValue(services.Caster)!;
        // The ids of magic.pas:2833-2955, with C_Spell's constants resolved (c_spell.pas).
        byte[] source =
        [
            1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 37, 38, 39,
            40, 41, 42, 43, 44, 45, 46, 47, 48, 49, 50, 51, 52, 53, 54, 55, 56, 57, 58, 59, 60, 61, 62, 63, 64, 65, 66, 67, 68, 69, 70, 71, 72, 73, 74, 75,
            76, 77, 78, 79, 80, 81, 82, 83, 84, 85, 86, 87, 88, 89, 90, 91, 92, 93, 94, 95, 96, 97, 98, 99, 100, 101, 102, 103, 104, 105, 106, 107, 108,
            109, 110, 111, 112, 113, 114,
        ];
        Assert.Empty(source.Where(spell => !handlers.ContainsKey(spell)));
    }

    [Fact]
    public void QuickFightMagicIsTheSettingKeptOutsideTheFight()
    {
        // GDVars.magicOn is cleared only when the program starts (gameinit.pas:235; CS-6).
        var arena = new CombatArena(Enumerable.Repeat((byte)5, CombatArena.Width * CombatArena.Height).ToArray());
        var magic = new ModernGoldBox.Core.Combat.QuickFightMagic();
        FightAiServices Fight() => new([], new CombatState(arena, [], [], [], []), null, 0, 0, 0, new CombatRollsTests.Scripted([1]))
        {
            QuickFightMagic = magic,
        };

        Assert.False(Fight().MagicOn);
        magic.IsOn = true;
        Assert.True(Fight().MagicOn);
    }
}
