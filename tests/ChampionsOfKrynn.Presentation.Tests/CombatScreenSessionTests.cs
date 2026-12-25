using Krynn.Core.Combat;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using Krynn.Core.Characters;
using ModernGoldBox.Core.Magic;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.Combat;
using ChampionsOfKrynn.Presentation.MainMenu;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CombatScreenSessionTests
{
    [Fact]
    public void AutomaticEncounterPlaysWithoutMenuInput()
    {
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Demo Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20),
            automatic: true);

        for (var step = 0; step < 200 && !screen.Completed; step++)
        {
            Assert.True(screen.AdvanceAutomatic());
        }

        Assert.True(screen.Completed);
        Assert.NotEmpty(screen.Actions);
        Assert.True(screen.AdvanceAutomatic());
        Assert.True(screen.ReturnRequested);
    }

    [Fact]
    public void MonstersWithoutAFreeSquareAreLeftOutOfTheFight()
    {
        // combatst.pas:796-803 PlaceAllCreatures.
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 250, 3);
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            encounter,
            new CreatureCatalog(),
            new FixedRandom(20),
            overland: true);

        screen.Activate();

        Assert.Contains(screen.Combatants, combatant => combatant.IsPartyMember);
        Assert.InRange(screen.Combatants.Count, 2, 250);
    }

    [Fact]
    public void UsesSourceCommandAndDoneMenuOrdering()
    {
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();

        Assert.Equal(
            ["Move", "View", "Aim", "Done"],
            screen.Options);
        SelectOption(screen, "Done");
        Assert.Equal(
            CombatScreenMode.Done,
            screen.Mode);
        Assert.Equal(
            ["Guard", "Delay", "Quit", "Auto", "Speed", "Exit"],
            screen.Options);
        SelectOption(screen, "Exit");
        Assert.Equal(
            CombatScreenMode.Commands,
            screen.Mode);
    }

    [Fact]
    public void HotkeysChooseOptionsOnTheHorizontalMenus()
    {
        // menucore.pas:MenuHorizontal lines 395-410: a key matching an
        // option's capital returns that option; others are ignored.
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        Assert.False(screen.ActivateHotkey('M'));
        screen.Activate();

        Assert.False(screen.ActivateHotkey('Z'));
        Assert.False(screen.ActivateHotkey('!'));
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.True(screen.ActivateHotkey('d'));
        Assert.Equal(CombatScreenMode.Done, screen.Mode);
        Assert.True(screen.ActivateHotkey('S'));
        Assert.Equal(CombatScreenMode.Speed, screen.Mode);
        Assert.True(screen.ActivateHotkey('E'));
        Assert.Equal(CombatScreenMode.Done, screen.Mode);
        Assert.True(screen.ActivateHotkey('E'));
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.True(screen.ActivateHotkey('V'));
        Assert.Equal(CombatScreenMode.View, screen.Mode);
        Assert.False(screen.ActivateHotkey('E'));
        screen.Cancel();
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.True(screen.ActivateHotkey('M'));
        Assert.Equal(CombatScreenMode.Move, screen.Mode);
        // combat.pas:450-452, 446: MoveMenu's MenuHorizontal offers
        // " Done", and its 'D' ends the move.
        Assert.True(screen.HotkeyMenu);
        Assert.True(screen.ActivateHotkey('D'));
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
    }

    // cbtacts.pas:246-248 CalcCreatureMovement: the zone's modPartyMove
    // (handed over from the exploration world state) adds to the party's
    // movement only: 12 + 6 = 18 squares, 36 half-steps; the monster's 12
    // stays 24 half-steps.
    [Fact]
    public void ZoneMovementModifierReachesThePartysRoundMovement()
    {
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20),
            partyMovementModifier: 6);

        screen.Activate();

        Assert.Equal(
            36,
            screen.Combatants
                .Single(combatant => combatant.Side == CombatSide.Player)
                .Movement);
        Assert.Contains(
            screen.Combatants,
            combatant => combatant.Side == CombatSide.Enemy);
        Assert.All(
            screen.Combatants.Where(combatant =>
                combatant.Side == CombatSide.Enemy),
            combatant => Assert.Equal(24, combatant.Movement));
    }

    [Fact]
    public void SpeedMenuAdjustsCombatPacingWithinSourceBounds()
    {
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20),
            gameDelay: 8);

        screen.Activate();
        SelectOption(screen, "Done");
        SelectOption(screen, "Speed");

        Assert.Equal(CombatScreenMode.Speed, screen.Mode);
        // combat.pas:SpeedMenu line 589 rebuilds the query with the
        // current gameDelay on every pass; the menu text's leading space
        // (line 590) separates it from the options.
        Assert.True(screen.HotkeyMenu);
        Assert.Equal("GameSpeed (8) : ", screen.MenuQuery);
        Assert.Equal(
            ["Slower", "Faster", "Exit"],
            screen.Options);
        SelectOption(screen, "Slower");
        Assert.Equal(9, screen.GameDelay);
        Assert.Equal("GameSpeed (9) : ", screen.MenuQuery);
        Assert.DoesNotContain("Slower", screen.Options);
        SelectOption(screen, "Faster");
        Assert.Equal(8, screen.GameDelay);
        Assert.Equal("GameSpeed (8) : ", screen.MenuQuery);
        SelectOption(screen, "Exit");
        Assert.Equal(CombatScreenMode.Done, screen.Mode);
        Assert.Null(screen.MenuQuery);
    }

    [Fact]
    public void ViewOpensTheCharacterSheetWithoutTradeAndExits()
    {
        // combat.pas:251-255 runs viewchar.pas:ViewCharMenu for the
        // current character; with the interface IN_COMBAT, Trade is not
        // offered (line 357) even with money. Exit or Escape returns to
        // the combat menu.
        var hero = CreateCharacter(
            1,
            "Hero",
            Race.Human,
            20);
        hero.Money = new(0, 0, 0, 5, 0, 0, 0);
        var screen = new CombatScreenSession(
            new Party([hero]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        Assert.Null(screen.CharacterView);

        SelectOption(screen, "View");

        Assert.Equal(CombatScreenMode.View, screen.Mode);
        var view = Assert.IsType<CharacterViewSession>(
            screen.CharacterView);
        Assert.Same(hero, view.Character);
        Assert.Equal(["Drop", "Exit"], view.Options);
        Assert.False(screen.HotkeyMenu);
        screen.MoveSelection(1);
        Assert.Equal(1, view.Selection);
        screen.Activate();
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.Null(screen.CharacterView);

        SelectOption(screen, "View");
        screen.Cancel();
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.Null(screen.CharacterView);
    }

    [Fact]
    public void AimIncludesInRangeRangedWeaponTargets()
    {
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Archer",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        var archer = screen.Current!;
        var enemy = screen.Combatants.Single(
            candidate => !candidate.IsPartyMember);
        archer.SetPrimaryWeapon(new(
            2,
            1,
            6,
            Range: 8,
            Ranged: true,
            ConsumesAmmunition: false));
        enemy.MoveTo(new(
            archer.Position.X + 5,
            archer.Position.Y));

        SelectOption(screen, "Aim");
        // cbtacts.pas:1807-1809: the aim starts on the nearest target, the
        // aimer itself at distance 0; Next reaches the enemy.
        SelectOption(screen, "Next");

        Assert.Equal(
            CombatScreenMode.Target,
            screen.Mode);
        Assert.Equal(
            ["Next", "Prev", "Manual", "Target", "Center", "Exit"],
            screen.Options);
        Assert.Same(
            enemy,
            screen.FocusedCombatant);
        SelectOption(screen, "Target");
        Assert.Contains(
            screen.Actions,
            action =>
                action.Attack is not null &&
                action.Decision.Target ==
                    enemy.Character.Identity.Id);
    }

    [Fact]
    public void AimOpensWithNoEnemyInReachAndStartsOnTheAimer()
    {
        var (screen, aimer, enemy) = CreateAimer(
            new(2, 1, 8),
            3,
            0);

        SelectOption(screen, "Aim");

        // cbtacts.pas:1752-1765, 1807-1809: the menu always opens, on the
        // nearest target (the aimer, at distance 0); cbtacts.pas:1535
        // queries "Aim:"; line 1521 offers no Target for the aimer.
        Assert.Equal(CombatScreenMode.Target, screen.Mode);
        Assert.Equal("Aim:", screen.MenuQuery);
        Assert.Same(aimer, screen.FocusedCombatant);
        Assert.Equal("Range = 0", screen.AimRangeLine);
        Assert.Equal(
            ["Next", "Prev", "Manual", "Center", "Exit"],
            screen.Options);

        SelectOption(screen, "Next");

        // cbtacts.pas:1514-1517: 3 cells is beyond the melee reach of 1.
        Assert.Same(enemy, screen.FocusedCombatant);
        Assert.Equal("Range = 3", screen.AimRangeLine);
        Assert.DoesNotContain("Target", screen.Options);
        SelectOption(screen, "Exit");
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.Null(screen.AimRangeLine);
    }

    [Theory]
    [InlineData(0, 1, 0, true)]
    [InlineData(0, 1, 1, true)]
    [InlineData(0, 2, 0, false)]
    [InlineData(1, 1, 1, true)]
    [InlineData(1, 2, 2, false)]
    [InlineData(2, 1, 0, true)]
    [InlineData(2, 2, 0, true)]
    [InlineData(2, 3, 0, false)]
    [InlineData(8, 7, 0, true)]
    [InlineData(8, 5, 5, true)]
    [InlineData(8, 6, 6, false)]
    [InlineData(8, 8, 0, true)]
    [InlineData(8, 9, 0, false)]
    public void AimOffersTargetWithinTheWeaponRange(
        byte weaponRange,
        int deltaX,
        int deltaY,
        bool offered)
    {
        // cbtacts.pas:1799-1806: range 255 (combat.pas:256) becomes the
        // weapon's range (CB-11, user, 2026-12-24: DKK's rule; CoK takes
        // 1 off), and 0 or 255 becomes 1. Lines
        // 1508-1517 compare that with the terrain-free WalkLine distance
        // (2 per straight step, 3 per diagonal) shifted right by 1. A
        // thrown weapon is used so no adjacency rule applies.
        var (screen, _, enemy) = CreateAimer(
            new(
                2,
                1,
                6,
                Range: weaponRange,
                Ranged: weaponRange > 1,
                Throwable: true),
            deltaX,
            deltaY);

        SelectOption(screen, "Aim");
        SelectOption(screen, "Next");

        Assert.Same(enemy, screen.FocusedCombatant);
        Assert.Equal(
            offered,
            screen.Options.Contains("Target"));
    }

    [Theory]
    [InlineData(false, false)]
    [InlineData(true, true)]
    public void MissileWeaponNeedsNoAdjacentEnemyUnlessThrown(
        bool throwable,
        bool offered)
    {
        // cbtacts.pas:1522-1526: with a ranged weapon, an adjacent enemy
        // (CountTargets) withholds Target unless the weapon is thrown.
        var (screen, _, enemy) = CreateAimer(
            new(
                2,
                1,
                6,
                Range: 8,
                Ranged: true,
                Throwable: throwable),
            1,
            0);

        SelectOption(screen, "Aim");
        SelectOption(screen, "Next");

        Assert.Same(enemy, screen.FocusedCombatant);
        Assert.Equal(
            offered,
            screen.Options.Contains("Target"));
    }

    [Fact]
    public void ManualWeaponAimRejectsTheAimer()
    {
        var (screen, aimer, enemy) = CreateAimer(
            new(2, 1, 8),
            1,
            0);
        SelectOption(screen, "Aim");

        // cbtacts.pas:1665-1667: in weapon mode the aimer under the
        // cursor is not a valid target.
        screen.BeginManualTarget();
        Assert.Equal(aimer.Position, screen.FocusedPosition);
        Assert.False(screen.ManualAimValid);
        Assert.Equal("Range = 0", screen.AimRangeLine);

        screen.MoveManualTarget(1, 0);
        Assert.True(screen.ManualAimValid);
        Assert.Same(enemy, screen.ManualAimTarget);
        Assert.Equal("Range = 1", screen.AimRangeLine);
    }

    [Fact]
    public void ManualCursorOffersTargetOrExitAndStepsOnTheNumberPad()
    {
        var (screen, aimer, enemy) = CreateAimer(
            new(2, 1, 8),
            3,
            0);
        SelectOption(screen, "Aim");
        SelectOption(screen, "Manual");

        // cbtacts.pas:1674-1679: "(Use Cursor keys) " then Target on a
        // valid cell, else Exit. The cursor starts on the aimer.
        Assert.Equal(CombatScreenMode.ManualTarget, screen.Mode);
        Assert.Equal("(Use Cursor keys) ", screen.MenuQuery);
        Assert.Equal(["Exit"], screen.Options);
        Assert.Same(aimer, screen.FocusedCombatant);

        // Lines 1694-1701 with reinterpret True (line 1678): 9 is PgUp,
        // north-east; 3 is PgDn, south-east.
        Assert.True(screen.MoveByDigit('9'));
        Assert.Equal(
            new CombatPosition(11, 9),
            screen.FocusedPosition);
        Assert.True(screen.MoveByDigit('3'));
        Assert.Equal(
            new CombatPosition(12, 10),
            screen.FocusedPosition);
        Assert.False(screen.MoveByDigit('5'));
        Assert.True(screen.MoveByDigit('6'));

        // Lines 1638-1659: the panel shows the creature under the cursor
        // while the line reaches it; 3 cells is beyond melee reach.
        Assert.Same(enemy, screen.FocusedCombatant);
        Assert.Equal("Range = 3", screen.AimRangeLine);
        Assert.Equal(["Exit"], screen.Options);
        Assert.False(screen.ActivateHotkey('T'));

        Assert.True(screen.ActivateHotkey('E'));
        Assert.Equal(CombatScreenMode.Target, screen.Mode);
        Assert.Equal("Manual", screen.Options[screen.Selection]);
    }

    [Fact]
    public void CastShowsTheMemorizedSpellMenuWithCastAndExit()
    {
        // cbtacts.pas:1270 SpellMenu(0, 1): GenerateSpellList(0)
        // (magic.pas:731-735) lists memorized spells only, combat-only
        // or not; AddSpellToList (lines 594-671) merges a repeat into
        // "(n)" and keeps each level's first-memorized order. Scrolls are
        // not listed.
        var cleric = CreateCharacter(
            1,
            "Cleric",
            Race.Human,
            20,
            CharacterClass.Cleric);
        cleric.Abilities[Ability.Wisdom] = new(18, 18);
        cleric.Progression.SetClassLevel(0, 3);
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        cleric.Spells.SetMemorized(1, new(SpellKind.FindTraps));
        cleric.Spells.SetMemorized(2, new(SpellKind.BlessCleric));
        cleric.Spells.SetMemorized(3, new(SpellKind.CureLightWounds));
        cleric.AddItem(new(
            new(1),
            "Scroll",
            new(39),
            new ScrollData(
                new(new(SpellKind.DetectMagicCleric), false),
                new(new(0), false),
                new(new(0), false)))
        {
            Equipped = true,
        });
        var screen = new CombatScreenSession(
            new Party([cleric]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        Assert.Same(cleric, screen.Current!.Character);

        SelectOption(screen, "Cast");

        Assert.Equal(CombatScreenMode.CastSpell, screen.Mode);
        var menu = Assert.IsType<LabeledVerticalMenu>(
            screen.CastSpellMenu);
        Assert.Equal(
            [
                ("1st Level", true),
                ("  Cure Light Wounds (2)", false),
                ("  Bless", false),
                ("2nd Level", true),
                ("  Find Traps", false),
            ],
            menu.Members.Select(member => (member.Text, member.IsLabel)));
        // magic.pas:523 rows 5-22; viewchar.pas:1127 menu type 0.
        Assert.Equal(18, menu.Rows);
        Assert.Equal("Spells in Memory", screen.SpellMenuTitle);
        // magic.pas:503-515: 'Choose Spell: ' and 'Cast', plus Exit
        // (addExit) and no Next/Prev for a list that fits.
        Assert.Equal("Choose Spell: ", CombatScreenSession.CastSpellQuery);
        Assert.Equal("Cast Exit", screen.CastSpellCommands!.Text);
        Assert.Equal(["Cast", "Exit"], screen.Options);
        Assert.Equal(string.Empty, screen.Status);
        Assert.False(screen.HotkeyMenu);
        // SOURCE DEFECT (LabeledVerticalMenu): idx 0 is a level label,
        // so MenuVertical's start wraps the highlight to the last spell.
        Assert.Equal(4, menu.Selection);
        screen.MoveCastAction(1);
        Assert.Equal(1, screen.CastSpellCommands!.Selection);
        screen.MoveCastAction(1);
        Assert.Equal(0, screen.CastSpellCommands!.Selection);
        Assert.False(screen.ActivateHotkey('N'));

        // cbtacts.pas:1271-1275: Find Traps has combatOk 0, so 'C'
        // prints 'Camp Only Spell' and casts nothing.
        Assert.True(screen.ActivateHotkey('C'));
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.Null(screen.CastSpellMenu);
        Assert.Null(screen.SpellMenuTitle);
        Assert.Equal("Camp Only Spell", screen.TakeBottomLine());
        Assert.Contains(
            cleric.Spells.Memorized,
            slot => slot?.Spell == new SpellId(SpellKind.FindTraps));

        // Down from the last line wraps to the page top and off the
        // label (menucore.pas MoveLine/SkipLabels). 'E' returns spell 0
        // (magic.pas:542-543); nothing is cast.
        SelectOption(screen, "Cast");
        screen.MoveSelection(1);
        Assert.Equal(1, screen.CastSpellMenu!.Selection);
        Assert.True(screen.ActivateHotkey('E'));
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.Equal(
            2,
            cleric.Spells.Memorized.Count(
                slot => slot?.Spell == new SpellId(SpellKind.CureLightWounds)));
    }

    [Fact]
    public void ManualSpellAimCanPickADownedBody()
    {
        var cleric = CreateCharacter(
            1,
            "Cleric",
            Race.Human,
            20,
            CharacterClass.Cleric);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        cleric.Progression.SetClassLevel(0, 1);
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var fallen = CreateCharacter(2, "Fallen", Race.Human, 20);
        fallen.Status = CreatureStatus.Dying;
        fallen.CurrentHitPoints = 0;
        fallen.InPlay = false;
        var screen = new CombatScreenSession(
            new Party([cleric, fallen]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        var caster = screen.Current!;
        var body = screen.Combatants.Single(
            candidate =>
                candidate.Character.Identity.Id ==
                    fallen.Identity.Id);
        Assert.Same(cleric, caster.Character);

        CastDelayedAndResume(screen);
        Assert.Equal(CombatScreenMode.CastTarget, screen.Mode);
        SelectOption(screen, "Manual");
        screen.MoveManualTarget(
            body.Position.X - screen.ManualAimPosition.X,
            body.Position.Y - screen.ManualAimPosition.Y);

        // cbtacts.pas:1646-1653: the body on its corpse cell is under the
        // cursor; in spell mode (weaponMode 0) it may be chosen.
        Assert.Same(body, screen.FocusedCombatant);
        Assert.Same(body, screen.ManualAimTarget);
        Assert.Equal(["Target"], screen.Options);
        screen.Activate();

        Assert.Contains(
            screen.Actions,
            action =>
                action.Actor == cleric.Identity.Id &&
                action.Decision.Target == fallen.Identity.Id);
    }

    [Fact]
    public void DelayedCureOnABodyResolvesOnTheCastersNextTurn()
    {
        // cbtacts.pas:1284-1300 CastSpellCombat: Cure Light Wounds (cast
        // time 5, delay 1) begins casting and moves the caster back in
        // the order; it resolves on the caster's later action and
        // magic.pas:1199-1210 heals the body, which fxengine.pas:1072-1073
        // makes unconscious. The body is aimed at when the spell resolves
        // (magic.pas:946), not when it begins.
        var cleric = CreateCharacter(
            1,
            "Cleric",
            Race.Human,
            20,
            CharacterClass.Cleric);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        cleric.Progression.SetClassLevel(0, 1);
        cleric.Spells.SetMemorized(0, new(SpellKind.CureLightWounds));
        var fallen = CreateCharacter(2, "Fallen", Race.Human, 20);
        fallen.Status = CreatureStatus.Dying;
        fallen.CurrentHitPoints = 0;
        fallen.InPlay = false;
        var screen = new CombatScreenSession(
            new Party([cleric, fallen]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        var body = screen.Combatants.Single(
            candidate =>
                candidate.Character.Identity.Id ==
                    fallen.Identity.Id);
        // Out of reach, so no blow interrupts the casting.
        screen.Combatants.Single(candidate => !candidate.IsPartyMember)
            .MoveTo(new(45, 20));

        SelectOption(screen, "Cast");
        screen.Activate();
        SelectOption(screen, "Manual");
        screen.MoveManualTarget(
            body.Position.X - screen.ManualAimPosition.X,
            body.Position.Y - screen.ManualAimPosition.Y);
        screen.Activate();

        Assert.Contains(
            screen.Actions,
            action => action.CastDelayed &&
                action.Decision.Spell == new SpellId(SpellKind.CureLightWounds));
        Assert.Contains(
            screen.Actions,
            action => action.Spell is { AmountApplied: 8 } &&
                action.Decision.Target == fallen.Identity.Id);
        Assert.Equal(8, fallen.CurrentHitPoints);
        Assert.Equal(CreatureStatus.Unconscious, fallen.Status);
        Assert.Same(screen.Current?.Character, cleric);
    }

    [Fact]
    public void ABodyDrawsAsTheCorpseTerrainTile()
    {
        // combatst.pas:776-787: a party member placed out of play has its
        // arena cell set to TERRAIN_CORPSE (c_terr.pas:12), so the body
        // is drawn as that terrain; its icon is removed.
        var fallen = CreateCharacter(2, "Fallen", Race.Human, 20);
        fallen.Status = CreatureStatus.Dying;
        fallen.InPlay = false;
        var screen = new CombatScreenSession(
            new Party([
                CreateCharacter(1, "Hero", Race.Human, 20),
                fallen,
            ]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        var body = screen.Combatants.Single(
            candidate =>
                candidate.Character.Identity.Id ==
                    fallen.Identity.Id);

        Assert.Equal((byte)31, screen.TerrainIdAt(body.Position));
        Assert.Equal(
            screen.Arena!.GetTerrainId(screen.Current!.Position),
            screen.TerrainIdAt(screen.Current.Position));
    }

    [Fact]
    public void ManualWeaponAimShowsButRejectsADownedBody()
    {
        var fallen = CreateCharacter(2, "Fallen", Race.Human, 20);
        fallen.Status = CreatureStatus.Dying;
        fallen.InPlay = false;
        var screen = new CombatScreenSession(
            new Party([
                CreateCharacter(1, "Hero", Race.Human, 20),
                fallen,
            ]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        var body = screen.Combatants.Single(
            candidate =>
                candidate.Character.Identity.Id ==
                    fallen.Identity.Id);
        SelectOption(screen, "Aim");
        SelectOption(screen, "Manual");
        screen.MoveManualTarget(
            body.Position.X - screen.ManualAimPosition.X,
            body.Position.Y - screen.ManualAimPosition.Y);

        // cbtacts.pas:1665-1667: a body on an empty corpse cell is shown
        // but is never a weapon target.
        Assert.Same(body, screen.FocusedCombatant);
        Assert.Null(screen.ManualAimTarget);
        Assert.Equal(["Exit"], screen.Options);
    }

    private static (
        CombatScreenSession Screen,
        CombatantState Aimer,
        CombatantState Enemy) CreateAimer(
        CombatWeaponProfile weapon,
        int deltaX,
        int deltaY)
    {
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(1, "Aimer", Race.Human, 20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        var aimer = screen.Current!;
        var enemy = screen.Combatants.Single(
            candidate => !candidate.IsPartyMember);
        aimer.SetPrimaryWeapon(weapon);
        aimer.MoveTo(new(10, 10));
        enemy.MoveTo(new(10 + deltaX, 10 + deltaY));
        return (screen, aimer, enemy);
    }

    [Fact]
    public void ManualMeleeAimUsesSourceSweepPass()
    {
        var fighter = CreateCharacter(
            1,
            "Fighter",
            Race.Human,
            20);
        fighter.Runtime.AttackLevel = 3;
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 3, 3);
        var screen = new CombatScreenSession(
            new Party([fighter]),
            encounter,
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        var actor = screen.Current!;
        var enemies = screen.Combatants
            .Where(candidate => !candidate.IsPartyMember)
            .ToArray();
        enemies[0].MoveTo(new(
            actor.Position.X + 1,
            actor.Position.Y));
        enemies[1].MoveTo(new(
            actor.Position.X,
            actor.Position.Y + 1));
        enemies[2].MoveTo(new(
            actor.Position.X + 1,
            actor.Position.Y + 1));
        SelectOption(screen, "Aim");
        // cbtacts.pas:1807-1809: the aim starts on the nearest target, the
        // aimer itself at distance 0; Next reaches the enemy.
        SelectOption(screen, "Next");

        SelectOption(screen, "Target");

        Assert.Contains(
            screen.Actions,
            action => action.Sweep is not null);
    }

    [Fact]
    public void YellEndsTheKenderTurnAndRemovesTheOption()
    {
        var kender = CreateCharacter(
            1,
            "Kender",
            Race.Kender,
            20);
        var screen = new CombatScreenSession(
            new Party([kender]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        Assert.Contains("Yell", screen.Options);

        SelectOption(screen, "Yell");

        Assert.Contains(
            screen.Actions,
            action => action.Decision.Intent ==
                CombatAiIntent.Yell);
        Assert.DoesNotContain("Yell", screen.Options);
    }

    [Fact]
    public void YellRecordsTheCreaturesItTaunts()
    {
        // fxengine.pas:230-243 YellTaunt: an okay creature on another
        // side with Intelligence above 3, not helpless, that fails a
        // type-4 save gets effect 91 and "wants to kill" the kender.
        var kender = CreateCharacter(1, "Kender", Race.Kender, 20);
        var screen = new CombatScreenSession(
            new Party([kender]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(1));
        screen.Activate();
        Assert.Same(kender, screen.Current!.Character);
        var enemy = screen.Combatants.Single(
            candidate => !candidate.IsPartyMember);
        enemy.Character.Runtime.Hostile = 1;
        enemy.Character.Abilities[Ability.Intelligence] = new(10, 10);

        SelectOption(screen, "Yell");

        var yell = Assert.Single(
            screen.Actions,
            action => action.Decision.Intent == CombatAiIntent.Yell);
        Assert.Equal(
            [enemy.Character.Identity.Id],
            yell.Taunted!);
        Assert.True(enemy.Character.HasEffect(KnownEffectIds.Taunted));
        var step = Assert.Single(CombatActionMessageBuilder.Build(
            yell,
            id => screen.Combatants
                .Single(candidate =>
                    candidate.Character.Identity.Id == id)
                .Character.Identity.Name,
            gameDelay: 1));
        Assert.Equal(enemy.Character.Identity.Id, step.Creature);
        // The message wraps in the 16-column window (columns 23-38).
        Assert.Equal(
            [enemy.Character.Identity.Name, "wants to kill", "Kender"],
            step.Lines!.Select(line => line.Text));
        Assert.True(step.EffectAnimation);
    }

    [Fact]
    public void AutoRunsTheCurrentTurnThroughCombatAi()
    {
        var hero = CreateCharacter(
            1,
            "Hero",
            Race.Human,
            20);
        var screen = new CombatScreenSession(
            new Party([hero]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        SelectOption(screen, "Done");
        var before = screen.Actions.Count;
        SelectOption(screen, "Auto");

        Assert.Equal(1, hero.Runtime.QuickFight);
        // combat.pas:569-571: Delay(200) before CombatAiControl.
        Assert.Equal(0.2, screen.PresentationHoldBefore(before), 6);
        Assert.Equal(0, screen.PresentationHoldBefore(before + 1));
        Assert.Contains(
            screen.Actions,
            action => action.Actor ==
                hero.Identity.Id &&
                action.Decision.Intent !=
                    CombatAiIntent.Done);
    }

    [Fact]
    public void QuickFightShortcutEnablesAiForTheParty()
    {
        var hero = CreateCharacter(
            1,
            "Hero",
            Race.Human,
            20);
        var ally = CreateCharacter(
            2,
            "Ally",
            Race.Human,
            20);
        var screen = new CombatScreenSession(
            new Party([hero, ally]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        var before = screen.Actions.Count;
        var current = screen.Current!.Character.Identity.Id;

        screen.EnablePartyQuickFight();

        Assert.Equal(1, hero.Runtime.QuickFight);
        Assert.Equal(1, ally.Runtime.QuickFight);
        // combat.pas:296-297: Delay(200) before the computer plays on.
        Assert.Equal(0.2, screen.PresentationHoldBefore(before), 6);
        // Lines 289-290: roundIndex steps back and initiative becomes 20,
        // so the creature whose menu it was acts at once, by computer.
        Assert.Equal(current, screen.Actions[before].Actor);
        Assert.True(screen.Actions[before].ComputerControlled);
        Assert.Contains(
            screen.Actions,
            action =>
                action.Decision.Intent !=
                    CombatAiIntent.Done);
    }

    // combatai.pas:606-648: with computer turns paced, a turn waits until
    // the presentation asks for each pass, shows no menu meanwhile, and a
    // Space pressed during it returns every party character to manual
    // control at its next CheckKeystroke; play then stops at a party
    // character's menu.
    [Fact]
    public void PacedComputerTurnHandsThePartyBackOnSpace()
    {
        var hero = CreateCharacter(
            1,
            "Hero",
            Race.Human,
            20);
        var ally = CreateCharacter(
            2,
            "Ally",
            Race.Human,
            20);
        var screen = new CombatScreenSession(
            new Party([hero, ally]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20))
        {
            PaceComputerTurns = true,
        };
        screen.Activate();
        var before = screen.Actions.Count;

        screen.EnablePartyQuickFight();

        Assert.True(screen.ComputerTurnWaiting);
        Assert.Equal(before, screen.Actions.Count);
        Assert.Empty(screen.Options);
        screen.PressComputerTurnKey(CombatAiKey.ReturnToManual);
        // Only the first waiting key is read.
        screen.PressComputerTurnKey(CombatAiKey.ToggleMagic);
        screen.AdvanceComputerTurn();
        Assert.Equal(0, hero.Runtime.QuickFight);
        Assert.Equal(0, ally.Runtime.QuickFight);
        Assert.False(screen.MagicEnabled);
        for (var pass = 0;
             pass < 500 && screen.ComputerTurnWaiting;
             pass++)
        {
            screen.AdvanceComputerTurn();
        }

        Assert.False(screen.ComputerTurnWaiting);
        Assert.False(screen.Completed);
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.True(screen.Current!.IsPartyMember);
        Assert.NotEmpty(screen.Options);
        Assert.All(
            screen.Actions.Skip(before),
            action => Assert.True(action.ComputerControlled));
    }

    // combatai.pas:647: only CheckKeystroke flushes the keyboard buffer.
    // A key pressed after a computer turn's last check is still waiting
    // when the party character's menu opens, and MenuHorizontal
    // (combat.pas:354) reads it as its first key; it is not applied as a
    // CheckKeystroke key (Alt-M does not toggle magic here).
    [Fact]
    public void KeyAfterTheLastComputerCheckIsHandedToTheMenu()
    {
        // The scenario is deterministic: count its waits, then press the
        // key at the last one, after every check has been made.
        var waits = RunPacedTurnsToMenu(pressAtWait: null).Waits;
        Assert.True(waits > 2);

        var (_, screen, magicBefore) = RunPacedTurnsToMenu(waits - 1);

        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.Equal(magicBefore, screen.MagicEnabled);
        Assert.Equal(CombatAiKey.ToggleMagic, screen.TakeMenuKey());
        Assert.Equal(CombatAiKey.None, screen.TakeMenuKey());
    }

    // combatai.pas:612-647: a key read by CheckKeystroke is flushed and
    // never reaches the menu.
    [Fact]
    public void KeyReadByCheckKeystrokeIsNotHandedToTheMenu()
    {
        var (_, screen, magicBefore) = RunPacedTurnsToMenu(pressAtWait: 1);

        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.NotEqual(magicBefore, screen.MagicEnabled);
        Assert.Equal(CombatAiKey.None, screen.TakeMenuKey());
    }

    [Fact]
    public void ComputerTurnKeyIsBufferedOnlyDuringAComputerTurn()
    {
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20))
        {
            PaceComputerTurns = true,
        };
        screen.Activate();

        Assert.False(screen.ComputerTurnWaiting);
        Assert.False(screen.PressComputerTurnKey(CombatAiKey.Other));
        screen.EnablePartyQuickFight();
        Assert.True(screen.ComputerTurnWaiting);
        Assert.False(screen.PressComputerTurnKey(CombatAiKey.None));
        Assert.True(screen.PressComputerTurnKey(CombatAiKey.Other));
        // Only the first waiting key is read.
        Assert.False(screen.PressComputerTurnKey(CombatAiKey.Other));
    }

    // Alt-Q puts the hero on quick fight; its paced computer turns run
    // until Space (pressed at the first wait) hands it back; the enemy's
    // paced turns follow until the hero's menu opens. Alt-M is pressed at
    // wait pressAtWait (after the first), if given.
    private static (int Waits, CombatScreenSession Screen, bool MagicBefore)
        RunPacedTurnsToMenu(int? pressAtWait)
    {
        var hero = CreateCharacter(
            1,
            "Hero",
            Race.Human,
            20);
        var screen = new CombatScreenSession(
            new Party([hero]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20))
        {
            PaceComputerTurns = true,
        };
        screen.Activate();
        var magicBefore = screen.MagicEnabled;
        screen.EnablePartyQuickFight();
        var waits = 0;
        while (screen.ComputerTurnWaiting)
        {
            Assert.True(waits < 500);
            if (waits == 0)
            {
                Assert.True(
                    screen.PressComputerTurnKey(CombatAiKey.ReturnToManual));
                screen.AdvanceComputerTurn();
                // Space was read; the buffer is empty again.
            }
            else
            {
                if (waits == pressAtWait)
                {
                    Assert.True(
                        screen.PressComputerTurnKey(CombatAiKey.ToggleMagic));
                }
                screen.AdvanceComputerTurn();
            }
            waits++;
        }
        return (waits, screen, magicBefore);
    }

    [Fact]
    public void QuickFightMagicStaysAsSetForTheNextFight()
    {
        // CS-6 (user, 2026-12-24): DKK's rule; CoK's source clears it (combatst.pas:832).
        var magic = new QuickFightMagic();
        CombatScreenSession Fight() => new(
            new Party([CreateCharacter(1, "Hero", Race.Human, 20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20),
            quickFightMagic: magic);

        Fight().ToggleMagic();

        Assert.True(Fight().MagicEnabled);
    }

    [Fact]
    public void MagicToggleControlsAiMagic()
    {
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        Assert.False(screen.MagicEnabled);
        screen.ToggleMagic();
        Assert.True(screen.MagicEnabled);
        screen.ToggleMagic();
        Assert.False(screen.MagicEnabled);
        // combat.pas:284-286: each toggle prints on the bottom line, in
        // order.
        Assert.Equal("Magic On", screen.TakeBottomLine());
        Assert.Equal("Magic Off", screen.TakeBottomLine());
        Assert.Null(screen.TakeBottomLine());
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    public void BumpingWithAnUnthrowableRangedWeaponIsRefused(
        bool throwable,
        bool refused)
    {
        // combat.pas:510-511 MeleeAttack: HasRangedWeapon and not
        // HasThrowableWeapon prints "Not with that weapon" and makes no
        // attack; the move menu stays up.
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Archer",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        var archer = screen.Current!;
        var enemy = screen.Combatants.Single(
            candidate => !candidate.IsPartyMember);
        archer.SetPrimaryWeapon(new(
            2,
            1,
            6,
            Range: 8,
            Ranged: true,
            ConsumesAmmunition: false,
            Throwable: throwable));
        enemy.MoveTo(new(
            archer.Position.X + 1,
            archer.Position.Y));
        SelectOption(screen, "Move");

        screen.MoveCurrent(1, 0);

        if (refused)
        {
            Assert.Equal("Not with that weapon", screen.TakeBottomLine());
            Assert.DoesNotContain(
                screen.Actions,
                action => action.Attack is not null);
            Assert.Equal(CombatScreenMode.Move, screen.Mode);
        }
        else
        {
            Assert.Null(screen.TakeBottomLine());
            Assert.Contains(
                screen.Actions,
                action => action.Attack is not null);
        }
    }

    // DECIDED (user, 2026-12-25, CB-10): DKK combat.pas:116, 123-185: each aging message waits for a key, and the member dies
    // after the second, before the battle is over.
    [Fact]
    public void AnAgedMemberPastTheLimitDiesAfterTheBattle()
    {
        var player = CreateCharacter(1, "Hero", Race.Human, 20);
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3);
        var screen = new CombatScreenSession(
            new Party([player]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        player.Identity.Age = 121;
        player.AgedSinceFight = true;

        while (!screen.Completed && screen.Mode != CombatScreenMode.AgingDeaths)
        {
            SelectOption(screen, "Done");
            SelectOption(screen, "Quit");
        }

        Assert.Equal(AgingPageKind.Window, screen.AgingPage!.Kind);
        screen.Activate();
        Assert.NotEqual(CreatureStatus.Gone, player.Status);
        screen.Activate();
        Assert.Equal(AgingPageKind.Witness, screen.AgingPage!.Kind);
        Assert.Equal(CreatureStatus.Gone, player.Status);
        Assert.Contains(
            screen.RoundEvents.SelectMany(block => block.Events),
            combatEvent => combatEvent is CombatCreatureDownedEvent);
        screen.Activate();
        Assert.True(screen.Completed);
    }

    [Fact]
    public void RunsEncounterAndRequiresExplicitReturn()
    {
        var player = CreateCharacter(
            1,
            "Hero",
            Race.Human,
            20);
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3);
        var screen = new CombatScreenSession(
            new Party([player]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        var enemy = screen.Combatants.Single(
            combatant => !combatant.IsPartyMember);
        Assert.Equal(
            3,
            screen.CombatPictureId(
                enemy.Character.Identity.Id));
        while (!screen.Completed)
        {
            Assert.Equal(CombatScreenMode.Commands, screen.Mode);
            SelectOption(screen, "Done");
            SelectOption(screen, "Quit");
        }

        var result = Assert.IsType<CombatEncounterResult>(
            screen.Result);
        Assert.NotEqual(
            CombatOutcome.Continuing,
            result.Outcome.Outcome);
        Assert.False(screen.ReturnRequested);
        Assert.NotNull(screen.Outcome);
        Assert.NotEmpty(screen.Combatants);
        if (screen.Result!.Actions.Count > 1)
        {
            Assert.Equal(
                screen.Result.Actions.Count,
                screen.ActionLog.Count);
            screen.MoveAction(-1);
            Assert.InRange(
                screen.ActionSelection,
                0,
                screen.Result.Actions.Count - 1);
            Assert.NotEqual(
                "No combat actions were recorded.",
                screen.ActionSummary);
        }

        screen.Activate();

        Assert.True(screen.ReturnRequested);
    }

    [Fact]
    public void PlayerCanMoveLiveAndFinishWithEnter()
    {
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        var start = screen.Current!.Position;
        SelectOption(screen, "Move");
        Assert.Equal(CombatScreenMode.Move, screen.Mode);
        Assert.Equal(
            start,
            screen.FocusedMoveDestination);
        screen.MoveCurrent(1, 0);
        screen.Activate();

        Assert.Equal(
            new CombatPosition(start.X + 1, start.Y),
            screen.Current?.Position);
        // combat.pas:466: a move step redraws the normal frame 0.
        Assert.Equal(
            0,
            screen.SpriteFrameOffset(
                screen.Current!.Character.Identity.Id));
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        SelectOption(screen, "Aim");
        Assert.Equal(CombatScreenMode.Target, screen.Mode);
        // cbtacts.pas:1807-1809: the aim starts on the nearest target, the
        // aimer itself at distance 0; Next reaches the enemy.
        Assert.Same(screen.Current, screen.FocusedCombatant);
        Assert.DoesNotContain("Target", screen.Options);
        SelectOption(screen, "Next");
        // cbtacts.pas:1496-1544 centers and highlights the aimed target.
        Assert.Same(
            screen.Combatants.Single(
                combatant => !combatant.IsPartyMember),
            screen.FocusedCombatant);
        SelectOption(screen, "Target");

        Assert.Contains(
            screen.Actions,
            action => action.Attack is not null);
    }

    [Fact]
    public void MovePromptsWithMovementLeftAndRefusesStepsItCannotPay()
    {
        // combat.pas:450-452 prompts "Move/Attack, Move Left = " with
        // movement div 2; lines 479-485 cost a step 2 (3 diagonally) per
        // terrain cost and print "can't go there" for one costing more than
        // the movement left, without moving.
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        var actor = screen.Current!;
        SelectOption(screen, "Move");
        actor.Movement = 2;
        var start = actor.Position;
        Assert.Equal(
            "Move/Attack, Move Left = 1 ",
            screen.MenuQuery);
        Assert.Equal(["Done"], screen.Options);

        screen.MoveCurrent(1, 1);

        Assert.Equal(start, actor.Position);
        Assert.Equal(2, actor.Movement);
        Assert.Equal("can't go there", screen.TakeBottomLine());
        Assert.Null(screen.TakeBottomLine());

        screen.MoveCurrent(1, 0);

        Assert.Equal(
            new CombatPosition(start.X + 1, start.Y),
            actor.Position);
        Assert.Equal(0, actor.Movement);
        Assert.Null(screen.TakeBottomLine());
        // The menu stays up at no movement (lines 446-491), for a bump
        // attack or Done.
        Assert.Equal(CombatScreenMode.Move, screen.Mode);
        Assert.Equal(
            "Move/Attack, Move Left = 0 ",
            screen.MenuQuery);

        screen.MoveCurrent(-1, 0);

        Assert.Equal("can't go there", screen.TakeBottomLine());
        Assert.Equal(
            new CombatPosition(start.X + 1, start.Y),
            actor.Position);
    }

    [Theory]
    [InlineData('1', -1, 1)]
    [InlineData('2', 0, 1)]
    [InlineData('3', 1, 1)]
    [InlineData('4', -1, 0)]
    [InlineData('5', 0, 0)]
    [InlineData('6', 1, 0)]
    [InlineData('7', -1, -1)]
    [InlineData('8', 0, -1)]
    [InlineData('9', 1, -1)]
    [InlineData('0', 0, 0)]
    public void DigitsMoveLikeTheNumberPad(
        char digit,
        int deltaX,
        int deltaY)
    {
        // menucore.pas:412-421 reinterprets 1-9 through digitScanCodes
        // (gdconsts.pas:565-567): End, Down, PgDn, Left, space, Right,
        // Home, Up, PgUp. 5 is a space and 0 is not reinterpreted.
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        var actor = screen.Current!;
        actor.MoveTo(new(10, 10));
        foreach (var other in screen.Combatants.Where(
                     combatant => combatant != actor))
        {
            other.MoveTo(new(20, 2));
        }
        actor.Movement = 12;
        Assert.False(screen.MoveByDigit(digit));
        SelectOption(screen, "Move");

        var moved = screen.MoveByDigit(digit);

        Assert.Equal(deltaX != 0 || deltaY != 0, moved);
        Assert.Equal(
            new CombatPosition(10 + deltaX, 10 + deltaY),
            actor.Position);
        Assert.Equal(CombatScreenMode.Move, screen.Mode);
    }

    [Fact]
    public void EscapeUndoRestoresWholeMovementSegment()
    {
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        var actor = screen.Current!;
        var start = actor.Position;
        var movement = actor.Movement;
        var facing = actor.Facing;
        SelectOption(screen, "Move");

        screen.MoveCurrent(1, 0);
        screen.MoveCurrent(0, 1);
        screen.Cancel();

        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.Equal(start, actor.Position);
        Assert.Equal(facing, actor.Facing);
        Assert.Equal(movement, actor.Movement);
        Assert.DoesNotContain(
            screen.Actions,
            action => action.Movement is not null);
    }

    // combat.pas:425-434 and 498-499: UndoMove restores the movement and
    // MoveMenu's common tail then drops movement below 2 half-steps, as
    // for Enter or Done.
    [Fact]
    public void EscapeUndoDropsMovementBelowTwoHalfSteps()
    {
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        var actor = screen.Current!;
        var start = actor.Position;
        actor.Movement = 1;
        SelectOption(screen, "Move");

        screen.Cancel();

        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.Same(actor, screen.Current);
        Assert.Equal(start, actor.Position);
        Assert.Equal(0, actor.Movement);
    }

    // combat.pas:429 and cbtmap.pas:590-594: UndoMove checks the start
    // cell with IsValidCreatureLoc(moving False). When another creature
    // covers it, the creature is still put back there (lines 590-591)
    // and done ends the turn through ManualControl (combat.pas:245-250).
    [Fact]
    public void EscapeUndoOntoACoveredStartCellEndsTheTurn()
    {
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        var actor = screen.Current!;
        actor.MoveTo(new(10, 10));
        var others = screen.Combatants
            .Where(combatant => combatant != actor)
            .ToList();
        foreach (var other in others)
        {
            other.MoveTo(new(20, 2));
        }
        actor.Movement = 12;
        var round = screen.Round;
        SelectOption(screen, "Move");
        screen.MoveCurrent(1, 0);
        Assert.Equal(new CombatPosition(11, 10), actor.Position);
        others[0].MoveTo(new(10, 10));

        screen.Cancel();

        Assert.Equal(new CombatPosition(10, 10), actor.Position);
        Assert.True(
            screen.Round > round || !ReferenceEquals(actor, screen.Current),
            "The actor's turn should have ended.");
        Assert.DoesNotContain(
            screen.Actions,
            action => action.Actor == actor.Character.Identity.Id &&
                action.Movement is not null);
    }

    // DKK cbtacts.pas:2179-2246 UseLeadership (CB-9, user, 2026-12-24).
    [Theory]
    [InlineData(1, false)] // d100 of 1 is under the order's 20: the player controls the NPC
    [InlineData(20, true)] // 20 is not under 20
    public void AKnightMayLeadAnNpcAlly(int roll, bool computer)
    {
        var knight = new Character(
            new(new(1), "Knight", Race.Human, CharacterClass.Knight, 0, 0) { KnightOrder = 1 },
            new(),
            new())
        {
            Status = CreatureStatus.Okay,
            CurrentHitPoints = 20,
            MaximumHitPoints = 20,
            Progression = new() { BaseThac0 = 10, BaseArmorClass = 5, MovementBase = 12 },
        };
        knight.Progression.SetClassLevel((int)CharacterClass.Knight, 3);
        knight.Runtime.QuickFight = 1;
        var ally = CreateCharacter(2, "Ally", Race.Human, 20);
        ally.Identity.SetNpc(0x81);
        ally.Abilities[Ability.Intelligence] = new(10, 10);
        var screen = new CombatScreenSession(
            new Party([knight, ally]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(roll));

        screen.Activate();

        Assert.Equal(computer, ally.Runtime.QuickFight != 0);
        Assert.Equal(0, knight.Runtime.QuickFight); // the party's own members leave quick fight, as in DKK (user, 2026-12-25)
    }

    [Fact]
    public void MovingIntoAllyRequiresAttackConfirmation()
    {
        var hero = CreateCharacter(
            1,
            "Hero",
            Race.Human,
            20);
        var ally = CreateCharacter(
            2,
            "Ally",
            Race.Human,
            20);
        ally.Identity.SetNpc(0x81);
        var screen = new CombatScreenSession(
            new Party([hero, ally]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        var actor = screen.Current!;
        var allyCombatant = screen.Combatants.Single(
            candidate =>
                candidate.Character.Identity.Id ==
                ally.Identity.Id);
        allyCombatant.MoveTo(new(
            actor.Position.X + 1,
            actor.Position.Y));
        SelectOption(screen, "Move");

        screen.MoveCurrent(1, 0);

        Assert.Equal(
            CombatScreenMode.AllyAttackConfirmation,
            screen.Mode);
        // cbtacts.pas CheckAttackAlly: YesNoMenu('Attack Ally: '), No first.
        Assert.Equal("Attack Ally: ", screen.MenuQuery);
        Assert.Equal("No", screen.Options[screen.Selection]);
        SelectOption(screen, "Yes");
        Assert.Contains(
            screen.Actions,
            action =>
                action.Decision.Target ==
                ally.Identity.Id);
        // CB-1 (user, 2026-12-24): the NPC allies stay on the party's side; CoK's source turns them hostile.
        Assert.Equal(
            CombatSide.Player,
            allyCombatant.Side);
        Assert.True(screen.AttackedAlly);
    }

    [Fact]
    public void ConsentedRangedAttackStrikesAnAlly()
    {
        // cbtacts.pas:1546-1573 ConfirmAttackTarget: after CheckAttackAlly
        // consents, MakeAttack strikes the ally with the ranged weapon.
        var ally = CreateCharacter(2, "Ally", Race.Human, 20);
        var screen = new CombatScreenSession(
            new Party([
                CreateCharacter(1, "Archer", Race.Human, 20),
                ally,
            ]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        var archer = screen.Current!;
        var allyCombatant = screen.Combatants.Single(
            candidate =>
                candidate.Character.Identity.Id ==
                    ally.Identity.Id);
        var enemy = screen.Combatants.Single(
            candidate => !candidate.IsPartyMember);
        archer.SetPrimaryWeapon(new(
            2,
            1,
            6,
            Range: 8,
            Ranged: true));
        archer.MoveTo(new(10, 10));
        allyCombatant.MoveTo(new(13, 10));
        enemy.MoveTo(new(10, 20));

        SelectOption(screen, "Aim");
        SelectOption(screen, "Next");
        Assert.Same(allyCombatant, screen.FocusedCombatant);
        SelectOption(screen, "Target");
        Assert.Equal(
            CombatScreenMode.AllyAttackConfirmation,
            screen.Mode);
        SelectOption(screen, "Yes");

        Assert.Contains(
            screen.Actions,
            action =>
                action.Decision.Intent ==
                    CombatAiIntent.RangedAttack &&
                action.Decision.Target == ally.Identity.Id);
    }

    [Fact]
    public void MovingOffArenaRequiresFleeConfirmation()
    {
        var hero = CreateCharacter(
            1,
            "Hero",
            Race.Human,
            20);
        var screen = new CombatScreenSession(
            new Party([hero]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(1));
        screen.Activate();
        screen.Current!.MoveTo(new(0, 0));
        SelectOption(screen, "Move");

        screen.MoveCurrent(-1, 0);

        Assert.Equal(
            CombatScreenMode.FleeConfirmation,
            screen.Mode);
        // combat.pas:476 YesNoMenu('Flee:'); menucore.pas:747 highlights No.
        Assert.Equal("Flee:", screen.MenuQuery);
        Assert.Equal("No", screen.Options[screen.Selection]);
        SelectOption(screen, "Yes");
        Assert.Contains(
            screen.Actions,
            action => action.Flee is not null);
    }

    [Fact]
    public void ManualCursorRequiresAValidCreatureBeforeAttack()
    {
        // cbtacts.pas:1596-1691 moves a bounded arena cursor and validates
        // the creature/cell before accepting Enter or Target.
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        SelectOption(screen, "Move");
        screen.MoveCurrent(1, 0);
        screen.Activate();
        SelectOption(screen, "Aim");
        Assert.Equal(
            CombatScreenMode.Target,
            screen.Mode);
        // cbtacts.pas:1807-1809: the aim starts on the nearest target, the
        // aimer itself at distance 0; Next reaches the enemy.
        SelectOption(screen, "Next");
        var target = screen.FocusedCombatant!;
        screen.BeginManualTarget();

        Assert.Equal(
            CombatScreenMode.ManualTarget,
            screen.Mode);
        Assert.True(screen.ManualAimValid);
        Assert.Equal(
            target.Position,
            screen.FocusedPosition);

        screen.MoveManualTarget(10, 0);
        Assert.False(screen.ManualAimValid);
        var actionCount = screen.Actions.Count;
        // menucore.pas MenuHorizontal default select: Enter returns the
        // shown option, Exit on an invalid cell (cbtacts.pas:1674-1679),
        // which returns to the Aim menu with Manual highlighted (line
        // 1856).
        screen.Activate();
        Assert.Equal(actionCount, screen.Actions.Count);
        Assert.Equal(
            CombatScreenMode.Target,
            screen.Mode);
        Assert.Equal("Manual", screen.Options[screen.Selection]);

        screen.Activate();
        Assert.Equal(
            CombatScreenMode.ManualTarget,
            screen.Mode);
        Assert.Equal(target.Position, screen.FocusedPosition);
        screen.Activate();

        Assert.Contains(
            screen.Actions,
            action => action.Attack is not null);
        Assert.NotEqual(
            CombatScreenMode.ManualTarget,
            screen.Mode);
    }

    [Fact]
    public void ManualCursorBoundsToArenaEdges()
    {
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        SelectOption(screen, "Move");
        screen.MoveCurrent(1, 0);
        screen.Activate();
        SelectOption(screen, "Aim");
        screen.BeginManualTarget();

        screen.MoveManualTarget(-100, -100);
        Assert.Equal(new CombatPosition(0, 0), screen.ManualAimPosition);
        screen.MoveManualTarget(100, 100);
        Assert.Equal(
            new CombatPosition(
                CombatPosition.MaximumX,
                CombatPosition.MaximumY),
            screen.ManualAimPosition);
    }

    [Fact]
    public void PlayerCanSelectAndCastMemorizedSpell()
    {
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.Progression.SetClassLevel(5, 1);
        // Magic Missile has area 4, so SelectCombatTargets asks for a pick
        // (cbtacts.pas:1128-1132 is only for area 0).
        mage.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        SelectOption(screen, "Cast");
        Assert.Equal(
            CombatScreenMode.CastSpell,
            screen.Mode);
        screen.Activate();
        Assert.Equal(
            CombatScreenMode.CastTarget,
            screen.Mode);
        SelectOption(screen, "Target");

        Assert.True(
            screen.Actions.Any(
                action => action.Spell is not null),
            screen.Status);
        Assert.DoesNotContain(
            mage.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == new SpellId(SpellKind.MagicMissile));
    }

    [Fact]
    public void PlayerCastPrintsTheCasterBeforeTheSpell()
    {
        // cbtacts.pas:1276-1281 CastSpellCombat: panelDirty := 1 and
        // CombatPrintCreatureInfo(caster) before the spell resolves.
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.Progression.SetClassLevel(5, 1);
        mage.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        SelectOption(screen, "Cast");
        screen.Activate();
        SelectOption(screen, "Target");

        var cast = screen.Actions.Single(action => action.Spell is not null);
        var print = Assert.IsType<CombatCreatureInfoEvent>(cast.Events[0]);
        Assert.True(print.MarkDirty);
        Assert.Equal(mage.Identity.Id, print.Info.Creature);
        var lines = screen.CreatureInfoLines(print.Info);
        Assert.Equal("Mage", lines[0].Text);
        Assert.Equal("Hitpoints", lines[1].Text);
    }

    [Fact]
    public void AreaZeroSpellIsCastOnTheCasterWithoutATargetPick()
    {
        // cbtacts.pas:1128-1132: SelectCombatTargets puts the caster in
        // the target list for an area of 0 (Detect Magic).
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.Progression.SetClassLevel(5, 1);
        mage.Spells.SetMemorized(0, new(SpellKind.DetectMagicMage));
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        SelectOption(screen, "Cast");
        screen.Activate();

        Assert.NotEqual(CombatScreenMode.CastTarget, screen.Mode);
        var action = Assert.Single(
            screen.Actions,
            action => action.Spell is not null);
        Assert.Equal(mage.Identity.Id, action.Decision.Target);
        Assert.DoesNotContain(
            mage.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == new SpellId(SpellKind.DetectMagicMage));
    }

    [Fact]
    public void HoldPersonTakesSeparatePicksAndRefusesRepeatsAndTheCaster()
    {
        // cbtacts.pas:1216-1241 SelectCombatTargets: Hold Person (23,
        // area 6) takes (6 and 3) + 1 = 3 picks; a repeat prints 'Already
        // been targeted' (line 1235) and the caster 'Cannot target
        // yourself' (lines 1222-1224, 1233), neither using a pick; leaving
        // the aim menu ends the picks (line 1240) and casts on the picks
        // made (line 1244).
        var cleric = CreateCharacter(
            1,
            "Cleric",
            Race.Human,
            20,
            CharacterClass.Cleric);
        cleric.Abilities[Ability.Wisdom] = new(18, 18);
        cleric.Progression.SetClassLevel(0, 3);
        cleric.Spells.SetMemorized(0, new(SpellKind.HoldPersonCleric));
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 2, 3);
        var screen = new CombatScreenSession(
            new Party([cleric]),
            encounter,
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        var caster = screen.Current!;
        var enemies = screen.Combatants
            .Where(combatant => !combatant.IsPartyMember)
            .ToArray();
        Assert.Equal(2, enemies.Length);
        CastDelayedAndResume(screen);
        Assert.Equal(CombatScreenMode.CastTarget, screen.Mode);

        PickSpellTarget(screen, enemies[0]);
        Assert.Equal(CombatScreenMode.CastTarget, screen.Mode);
        Assert.Null(screen.TakeBottomLine());

        PickSpellTarget(screen, enemies[0]);
        Assert.Equal("Already been targeted", screen.TakeBottomLine());
        Assert.Equal(CombatScreenMode.CastTarget, screen.Mode);

        PickSpellTarget(screen, caster);
        Assert.Equal("Cannot target yourself", screen.TakeBottomLine());
        Assert.Equal(CombatScreenMode.CastTarget, screen.Mode);

        PickSpellTarget(screen, enemies[1]);
        Assert.Equal(CombatScreenMode.CastTarget, screen.Mode);
        // Two of the three picks are kept; the refusals used none.
        Assert.Equal(
            "Choose the next spell target.",
            screen.Status);
    }

    [Fact]
    public void SilenceAimLeftEmptyByTheManualCursorCastsAtTheCell()
    {
        // cbtacts.pas:1834-1857: leaving the manual cursor with Exit sets
        // currentTarget nil and the aim cell back to the starting one; the
        // Aim menu still offers Target while ManualAimCursor's last
        // 'valid' (line 1830's 'ground') is True, as on the second enemy
        // the cursor was left on. Target confirms the cell with no creature
        // (lines 1858-1871). Silence (25, area 31) then takes the type-15
        // fallback (lines 1189-1197): the list at that cell. User override
        // (2026-12-21): DKK's radius 1 (cbtacts.pas:1137), not CoK's 0.
        var cleric = CreateCharacter(
            1,
            "Cleric",
            Race.Human,
            20,
            CharacterClass.Cleric);
        cleric.Abilities[Ability.Wisdom] = new(18, 18);
        cleric.Progression.SetClassLevel(0, 3);
        cleric.Spells.SetMemorized(0, new(SpellKind.Silence15Radius));
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 2, 3);
        var screen = new CombatScreenSession(
            new Party([cleric]),
            encounter,
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        var caster = screen.Current!;
        var enemy = screen.Combatants.First(
            combatant => !combatant.IsPartyMember);
        var cell = enemy.Position;
        CastDelayedAndResume(screen);
        Assert.Equal(CombatScreenMode.CastTarget, screen.Mode);
        for (var step = 0;
             !ReferenceEquals(screen.FocusedCombatant, enemy);
             step++)
        {
            Assert.True(step < 32, "The target was not offered.");
            SelectOption(screen, "Next");
        }

        SelectOption(screen, "Manual");
        Assert.Equal(CombatScreenMode.ManualTarget, screen.Mode);
        screen.MoveManualTarget(1, 0);
        screen.Cancel();

        Assert.Equal(CombatScreenMode.CastTarget, screen.Mode);
        Assert.Null(screen.FocusedCombatant);
        Assert.Equal("No target.", screen.Status);
        // Exit leaves Manual highlighted (horizontalChoice 3).
        Assert.Equal("Manual", screen.Options[screen.Selection]);

        SelectOption(screen, "Target");

        var cast = Assert.Single(
            screen.Actions,
            action => action.Spell is not null).Spell!.Cast;
        Assert.Equal(cell, cast.TargetPosition);
        var nearby = screen.Combatants
            .Where(combatant =>
                Math.Abs(combatant.Position.X - cell.X) <= 1 &&
                Math.Abs(combatant.Position.Y - cell.Y) <= 1)
            .Select(combatant => combatant.Character.Identity.Id);
        Assert.Equal(nearby.Order(Comparer<CharacterId>.Create(
                (a, b) => a.Value.CompareTo(b.Value))),
            cast.AreaTargets!.OrderBy(id => id.Value));
        Assert.Null(caster.QueuedSpell);
    }

    [Fact]
    public void ASilencedPlayersMessageShowsAsTheTurnStarts()
    {
        // combat.pas:211: condition 15 prints before ManualControl's menu.
        var cleric = CreateCharacter(
            1,
            "Cleric",
            Race.Human,
            20,
            CharacterClass.Cleric);
        cleric.AddEffect(new(KnownEffectIds.Silence, 0, 0, 0));
        var screen = new CombatScreenSession(
            new Party([cleric]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();

        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.Contains(
            screen.Actions.SelectMany(action => action.Events),
            combatEvent => combatEvent is CombatCreatureMessageEvent
            {
                Text: "is silenced",
            });
    }

    [Fact]
    public void NextAfterAnEmptySilenceAimShowsATargetAgain()
    {
        // cbtacts.pas:1817-1826: N steps from the kept index and sets
        // currentTarget again.
        var cleric = CreateCharacter(
            1,
            "Cleric",
            Race.Human,
            20,
            CharacterClass.Cleric);
        cleric.Abilities[Ability.Wisdom] = new(18, 18);
        cleric.Progression.SetClassLevel(0, 3);
        cleric.Spells.SetMemorized(0, new(SpellKind.Silence15Radius));
        var screen = new CombatScreenSession(
            new Party([cleric]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        CastDelayedAndResume(screen);
        SelectOption(screen, "Manual");
        screen.Cancel();
        Assert.Null(screen.FocusedCombatant);

        SelectOption(screen, "Next");

        Assert.NotNull(screen.FocusedCombatant);
    }

    [Fact]
    public void SpellAimOffersNoTargetBeyondTheSpellRange()
    {
        // cbtacts.pas:1071 passes CalcSpellRange to CombatAimMenu, and
        // AimTargetMenu (lines 1508-1527) offers Target only when the
        // terrain-ignoring distance to the aim cell is within it. Cause
        // Light Wounds is a touch spell, so an enemy beyond reach is never
        // offered, and the spell stays memorized.
        var cleric = CreateCharacter(
            1,
            "Cleric",
            Race.Human,
            20,
            CharacterClass.Cleric);
        cleric.Abilities[Ability.Wisdom] = new(18, 18);
        cleric.Progression.SetClassLevel(0, 3);
        cleric.Spells.SetMemorized(0, new(SpellKind.CauseLightWounds));
        var screen = new CombatScreenSession(
            new Party([cleric]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        var caster = screen.Current!;
        var enemy = screen.Combatants.Single(
            combatant => !combatant.IsPartyMember);
        CastDelayedAndResume(screen);
        Assert.Equal(CombatScreenMode.CastTarget, screen.Mode);
        // Lines 1807-1809: the menu opens on the aimer, at distance 0.
        Assert.Same(caster, screen.FocusedCombatant);
        Assert.Contains("Target", screen.Options);
        for (var step = 0;
             !ReferenceEquals(screen.FocusedCombatant, enemy);
             step++)
        {
            Assert.True(step < 32, "The target was not listed.");
            SelectOption(screen, "Next");
        }

        Assert.DoesNotContain("Target", screen.Options);
        Assert.Contains(
            cleric.Spells.Memorized,
            slot => slot?.Spell == new SpellId(SpellKind.CauseLightWounds));
        Assert.DoesNotContain(
            screen.Actions,
            action => action.Spell is not null);
    }

    [Fact]
    public void LeavingTheManualCursorOnAnInvalidCellWithdrawsTarget()
    {
        // cbtacts.pas:1830: ManualAimCursor's var 'valid' is CombatAimMenu's
        // 'ground', which AimTargetMenu needs to offer Target (line 1518);
        // Next or Prev set it True again (lines 1821, 1827).
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.Progression.SetClassLevel(5, 1);
        mage.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        SelectOption(screen, "Cast");
        screen.Activate();
        Assert.Equal(CombatScreenMode.CastTarget, screen.Mode);
        SelectOption(screen, "Next");
        Assert.Contains("Target", screen.Options);

        SelectOption(screen, "Manual");
        screen.MoveManualTarget(40, 20);
        Assert.False(screen.ManualAimValid);
        Assert.Equal(["Exit"], screen.Options);
        screen.Cancel();

        Assert.Equal(CombatScreenMode.CastTarget, screen.Mode);
        Assert.DoesNotContain("Target", screen.Options);
        SelectOption(screen, "Prev");
        SelectOption(screen, "Next");
        Assert.Contains("Target", screen.Options);
    }

    [Fact]
    public void AimMenusAskTheViewToRecentre()
    {
        // cbtacts.pas:1874-1890: Center and Exit recentre on the aim cell
        // (px, py) and Escape on the cell the menu opened on (the aimer);
        // leaving ManualAimCursor recentres on its starting cell (line
        // 1716). Each is ScrollView(x, y, 0, 8).
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.Progression.SetClassLevel(5, 1);
        mage.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        var caster = screen.Current!;
        SelectOption(screen, "Cast");
        screen.Activate();
        Assert.Null(screen.TakeViewRecenter());
        SelectOption(screen, "Next");
        var aimed = screen.FocusedCombatant!;
        SelectOption(screen, "Center");
        Assert.Equal(aimed.Position, screen.TakeViewRecenter());
        Assert.Null(screen.TakeViewRecenter());

        SelectOption(screen, "Manual");
        screen.MoveManualTarget(2, 2);
        screen.Cancel();
        Assert.Equal(aimed.Position, screen.TakeViewRecenter());

        screen.Cancel();
        Assert.Equal(caster.Position, screen.TakeViewRecenter());
    }

    [Fact]
    public void GroundSpellAimsAtAListedCreaturesCell()
    {
        // cbtacts.pas:1199-1210: an area of 8-14 runs SelectSpellTarget
        // with groundOk 1, so CombatAimMenu's list opens as for any spell;
        // Target on a creature sets targetX/Y to its cell (lines
        // 1103-1105), and the area list is built there.
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Abilities[Ability.Intelligence] = new(18, 18);
        mage.Progression.SetClassLevel(5, 7);
        mage.Spells.SetMemorized(0, new(SpellKind.IceStorm));
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        var enemy = screen.Combatants.Single(
            combatant => !combatant.IsPartyMember);
        var cell = enemy.Position;
        CastDelayedAndResume(screen);
        Assert.Equal(CombatScreenMode.CastTarget, screen.Mode);
        PickSpellTarget(screen, enemy);

        var cast = Assert.Single(
            screen.Actions,
            action => action.Spell is not null).Spell!.Cast;
        Assert.Equal(cell, cast.TargetPosition);
    }

    [Fact]
    public void BlessAimedAtTheCasterBlessesItsSideAroundTheCell()
    {
        // Bless has area 10, so SelectCombatTargets builds the radius-2
        // list at the aim cell (cbtacts.pas:1199-1210); the aim menu opens
        // on the caster, and Target aims at its cell. SpellBless
        // (magic.pas:1189-1192) is CastOneSide on the caster's side
        // (lines 1175-1187), which drops creatures of the other side and,
        // for Bless in combat, creatures with an enemy adjacent.
        var cleric = CreateCharacter(
            1,
            "Cleric",
            Race.Human,
            20,
            CharacterClass.Cleric);
        cleric.Abilities[Ability.Wisdom] = new(18, 18);
        cleric.Progression.SetClassLevel(0, 3);
        cleric.Spells.SetMemorized(0, new(SpellKind.BlessCleric));
        var screen = new CombatScreenSession(
            new Party([cleric]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        var caster = screen.Current!;
        CastDelayedAndResume(screen);
        Assert.Equal(CombatScreenMode.CastTarget, screen.Mode);
        Assert.Same(caster, screen.FocusedCombatant);
        SelectOption(screen, "Target");

        var cast = Assert.Single(
            screen.Actions,
            action => action.Spell is not null).Spell!.Cast;
        Assert.Equal(caster.Position, cast.TargetPosition);
        Assert.True(cleric.HasEffect(KnownEffectIds.Bless));
        Assert.All(
            screen.Combatants.Where(
                combatant => !combatant.IsPartyMember),
            enemy => Assert.False(
                enemy.Character.HasEffect(KnownEffectIds.Bless)));
    }

    [Fact]
    public void ManualGroundCursorRefusesACellBeyondTheSpellRange()
    {
        // cbtacts.pas:1660: a cell beyond the aim range is invalid, bare
        // or not, even with groundMode 1.
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.Progression.SetClassLevel(5, 1);
        mage.Spells.SetMemorized(0, new(SpellKind.IceStorm));
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        CastDelayedAndResume(screen);
        SelectOption(screen, "Manual");
        Assert.True(screen.ManualAimValid);
        screen.MoveManualTarget(0, 10);

        Assert.False(screen.ManualAimValid);
        Assert.Equal(["Exit"], screen.Options);
    }

    [Fact]
    public void HoldPersonWithNoPickAsksToAbortTheSpell()
    {
        // cbtacts.pas:1243-1244: no separate pick leaves cast False; a
        // refused pick of the caster is not a pick.
        var cleric = CreateCharacter(
            1,
            "Cleric",
            Race.Human,
            20,
            CharacterClass.Cleric);
        cleric.Abilities[Ability.Wisdom] = new(18, 18);
        cleric.Progression.SetClassLevel(0, 3);
        cleric.Spells.SetMemorized(0, new(SpellKind.HoldPersonCleric));
        var screen = new CombatScreenSession(
            new Party([cleric]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        var caster = screen.Current!;
        CastDelayedAndResume(screen);
        PickSpellTarget(screen, caster);
        Assert.Equal("Cannot target yourself", screen.TakeBottomLine());

        SelectOption(screen, "Exit");

        // magic.pas:982-988: the spell resolves after its delay, so a
        // failed pick (b 0) asks 'Abort Spell? '; No aims again.
        Assert.Equal(CombatScreenMode.QueuedSpellAbort, screen.Mode);
        Assert.Equal("Abort Spell? ", screen.MenuQuery);
        Assert.Equal("No", screen.Options[screen.Selection]);
        screen.Activate();
        Assert.Equal(CombatScreenMode.CastTarget, screen.Mode);
        Assert.Equal(new SpellId(SpellKind.HoldPersonCleric), caster.QueuedSpell);

        // Yes prints 'Spell Aborted' and loses the spell.
        SelectOption(screen, "Exit");
        SelectOption(screen, "Yes");
        Assert.Null(caster.QueuedSpell);
        Assert.DoesNotContain(
            cleric.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == new SpellId(SpellKind.HoldPersonCleric));
        Assert.Contains(
            screen.Actions.SelectMany(action => action.Events),
            combatEvent => combatEvent is CombatBottomLineEvent
            {
                Text: "Spell Aborted",
            });
    }

    [Fact]
    public void WeightedSpellLeftBeforeAnyPickIsSpentOnNoTarget()
    {
        // SOURCE DEFECT (cbtacts.pas:1124, 1137-1179): type 5 (Faerie
        // Fire 79, area 5) sets cast True and never clears it, so leaving
        // the aim menu before the first pick still spends the spell, with
        // no target.
        // Faerie Fire is cast class 1, cast by a ranger above level 6
        // (MagicSpellRules.ClassCanCastSpell).
        var ranger = CreateCharacter(
            1,
            "Ranger",
            Race.Human,
            20,
            CharacterClass.Ranger);
        ranger.Abilities[Ability.Wisdom] = new(18, 18);
        ranger.Progression.SetClassLevel(4, 9);
        ranger.Spells.SetMemorized(0, new(SpellKind.FaerieFire));
        var screen = new CombatScreenSession(
            new Party([ranger]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        var caster = screen.Current!;
        CastDelayedAndResume(screen);
        Assert.Equal(CombatScreenMode.CastTarget, screen.Mode);

        SelectOption(screen, "Exit");

        // The loop ends with cast True, so the screen casts instead of
        // returning to the command menu. castTime 3 div 3 delays it
        // (cbtacts.pas:1284-1300); when it resolves, RemoveSpell spends it
        // (magic.pas:970) and SOURCE DEFECT: SpellFaerieFire
        // (magic.pas:2090) has an empty body, so nothing else happens.
        Assert.DoesNotContain(
            ranger.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == new SpellId(SpellKind.FaerieFire));
        Assert.Null(caster.QueuedSpell);
        Assert.Empty(caster.Character.Effects);
    }

    [Fact]
    public void ItemSpellCastsOnEverySeparatePickInOrder()
    {
        // cbtacts.pas:1216-1247: Dust of Disappearance (63, area 7) takes
        // (7 and 3) + 1 = 4 picks; the caster is accepted (only 23 and 49
        // refuse it, lines 1222-1224); leaving the aim menu casts on the
        // picks made, in order. spellTbl[63] castTime 0 casts at once.
        var fighter = CreateCharacter(
            1,
            "Fighter",
            Race.Human,
            20);
        fighter.AddItem(new(
            new(21),
            "Dust",
            new(2),
            new StandardItemData(1, 63, 0))
        {
            Equipped = true,
        });
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 2, 3);
        var screen = new CombatScreenSession(
            new Party([fighter]),
            encounter,
            new CreatureCatalog(),
            new FixedRandom(20),
            baseItems: CreateWandCatalog());

        screen.Activate();
        var caster = screen.Current!;
        var enemies = screen.Combatants
            .Where(combatant => !combatant.IsPartyMember)
            .ToArray();
        // spellTbl[63] range 0 with a nonzero area is 1 (magic.pas
        // CalcSpellRange): the second pick stands beside the caster.
        var beside = new[] { (1, 0), (-1, 0), (0, 1), (0, -1) }
            .Select(step => new CombatPosition(
                caster.Position.X + step.Item1,
                caster.Position.Y + step.Item2))
            .First(cell => screen.Combatants.All(
                combatant => combatant.Position != cell));
        enemies[1].MoveTo(beside);
        SelectOption(screen, "Use");
        ChooseItemAction(screen, 0, "Use");
        Assert.Equal(CombatScreenMode.UseTarget, screen.Mode);

        PickSpellTarget(screen, caster);
        Assert.Null(screen.TakeBottomLine());
        PickSpellTarget(screen, enemies[1]);
        PickSpellTarget(screen, caster);
        Assert.Equal("Cannot target yourself", screen.TakeBottomLine());
        PickSpellTarget(screen, enemies[1]);
        Assert.Equal("Already been targeted", screen.TakeBottomLine());
        Assert.Equal(CombatScreenMode.UseTarget, screen.Mode);

        SelectOption(screen, "Exit");

        var action = Assert.Single(
            screen.Actions,
            candidate => candidate.Spell is not null);
        Assert.Equal(
            [caster.Character.Identity.Id, enemies[1].Character.Identity.Id],
            action.Spell!.Cast.AreaTargets);
        // The aim cell is the last pick's (lines 1228-1229, 1245-1246).
        Assert.Equal(
            enemies[1].Character.Identity.Id,
            action.Spell.Cast.Target);
    }

    [Fact]
    public void CampOnlyItemSpellIsCastAndEndsTheTurn()
    {
        // viewchar.pas:771-773, 805 UseItem casts an effect item's spell
        // (effect and $7F) without reading combatOk: Neutralize Poison
        // (67, combatOk 0, area 0; gdconsts.pas:804-806) cures the user at
        // once (magic.pas:2005-2025). done is True, so the turn ends,
        // though EndActions is skipped (lines 807-809).
        var fighter = CreateCharacter(
            1,
            "Fighter",
            Race.Human,
            20);
        fighter.AddEffect(new(KnownEffectIds.Poisoned, 0, 255, 0));
        fighter.AddItem(new(
            new(21),
            "Staff",
            new(2),
            new StandardItemData(1, 67, 0))
        {
            Equipped = true,
        });
        var screen = new CombatScreenSession(
            new Party([fighter]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20),
            baseItems: CreateWandCatalog());
        screen.Activate();
        Assert.Same(fighter, screen.Current!.Character);
        var round = screen.Round;
        SelectOption(screen, "Use");
        ChooseItemAction(screen, 0, "Use");

        Assert.False(fighter.HasEffect(KnownEffectIds.Poisoned));
        Assert.Contains(
            screen.Actions,
            action =>
                action.Decision.Spell == new SpellId(SpellKind.NeutralizePoison) &&
                action.Spell is not null);
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.NotNull(screen.Current);
        Assert.True(
            screen.Round > round ||
            !ReferenceEquals(screen.Current!.Character, fighter));
    }

    [Fact]
    public void ManualSpellAimRejectsOutOfRangeCreature()
    {
        // magic.pas:794-805 supplies range; cbtacts.pas:1596-1684 walks
        // the line and validates the cell before target confirmation.
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.Progression.SetClassLevel(5, 1);
        mage.Spells.SetMemorized(0, new(SpellKind.MagicMissile));
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        screen.Combatants.Single(
                combatant => !combatant.IsPartyMember)
            .MoveTo(
                new CombatPosition(
                    CombatPosition.MaximumX,
                    CombatPosition.MaximumY));
        SelectOption(screen, "Cast");
        screen.Activate();
        SelectOption(screen, "Next");
        screen.BeginManualTarget();

        Assert.Equal(
            CombatScreenMode.ManualTarget,
            screen.Mode);
        Assert.False(screen.ManualAimValid);
        Assert.Null(screen.ManualAimTarget);
    }

    [Fact]
    public void DelayedGroundSpellOpensTheAimMenuWhenItResolves()
    {
        // cbtacts.pas:1199-1211: area nibbles 8..14 open CombatAimMenu
        // with groundMode 1, and its Manual cursor may take a bare cell.
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.Progression.SetClassLevel(5, 1);
        mage.Spells.SetMemorized(0, new(SpellKind.IceStorm));
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        CastDelayedAndResume(screen);

        Assert.Equal(
            CombatScreenMode.CastTarget,
            screen.Mode);
        Assert.Same(screen.Combatants[0], screen.FocusedCombatant);
        SelectOption(screen, "Manual");
        Assert.Equal(
            CombatScreenMode.ManualTarget,
            screen.Mode);
        Assert.True(screen.ManualAimValid);
        Assert.Null(screen.ManualAimTarget);

        screen.MoveManualTarget(1, 0);
        screen.Activate();

        var cast = Assert.Single(
            screen.Actions,
            action => action.Spell is not null).Spell!.Cast;
        Assert.Equal(new CombatPosition(2, 1), cast.TargetPosition);
        Assert.Null(screen.Combatants[0].QueuedSpell);
        Assert.Contains(
            screen.Actions,
            action =>
                action.Decision.Spell == new SpellId(SpellKind.IceStorm));
    }

    [Fact]
    public void DimensionDoorAimRejectsCreatureCellsAndMovesTheCaster()
    {
        // cbtacts.pas:1070: spell 83 passes attackGate 0, so
        // ManualAimCursor (lines 1662-1664) rejects a cell holding a
        // creature; a bare cell is valid (area 8, lines 1201-1210), and
        // magic.pas:2142 moves the caster there.
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Abilities[Ability.Intelligence] = new(18, 18);
        mage.Progression.SetClassLevel(5, 7);
        mage.Spells.SetMemorized(0, new(SpellKind.DimensionDoor));
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();
        SelectOption(screen, "Cast");
        screen.Activate();

        // SOURCE DEFECT: AimTargetMenu ignores attackGate, so the list
        // offers Target on the caster (cbtacts.pas:1517-1519).
        Assert.Equal(
            CombatScreenMode.CastTarget,
            screen.Mode);
        Assert.Contains("Target", screen.Options);
        SelectOption(screen, "Manual");
        Assert.Equal(
            CombatScreenMode.ManualTarget,
            screen.Mode);
        // The cursor starts on the caster's own cell.
        Assert.False(screen.ManualAimValid);
        var enemy = screen.Combatants.First(
            combatant => !combatant.IsPartyMember);
        var caster = screen.Combatants[0];
        screen.MoveManualTarget(
            enemy.Position.X - caster.Position.X,
            enemy.Position.Y - caster.Position.Y);
        Assert.False(screen.ManualAimValid);

        var destination = new CombatPosition(
            caster.Position.X,
            caster.Position.Y + 2);
        screen.MoveManualTarget(
            destination.X - enemy.Position.X,
            destination.Y - enemy.Position.Y);
        Assert.True(screen.ManualAimValid);
        screen.Activate();

        Assert.Equal(destination, caster.Position);
        var action = Assert.Single(
            screen.Actions,
            candidate => candidate.Spell is not null);
        Assert.Contains(
            action.Spell!.PresentationEvents!,
            presentation => presentation.Text == "Mage teleports");
    }

    [Fact]
    public void PlayerCanUseScrollSpellAsItemSource()
    {
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Abilities[Ability.Intelligence] = new(10, 10);
        mage.Progression.SetClassLevel(5, 1);
        mage.AddItem(new(
            new(10),
            "Magic Missile Scroll",
            new(39),
            new ScrollData(
                new(new(SpellKind.MagicMissile), false),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
            Equipped = true,
        });
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        // combat.pas:257-262: Use runs UseItemMenu; Use on the readied
        // scroll lists its spells (viewchar.pas:UseItem, line 768).
        screen.Activate();
        SelectOption(screen, "Use");
        ChooseItemAction(screen, 0, "Use");
        Assert.Equal(
            CombatScreenMode.UseItem,
            screen.Mode);
        screen.Activate();
        Assert.Equal(
            CombatScreenMode.UseTarget,
            screen.Mode);
        SelectOption(screen, "Target");

        Assert.Contains(
            screen.Actions,
            action => action.Decision.Intent ==
                CombatAiIntent.UseItem);
        Assert.Empty(mage.Inventory);
    }

    [Fact]
    public void ScrollUseShowsTheScrollSpellMenuAndExitReturnsToItems()
    {
        // viewchar.pas:UseItem line 768 SpellMenu(2, 1): "Spells on
        // Scroll" over magic.pas:AddScrollSpells (677-698), each slot in
        // order through AddScrollSpellLine (552-592): a label when the
        // level changes, ' *' for a spell marked for scribing, and no
        // merged counts.
        var cleric = CreateCharacter(
            1,
            "Cleric",
            Race.Human,
            20,
            CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 1);
        var scroll = new Item(
            new(10),
            "Scroll",
            new(39),
            new ScrollData(
                new(new(SpellKind.CureLightWounds), false),
                new(new(SpellKind.CureLightWounds), true),
                new(new(SpellKind.FindTraps), false)))
        {
            UnidentifiedMask = 0x20,
            Equipped = true,
        };
        cleric.AddItem(scroll);
        var screen = new CombatScreenSession(
            new Party([cleric]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        SelectOption(screen, "Use");
        var view = screen.CharacterView!;
        ChooseItemAction(screen, 0, "Use");

        Assert.Equal(CombatScreenMode.UseItem, screen.Mode);
        Assert.Null(screen.CharacterView);
        var menu = Assert.IsType<LabeledVerticalMenu>(
            screen.CastSpellMenu);
        Assert.Equal(
            [
                ("1st Level", true),
                ("  Cure Light Wounds", false),
                (" *Cure Light Wounds", false),
                ("2nd Level", true),
                ("  Find Traps", false),
            ],
            menu.Members.Select(member => (member.Text, member.IsLabel)));
        Assert.Equal("Spells on Scroll", screen.SpellMenuTitle);
        // magic.pas:503-515 SpellSelection(1): 'Choose Spell: ' and
        // 'Cast' plus Exit.
        Assert.Equal("Cast Exit", screen.CastSpellCommands!.Text);
        Assert.Equal(["Cast", "Exit"], screen.Options);
        Assert.Equal(string.Empty, screen.Status);
        // SOURCE DEFECT (LabeledVerticalMenu): the highlight starts on
        // the last spell because member 0 is a label.
        Assert.Equal(4, menu.Selection);

        // Exit returns spell 0: UseItem leaves done False and the item
        // menu shows again with no message (viewchar.pas:773-775).
        Assert.True(screen.ActivateHotkey('E'));
        Assert.Equal(CombatScreenMode.View, screen.Mode);
        Assert.Same(view, screen.CharacterView);
        Assert.Equal(CharacterViewMode.Items, view.Mode);
        Assert.Equal(string.Empty, view.Status);
        Assert.Null(screen.CastSpellMenu);
        Assert.Contains(scroll, cleric.Inventory);

        // Escape does the same (menucore.pas:269-273).
        ChooseItemAction(screen, 0, "Use");
        Assert.Equal(CombatScreenMode.UseItem, screen.Mode);
        screen.Cancel();
        Assert.Equal(CombatScreenMode.View, screen.Mode);
        Assert.Same(view, screen.CharacterView);

        // Cure Light Wounds from the first slot targets a creature.
        ChooseItemAction(screen, 0, "Use");
        screen.MoveSelection(1);
        Assert.Equal(1, screen.CastSpellMenu!.Selection);
        Assert.True(screen.ActivateHotkey('C'));
        Assert.NotEqual(CombatScreenMode.UseItem, screen.Mode);
    }

    [Fact]
    public void CampOnlyScrollSpellIsCastAndEndsTheTurn()
    {
        // viewchar.pas:760-824 UseItem never reads combatOk: Find Traps
        // (22, combatOk 0, castTime 5, area 0; gdconsts.pas:669-671) is
        // cast at once on the reader through Magic.CastSpell, whose
        // SpellDetection (magic.pas:1217-1220) adds effect 19 with
        // 'is affected'. The scroll spell is spent (line 813) and the
        // turn ends (done True), though EndActions is skipped (lines
        // 807-809).
        var cleric = CreateCharacter(
            1,
            "Cleric",
            Race.Human,
            20,
            CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 3);
        var scroll = new Item(
            new(10),
            "Scroll",
            new(39),
            new ScrollData(
                new(new(SpellKind.FindTraps), false),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
            Equipped = true,
        };
        cleric.AddItem(scroll);
        var screen = new CombatScreenSession(
            new Party([cleric]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        var round = screen.Round;
        SelectOption(screen, "Use");
        ChooseItemAction(screen, 0, "Use");
        Assert.Equal(CombatScreenMode.UseItem, screen.Mode);

        Assert.True(screen.ActivateHotkey('C'));

        Assert.Null(screen.TakeBottomLine());
        Assert.Single(
            cleric.Effects,
            effect => effect.Id == new EffectId(EffectKind.Effect19));
        Assert.Equal(
            new SpellId(0),
            Assert.IsType<ScrollData>(scroll.Variant).First.Spell);
        Assert.Contains(
            screen.Actions,
            action =>
                action.Decision.Intent == CombatAiIntent.UseItem &&
                action.Decision.Spell == new SpellId(SpellKind.FindTraps) &&
                action.Spell is not null &&
                !action.CastDelayed);
        // The turn ended: the screen waits for the reader's next turn.
        Assert.True(screen.Round > round);
        Assert.Same(cleric, screen.Current?.Character);
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
    }

    [Fact]
    public void MiscastCampOnlyScrollSpellReturnsToTheItemMenu()
    {
        // magic.pas:935-941: with effect 74 a 1 on RollDice(1, 2)
        // miscasts and leaves sel False. Knock (31) has combatOk 0, so
        // UseItem does not call EndActions (viewchar.pas:807-809): done
        // stays False, nothing is spent (lines 812-813) and UseItemMenu
        // shows the item menu again (lines 531-535); the turn goes on.
        var cleric = CreateCharacter(
            1,
            "Cleric",
            Race.Human,
            20,
            CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 3);
        cleric.AddEffect(new(KnownEffectIds.RandomDispelMagic, 100, 0, 0));
        var scroll = new Item(
            new(10),
            "Scroll",
            new(39),
            new ScrollData(
                new(new(SpellKind.Knock), false),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
            Equipped = true,
        };
        cleric.AddItem(scroll);
        var screen = new CombatScreenSession(
            new Party([cleric]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(1));
        screen.Activate();
        Assert.Same(cleric, screen.Current?.Character);
        var round = screen.Round;
        SelectOption(screen, "Use");
        var view = screen.CharacterView!;
        ChooseItemAction(screen, 0, "Use");
        Assert.Equal(CombatScreenMode.UseItem, screen.Mode);

        Assert.True(screen.ActivateHotkey('C'));

        Assert.Equal(CombatScreenMode.View, screen.Mode);
        Assert.Same(view, screen.CharacterView);
        Assert.Equal(CharacterViewMode.Items, view.Mode);
        Assert.Null(screen.CastSpellMenu);
        Assert.Equal(
            new SpellId(SpellKind.Knock),
            Assert.IsType<ScrollData>(scroll.Variant).First.Spell);
        Assert.Equal(round, screen.Round);
        Assert.Same(cleric, screen.Current?.Character);
        Assert.Contains(
            screen.Actions,
            action => action.MiscastEvents is { Count: > 0 });
    }

    [Fact]
    public void GiantStrengthScrollCastsOnTheReaderAtOnce()
    {
        // Giant Strength (59) has combatOk 2 in spellTbl
        // (gdconsts.pas:780-782), so it is not a camp-only spell: picking
        // it casts on the reader at once (area 0, cast time 0) and runs
        // magic.pas:1952-1962 SpellGiantStrength. (This test used to cover
        // the refusal for a missing combat profile; 59 was the last
        // combat-legal spell without one.)
        Assert.True(
            SourceCombatSpellCatalog.Create().TryGet(new(SpellKind.Spell59), out _));
        var cleric = CreateCharacter(
            1,
            "Cleric",
            Race.Human,
            20,
            CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 5);
        cleric.Abilities[Ability.Strength] = new(10, 10);
        var scroll = new Item(
            new(10),
            "Scroll",
            new(39),
            new ScrollData(
                new(new(SpellKind.Spell59), false),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
            Equipped = true,
        };
        cleric.AddItem(scroll);
        var screen = new CombatScreenSession(
            new Party([cleric]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        SelectOption(screen, "Use");
        ChooseItemAction(screen, 0, "Use");
        Assert.Equal(CombatScreenMode.UseItem, screen.Mode);

        Assert.True(screen.ActivateHotkey('C'));

        Assert.Single(
            cleric.Effects,
            effect => effect.Id == KnownEffectIds.GiantStrength);
        Assert.Equal(21, cleric.Abilities[Ability.Strength].Current);
        Assert.Equal(
            new SpellId(0),
            Assert.IsType<ScrollData>(scroll.Variant).First.Spell);
    }

    [Fact]
    public void QueuedFireShieldAsksFlameTypeWhenItResolves()
    {
        // cbtacts.pas:1284-1300: Fire Shield (cast time 4) "Begins
        // Casting". combat.pas:238-242 ManualControl resolves it on the
        // caster's next turn, and SpellFireShield asks 'flame type: '
        // (magic.pas:2182). Escape asks 'Abort spell? ' (line 2197); N
        // repeats the flame menu (lines 2198-2201); C then adds effects 54
        // and 112 to the caster (lines 2191-2196).
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Abilities[Ability.Intelligence] = new(18, 18);
        mage.Progression.SetClassLevel(5, 7);
        mage.Spells.SetMemorized(0, new(SpellKind.FireShield));
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(1));
        screen.Activate();
        var caster = screen.Current!;

        SelectOption(screen, "Cast");
        screen.Activate();

        Assert.Equal(CombatScreenMode.FireShieldFlame, screen.Mode);
        Assert.Same(caster, screen.Current);
        Assert.Equal(new SpellId(SpellKind.FireShield), caster.QueuedSpell);
        Assert.Equal("flame type: ", screen.MenuQuery);
        Assert.Equal(["Hot", "Cold"], screen.Options);
        Assert.Empty(mage.Effects);

        screen.Cancel();
        Assert.Equal(CombatScreenMode.FireShieldAbort, screen.Mode);
        Assert.Equal("Abort spell? ", screen.MenuQuery);
        Assert.Equal(["Yes", "No"], screen.Options);

        Assert.True(screen.ActivateHotkey('N'));
        Assert.Equal(CombatScreenMode.FireShieldFlame, screen.Mode);

        Assert.True(screen.ActivateHotkey('C'));

        Assert.Equal(
            [54, 112],
            mage.Effects.Select(effect => (int)effect.Id.ChampionsNumber));
        Assert.Null(caster.QueuedSpell);
        Assert.DoesNotContain(
            mage.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == new SpellId(SpellKind.FireShield));
        Assert.Contains(
            screen.Actions,
            action => action.Spell?.Cast.FireShieldChoice ==
                FireShieldChoice.Cold);
    }

    [Fact]
    public void FireShieldAbortLosesTheSpellWithNoEffect()
    {
        // magic.pas:2197-2199: Y to 'Abort spell? ' ends the handler. The
        // spell was already removed (magic.pas:969).
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Abilities[Ability.Intelligence] = new(18, 18);
        mage.Progression.SetClassLevel(5, 7);
        mage.Spells.SetMemorized(0, new(SpellKind.FireShield));
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(1));
        screen.Activate();
        SelectOption(screen, "Cast");
        screen.Activate();
        Assert.Equal(CombatScreenMode.FireShieldFlame, screen.Mode);

        screen.Cancel();
        Assert.True(screen.ActivateHotkey('Y'));

        Assert.Empty(mage.Effects);
        Assert.DoesNotContain(
            mage.Spells.Memorized,
            slot => slot is { Pending: false } && slot.Spell == new SpellId(SpellKind.FireShield));
        Assert.NotEqual(CombatScreenMode.FireShieldFlame, screen.Mode);
    }

    [Fact]
    public void UnidentifiedScrollUseListsNothingAndStaysOnItems()
    {
        // magic.pas:AddScrollSpells lines 686-688: a scroll still
        // unidentified (mask and 7) adds nothing; SpellMenu returns 0 and
        // UseItem leaves done False (viewchar.pas:773-775).
        var mage = CreateCharacter(
            1,
            "Mage",
            Race.Human,
            20,
            CharacterClass.Mage);
        mage.Progression.SetClassLevel(5, 1);
        var scroll = new Item(
            new(10),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(SpellKind.MagicMissile), false),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x21,
            Equipped = true,
        };
        mage.AddItem(scroll);
        var screen = new CombatScreenSession(
            new Party([mage]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        SelectOption(screen, "Use");
        var view = screen.CharacterView!;
        ChooseItemAction(screen, 0, "Use");

        Assert.Equal(CombatScreenMode.View, screen.Mode);
        Assert.Same(view, screen.CharacterView);
        Assert.Equal(CharacterViewMode.Items, view.Mode);
        Assert.Equal(string.Empty, view.Status);
        Assert.Contains(scroll, mage.Inventory);
    }

    [Fact]
    public void BaseItemsDriveEquippedWeaponAndChargedItemUse()
    {
        var fighter = CreateCharacter(
            1,
            "Fighter",
            Race.Human,
            20);
        fighter.AddItem(new(
            new(20),
            "Sword",
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
        });
        fighter.AddItem(new(
            new(21),
            "Wand",
            new(2),
            new StandardItemData(1, 65, 0))
        {
            Equipped = true,
        });
        var catalog = CreateWandCatalog();
        var screen = new CombatScreenSession(
            new Party([fighter]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20),
            baseItems: catalog);

        screen.Activate();
        Assert.Equal(
            8,
            screen.Current!.PrimaryWeapon!.DamageSides);

        SelectOption(screen, "Use");
        ChooseItemAction(screen, 1, "Use");
        Assert.Equal(
            CombatScreenMode.UseTarget,
            screen.Mode);
        SelectOption(screen, "Target");

        Assert.Contains(
            screen.Actions,
            action => action.Decision.Intent ==
                CombatAiIntent.UseItem);
        Assert.DoesNotContain(
            fighter.Inventory,
            item => item.Type.Value == 2);
    }

    [Fact]
    public void ReadyingAWeaponInCombatChangesTheNextAttack()
    {
        // The source attacks with the readied equipped[0] itself
        // (cbtacts.pas MakeAttack); combat.pas:251-262 recalculates the
        // attacks after the item menu, so a weapon readied there is the
        // one used next.
        var fighter = CreateCharacter(1, "Fighter", Race.Human, 20);
        fighter.AddItem(new(
            new(20),
            "Sword",
            new(1),
            new StandardItemData(0, 0, 0)));
        // EquipmentCommand: readying needs a shared class-mask bit.
        fighter.Runtime.ClassMask = 0x01;
        var sword = CreateWandCatalog().Require(new(1));
        var screen = new CombatScreenSession(
            new Party([fighter]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20),
            baseItems: new([
                new(new(1), sword with { ClassMask = 0x01 }),
            ]));
        screen.Activate();
        Assert.Equal(
            2,
            screen.Current!.PrimaryWeapon!.DamageSides);

        SelectOption(screen, "Use");
        ChooseItemAction(screen, 0, "Ready");
        Assert.True(fighter.Inventory[0].Equipped, screen.Status);
        while (screen.Mode != CombatScreenMode.Commands)
        {
            screen.Cancel();
        }

        Assert.Equal(
            8,
            screen.Current!.PrimaryWeapon!.DamageSides);
    }

    [Fact]
    public void CombatStartRecalculatesAMonsterWhoseStoredArmorClassIsBlank()
    {
        // combatst.pas:524-528 InitCreatureCombatData calls RecalcStats for
        // every creature, and charhlp.pas:723-749 rebuilds acCur[0] from
        // acBase. A monster record whose current armor class bytes are 0
        // decodes to 60 until then; it must fight at its base armor class.
        var hero = CreateCharacter(1, "Hero", Race.Human, 20);
        var screen = new CombatScreenSession(
            new Party([hero]),
            CreateEncounter(),
            new BlankArmorCreatureCatalog(),
            new FixedRandom(20),
            baseItems: CreateWandCatalog());

        screen.Activate();

        var monster = screen.Combatants.Single(
            candidate => !candidate.IsPartyMember);
        Assert.Equal(4, monster.Character.Runtime.FrontArmorClass);
        Assert.Equal(4, monster.FrontArmorClass);
    }

    [Fact]
    public void MonsterWithNothingReadiedAttacksWithItsOwnNaturalDice()
    {
        // combatst.pas:524-528 RecalcStats copies unarmedRolls/Dice/Mod[1]
        // into curRolls/curDice/curMod[1] (charhlp.pas:714-718), and
        // cbtacts.pas:272-278 rolls those with nothing readied: an ogre's
        // record gives 1d10, not a shared unarmed profile.
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(1, "Hero", Race.Human, 20)]),
            CreateEncounter(),
            new NaturalAttackCreatureCatalog(),
            new FixedRandom(20),
            baseItems: CreateWandCatalog());

        screen.Activate();

        var weapon = screen.Combatants
            .Single(candidate => !candidate.IsPartyMember)
            .PrimaryWeapon!;
        Assert.Equal(1, weapon.DamageDice);
        Assert.Equal(10, weapon.DamageSides);
        Assert.Equal(3, weapon.DamageModifier);
    }

    [Fact]
    public void ViewSheetAndItemMenusAnswerTheirHotkeys()
    {
        // viewchar.pas:ViewCharMenu (lines 366-374) and UseItemMenu
        // (lines 515-546) dispatch on MenuHorizontal's returned hotkey.
        var hero = CreateCharacter(
            1,
            "Hero",
            Race.Human,
            20);
        hero.AddItem(new(
            new(20),
            "Sword",
            new(1),
            new StandardItemData(0, 0, 0)));
        var screen = new CombatScreenSession(
            new Party([hero]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();
        SelectOption(screen, "View");
        var view = screen.CharacterView!;

        screen.Type('i');
        Assert.Equal(CharacterViewMode.Items, view.Mode);
        screen.Type('E');
        Assert.Equal(CharacterViewMode.Sheet, view.Mode);
        screen.Type('E');
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.Null(screen.CharacterView);
    }

    [Fact]
    public void GiantStrengthItemCastsOnTheUserAtOnce()
    {
        // viewchar.pas:772 UseItem casts the item's effect and $7F. Giant
        // Strength (59) has combatOk 2 in spellTbl (gdconsts.pas:780-782),
        // so Use casts it on the user at once (area 0, cast time 0):
        // magic.pas:1957-1960 prints 'is stronger' for a user below
        // Strength 21 and adds effect 113. (This test used to cover the
        // refusal for a missing combat profile; 59 was the last
        // combat-legal spell without one.)
        var fighter = CreateCharacter(
            1,
            "Fighter",
            Race.Human,
            20);
        fighter.Abilities[Ability.Strength] = new(10, 10);
        fighter.AddItem(new(
            new(21),
            "Charm",
            new(2),
            new StandardItemData(1, 59, 0))
        {
            Equipped = true,
        });
        var screen = new CombatScreenSession(
            new Party([fighter]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20),
            baseItems: CreateWandCatalog());
        screen.Activate();
        SelectOption(screen, "Use");

        ChooseItemAction(screen, 0, "Use");

        Assert.Single(
            fighter.Effects,
            effect => effect.Id == KnownEffectIds.GiantStrength);
        Assert.Equal(21, fighter.Abilities[Ability.Strength].Current);
    }

    [Fact]
    public void UseOpensTheItemMenuAndExitReturnsToTheCombatMenu()
    {
        // combat.pas:257-262 runs UseItemMenu alone; its Exit (or Escape)
        // returns to the combat menu. SOURCE DEFECT (menucore.pas:649):
        // the menu opens on Ready although line 258 asks for Use.
        var hero = CreateCharacter(
            1,
            "Hero",
            Race.Human,
            20);
        hero.AddItem(new(
            new(20),
            "Wand",
            new(2),
            new StandardItemData(1, 11, 0)));
        var screen = new CombatScreenSession(
            new Party([hero]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));
        screen.Activate();

        SelectOption(screen, "Use");

        var view = Assert.IsType<CharacterViewSession>(
            screen.CharacterView);
        Assert.Equal(CombatScreenMode.View, screen.Mode);
        Assert.Equal(CharacterViewMode.Items, view.Mode);
        Assert.Equal(
            ["Ready", "Use", "Drop", "Halve", "Join", "Exit"],
            view.ItemActionOptions);
        Assert.Equal(0, view.ItemActionSelection);

        screen.Type('U');
        Assert.Equal("Must be Readied", view.Status);
        Assert.Equal(CombatScreenMode.View, screen.Mode);

        screen.Type('E');
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.Null(screen.CharacterView);

        SelectOption(screen, "Use");
        screen.Cancel();
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.Null(screen.CharacterView);
    }

    [Fact]
    public void ViewItemsUseCastsTheChosenItemThroughCombatTargeting()
    {
        const byte effect = 65;
        // combat.pas:251-255 runs ViewCharMenu; its item menu offers Use
        // while itemUseAllowed (viewchar.pas:485-489), and UseItem casts
        // a non-scroll item's spell at once as effect and $7F (lines
        // 770-772), so an effect above 56 casts its own spell.
        var fighter = CreateCharacter(
            1,
            "Fighter",
            Race.Human,
            20);
        fighter.AddItem(new(
            new(20),
            "Sword",
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
        });
        fighter.AddItem(new(
            new(21),
            "Wand",
            new(2),
            new StandardItemData(1, effect, 0))
        {
            Equipped = true,
        });
        var screen = new CombatScreenSession(
            new Party([fighter]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20),
            baseItems: CreateWandCatalog());
        screen.Activate();
        SelectOption(screen, "View");
        var view = screen.CharacterView!;
        screen.MoveViewHorizontal(
            view.Options.ToList().IndexOf("Items") - view.Selection);
        screen.Activate();
        Assert.Equal(CharacterViewMode.Items, view.Mode);
        screen.MoveViewVertical(1);
        screen.MoveViewHorizontal(
            view.ItemActionOptions.ToList().IndexOf("Use") -
            view.ItemActionSelection);

        screen.Activate();

        Assert.Null(screen.CharacterView);
        Assert.Equal(CombatScreenMode.UseTarget, screen.Mode);
        SelectOption(screen, "Next");
        Assert.False(screen.FocusedCombatant!.IsPartyMember);
        SelectOption(screen, "Target");
        // magic.pas:946-962: the wand's spell flies to its target.
        var use = Assert.Single(
            screen.Actions,
            action => action.Decision.Intent ==
                CombatAiIntent.UseItem);
        Assert.Contains(
            use.Spell!.PresentationEvents!,
            presentation => presentation.Kind ==
                SpellPresentationEventKind.ProjectileAnimation);
        Assert.DoesNotContain(
            fighter.Inventory,
            item => item.Type.Value == 2);
    }

    [Theory]
    [InlineData(62)]
    [InlineData(99)]
    public void HealingPotionHealsItsUserWithoutATargetPick(byte effect)
    {
        // Spells 62 and 99 have area 0, so the user is the target
        // (cbtacts.pas:1128-1132); SpellPotionOfHealing and SpellHealSelf
        // restore 2d4 + 2 (magic.pas:1978-1982, 2306-2310). FixedRandom(20)
        // rolls 4 on each d4: 4 + 4 + 2 = 10.
        var fighter = CreatePotionUser(effect);
        fighter.CurrentHitPoints = 5;
        var screen = UsePotion(fighter);

        var action = Assert.Single(
            screen.Actions,
            action => action.Decision.Intent ==
                CombatAiIntent.UseItem);
        Assert.Equal(fighter.Identity.Id, action.Decision.Target);
        // The action names its item for the "Item:" line
        // (viewchar.pas:784-786).
        Assert.Equal("Potion", action.Decision.Item?.Name);
        var result = action.Spell!;
        Assert.Equal(10, result.AmountRolled);
        Assert.Equal(10, result.AmountApplied);
        Assert.Contains(
            result.PresentationEvents!,
            presentation => presentation.Text == "Fighter is Healed" &&
                presentation.EffectAnimation);
        Assert.DoesNotContain(
            fighter.Inventory,
            item => item.Type.Value == 2);
    }

    [Fact]
    public void HealingPotionStopsAtMaximumHitPoints()
    {
        // fxengine.pas:1067-1069 caps the restored hit points.
        var fighter = CreatePotionUser(62);
        fighter.CurrentHitPoints = 18;

        var result = PotionResult(UsePotion(fighter));

        Assert.Equal(10, result.AmountRolled);
        Assert.Equal(2, result.AmountApplied);
    }

    [Fact]
    public void SpeedPotionHastesItsUserForFiveD4()
    {
        // magic.pas:1933-1937 resolves spell 57's effect 39 (Hasted) when
        // there is no Slow to cure; CalcSpellDuration gives 5d4 (lines
        // 816-818), 20 with FixedRandom(20).
        var fighter = CreatePotionUser(57);

        var result = PotionResult(UsePotion(fighter));

        var haste = Assert.Single(result.SideApplications!);
        Assert.Equal(KnownEffectIds.Hasted, haste.Effect);
        Assert.True(haste.EffectApplied);
        Assert.Equal(20, haste.Duration);
        Assert.Contains(
            haste.PresentationEvents,
            presentation => presentation.Text == "Fighter is Speedy");
    }

    [Fact]
    public void SpeedPotionCuresSlowInsteadOfHasting()
    {
        // magic.pas:1935: RemoveEffectWithMessage(SLOWED) succeeds, so
        // ResolveSpell is skipped.
        var fighter = CreatePotionUser(57);
        fighter.AddEffect(new(KnownEffectIds.Slowed, 10, 0, 0));

        var result = PotionResult(UsePotion(fighter));

        Assert.Null(result.SideApplications);
        Assert.Contains(
            result.PresentationEvents!,
            presentation => presentation.Text == "Fighter is Cured");
        Assert.DoesNotContain(
            fighter.Effects,
            candidate => candidate.Id == KnownEffectIds.Slowed ||
                candidate.Id == KnownEffectIds.Hasted);
    }

    private static Character CreatePotionUser(byte effect)
    {
        var fighter = CreateCharacter(
            1,
            "Fighter",
            Race.Human,
            20);
        fighter.AddItem(new(
            new(20),
            "Sword",
            new(1),
            new StandardItemData(0, 0, 0))
        {
            Equipped = true,
        });
        fighter.AddItem(new(
            new(21),
            "Potion",
            new(2),
            new StandardItemData(1, effect, 0))
        {
            Equipped = true,
        });
        return fighter;
    }

    private static CombatSpellEffectResult PotionResult(
        CombatScreenSession screen) =>
        screen.Actions.Single(
                action => action.Decision.Intent ==
                    CombatAiIntent.UseItem)
            .Spell!;

    private static CombatScreenSession UsePotion(Character fighter)
    {
        var screen = new CombatScreenSession(
            new Party([fighter]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20),
            baseItems: CreateWandCatalog());
        screen.Activate();
        SelectOption(screen, "Use");
        ChooseItemAction(screen, 1, "Use");
        Assert.Null(screen.CharacterView);
        return screen;
    }

    [Fact]
    public void HostilePartyMemberFightsForTheEnemyAndLeavesTheParty()
    {
        // ECL1 script 32 writes $81 to the soldier's side
        // (eclmenu.pas:SpecialWriteZ1, line 609); combatst.pas:532-540
        // picks the team from that byte.
        var hero = CreateCharacter(1, "Hero", Race.Human, 20);
        var traitor = CreateCharacter(2, "Soldier", Race.Human, 20);
        traitor.Runtime.Hostile = 1;
        traitor.Runtime.QuickFight = 1;
        var party = new Party([hero, traitor]);
        var screen = new CombatScreenSession(
            party,
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20));

        screen.Activate();

        var combatant = Assert.Single(
            screen.Combatants,
            candidate => candidate.Character == traitor);
        Assert.Equal(CombatSide.Enemy, combatant.Side);
    }

    [Fact]
    public void LiveMapUsesSourceDungeonPlacement()
    {
        var barriers = new byte[256];
        Array.Fill(barriers, (byte)0x55);
        var mapState = new ExplorationMapState(
            new GeoMap(
                new byte[256],
                new byte[256],
                new byte[256],
                barriers),
            4,
            4,
            MapFacing.North);
        var encounter = CreateEncounter();
        encounter.SetupMonster(
            0,
            1,
            0,
            mapState,
            view3d: true);
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            encounter,
            new CreatureCatalog(),
            new FixedRandom(20),
            mapState);

        screen.Activate();

        Assert.NotNull(screen.Arena);
        Assert.All(
            screen.Combatants,
            combatant => Assert.InRange(
                combatant.Position.X,
                0,
                CombatPosition.MaximumX));
        Assert.DoesNotContain(
            screen.Combatants,
            combatant => combatant.Position == new CombatPosition(1, 1));
        Assert.DoesNotContain(
            screen.Combatants,
            combatant => combatant.Position == new CombatPosition(3, 1));
    }

    [Fact]
    public void OverlandCombatUsesWildernessArenaAndPlacement()
    {
        var mapState = new ExplorationMapState(
            new GeoMap(
                new byte[256],
                new byte[256],
                new byte[256],
                new byte[256]),
            7,
            13,
            MapFacing.East);
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20),
            mapState,
            overland: true,
            overlandFacing: OverlandFacing.NorthEast);

        screen.Activate();

        Assert.NotNull(screen.Arena);
        Assert.DoesNotContain(
            screen.Arena.ToByteArray(),
            terrain => terrain == 0);
        var player = Assert.Single(
            screen.Combatants,
            combatant => combatant.IsPartyMember);
        var enemy = Assert.Single(
            screen.Combatants,
            combatant => !combatant.IsPartyMember);
        Assert.Equal(new CombatPosition(27, 13), player.Position);
        Assert.NotEqual(player.Position, enemy.Position);
        Assert.Equal(new CombatPosition(27, 12), enemy.Position);
    }

    [Fact]
    public void FriendlyLoadedCreatureTakesZoneMoraleWhenItHasNone()
    {
        // combatst.pas:537-540 InitCreatureCombatData: a player-side
        // non-party creature with morale 0 or above 102 takes
        // zone1^.moraleBase + NON_PLAYER; others keep theirs.
        var encounter = new EclEncounterState();
        encounter.LoadMonster(1, 1, 3);
        encounter.LoadMonster(2, 1, 3);
        encounter.LoadMonster(3, 1, 3);
        encounter.LoadMonster(4, 1, 3);
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            encounter,
            new CreatureCatalog(creatureId => creatureId switch
            {
                1 => (0, 0x80),
                2 => (0, 0x80 + 103),
                3 => (0, 50),
                _ => (1, 0),
            }),
            new FixedRandom(20),
            new ExplorationMapState(
                new GeoMap(
                    new byte[256],
                    new byte[256],
                    new byte[256],
                    new byte[256]),
                7,
                13,
                MapFacing.East),
            hostileMoraleBase: 40,
            overland: true);

        screen.Activate();

        var loaded = screen.Combatants
            .Where(combatant => !combatant.IsPartyMember)
            .ToArray();
        Assert.Equal(
            [CombatSide.Player, CombatSide.Player, CombatSide.Player,
                CombatSide.Enemy],
            loaded.Select(combatant => combatant.Side));
        Assert.Equal(
            [(byte)(0x80 + 40), 0x80 + 40, 50, 0],
            loaded.Select(combatant => combatant.Character.Identity.Npc));
    }

    [Fact]
    public void CaravanNorthFormationUsesSourceTeamRows()
    {
        var party = new Party(Enumerable.Range(1, 6)
            .Select(index => CreateCharacter(
                index,
                $"Hero {index}",
                Race.Human,
                20)));
        var encounter = new EclEncounterState();
        encounter.LoadMonster(1, 4, 1);
        var screen = new CombatScreenSession(
            party,
            encounter,
            new CreatureCatalog(),
            new FixedRandom(20),
            overland: true,
            overlandFacing: OverlandFacing.North);

        screen.Activate();

        var positions = screen.Combatants
            .Select(combatant => combatant.Position)
            .ToArray();
        Assert.Equal(
        [
            new CombatPosition(27, 13),
            new CombatPosition(28, 13),
            new CombatPosition(26, 13),
            new CombatPosition(28, 14),
            new CombatPosition(29, 14),
            new CombatPosition(27, 14),
            new CombatPosition(27, 12),
            new CombatPosition(26, 12),
            new CombatPosition(26, 11),
            new CombatPosition(25, 11),
        ],
            positions);
    }

    private static void ChooseItemAction(
        CombatScreenSession screen,
        int item,
        string action)
    {
        var view = screen.CharacterView!;
        Assert.Equal(CharacterViewMode.Items, view.Mode);
        screen.MoveViewVertical(item - view.Selection);
        screen.MoveViewHorizontal(
            view.ItemActionOptions.ToList().IndexOf(action) -
            view.ItemActionSelection);
        screen.Activate();
    }

    // combat.pas:300-305: without the developer password Alt-X prints
    // 'That doesn't work' and the menu stays.
    [Fact]
    public void LockedVictoryCheatPrintsThatDoesntWork()
    {
        var screen = CheatScreen(developerUnlocked: false);

        screen.TryVictoryCheat();

        Assert.Equal("That doesn't work", screen.TakeBottomLine());
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.Contains(
            screen.Combatants,
            combatant => !combatant.IsPartyMember && combatant.IsInPlay);
    }

    // cbtacts.pas:1963-1985 with the password, then combat.pas:395-397:
    // the party alone asks 'Continue Battle:' with No highlighted
    // (menucore.pas:747), and YesNoMenu ignores Escape (748-750).
    [Fact]
    public void VictoryCheatEndsTheRoundAtTheContinueBattlePrompt()
    {
        var clock = new GameClock(0, 9, 5, 23, 4, 1, 10);
        var days = 0;
        var screen = CheatScreen(
            developerUnlocked: true,
            clock,
            () => days++);

        screen.TryVictoryCheat();

        Assert.Equal(
            CombatScreenMode.ContinueBattleConfirmation,
            screen.Mode);
        Assert.Equal("Continue Battle:", screen.MenuQuery);
        Assert.Equal(["Yes", "No"], screen.Options);
        Assert.Equal("No", screen.Options[screen.Selection]);
        Assert.All(
            screen.Combatants.Where(combatant => !combatant.IsPartyMember),
            enemy => Assert.Equal(
                CreatureStatus.Dead,
                enemy.Character.Status));
        Assert.Contains(
            screen.Actions.SelectMany(action => action.Events),
            combatEvent => combatEvent ==
                new CombatBottomLineEvent("The Gods intervene!"));
        // combat.pas:373: the round's minute carried the hours into a new
        // day, which redraws the clock ornaments (gametime.pas:174).
        Assert.Equal(5, clock[GameClockUnit.Day]);
        Assert.Equal(1, days);

        screen.Cancel();
        Assert.Equal(
            CombatScreenMode.ContinueBattleConfirmation,
            screen.Mode);

        screen.Activate();
        Assert.Equal(CombatScreenMode.Complete, screen.Mode);
        Assert.Equal(
            CombatOutcome.PlayerVictory,
            screen.Result!.Outcome.Outcome);
    }

    // combat.pas:202: VictoryCheat ended every creature's actions, so no
    // later turn in the round centers on one.
    [Fact]
    public void VictoryCheatGivesNoTurnToTheDead()
    {
        var screen = CheatScreen(developerUnlocked: true);
        var before = screen.Actions.Count;

        screen.TryVictoryCheat();

        var added = Assert.Single(screen.Actions.Skip(before));
        Assert.True(
            screen.Combatants.Single(combatant =>
                combatant.Character.Identity.Id == added.Actor)
                .IsPartyMember);
    }

    // combat.pas:396-397: Y clears done and the next round begins.
    [Fact]
    public void ContinuingTheBattleBeginsAnotherRound()
    {
        var screen = CheatScreen(developerUnlocked: true);
        screen.TryVictoryCheat();
        var round = screen.Round;

        SelectOption(screen, "Yes");

        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        Assert.Null(screen.Result);
        Assert.Equal(round + 1, screen.Round);
    }

    private static CombatScreenSession CheatScreen(
        bool developerUnlocked,
        GameClock? clock = null,
        Action? newDay = null)
    {
        var screen = new CombatScreenSession(
            new Party([CreateCharacter(
                1,
                "Hero",
                Race.Human,
                20)]),
            CreateEncounter(),
            new CreatureCatalog(),
            new FixedRandom(20),
            clock: clock,
            clockHourCarried: newDay,
            developerUnlocked: developerUnlocked);
        screen.Activate();
        Assert.Equal(CombatScreenMode.Commands, screen.Mode);
        return screen;
    }

    /// <summary>
    /// Casts the spell under the cast menu's highlight, which has a cast
    /// delay: cbtacts.pas:1283-1300 'Begins Casting' with no aim. The
    /// enemies sit out the round (initiative 0, as after their actions),
    /// so no blow interrupts the casting (cbtacts.pas:339-342), and the
    /// caster's turn comes back to CastSpell's aim (combat.pas:238-242).
    /// </summary>
    private static void CastDelayedAndResume(CombatScreenSession screen)
    {
        var caster = screen.Current!;
        foreach (var enemy in screen.Combatants.Where(
                     combatant => !combatant.IsPartyMember))
        {
            enemy.Initiative = 0;
        }
        SelectOption(screen, "Cast");
        screen.Activate();
        Assert.Same(caster, screen.Current);
        Assert.NotNull(caster.QueuedSpell);
        Assert.Contains(
            screen.Actions,
            action => action.CastDelayed &&
                action.Actor == caster.Character.Identity.Id);
    }

    private static void SelectOption(
        CombatScreenSession screen,
        string option)
    {
        var index = screen.Options.ToList().IndexOf(option);
        Assert.True(
            index >= 0,
            $"Option '{option}' was not present.");
        screen.MoveSelection(index - screen.Selection);
        screen.Activate();
    }

    private static void PickSpellTarget(
        CombatScreenSession screen,
        CombatantState target)
    {
        for (var step = 0;
             !ReferenceEquals(screen.FocusedCombatant, target);
             step++)
        {
            Assert.True(step < 32, "The target was not offered.");
            SelectOption(screen, "Next");
        }
        SelectOption(screen, "Target");
    }

    private static BaseItemCatalog CreateWandCatalog() =>
        new(
        [
            new(
                new(1),
                new(
                    Slot: 0,
                    Hands: 0,
                    LargeDamageRolls: 1,
                    LargeDamageDice: 8,
                    LargeDamageModifier: 0,
                    RateOfFire: 2,
                    ArmorDescription: 0,
                    DefenseFlags: 0,
                    WeaponFlag: 0,
                    SmallDamageRolls: 1,
                    SmallDamageDice: 8,
                    SmallDamageModifier: 0,
                    Range: 0,
                    ClassMask: 0,
                    Properties: 0)),
            new(
                new(2),
                new(
                    Slot: 1,
                    Hands: 0,
                    LargeDamageRolls: 0,
                    LargeDamageDice: 0,
                    LargeDamageModifier: 0,
                    RateOfFire: 0,
                    ArmorDescription: 0,
                    DefenseFlags: 0,
                    WeaponFlag: 0,
                    SmallDamageRolls: 0,
                    SmallDamageDice: 0,
                    SmallDamageModifier: 0,
                    Range: 0,
                    ClassMask: 0,
                    Properties: 0)),
        ]);

    private static EclEncounterState CreateEncounter()
    {
        var encounter = new EclEncounterState();
        encounter.LoadMonster(7, 1, 3);
        return encounter;
    }

    private static Character CreateCharacter(
        int id,
        string name,
        Race race,
        byte hitPoints,
        CharacterClass characterClass =
            CharacterClass.Fighter) =>
        new(
            new(
                new(id),
                name,
                race,
                characterClass,
                0,
                0),
            new(),
            new())
        {
            Status = CreatureStatus.Okay,
            CurrentHitPoints = hitPoints,
            MaximumHitPoints = hitPoints,
            Progression = new()
            {
                BaseThac0 = 10,
                BaseArmorClass = 5,
                MovementBase = 12,
                RolledHitPoints = hitPoints,
            },
        };

    private sealed class CreatureCatalog(
        Func<byte, (sbyte Hostile, byte Npc)>? record = null)
        : IEclCreatureCatalog
    {
        public Character Create(
            byte creatureId,
            int encounterIndex)
        {
            var monster = CreateCharacter(
                1_000 + encounterIndex,
                "Goblin",
                Race.Monster,
                1);
            // eclvm.pas:230-279: an enemy record's hostile byte is
            // C_Side.ENEMY (1) unless the test says otherwise.
            var (hostile, npc) = record?.Invoke(creatureId) ?? (1, 0);
            monster.Runtime.Hostile = hostile;
            monster.Identity.SetNpc(npc);
            return monster;
        }
    }

    private sealed class NaturalAttackCreatureCatalog : IEclCreatureCatalog
    {
        public Character Create(
            byte creatureId,
            int encounterIndex)
        {
            var monster = CreateCharacter(
                1_000 + encounterIndex,
                "Ogre",
                Race.Monster,
                10);
            monster.Runtime.Hostile = 1;
            monster.Progression.UsesStrength = false;
            monster.Runtime.SetUnarmedProfile(0, 1, 10, 3);
            monster.Runtime.SetUnarmedProfile(1, 2, 4, 0);
            return monster;
        }
    }

    private sealed class BlankArmorCreatureCatalog : IEclCreatureCatalog
    {
        public Character Create(
            byte creatureId,
            int encounterIndex)
        {
            var monster = CreateCharacter(
                1_000 + encounterIndex,
                "Baaz",
                Race.Monster,
                10);
            monster.Progression = new()
            {
                BaseThac0 = 10,
                BaseArmorClass = 4,
                MovementBase = 12,
                RolledHitPoints = 10,
            };
            monster.Runtime.FrontArmorClass = 60;
            monster.Runtime.RearArmorClass = 60;
            monster.Runtime.Hostile = 1;
            return monster;
        }
    }

    private sealed class FixedRandom(int value) : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            Math.Clamp(
                value,
                minimumInclusive,
                maximumInclusive);
    }
}
