using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>One list of Create New Character. With no choices the character is not asked.</summary>
public sealed record CreationList(string Heading, IReadOnlyList<string> Choices);

/// <summary>The head and body picked for the sheet's portrait.</summary>
public interface IPortraitChooser
{
    void Draw(IndexedCanvas canvas);

    void NextHead();

    void NextBody();
}

/// <summary>The character one game is creating.</summary>
public interface ICharacterCreationHost
{
    /// <summary>The list of one step, asked once the steps before it are chosen; null past the last.</summary>
    CreationList? List(int step);

    void Choose(int step, int index);

    /// <summary>What is drawn behind the lists.</summary>
    void DrawListWindow(IndexedCanvas canvas);

    /// <summary>Rolls, or rolls again, the abilities and hit points.</summary>
    void Roll();

    void DrawSheet(IndexedCanvas canvas);

    /// <summary>Names the character, or its new save file; false when the name cannot be used.</summary>
    bool Rename(string name);

    string Name { get; }

    /// <summary>Asked after the name; null for a game with no portraits.</summary>
    IPortraitChooser? Portraits => null;

    IIconEditorArt IconArt { get; }

    /// <summary>The frame of the icon editor.</summary>
    void DrawIconWindow(IndexedCanvas canvas);

    /// <summary>The icon the named character starts with.</summary>
    IconLook DefaultIcon();

    void SetIcon(IconLook look);

    /// <summary>
    /// Saves the character. Returns the name of a saved character in the way, when there is one and <paramref name="overwrite"/> is
    /// false; else null, the character saved or the attempt given up.
    /// </summary>
    string? Save(bool overwrite);

    /// <summary>Why the last <see cref="Save"/> could not write the character, or null.</summary>
    string? SaveFailure => null;
}

/// <summary>chargen.pas:CreateCharacterMenu (CoK 258-832, DKK 259-869): a list for each choice, the rolled sheet, the name, the icon and the save.</summary>
// DECIDED (user, 2026-12-27): DKK's words for both games (CoK: "Reroll stats? ", "Character name: ").
// DECIDED (user, 2026-12-27): DKK's "save character? " starting on Yes; CoK chargen.pas:825 asks "Save NAME? " starting on No.
// DECIDED (user, 2027-01-02): CoK chargen.pas:640-760 and DKK chargen.pas:550-760 draw the sheet before the abilities are rolled and print each one as
// it is found; the port rolls them at once and draws the finished sheet.
// PORT DEFECT: saveload.pas (CoK 386, DKK 362) asks to overwrite in yellow; the question shows in the menu's own colours.
public sealed class CharacterCreationScreen(CanvasText text, InterfaceState interfaceState, ICharacterCreationHost host)
    : FlowScreen(text, interfaceState)
{
    public const string SelectWord = "Select";
    public const string RerollStatsQuery = "reroll stats? ";
    public const string CharacterNameQuery = "character name: ";
    public const string PortraitWords = "Head Body Keep";
    public const string SaveCharacterQuery = "save character? ";
    public const string SaveFailedQuery = "save failed. try again? ";
    public const string OverwritePrefix = "overwrite ";
    public const string OverwriteSuffix = "? ";
    public const string NewFileNameQuery = "new file name : ";

    private const byte LightGreen = 10;
    private const byte LightMagenta = 13;

    protected override IEnumerable<bool> Run(IndexedCanvas canvas)
    {
        var list = new VerticalMenuView(Text, Menu, new MenuClickContext());
        var prompt = new StringPrompt(Text);
        host.DrawListWindow(canvas);

        for (var step = 0; host.List(step) is { } asked; step++)
        {
            if (asked.Choices.Count == 0)
            {
                continue;
            }
            var rows = new List<VerticalMenuRow> { new(asked.Heading, true) };
            rows.AddRange(asked.Choices.Select(name => new VerticalMenuRow("  " + name, false)));
            Menu.Menu.EnableChoices(0);
            list.Open(canvas, "", SelectWord, rows, 1, 2, 38, 22, true, 0, 0, 1, true);
            yield return WaitForList(list);
            // Select takes the cursor row; anything else leaves.
            if (ListResult is not { Key: 0, Row: { } row } || row < 1)
            {
                yield break;
            }
            host.Choose(step, row - 1);
        }

        do
        {
            host.Roll();
            host.DrawSheet(canvas);
            Menu.OpenYesNo(canvas, RerollStatsQuery, 1);
            yield return WaitForQuestion();
        }
        while (Answer == 0);

        host.DrawSheet(canvas);
        do
        {
            prompt.Begin(canvas, CharacterNameQuery, LightMagenta, 0, 15);
            yield return WaitForLine(prompt);
        }
        while (Typed.Length == 0 || !host.Rename(Typed));

        // OVL16.PAS:1510-1551, ChooseHeadAndBody (PoR): Head and Body step the pictures, only Keep leaves.
        if (host.Portraits is { } portraits)
        {
            byte choice = 1;
            while (true)
            {
                portraits.Draw(canvas);
                Menu.Menu.EnableChoices(2);
                Menu.Menu.SelectedChoice = choice;
                Menu.Open(canvas, "", PortraitWords);
                yield return WaitForRow();
                if (Extended)
                {
                    continue;
                }
                if (Answer == 2)
                {
                    break;
                }
                choice = (byte)(Answer + 1);
                if (Answer == 0)
                {
                    portraits.NextHead();
                }
                else
                {
                    portraits.NextBody();
                }
            }
        }

        // chargen.pas:CustomizeIcon.
        var icons = new IconEditor(Text, Menu, host.IconArt);
        var look = host.DefaultIcon();
        host.DrawIconWindow(canvas);
        icons.Begin(canvas, look);
        yield return WaitForIcon(icons);
        host.SetIcon(Look!);

        // DECIDED (user, 2027-01-02): saveload.pas:SaveChar's disk-space check and "try another disk" menu (DKK 329-336) are DOS matters
        // and are replaced: the port writes its own file (user, 2026-12-22), a write that fails is offered again, and No gives the
        // character up.
        var query = SaveCharacterQuery;
        while (true)
        {
            Menu.OpenYesNo(canvas, query, 0);
            yield return WaitForQuestion();
            if (Answer != 0)
            {
                yield break;
            }

            // saveload.pas:SaveChar (CoK 383-393, DKK 360-369): a name already saved is overwritten, or a new one is asked for.
            var taken = host.Save(overwrite: false);
            while (taken is not null)
            {
                Menu.OpenYesNo(canvas, OverwritePrefix + taken + OverwriteSuffix, 1);
                yield return WaitForQuestion();
                if (Answer == 0)
                {
                    host.Save(overwrite: true);
                    break;
                }
                do
                {
                    prompt.Begin(canvas, NewFileNameQuery, LightGreen, 0, 8);
                    yield return WaitForLine(prompt);
                }
                while (Typed.Length == 0 || !host.Rename(Typed));
                taken = host.Save(overwrite: false);
            }
            if (host.SaveFailure is null)
            {
                yield break;
            }
            query = SaveFailedQuery;
        }
    }
}
