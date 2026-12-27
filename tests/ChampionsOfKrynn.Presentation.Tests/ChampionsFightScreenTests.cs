using ChampionsOfKrynn.Core.Audio;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Shared;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core.Magic;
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

    // combatst.pas:853-855: the fight opens with the view on the head of the party, whoever moves first.
    [Fact]
    public void TheFightOpensWithTheViewOnTheParty()
    {
        using var screen = Screen(quickFight: false, out var party, out _, out var session);

        Assert.Equal((party.X - 3, party.Y - 3), (session.Map.ViewOriginX, session.Map.ViewOriginY));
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

    // The source waits between turns only: a key in the player's turn is acted on by the next frame, with no wait between turns.
    [Fact]
    public void AKeyInThePlayersTurnIsActedOnByTheNextFrame()
    {
        using var screen = Screen(quickFight: false, out var party, out _);
        party.Character.CurrentHitPoints = 100;
        for (var tick = 0; tick < 2000 && !screen.Control.Waiting; tick++)
        {
            screen.Advance(100);
        }

        // Speed opens a menu of its own: it is up one frame after the key.
        screen.PressKey('s', false);
        Assert.False(screen.Control.Waiting);
        screen.Advance(16);

        Assert.True(screen.Control.Waiting);
    }

    // cbtacts.pas:CombatMoveCreature sends the step sound for a creature out of the view too, and leaves the view where it is.
    [Fact]
    public void AStepOutOfSightIsHeardAndTheViewStays()
    {
        var heard = new List<ushort>();
        using var screen = Screen(quickFight: false, out _, out var monster);
        var view = new ChampionsCombatView(new ChampionsCombatArt(new())) { Sound = heard.Add };
        var fight = new ChampionsFight(
            [monster], new CombatArenaGrid(new ChampionsCombatPolicy(), 23), new ReadiedItemQuery(new BaseItemCatalog([])), new Highest(),
            new AttackSounds(1, 2, 3));
        var session = new ChampionsFightSession(fight, new ChampionsAiSettings());
        var canvas = new IndexedCanvas(320, 200);
        var origin = (session.Map.ViewOriginX, session.Map.ViewOriginY);

        view.QueueSteps([new(monster, 40, 20, 41, 20, false, Shown: false)]);
        view.AdvanceSteps(canvas, session, 16);

        Assert.Equal([KrynnSoundCommands.Step], heard);
        Assert.Equal(origin, (session.Map.ViewOriginX, session.Map.ViewOriginY));
        Assert.True(view.Stepping);
    }

    // cbtacts.pas:1206-1207: the full-screen list; Cast picks the highlighted spell and Escape none.
    [Theory]
    [InlineData('c', SpellKind.CureLightWounds)]
    [InlineData((char)27, (SpellKind)0)]
    public void TheSpellListGivesThePickedSpell(char key, SpellKind expected)
    {
        using var screen = Screen(quickFight: false, out var party, out _);
        party.Character.Abilities[Ability.Wisdom] = new(16, 16);
        party.Character.Progression.SetClassLevel((int)CharacterClass.Cleric, 3);
        party.Character.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var got = byte.MaxValue;
        using var pick = screen.Control.PickSpell!(party, spell => got = spell).GetEnumerator();

        Assert.True(pick.MoveNext());
        screen.PressKey(key, false);

        Assert.False(pick.MoveNext());
        Assert.Equal((byte)expected, got);
    }

    private static void Play(ChampionsFightScreen screen)
    {
        for (var tick = 0; tick < 100_000 && !screen.Finished; tick++)
        {
            screen.Advance(1000);
        }
    }

    private static ChampionsFightScreen Screen(bool quickFight, out CombatantState party, out CombatantState monster) =>
        Screen(quickFight, out party, out monster, out _);

    private static ChampionsFightScreen Screen(
        bool quickFight, out CombatantState party, out CombatantState monster, out ChampionsFightSession session)
    {
        party = Creature(1, CombatSide.Player, 10);
        monster = Creature(2, CombatSide.Enemy, 13);
        party.Character.CurrentHitPoints = 3;
        var fight = new ChampionsFight(
            [party, monster], new CombatArenaGrid(new ChampionsCombatPolicy(), 23),
            new ReadiedItemQuery(new BaseItemCatalog([])), new Highest(), new AttackSounds(1, 2, 3));
        fight.State.RoundLimit = 30;
        session = new ChampionsFightSession(fight, new ChampionsAiSettings { MoraleBase = 100 });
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
