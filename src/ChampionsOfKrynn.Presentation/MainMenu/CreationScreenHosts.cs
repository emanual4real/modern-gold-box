using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.Frames;
using Krynn.Core.Characters;
using Krynn.Presentation;
using Krynn.Core.Deities;
using ModernGoldBox.Core;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.MainMenu;

/// <summary>The CoK character sheet on the canvas, as the creation and modification screens draw it.</summary>
internal sealed class ChampionsSheet(PartyScreenContext context, PartyRosterPanel panel, BaseItemCatalog? baseItems)
{
    private readonly CharacterSheetPanel sheet = new(context.Text, panel);
    private readonly CharacterSheetBuilder builder = new();

    public void Draw(IndexedCanvas canvas, Character character, string? name = null)
    {
        context.Frames.DrawCharacterSheetFrame(canvas);
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        sheet.Draw(canvas, Contents(character, name), InterfaceStateOfSheet);
    }

    public void PrintStat(IndexedCanvas canvas, Character character, int stat, bool active) =>
        sheet.PrintStat(canvas, Contents(character), stat, active);

    public void PrintCombatStats(IndexedCanvas canvas, Character character) =>
        sheet.PrintCombatStats(canvas, Contents(character));

    public void PrintHitPoints(IndexedCanvas canvas, Character character, bool active) =>
        panel.PrintHitPoints(canvas, Contents(character).Member, 31, 3, active, false);

    private const ModernGoldBox.Presentation.Menus.InterfaceState InterfaceStateOfSheet =
        ModernGoldBox.Presentation.Menus.InterfaceState.MainMenu;

    private CharacterSheetContents Contents(Character character, string? name = null)
    {
        var view = builder.Build(character, baseItems, false);
        return CharacterSheetContentsBuilder.Build(character, name is null ? view : view with { Name = name });
    }
}

/// <summary>The character CoK is creating, for the shared <see cref="CharacterCreationScreen"/>.</summary>
internal sealed class ChampionsCreationHost(
    PartyScreenContext context,
    ChampionsSheet sheet,
    CharacterId id,
    IRandom random,
    Func<Character, string, bool, string>? save) : ICharacterCreationHost
{
    // The name of a character not yet named, which the sheet leaves blank.
    private const string Unnamed = "NEWCHAR";

    private static readonly Race[] Races =
    [
        Race.SilvanestiElf,
        Race.QualinestiElf,
        Race.HalfElf,
        Race.MountainDwarf,
        Race.HillDwarf,
        Race.Kender,
        Race.Human,
    ];

    private readonly CharacterCreationService creation = new();
    private IReadOnlyList<CharacterClass> classes = [];
    private IReadOnlyList<sbyte> deities = [];
    private IReadOnlyList<sbyte> alignments = [];
    private Race race;
    private sbyte gender;
    private CharacterClass characterClass;
    private sbyte deity;
    private Character? made;
    private bool rolled;
    private bool named;

    /// <summary>What went wrong with the save, or null.</summary>
    public string? SaveFailure { get; private set; }

    /// <summary>The character made, once it has its alignment.</summary>
    public Character? Character => made;

    public string Name => named ? made!.Identity.Name : string.Empty;

    public IIconEditorArt IconArt => context.IconArt;

    public CreationList? List(int step) => KrynnCreationLists.At(step, Choices);

    private IReadOnlyList<string> Choices(KrynnCreationChoice choice)
    {
        switch (choice)
        {
            case KrynnCreationChoice.Race:
                return [.. KrynnNames.Races.Take(7)];
            case KrynnCreationChoice.Gender:
                return ["Male", "Female"];
            case KrynnCreationChoice.Class:
                classes = CharacterRaceClassRules.For(race);
                return [.. classes.Select(value => KrynnNames.Classes[(int)value])];
            case KrynnCreationChoice.Deity:
                deities = IsCleric(characterClass)
                    ? [.. DeityRules.Choices(race is Race.MountainDwarf or Race.HillDwarf)]
                    : [];
                return [.. deities.Select(value => DeityRules.Names[value])];
            default:
                alignments = CharacterCreationAlignmentRules.For(characterClass, deity);
                return [.. alignments.Select(value => KrynnNames.Alignments[value])];
        }
    }

    public void Choose(int step, int index)
    {
        switch ((KrynnCreationChoice)step)
        {
            case KrynnCreationChoice.Race:
                race = Races[index];
                break;
            case KrynnCreationChoice.Gender:
                gender = (sbyte)index;
                break;
            case KrynnCreationChoice.Class:
                characterClass = classes[index];
                break;
            case KrynnCreationChoice.Deity:
                deity = deities[index];
                break;
            default:
                made = creation.Create(
                    new(
                        id,
                        Unnamed,
                        race,
                        characterClass,
                        gender,
                        deity,
                        alignments[index],
                        characterClass == CharacterClass.Knight ? new ItemId(1) : null),
                    random);
                break;
        }
    }

    public void DrawListWindow(IndexedCanvas canvas) => context.Frames.DrawWindowFrame(canvas);

    // Create has rolled the first set.
    public void Roll()
    {
        if (rolled)
        {
            creation.Reroll(made!, random);
        }
        rolled = true;
    }

    public void DrawSheet(IndexedCanvas canvas) => sheet.Draw(canvas, made!, Name);

    public bool Rename(string name)
    {
        if (CharacterSaveFileName.CreateStem(name).Length == 0)
        {
            return false;
        }
        made!.Identity.Rename(name);
        named = true;
        return true;
    }

    public void DrawIconWindow(IndexedCanvas canvas) => context.Frames.DrawWindowFrame(canvas);

    public IconLook DefaultIcon()
    {
        var appearance = made!.Appearance;
        return new IconLook(appearance.IconHead, appearance.IconBody, appearance.IconSize, [.. appearance.IconColors]);
    }

    public void SetIcon(IconLook look) => IconEditorScreen.Apply(made!, look);

    public string? Save(bool overwrite)
    {
        var stem = CharacterSaveFileName.CreateStem(made!.Identity.Name);
        try
        {
            save?.Invoke(made, stem, overwrite);
        }
        catch (CharacterSaveConflictException)
        {
            return stem;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException or ArgumentException)
        {
            SaveFailure = exception.Message;
        }
        return null;
    }

    private static bool IsCleric(CharacterClass characterClass) =>
        characterClass is
            CharacterClass.Cleric or
            CharacterClass.ClericFighter or
            CharacterClass.ClericFighterMage or
            CharacterClass.ClericRanger or
            CharacterClass.ClericMage or
            CharacterClass.ClericThief;
}

/// <summary>The member CoK is modifying, for the shared <see cref="CharacterModifyScreen"/>.</summary>
internal sealed class ChampionsModifyHost(
    ChampionsSheet sheet,
    Character member,
    CharacterModificationService modification,
    double messageMilliseconds) : ICharacterModifyHost
{
    private CharacterModificationSnapshot? snapshot;
    private string name = member.Identity.Name;

    public bool CanModify => modification.CanModify(member);

    public string Name => member.Identity.Name;

    public double MessageMilliseconds => messageMilliseconds;

    // Held until Keep: a half-typed name need not be one a character can have.
    public void SetName(string changed) => name = changed;

    public void DrawSheet(IndexedCanvas canvas)
    {
        snapshot = modification.Capture(member);
        sheet.Draw(canvas, member);
    }

    public void PrintStat(IndexedCanvas canvas, int stat, bool active) => sheet.PrintStat(canvas, member, stat, active);

    public void PrintHitPoints(IndexedCanvas canvas, bool active) => sheet.PrintHitPoints(canvas, member, active);

    public void PrintCombatStats(IndexedCanvas canvas) => sheet.PrintCombatStats(canvas, member);

    public void Adjust(int field, bool increase)
    {
        if (field == CharacterModifyScreen.HitPointsField)
        {
            modification.SetMaximumHitPoints(member, member.MaximumHitPoints + (increase ? 1 : -1));
        }
        else
        {
            modification.AdjustAbility(member, (Ability)field, increase);
        }
    }

    public void Restore() => modification.Cancel(member, snapshot!);

    public bool Keep()
    {
        if (CharacterSaveFileName.CreateStem(name).Length == 0)
        {
            return false;
        }
        member.Identity.Rename(name);
        modification.Finalize(member);
        return true;
    }
}
