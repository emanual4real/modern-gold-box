using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Items;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Formats.Characters;

namespace PoolOfRadiance.Presentation;

/// <summary>OVL16.PAS:363-916, CreateCharacter, on the shared <see cref="CharacterCreationScreen"/>.</summary>
// DECIDED (user, 2026-12-27): the shared flow and DKK's words. PoR asks "Keep this character? " where this asks
// "reroll stats? ".
// Unimplemented: the combat icon's pictures, so the icon editor shows none.
public sealed class PoolOfRadianceCreationHost(
    IRandom random, PoolOfRadianceGraphics graphics, CharacterSheetPanel panel, PoolCharacterFiles files,
    BaseItemTable baseItems)
    : ICharacterCreationHost, IPortraitChooser
{
    private static readonly Race[] Races =
        [Race.Dwarf, Race.Elf, Race.Gnome, Race.HalfElf, Race.Halfling, Race.Human];

    private readonly CharacterGenerator generator = new(random);
    private Race race;
    private Sex sex;
    private ClassCombination classes;
    private PoolCharacter? character;

    /// <summary>The character, once its alignment is picked.</summary>
    public PoolCharacter Character =>
        character ?? throw new InvalidOperationException("The picks are not finished.");

    public string Name => Character.Name;

    public IPortraitChooser Portraits => this;

    void IPortraitChooser.Draw(IndexedCanvas canvas) => PoolOfRadiancePortrait.Draw(canvas, graphics, Character);

    public void NextHead() => PortraitRules.NextHead(Character);

    public void NextBody() => PortraitRules.NextBody(Character);

    public IIconEditorArt IconArt { get; } = new NoIconArt();

    public CreationList? List(int step) => step switch
    {
        // OVL16.PAS:483-503: the menu leaves out the half-orc.
        0 => new CreationList("Pick Race", [.. Races.Select(which => PoolOfRadianceSheet.RaceNames[(int)which])]),
        1 => new CreationList("Pick Gender", CharacterWords.Genders),
        2 => new CreationList("Pick Class",
            [.. CharacterGenerator.ClassChoices(race).Select(which => PoolOfRadianceSheet.ClassNames[(int)which])]),
        3 => new CreationList("Pick Alignment",
            [.. CharacterGenerator.AlignmentChoices(classes).Select(which => CharacterWords.Alignments[(int)which])]),
        _ => null
    };

    public void Choose(int step, int index)
    {
        switch (step)
        {
            case 0:
                race = Races[index];
                break;
            case 1:
                sex = (Sex)index;
                break;
            case 2:
                classes = CharacterGenerator.ClassChoices(race)[index];
                break;
            default:
                character = generator.Start(race, sex, classes, CharacterGenerator.AlignmentChoices(classes)[index]);
                break;
        }
    }

    public void DrawListWindow(IndexedCanvas canvas)
    {
    }

    public void Roll() => generator.Roll(Character);

    public void DrawSheet(IndexedCanvas canvas)
    {
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 38, 22);
        panel.Draw(canvas, PoolOfRadianceSheet.Contents(Character, baseItems), InterfaceState.MainMenu);
        PoolOfRadiancePortrait.Draw(canvas, graphics, Character);
    }

    public bool Rename(string name)
    {
        if (CharacterFileStem.Create(name).Length == 0)
        {
            return false;
        }
        Character.Name = name;
        return true;
    }

    public void DrawIconWindow(IndexedCanvas canvas) => PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 38, 22);

    public IconLook DefaultIcon() => new(0, 0, Character.IconSize, [0, 0, 0, 0, 0, 0]);

    public void SetIcon(IconLook look) => Character.IconSize = look.Size;

    public string? Save(bool overwrite) => files.Save(Character, overwrite);

    private sealed class NoIconArt : IIconEditorArt
    {
        public byte MaximumHead => 13;

        public byte MaximumBody => 31;

        public IconImage[]? LoadIcon(byte head, byte body, byte size, IReadOnlyList<byte> colors) => null;

        public IconImage? LoadBacking() => null;
    }
}
