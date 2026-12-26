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
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class ChampionsFightScreenTests
{
    // combat.pas:CombatMain: with every party member quick-fighting the fight plays out on screen with no key.
    [Fact]
    public void AQuickFightPlaysOutOnTheScreen()
    {
        using var screen = Screen(quickFight: true, out var party, out _);

        Play(screen);

        Assert.True(screen.Finished);
        Assert.False(party.Character.InPlay);
    }

    // combat.pas:ManualControl: the player's turn waits for the menu.
    [Fact]
    public void ThePlayersTurnWaitsForTheMenu()
    {
        using var screen = Screen(quickFight: false, out var party, out _);
        // Enough to live through a monster that moves first.
        party.Character.CurrentHitPoints = 100;

        for (var tick = 0; tick < 2000 && !screen.Control.InTurn; tick++)
        {
            screen.Advance(100);
        }

        Assert.True(screen.Control.InTurn);
        Assert.True(screen.Control.Waiting);
    }

    private static void Play(ChampionsFightScreen screen)
    {
        for (var tick = 0; tick < 100_000 && !screen.Finished; tick++)
        {
            screen.Advance(1000);
        }
    }

    private static ChampionsFightScreen Screen(bool quickFight, out CombatantState party, out CombatantState monster)
    {
        party = Creature(1, CombatSide.Player, 10);
        monster = Creature(2, CombatSide.Enemy, 13);
        party.Character.CurrentHitPoints = 3;
        var fight = new ChampionsFight(
            [party, monster], new CombatArenaGrid(new ChampionsCombatPolicy(), 23),
            new ReadiedItemQuery(new BaseItemCatalog([])), new Highest(), new AttackSounds(1, 2, 3));
        fight.State.RoundLimit = 30;
        var session = new ChampionsFightSession(fight, new ChampionsAiSettings { MoraleBase = 100 });
        var setup = new ChampionsFightScreenSetup
        {
            Pictures = new(),
            MonsterPicture = _ => 1,
            DrawCombatFrame = _ => { },
            DrawWindow = _ => { },
            TextDelay = 0,
        };
        var text = new CanvasText(new byte[CanvasText.GlyphCount * CanvasText.CellSize]);
        var screen = new ChampionsFightScreen(session, setup, new IndexedCanvas(320, 200), text, new PartyRosterPanel(text));
        // Set once the fight is prepared, which gives the party back to the player.
        party.Character.Runtime.QuickFight = (byte)(quickFight ? 1 : 0);
        return screen;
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
