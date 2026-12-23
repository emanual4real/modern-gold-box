using Krynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>chargen.pas:CreateCharacterMenu (259-): the party menu's Create New Character, a menu for each choice, the rolled sheet, the name, the icon and the save.</summary>
// PORT DEFECT: chargen.pas:550-760 draw the sheet before the abilities are rolled and print each one as it is found; the port rolls them at
// once and draws the finished sheet.
// PORT DEFECT: the name is typed in upper case (the port's StringPrompt, textrend.pas:ReadString), as the source's saved names are.
public sealed partial class CampMenu
{
    public const string PickRace = "Pick Race";
    public const string PickGender = "Pick Gender";
    public const string PickClass = "Pick Class";
    public const string PickDeity = "Pick Diety";
    public const string PickAlignment = "Pick Alignment";
    public const string RerollStatsQuery = "reroll stats? ";
    public const string CharacterNameQuery = "character name: ";
    public const string SaveCharacterQuery = "save character? ";

    private StringPrompt? namePrompt;
    private int pickedRow;
    private string nameResult = string.Empty;

    private StringPrompt nameLine => namePrompt ??= new StringPrompt(text);

    // chargen.pas:CreateCharacterMenu's menu loops: a heading row and the choices, Select takes the cursor row, any other key leaves.
    private IEnumerable<bool> PickFromList(IndexedCanvas canvas, string heading, IReadOnlyList<string> names)
    {
        var rows = new List<VerticalMenuRow> { new(heading, true) };
        rows.AddRange(names.Select(name => new VerticalMenuRow("  " + name, false)));
        coinResult = -1;
        menu.Menu.EnableChoices(0);
        mode = Mode.Coin;
        if (vertical.Open(canvas, "", PartyKeyText, rows, 1, 2, 38, 22, true, 0, 0, 1, true) is null)
        {
            yield return true;
        }
        pickedRow = coinResult - 1;
    }

    private IEnumerable<bool> CreateCharacterFlow(IndexedCanvas canvas)
    {
        var random = Random;
        var made = CharacterCreation.Blank(random);

        foreach (var step in PickFromList(canvas, PickRace, CharacterCreation.RaceNames.Take(7).ToArray()))
        {
            yield return step;
        }
        if (pickedRow < 0)
        {
            yield break;
        }
        made = CharacterCreation.WithRace(made, (Race)pickedRow);

        foreach (var step in PickFromList(canvas, PickGender, CharacterCreation.GenderNames))
        {
            yield return step;
        }
        if (pickedRow < 0)
        {
            yield break;
        }
        made = made with { Identity = made.Identity with { Gender = (sbyte)pickedRow } };

        var classes = CharacterCreation.ClassesOf(made.Identity.Race);
        foreach (var step in PickFromList(canvas, PickClass, classes.Select(id => CharacterCreation.ClassNames[id]).ToArray()))
        {
            yield return step;
        }
        if (pickedRow < 0)
        {
            yield break;
        }
        made = CharacterCreation.WithClass(made, classes[pickedRow]);

        byte deityAlignments = 0xFF;
        if (CharacterCreation.NeedsDeity(made))
        {
            var deities = CharacterCreation.DeitiesOf(made);
            foreach (var step in PickFromList(canvas, PickDeity, deities.Select(id => CharacterCreation.DeityNames[id]).ToArray()))
            {
                yield return step;
            }
            if (pickedRow < 0)
            {
                yield break;
            }
            (made, deityAlignments) = CharacterCreation.WithDeity(made, deities[pickedRow]);
        }
        else
        {
            (made, deityAlignments) = CharacterCreation.WithDeity(made, 0);
        }

        var alignments = CharacterCreation.AlignmentsOf(made, deityAlignments);
        foreach (var step in PickFromList(canvas, PickAlignment, alignments.Select(id => CharacterCreation.AlignmentNames[id]).ToArray()))
        {
            yield return step;
        }
        if (pickedRow < 0)
        {
            yield break;
        }
        made = CharacterCreation.WithAge(CharacterCreation.WithAlignment(made, alignments[pickedRow]), random);

        // chargen.pas:577-: the abilities are rolled and the sheet shown until the player keeps them.
        var rolled = made;
        do
        {
            rolled = CharacterCreation.RollAbilities(made, random, state.BaseItems);
            sheet = rolled;
            DisplayChar(canvas);
            rolled = sheet;
            menu.OpenYesNo(canvas, RerollStatsQuery, 1);
            mode = Mode.Question;
            yield return true;
        }
        while (questionYes);

        sheet = rolled;
        DisplayChar(canvas);
        do
        {
            nameLine.Begin(canvas, CharacterNameQuery, LightMagenta, 0, 15);
            mode = Mode.Name;
            yield return true;
        }
        while (nameResult.Length == 0);
        rolled = CharGenRules.SetDefaultIcon(rolled with { Identity = rolled.Identity with { Name = nameResult } });
        sheet = rolled;

        // chargen.pas:CustomizeIcon: the icon editor; its result lands in the sheet.
        mode = Mode.Icon;
        icons.Begin(canvas, rolled.Appearance, state.MoonPhases);
        yield return true;
        rolled = sheet!;

        menu.OpenYesNo(canvas, SaveCharacterQuery, 0);
        mode = Mode.Question;
        yield return true;
        if (questionYes)
        {
            if (state.BaseItems is { } table)
            {
                rolled = CharGenRules.CreateStartingItems(rolled, kind => state.ItemTemplate(kind), table, state.PartyMoveModifier);
            }
            state.Roster?.Save(rolled);
        }
    }
}
