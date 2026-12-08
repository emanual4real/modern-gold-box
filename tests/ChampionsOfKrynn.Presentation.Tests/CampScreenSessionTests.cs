using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Presentation.Camp;
using ChampionsOfKrynn.Presentation.Characters;
using ModernGoldBox.Engine;

namespace ChampionsOfKrynn.Presentation.Tests;

public sealed class CampScreenSessionTests
{
    [Fact]
    public void DisplayUsesSourceVisibilityAndFunkyFallback()
    {
        var character = CreateCharacter(1, "Effects");
        character.AddEffect(new(new(30), 1, 0, 0));
        character.AddEffect(new(new(32), 1, 0, 0));
        var screen = new CampScreenSession(
            new CampSession(new Party([character])),
            new FixedRandom());

        Assert.DoesNotContain(
            screen.DisplayLines,
            line => line.Contains("Stinking Cloud"));
        Assert.Contains(" Funky--32", screen.DisplayLines);
    }

    [Fact]
    public void DisplayUsesPagedWindowSelection()
    {
        var members = Enumerable.Range(1, 6)
            .Select(index => CreateCharacter(
                index,
                $"Effects {index}"))
            .ToArray();
        members[0].AddEffect(new(new(1), 1, 0, 0));
        members[0].AddEffect(new(new(2), 1, 0, 0));
        var screen = new CampScreenSession(
            new CampSession(new Party(members)),
            new FixedRandom());

        screen.MoveSelection(2);
        screen.Activate();
        screen.MoveSelection(3);
        screen.Activate();

        Assert.Equal(CampScreenMode.Display, screen.Mode);
        Assert.Equal(19, screen.DisplayPageLines.Count);
        Assert.Contains("Next", screen.DisplayActions);
        screen.MoveSelection(1);
        Assert.Equal(2, screen.DisplaySelectionRow);
        Assert.False(screen.IsDisplayHeading(
            screen.DisplaySelectionRow));

        screen.Activate();

        Assert.Equal(CampScreenMode.Display, screen.Mode);
        Assert.Contains("Prev", screen.DisplayActions);
        Assert.DoesNotContain("Next", screen.DisplayActions);

        screen.ActivateHotkey('E');

        Assert.Equal(CampScreenMode.Magic, screen.Mode);
        Assert.Equal(3, screen.Selection);
    }

    [Fact]
    public void ViewUsesSelectableCharacterViewSession()
    {
        var character = CreateCharacter(1, "Viewer");
        character.Money = character.Money.With(CoinType.Steel, 10);
        var screen = new CampScreenSession(
            new CampSession(new Party([character])),
            new FixedRandom());

        screen.MoveSelection(1);
        screen.Activate();

        var view = Assert.IsType<CharacterViewSession>(
            screen.CharacterView);
        Assert.Equal(
            ["Trade", "Drop", "Exit"],
            view.Options);
        screen.MoveViewActionSelection(1);
        screen.Activate();
        Assert.Equal(CharacterViewMode.MoneyTypes, view.Mode);

        screen.Cancel();
        screen.Cancel();
        Assert.Equal(CampScreenMode.Commands, screen.Mode);
    }

    [Fact]
    public void ExtendedKeysSelectCampViewCharacter()
    {
        var first = CreateCharacter(1, "First");
        var second = CreateCharacter(2, "Second");
        var screen = new CampScreenSession(
            new CampSession(new Party([first, second])),
            new FixedRandom());

        screen.SelectNext();
        screen.MoveSelection(1);
        screen.Activate();

        Assert.Same(
            second,
            Assert.IsType<CharacterViewSession>(
                screen.CharacterView).Character);
    }

    [Fact]
    public void SourceMenusUseExpectedOrderAndHotkeys()
    {
        var screen = new CampScreenSession(
            new CampSession(
                new Party([CreateCharacter(1, "First")])),
            new FixedRandom());

        Assert.Equal(
            ["Save", "View", "Magic", "Rest", "Alter", "Fix", "Exit"],
            screen.Options);
        Assert.True(screen.ActivateHotkey('M'));
        Assert.Equal(CampScreenMode.Magic, screen.Mode);
        Assert.Equal(
            ["Cast", "Memorize", "Scribe", "Display", "Rest", "Exit"],
            screen.Options);

        screen.Cancel();
        Assert.True(screen.ActivateHotkey('A'));
        Assert.Equal(
            ["Order", "Drop", "Speed", "Icon", "Pics", "Level", "Exit"],
            screen.Options);
        Assert.True(screen.ActivateHotkey('L'));
        Assert.Equal(
            ["Novice", "Squire", "Veteran", "Adept", "Champion"],
            screen.Options);
    }

    [Fact]
    public void RestAndViewUseActiveCampState()
    {
        var first = CreateCharacter(1, "First");
        var second = CreateCharacter(2, "Second");
        var camp = new CampSession(new Party([first, second]));
        var screen = new CampScreenSession(
            camp,
            new FixedRandom());

        screen.MoveSelection(3);
        screen.Activate();
        screen.Type('R');
        while (screen.Mode == CampScreenMode.Resting)
        {
            screen.TickRest();
        }
        Assert.Contains("Rest", screen.Status);

        screen.MoveSelection(-2);
        screen.Activate();
        Assert.Equal(CampScreenMode.View, screen.Mode);
        Assert.Same(
            first,
            Assert.IsType<CharacterViewSession>(
                screen.CharacterView).Character);
    }

    [Fact]
    public void AlterAndExitUpdatePartyAndSession()
    {
        var camp = new CampSession(
            new Party([
                CreateCharacter(1, "First"),
                CreateCharacter(2, "Second"),
            ]));
        var screen = new CampScreenSession(
            camp,
            new FixedRandom());

        screen.MoveSelection(4);
        screen.Activate();
        screen.Activate();
        screen.SelectNext();
        screen.Activate();
        screen.SelectPrevious();

        Assert.Same(
            "Second",
            camp.Party.Members[0].Identity.Name);

        screen.Cancel();
        screen.Cancel();
        screen.MoveSelection(2);
        screen.Activate();

        Assert.True(screen.ExitRequested);
        Assert.False(camp.IsActive);
    }

    [Fact]
    public void MemorizeAndScribeSelectExactSpellEntries()
    {
        var mage = CreateCharacter(
            1,
            "Mage",
            CharacterClass.Cleric);
        mage.Progression.SetClassLevel(0, 1);
        mage.Abilities[Ability.Wisdom] = new(10, 10);
        mage.SpellSlots.Set(0, 1, 1);
        mage.Spells.SetKnown(new(1), true);
        var memorizeCamp = new CampSession(new Party([mage]));
        var memorize = new CampScreenSession(
            memorizeCamp,
            new FixedRandom());

        memorize.MoveSelection(2);
        memorize.Activate();
        memorize.MoveSelection(1);
        memorize.Activate();
        Assert.Equal(CampScreenMode.Memorize, memorize.Mode);
        memorize.Activate();
        Assert.Equal(
            CampScreenMode.MemorizeConfirm,
            memorize.Mode);
        memorize.Activate();

        Assert.NotNull(mage.Spells.Memorized
            .Single(slot => slot?.Spell == new SpellId(1)));

        var cleric = CreateCharacter(
            2,
            "Cleric",
            CharacterClass.Mage);
        cleric.Progression.SetClassLevel(5, 1);
        CharacterCreationInitializationService.ApplyAlignment(
            cleric,
            0);
        cleric.Abilities[Ability.Intelligence] = new(10, 10);
        cleric.SpellSlots.Set(3, 1, 1);
        cleric.AddItem(new(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(9), false),
                new(new(0), false),
                new(new(0), false)))
            {
                UnidentifiedMask = 0x20,
            });
        var scribe = new CampScreenSession(
            new CampSession(new Party([cleric])),
            new FixedRandom());

        scribe.MoveSelection(2);
        scribe.Activate();
        scribe.MoveSelection(2);
        scribe.Activate();
        Assert.Equal(CampScreenMode.Scribe, scribe.Mode);
        scribe.Activate();
        Assert.Equal(
            CampScreenMode.ScribeConfirm,
            scribe.Mode);
        scribe.Activate();

        var scroll = Assert.IsType<ScrollData>(
            cleric.Inventory[0].Variant);
        Assert.True(scroll.First.Pending);
    }

    [Fact]
    public void MemorizeConfirmsExistingAndNewPendingSelections()
    {
        var cleric = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 1);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        cleric.SpellSlots.Set(0, 1, 2);
        cleric.Spells.SetKnown(new(1), true);
        cleric.Spells.SetKnown(new(2), true);
        var screen = new CampScreenSession(
            new CampSession(new Party([cleric])),
            new FixedRandom());
        cleric.Spells.SetMemorized(0, new(1), pending: true);

        screen.MoveSelection(2);
        screen.Activate();
        screen.MoveSelection(1);
        screen.Activate();

        Assert.Equal(
            CampScreenMode.MemorizePendingConfirm,
            screen.Mode);
        screen.MoveSelection(1);
        screen.Activate();
        Assert.Equal(CampScreenMode.Memorize, screen.Mode);
        Assert.Null(cleric.Spells.Memorized[0]);

        screen.Activate();
        screen.Activate();
        Assert.Equal(
            CampScreenMode.MemorizeConfirm,
            screen.Mode);
        screen.Activate();
        Assert.Equal(CampScreenMode.Magic, screen.Mode);
        Assert.Contains(
            cleric.Spells.Memorized,
            slot => slot?.Pending == true);
    }

    [Fact]
    public void MemorizeKeepsNormalSpellAvailableUntilSlotsFill()
    {
        var cleric = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        cleric.Progression.SetClassLevel(0, 1);
        cleric.Abilities[Ability.Wisdom] = new(10, 10);
        cleric.SpellSlots.Set(0, 1, 2);
        cleric.Spells.SetKnown(new(1), true);
        var screen = new CampScreenSession(
            new CampSession(new Party([cleric])),
            new FixedRandom());

        screen.MoveSelection(2);
        screen.Activate();
        screen.MoveSelection(1);
        screen.Activate();
        screen.Activate();

        Assert.Equal(CampScreenMode.Memorize, screen.Mode);
        Assert.Contains(
            screen.Options,
            option => option.StartsWith("Bless"));
        screen.Activate();

        Assert.Equal(
            CampScreenMode.MemorizeConfirm,
            screen.Mode);
        Assert.Equal(
            2,
            cleric.Spells.Memorized.Count(
                slot => slot?.Spell == new SpellId(1)));
    }

    [Fact]
    public void CastSelectsExactMemorizedSourceAndPartyTarget()
    {
        var caster = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        caster.Progression.SetClassLevel(0, 1);
        caster.Abilities[Ability.Wisdom] = new(10, 10);
        caster.Spells.SetMemorized(0, new(3));
        var target = CreateCharacter(2, "Target");
        target.MaximumHitPoints = 10;
        target.CurrentHitPoints = 1;
        var screen = new CampScreenSession(
            new CampSession(new Party([caster, target])),
            new FixedRandom());

        screen.MoveSelection(2);
        screen.Activate();
        screen.Activate();
        Assert.Equal(CampScreenMode.CastSpell, screen.Mode);
        screen.Activate();

        Assert.Equal(CampScreenMode.CastTarget, screen.Mode);
        screen.MoveSelection(1);
        screen.Activate();

        Assert.Equal(CampScreenMode.Magic, screen.Mode);
        Assert.True(target.CurrentHitPoints > 1);
        Assert.All(
            caster.Spells.Memorized,
            slot => Assert.True(
                slot is null || slot.Spell != new SpellId(3)));
        Assert.Collection(
            screen.CastMessages,
            message =>
            {
                Assert.True(message.Cast);
                Assert.Equal("Cleric", message.Character);
            },
            message =>
            {
                Assert.False(message.Cast);
                Assert.Equal("Target", message.Character);
                Assert.Equal(
                    "is partially healed",
                    message.Detail);
            });

        screen.AdvanceCastMessage();
        screen.AdvanceCastMessage();
        Assert.Empty(screen.CastMessages);
    }

    [Fact]
    public void CastPromptsForFireShieldFlameAndCombatOnlySpellLoss()
    {
        var caster = CreateCharacter(
            1,
            "Mage",
            CharacterClass.Mage);
        caster.Progression.SetClassLevel(5, 1);
        caster.Abilities[Ability.Intelligence] = new(10, 10);
        caster.Spells.SetMemorized(0, new(85));
        var fireShield = new CampScreenSession(
            new CampSession(new Party([caster])),
            new FixedRandom());

        fireShield.MoveSelection(2);
        fireShield.Activate();
        fireShield.Activate();
        fireShield.Activate();
        Assert.Equal(
            CampScreenMode.CastFireShield,
            fireShield.Mode);
        fireShield.MoveSelection(1);
        fireShield.Activate();

        Assert.True(caster.HasEffect(new EffectId(54)));
        Assert.True(caster.HasEffect(new EffectId(112)));

        caster.Spells.SetMemorized(0, new(9));
        var combatOnly = new CampScreenSession(
            new CampSession(new Party([caster])),
            new FixedRandom());
        combatOnly.MoveSelection(2);
        combatOnly.Activate();
        combatOnly.Activate();
        combatOnly.Activate();

        Assert.Equal(
            CampScreenMode.CastCombatOnly,
            combatOnly.Mode);
        combatOnly.Activate();
        Assert.All(
            caster.Spells.Memorized,
            slot => Assert.True(
                slot is null || slot.Spell != new SpellId(9)));
    }

    [Fact]
    public void SaveChoosesSlotAndOverwritesDirectly()
    {
        char? savedSlot = null;
        var overwriteRequested = false;
        var screen = new CampScreenSession(
            new CampSession(
                new Party([CreateCharacter(1, "Saver")])),
            new FixedRandom(),
            services: new((session, slot, overwrite) =>
            {
                savedSlot = slot;
                overwriteRequested = overwrite;
                return $"SAVGAM{slot}.COK";
            }));

        screen.Activate();
        Assert.Equal(CampScreenMode.SaveSlot, screen.Mode);
        screen.MoveSelection(1);
        screen.Activate();

        Assert.Equal('B', savedSlot);
        Assert.True(overwriteRequested);
        Assert.Equal(
            CampScreenMode.ConfirmQuitAfterSave,
            screen.Mode);
        screen.Activate();
        Assert.Equal(CampScreenMode.Commands, screen.Mode);
    }

    [Fact]
    public void QuitAfterSaveRequestsApplicationExit()
    {
        var screen = new CampScreenSession(
            new CampSession(
                new Party([CreateCharacter(1, "Saver")])),
            new FixedRandom(),
            services: new((_, slot, _) =>
                $"SAVGAM{slot}.DAT"));

        screen.Activate();
        screen.Activate();
        Assert.Equal(
            CampScreenMode.ConfirmQuitAfterSave,
            screen.Mode);
        screen.MoveSelection(-1);
        screen.Activate();

        Assert.True(screen.QuitRequested);
        Assert.True(screen.ExitRequested);
    }

    [Fact]
    public void TenthSaveUsesInteractiveCompatibilityChallenge()
    {
        var camp = new CampSession(
            new Party([CreateCharacter(1, "Saver")]));
        for (var save = 0; save < 9; save++)
        {
            Assert.False(camp.RegisterSave());
        }

        var saved = false;
        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            services: new((session, slot, overwrite) =>
            {
                saved = true;
                return $"SAVGAM{slot}.COK";
            }));

        screen.Activate();
        Assert.Equal(
            CampScreenMode.CopyProtection,
            screen.Mode);
        var question = Assert.IsType<CopyProtectionQuestion>(
            screen.CopyProtectionQuestion);
        foreach (var character in question.Answer)
        {
            screen.Type(character);
        }
        screen.Activate();

        Assert.Equal(CampScreenMode.SaveSlot, screen.Mode);
        screen.Activate();
        Assert.True(saved);
        Assert.Equal(0, camp.SaveCountSinceChallenge);
    }

    [Fact]
    public void CanceledCompatibilityChallengeCanBeRestarted()
    {
        var camp = new CampSession(
            new Party([CreateCharacter(1, "Saver")]));
        for (var save = 0; save < 9; save++)
        {
            Assert.False(camp.RegisterSave());
        }

        var screen = new CampScreenSession(
            camp,
            new FixedRandom(),
            services: new((session, slot, overwrite) =>
                $"SAVGAM{slot}.COK"));
        screen.Activate();
        screen.Cancel();
        for (var save = 0; save < 9; save++)
        {
            Assert.False(camp.RegisterSave());
        }

        screen.Activate();

        Assert.Equal(
            CampScreenMode.CopyProtection,
            screen.Mode);
    }

    [Fact]
    public void RestCanCompletePendingPreparation()
    {
        var cleric = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        var camp = new CampSession(new Party([cleric]));
        var screen = new CampScreenSession(
            camp,
            new FixedRandom());
        cleric.Spells.SetMemorized(
            0,
            new(3),
            pending: true);

        screen.MoveSelection(3);
        screen.Activate();

        Assert.Equal(CampScreenMode.RestMenu, screen.Mode);
        Assert.Equal("00:04:15", screen.RestTime);
        screen.Type('R');
        while (screen.Mode == CampScreenMode.Resting)
        {
            screen.TickRest();
        }

        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        Assert.Contains(
            screen.RestCompletions,
            completion =>
                completion.Character == "Cleric" &&
                completion.Activity == "has memorized" &&
                completion.Spell == "Cure Light Wounds");
        Assert.True(camp.IsActive);
        Assert.False(
            cleric.Spells.Memorized
                .Single(slot => slot?.Spell == new SpellId(3))
                ?.Pending);
    }

    [Fact]
    public void RestSurfacesCompletionAtItsTick()
    {
        var cleric = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        var screen = new CampScreenSession(
            new CampSession(new Party([cleric])),
            new FixedRandom());
        cleric.Spells.SetMemorized(0, new(3), pending: true);
        cleric.Spells.SetPreparationElapsedMinutes(250);

        screen.MoveSelection(3);
        screen.Activate();
        Assert.Equal(CampScreenMode.RestMenu, screen.Mode);
        Assert.Equal("00:00:15", screen.RestTime);
        screen.Type('R');
        Assert.Equal(CampScreenMode.Resting, screen.Mode);
        Assert.Equal(15, screen.RestRemainingMinutes);
        Assert.Equal(250, cleric.Spells.SpellPreparationElapsedMinutes);
        screen.TickRest();
        Assert.Empty(screen.RestCompletions);
        screen.TickRest();
        screen.TickRest();
        Assert.Equal(
            0,
            cleric.Spells.Memorized[0]?.Pending == true
                ? 1
                : 0);

        Assert.Contains(
            screen.RestCompletions,
            completion =>
                completion.Activity == "has memorized");
        Assert.Equal(CampScreenMode.Commands, screen.Mode);
    }

    [Fact]
    public void RestSurfacesIntermediateCompletionWhileTimeRemains()
    {
        var cleric = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        var screen = new CampScreenSession(
            new CampSession(new Party([cleric])),
            new FixedRandom());
        cleric.Spells.SetMemorized(0, new(3), pending: true);
        cleric.Spells.SetMemorized(1, new(3), pending: true);

        screen.MoveSelection(3);
        screen.Activate();
        screen.Type('R');

        for (var minute = 0; minute < 255; minute += 5)
        {
            screen.TickRest();
        }

        Assert.Equal(CampScreenMode.Resting, screen.Mode);
        Assert.Equal(15, screen.RestRemainingMinutes);
        Assert.Contains(
            screen.RestCompletions,
            completion =>
                completion.Activity == "has memorized");
        Assert.False(
            cleric.Spells.Memorized[0]!
                .Pending);
        Assert.True(
            cleric.Spells.Memorized[1]!
                .Pending);
    }

    [Fact]
    public void RestMenuAdjustsFieldsAndStartsRest()
    {
        var cleric = CreateCharacter(
            1,
            "Cleric",
            CharacterClass.Cleric);
        var camp = new CampSession(new Party([cleric]));
        var screen = new CampScreenSession(
            camp,
            new FixedRandom());
        cleric.Spells.SetMemorized(
            0,
            new(3),
            pending: true);

        screen.MoveSelection(3);
        screen.Activate();
        Assert.Equal(CampScreenMode.RestMenu, screen.Mode);
        screen.AdjustRestTime(1);
        Assert.Equal("00:04:20", screen.RestTime);
        screen.Type('R');
        while (screen.Mode == CampScreenMode.Resting)
        {
            screen.TickRest();
        }

        Assert.Equal(CampScreenMode.Commands, screen.Mode);
        Assert.False(cleric.Spells.Memorized
            .Single(slot => slot?.Spell == new SpellId(3))
            ?.Pending);
    }

    private static Character CreateCharacter(
        int id,
        string name,
        CharacterClass characterClass =
            CharacterClass.Fighter) =>
        new(
            new(
                new(id),
                name,
                Race.Human,
                characterClass,
                0,
                0),
            new(),
            new());

    private sealed class FixedRandom : IRandom
    {
        public int Next(
            int minimumInclusive,
            int maximumInclusive) =>
            minimumInclusive;
    }
}
