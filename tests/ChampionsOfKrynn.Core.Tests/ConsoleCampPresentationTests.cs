using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Console.Camp;

namespace ChampionsOfKrynn.Core.Tests;

public sealed class ConsoleCampPresentationTests
{
    [Fact]
    public void ScribeSelectionPreservesScrollIdentityAndSlot()
    {
        var character = new Character(
            new CharacterIdentity(
                new(1),
                "Caster",
                Race.Human,
                CharacterClass.Cleric,
                0,
                0)
            {
                RobeOrder = 1,
            },
            new(),
            new());
        var first = new Item(
            new(1),
            "First scroll",
            new(40),
            new ScrollData(
                new(new(3), false),
                new(new(3), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
        };
        character.AddItem(first);
        using var reader = new StringReader("2");
        using var writer = new StringWriter();

        var selected = new ConsoleCampPresentation(reader, writer)
            .ReadScribeSelection(
                character,
                KnownSpellDefinitions.All.ToDictionary(
                    definition => definition.Id));

        Assert.NotNull(selected);
        Assert.Same(first, selected.SourceItem);
        Assert.Equal((byte)1, selected.SourceSlot);
        Assert.Contains("First scroll slot 2", writer.ToString());
    }

    [Fact]
    public void ScribeSelectionRendersLevelHeadersAndPendingMarkers()
    {
        var character = new Character(
            new CharacterIdentity(
                new(1),
                "Caster",
                Race.Human,
                CharacterClass.Cleric,
                0,
                0)
            {
                RobeOrder = 1,
            },
            new(),
            new());
        character.AddItem(new Item(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(3), true),
                new(new(0), false),
                new(new(0), false)))
        {
            UnidentifiedMask = 0x20,
        });
        using var reader = new StringReader("0");
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer)
            .ReadScribeSelection(
                character,
                KnownSpellDefinitions.All.ToDictionary(
                    definition => definition.Id));

        var output = writer.ToString();
        Assert.Contains("1st Level", output);
        Assert.Contains("1: * Cure Light Wounds", output);
    }

    [Fact]
    public void SelectsScrollableSpellWithItsSource()
    {
        using var reader = new StringReader("2");
        using var writer = new StringWriter();
        var caster = new Character(
            new CharacterIdentity(
                new(1),
                "Caster",
                Race.Human,
                CharacterClass.Cleric,
                0,
                0),
            new(),
            new());
        caster.Spells.SetMemorized(0, new(3));
        caster.Abilities[Ability.Wisdom] = new(9, 9);
        caster.Progression.SetClassLevel(
            (int)CharacterClass.Cleric,
            1);
        var scroll = new Item(
            new(10),
            "Scroll",
            new(40),
            new ScrollData(
                new(new(58), false),
                new(new(0), false),
                new(new(0), false)));
        caster.AddItem(scroll);

        var selection = new ConsoleCampPresentation(reader, writer)
            .ReadCastSelection(
                caster,
                KnownSpellDefinitions.All.ToDictionary(
                    definition => definition.Id));

        Assert.NotNull(selection);
        Assert.Equal(new SpellId(58), selection.Spell);
        Assert.Same(scroll, selection.Source.Item);
        Assert.Contains("scroll Scroll", writer.ToString());
    }

    [Fact]
    public void WritesOnlyTextualSpellPresentationEvents()
    {
        using var writer = new StringWriter();
        var result = CampCastResult.Success(new(3), 4, 4)
            .WithPresentationEvents(
                new(
                    SpellPresentationEventKind.CastMessage,
                    new(1),
                    new(3),
                    Text: "Raistlin casts Cure Light Wounds"),
                new(
                    SpellPresentationEventKind.ProjectileAnimation,
                    new(1),
                    new(3),
                    new(2),
                    Origin: new(1, 1),
                    Destination: new(2, 1)));
        var presentation = new ConsoleCampPresentation(
            new StringReader(string.Empty),
            writer);

        presentation.WriteCastResult(result);

        var output = writer.ToString();
        Assert.Contains("Raistlin casts Cure Light Wounds", output);
        Assert.DoesNotContain("ProjectileAnimation", output);
    }

    [Theory]
    [InlineData("v", CampCommand.View)]
    [InlineData("SAVE", CampCommand.Save)]
    [InlineData("exit", CampCommand.Exit)]
    public void ReadsCampCommands(string input, CampCommand expected)
    {
        using var reader = new StringReader(input);
        using var writer = new StringWriter();
        var presentation = new ConsoleCampPresentation(reader, writer);

        Assert.Equal(expected, presentation.ReadCommand());
    }

    [Fact]
    public void UnknownInputReturnsNull()
    {
        using var reader = new StringReader("unknown");
        using var writer = new StringWriter();

        Assert.Null(new ConsoleCampPresentation(reader, writer).ReadCommand());
    }

    [Fact]
    public void WritesCurrentCharacterDetails()
    {
        var abilities = new AbilityScores();
        abilities[Ability.Strength] = new(18, 16);
        abilities[Ability.Intelligence] = new(13, 13);
        var spells = new SpellbookState();
        spells.SetKnown(new(7), true);
        spells.SetMemorized(0, new(7), pending: true);
        var character = new Character(
            new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Fighter, 0, 0),
            abilities,
            spells)
        {
            CurrentHitPoints = 12,
            MaximumHitPoints = 20,
            Progression = new()
            {
                BaseArmorClass = 4,
                BaseThac0 = 18,
                Experience = 1_500,
            },
            Money = new(100, 25, 10, 5, 2, 3, 1),
        };
        character.AddItem(
            new Item(
                new(1),
                "Long sword",
                new(1),
                new StandardItemData(0, new(0), 0))
            {
                Equipped = true,
                Quantity = 1,
            });
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer).WriteCharacter(character);

        var output = writer.ToString();
        Assert.Contains("Test character", output);
        Assert.Contains("Human Fighter", output);
        Assert.Contains("HP: 12/20", output);
        Assert.Contains("STR: 16/18", output);
        Assert.Contains("INT: 13", output);
        Assert.Contains("Long sword [equipped]", output);
        Assert.Contains("Known spells: 7 (Protection from Good)", output);
        Assert.Contains(
            "Memorized spells: 7 (Protection from Good) (pending)",
            output);
        Assert.Contains("Active effects: <No Spell Effects>", output);
    }

    [Fact]
    public void WritesEmptyInventoryAndSpellbookLabels()
    {
        var character = new Character(
            new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer).WriteCharacter(character);

        var output = writer.ToString();
        Assert.Contains("Inventory:\n  (empty)", output);
        Assert.Contains("Known spells: (none)", output);
        Assert.Contains("Memorized spells: (none)", output);
    }

    [Fact]
    public void WritesCompletedRestResult()
    {
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer).WriteRestResult(new(255, false, 255, []));

        Assert.Contains("completed 255 minutes of rest", writer.ToString());
    }

    [Fact]
    public void WritesInterruptedRestResult()
    {
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer).WriteRestResult(new(360, true, 20, []));

        Assert.Contains("interrupted after 20 of the planned 360 minutes", writer.ToString());
    }

    [Fact]
    public void SelectsKnownSpellForMemorization()
    {
        var spells = new SpellbookState();
        spells.SetKnown(new(1), true);
        var character = new Character(
            new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Cleric, 0, 0),
            new(),
            spells);
        character.Abilities[Ability.Wisdom] = new(9, 9);
        character.Progression.SetClassLevel(0, 1);
        using var reader = new StringReader("1\n");
        using var writer = new StringWriter();
        var presentation = new ConsoleCampPresentation(reader, writer);

        var selected = presentation.ReadMemorizeSpell(
            character,
            KnownSpellDefinitions.All.ToDictionary(definition => definition.Id));

        Assert.Equal(new SpellId(1), selected);
        Assert.Contains("1: Bless", writer.ToString());
    }

    [Fact]
    public void SelectsSpellFromInventoryScrollForScribing()
    {
        var character = new Character(
            new CharacterIdentity(new(1), "Test character", Race.Human, CharacterClass.Cleric, 0, 0),
            new(),
            new());
        character.AddItem(new(
            new(1),
            "Scroll",
            new(40),
            new ScrollData(new(new(1), false), new(new(0), false), new(new(0), false))));
        using var reader = new StringReader("1\n");
        using var writer = new StringWriter();
        var presentation = new ConsoleCampPresentation(reader, writer);

        var selected = presentation.ReadScribeSpell(
            character,
            KnownSpellDefinitions.All.ToDictionary(definition => definition.Id));

        Assert.Equal(new SpellId(1), selected);
        Assert.Contains("1: Bless", writer.ToString());
    }

    [Fact]
    public void WritesAppliedFixResult()
    {
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer).WriteFixResult(new(9, 16, 9, 85, false));

        Assert.Contains("Restored 9 hit points after 85 minutes", writer.ToString());
    }

    [Fact]
    public void WritesInterruptedFixResult()
    {
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer).WriteFixResult(new(5, 8, 0, 60, true));

        var output = writer.ToString();
        Assert.Contains("interrupted", output);
        Assert.Contains("no hit points were restored", output);
    }

    [Fact]
    public void WritesHealthyPartyFixResult()
    {
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer).WriteFixResult(new(0, 0, 0, 0, false));

        Assert.Contains("already at full hit points", writer.ToString());
    }

    [Fact]
    public void EditsAllCampOptions()
    {
        using var reader = new StringReader("f\ns\np\na\nl\n5\ne\n");
        using var writer = new StringWriter();
        var options = new CampOptions();

        new ConsoleCampPresentation(reader, writer).EditOptions(options);

        Assert.Equal(Difficulty.Champion, options.Difficulty);
        // gameinit.pas:158 starts at 4: faster gives 3, slower 4.
        Assert.Equal(4, options.GameDelay);
        Assert.False(options.PicturesEnabled);
        Assert.False(options.AnimationsEnabled);
        var output = writer.ToString();
        Assert.Contains("Game delay is now 3", output);
        Assert.Contains("Game delay is now 4", output);
        Assert.Contains("Pictures are now off", output);
        Assert.Contains("Animations are now off", output);
    }

    [Fact]
    public void SpeedOptionsRemainClamped()
    {
        using var reader = new StringReader("f\nf\nf\nf\nf\ne\n");
        using var writer = new StringWriter();
        var options = new CampOptions();

        new ConsoleCampPresentation(reader, writer).EditOptions(options);

        Assert.Equal(0, options.GameDelay);
    }

    [Fact]
    public void DifficultySelectionRetriesInvalidInput()
    {
        using var reader = new StringReader("l\n9\n2\ne\n");
        using var writer = new StringWriter();
        var options = new CampOptions();

        new ConsoleCampPresentation(reader, writer).EditOptions(options);

        Assert.Equal(Difficulty.Standard, options.Difficulty);
        Assert.Contains("Choose a difficulty from 1 to 5", writer.ToString());
    }

    [Theory]
    [InlineData("save1", "save1")]
    [InlineData("save-fil", "save-fil")]
    [InlineData("SAVE_A", "SAVE_A")]
    public void ReadsValidSaveStem(string input, string expected)
    {
        using var reader = new StringReader(input + "\n");
        using var writer = new StringWriter();

        var stem = new ConsoleCampPresentation(reader, writer).ReadSaveFileStem();

        Assert.Equal(expected, stem);
    }

    [Fact]
    public void RetriesInvalidSaveStem()
    {
        using var reader = new StringReader("../bad\nsafe\n");
        using var writer = new StringWriter();

        var stem = new ConsoleCampPresentation(reader, writer).ReadSaveFileStem();

        Assert.Equal("safe", stem);
        Assert.Contains("Invalid file name", writer.ToString());
    }

    [Fact]
    public void ReadsAndNormalizesPartySaveSlot()
    {
        using var reader = new StringReader("k\nA\n");
        using var writer = new StringWriter();

        var slot = new ConsoleCampPresentation(reader, writer).ReadPartySaveSlot();

        Assert.Equal('A', slot);
        Assert.Contains("A through J", writer.ToString());
    }

    [Fact]
    public void SelectsPartySaveByNumber()
    {
        using var reader = new StringReader("2\n");
        using var writer = new StringWriter();

        var slot = new ConsoleCampPresentation(reader, writer)
            .ReadPartyLoadSlot(['A', 'D']);

        Assert.Equal('D', slot);
        Assert.Contains("1: A", writer.ToString());
        Assert.Contains("2: D", writer.ToString());
    }

    [Fact]
    public void SelectsDiscoveredSaveByNumber()
    {
        using var reader = new StringReader("2\n");
        using var writer = new StringWriter();

        var stem = new ConsoleCampPresentation(reader, writer)
            .ReadLoadFileStem(["first", "second"]);

        Assert.Equal("second", stem);
        Assert.Contains("1: first", writer.ToString());
        Assert.Contains("2: second", writer.ToString());
    }

    [Fact]
    public void BlankSelectionStartsNewCharacter()
    {
        using var reader = new StringReader("\n");
        using var writer = new StringWriter();

        var stem = new ConsoleCampPresentation(reader, writer).ReadLoadFileStem(["first"]);

        Assert.Null(stem);
    }

    [Fact]
    public void AlterMenuSelectsAndReordersPartyMember()
    {
        var party = new Party([CreateCharacter(1, "First"), CreateCharacter(2, "Second")]);
        var session = new CampSession(party);
        session.Enter();
        using var reader = new StringReader("c\n2\no\nu\ne\ne\n");
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer)
            .EditAlterMenu(session, new CampCommandService(new AlwaysCopyProtectionChallenge()));

        Assert.Equal(2, party.Current!.Identity.Id.Value);
        Assert.Equal([2, 1], party.Members.Select(member => member.Identity.Id.Value));
    }

    [Fact]
    public void AlterMenuDropsConfirmedPartyMember()
    {
        var party = new Party([CreateCharacter(1, "First"), CreateCharacter(2, "Second")]);
        var session = new CampSession(party);
        session.Enter();
        using var reader = new StringReader("d\ny\ne\n");
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer)
            .EditAlterMenu(session, new CampCommandService(new AlwaysCopyProtectionChallenge()));

        Assert.Single(party.Members);
        Assert.Equal(2, party.Current!.Identity.Id.Value);
        Assert.Contains("Dropped character from party", writer.ToString());
    }

    [Fact]
    public void AlterMenuConfirmsQuitBeforeDroppingLastMember()
    {
        var session = new CampSession(new Party([CreateCharacter(1, "Only")]));
        session.Enter();
        using var reader = new StringReader("d\ny\n");
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer)
            .EditAlterMenu(session, new CampCommandService(new AlwaysCopyProtectionChallenge()));

        Assert.False(session.IsActive);
        Assert.Single(session.Party.Members);
        Assert.Contains("Cannot drop the last party member", writer.ToString());
    }

    [Fact]
    public void SelectsOnlyReadyMemorizedSpellForCasting()
    {
        var character = new Character(
            new CharacterIdentity(new(1), "Caster", Race.Human, CharacterClass.Cleric, 0, 0),
            new(),
            new());
        character.Spells.SetMemorized(0, new(3));
        character.Spells.SetMemorized(1, new(58), pending: true);
        using var reader = new StringReader("3\n");
        using var writer = new StringWriter();

        var spell = new ConsoleCampPresentation(reader, writer).ReadCastSpell(
            character,
            KnownSpellDefinitions.All.ToDictionary(definition => definition.Id));

        Assert.Equal(new SpellId(3), spell);
        Assert.Contains("3: Cure Light Wounds", writer.ToString());
        Assert.DoesNotContain("58: Cure Serious Wounds", writer.ToString());
    }

    [Fact]
    public void DisplaysDuplicateMemorizedSpellCount()
    {
        var character = new Character(
            new CharacterIdentity(
                new(1),
                "Caster",
                Race.Human,
                CharacterClass.Cleric,
                0,
                0),
            new(),
            new());
        character.Spells.SetMemorized(0, new(3));
        character.Spells.SetMemorized(1, new(3));
        using var reader = new StringReader("3\n");
        using var writer = new StringWriter();

        var spell = new ConsoleCampPresentation(reader, writer)
            .ReadCastSpell(
                character,
                KnownSpellDefinitions.All.ToDictionary(
                    definition => definition.Id));

        Assert.Equal(new SpellId(3), spell);
        Assert.Contains("3: Cure Light Wounds (2)", writer.ToString());
    }

    [Fact]
    public void SelectsPartyCastTarget()
    {
        var first = new Character(
            new CharacterIdentity(new(1), "First", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
        var second = new Character(
            new CharacterIdentity(new(2), "Second", Race.Human, CharacterClass.Cleric, 0, 0),
            new(),
            new());
        using var reader = new StringReader("2\n");
        using var writer = new StringWriter();

        var target = new ConsoleCampPresentation(reader, writer)
            .ReadCastTarget(new Party([first, second]));

        Assert.Same(second, target);
    }

    [Fact]
    public void NoncombatPartyTargetSelectionNeedsNoPrompt()
    {
        var first = new Character(
            new CharacterIdentity(new(1), "First", Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
        var second = new Character(
            new CharacterIdentity(new(2), "Second", Race.Human, CharacterClass.Cleric, 0, 0),
            new(),
            new());
        using var writer = new StringWriter();
        var selection = new ConsoleCampPresentation(
            new StringReader(string.Empty),
            writer)
            .ReadCastTargets(
                new Party([first, second]),
                new SpellDefinition(new(1), 1, Targeting: 4),
                new NoncombatSpellTargetService());

        Assert.True(selection.CastAllowed);
        Assert.Equal([first, second], selection.Targets);
        Assert.Equal(string.Empty, writer.ToString());
    }

    [Fact]
    public void EnterReusesRememberedSingleTarget()
    {
        var first = CreateCharacter(1, "First");
        var second = CreateCharacter(2, "Second");
        using var writer = new StringWriter();
        var presentation = new ConsoleCampPresentation(
            new StringReader("\n"),
            writer);

        var selected = presentation.ReadCastTarget(
            new Party([first, second]),
            targeting: 2,
            rememberedTarget: second);

        Assert.Same(second, selected);
    }

    [Fact]
    public void WritesCastHealingResult()
    {
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer)
            .WriteCastResult(CampCastResult.Success(new(3), 8, 5));

        Assert.Contains("restored 5 hit points", writer.ToString());
    }

    [Fact]
    public void WritesVisibleActiveEffectNames()
    {
        var character = CreateCharacter(1, "Caster");
        character.AddEffect(new(KnownEffectIds.Poisoned, 10, 1, 0));
        character.AddEffect(new(new(119), 10, 1, 0));
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer).WriteCharacter(character);

        Assert.Contains("Active effects: Poisoned", writer.ToString());
        Assert.DoesNotContain("119", writer.ToString());
    }

    [Fact]
    public void WarnsWhenExpiredEffectNeedsHandler()
    {
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer).WriteExpiredEffects(
            [new(new(1), KnownEffectIds.Poisoned, 1, 1)]);

        var output = writer.ToString();
        Assert.Contains("Poisoned has expired", output);
        Assert.Contains("removal handler is not fully implemented", output);
    }

    [Fact]
    public void DoesNotWarnForAppliedRemovalHandler()
    {
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer).WriteExpiredEffects(
            [new(new(1), KnownEffectIds.SlowPoison, 1, 1, true)]);

        Assert.DoesNotContain("Warning:", writer.ToString());
    }

    [Fact]
    public void WarnsWhenAppliedRemovalHandlerIsIncomplete()
    {
        var character = CreateCharacter(1, "Caster");
        character.CurrentHitPoints = 5;
        character.AddEffect(new(KnownEffectIds.SlowPoison, 10, 1, 1));
        character.AddEffect(new(KnownEffectIds.Poisoned, 0, 1, 0));
        var advance = new CampSession(new Party([character])).AdvanceRestTime(10);
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer).WriteExpiredEffects(advance.ExpiredEffects);

        Assert.Contains("removal handler is not fully implemented", writer.ToString());
    }

    [Fact]
    public void WritesNaturalHealing()
    {
        var character = CreateCharacter(1, "Caster");
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer).WriteNaturalHealing(
            [new(character.Identity.Id, 1)],
            new Party([character]));

        Assert.Contains("Caster recovered 1 hit points during rest", writer.ToString());
    }

    [Fact]
    public void WritesSpellPreparationCompletions()
    {
        var character = CreateCharacter(1, "Caster");
        var party = new Party([character]);
        using var reader = new StringReader(string.Empty);
        using var writer = new StringWriter();

        new ConsoleCampPresentation(reader, writer).WriteSpellCompletions(
            [
                new(character.Identity.Id, new(1), true),
                new(character.Identity.Id, new(3), false),
            ],
            party);

        var output = writer.ToString();
        Assert.Contains("Caster has scribed spell 1", output);
        Assert.Contains("Caster has memorized spell 3", output);
    }

    private static Character CreateCharacter(int id, string name) =>
        new(
            new CharacterIdentity(new(id), name, Race.Human, CharacterClass.Fighter, 0, 0),
            new(),
            new());
}
