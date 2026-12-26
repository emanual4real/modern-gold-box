using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Presentation.Combat;
using Krynn.Core.Characters;
using Krynn.Core.Combat;
using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ChampionsFightSessionTests
{
    // combat.pas:CombatMain: the turns go round until one side is gone.
    [Fact]
    public void ASessionPlaysAFightAStepAtATime()
    {
        var party = Creature(1, CombatSide.Player, 10);
        var monster = Creature(2, CombatSide.Enemy, 14);
        party.Character.CurrentHitPoints = 3;
        var fight = new ChampionsFight(
            [party, monster], new CombatArenaGrid(new ChampionsCombatPolicy(), 23),
            new ReadiedItemQuery(new BaseItemCatalog([])), new Highest(), new AttackSounds(1, 2, 3));
        using var session = new ChampionsFightSession(fight, new ChampionsAiSettings { MoraleBase = 100 });
        session.ShowAsItHappens = true;
        fight.State.RoundLimit = 30;

        var shown = false;
        var cues = 0;
        var steps = 0;
        while (session.Step() && steps++ < 10_000)
        {
            shown |= session.Showing;
            cues += session.TakeCues().Count;
            session.TakeMoves();
            session.TakePoses();
        }

        Assert.True(session.Finished);
        Assert.True(shown);
        Assert.True(cues > 0);
        Assert.False(party.Character.InPlay);
    }

    private static CombatantState Creature(int id, CombatSide side, int x)
    {
        var character = new Character(
            new CharacterIdentity(new(id), $"C{id}", Race.Human, CharacterClass.Fighter, 0, 0), new(), new())
        {
            CurrentHitPoints = 100,
            MaximumHitPoints = 100,
            Progression = new() { BaseThac0 = 40, BaseArmorClass = 10, MovementBase = 12 },
        };
        character.Runtime.Attacks = 2;
        character.Runtime.SetUnarmedProfile(0, 1, 8, 0);
        return new CombatantState(character, side, new(x, 10), side == CombatSide.Player) { IconSize = 1, AttackForm = 1 };
    }

    private sealed class Highest : IRandom
    {
        public int Next(int minimumInclusive, int maximumInclusive) => maximumInclusive;
    }
}
