using Krynn.Core.Characters;
using ModernGoldBox.Presentation.Menus;
using DeathKnightsOfKrynn.Core.Characters;
using DeathKnightsOfKrynn.Core.Input;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation;

/// <summary>Where the party menu adds characters from: chargen.pas:1229-1235 sourceGameMenu "Death Champions Exit".</summary>
public enum RosterSource
{
    Death,
    Champions,
}

/// <summary>One character on disk, as the Add list names it.</summary>
public sealed record RosterEntry(string Name, DeathKnightsCharacter Character);

/// <summary>The characters on disk: what the party menu adds from, saves removed members to and deletes dropped members from.</summary>
public interface IPartyRoster
{
    /// <summary>saveload.pas:LoadCharlist: the characters of one source, in the order the list shows them.</summary>
    IReadOnlyList<RosterEntry> List(RosterSource source);

    /// <summary>
    /// saveload.pas:SaveChar(character, ''): writes the character to its own file. Returns the name of the saved character in the way,
    /// having written nothing, when there is one and <paramref name="overwrite"/> is false; else null.
    /// </summary>
    string? Save(DeathKnightsCharacter character, bool overwrite = true);

    /// <summary>saveload.pas:DeleteCharacterFiles: removes the character's files.</summary>
    void Delete(DeathKnightsCharacter character);
}

/// <summary>
/// chargen.pas:MainMenu (99-251), the party menu: View, Drop, Add, Remove, Load, Save, Begin Adventuring and Exit over the party list.
/// The original builds its list from the enabled choices only (chargen.pas:133-165), and so does this.
/// </summary>
// Load Saved Game and Save Current Game ask for a slot (saveload.pas:LoadGame, SaveGame) and hand it to the host; the quick save is
// offered by Load as "Quick" (see CampSlots.cs).
public sealed partial class CampMenu
{
    public const string PartyKeyText = "Select";
    public const string PickCharacterQuery = "Pick Character";
    public const string DropPrefix = "drop ";
    public const string ForeverText = " forever ";
    public const string AreYouSureQuery = "Are you sure? ";
    public const string PartyBidsFarewell = " bids you farewell.";
    public const string DumpedOutBack = " is dumped out back.";
    public const string PartySighOfRelief = " breathe a sigh of relief.";
    public const string AddFromWhere = "add from where? ";
    public const string SourceGameMenu = "Death Champions Exit";
    public const string AddCharacterQuery = "add a character: ";
    public const string AddWord = "Add";
    public const string TooManyRangers = "too many rangers in your party";
    public const string QuitUnsavedQuery = "game not saved. quit anyway? ";
    public const string InitInputQuery = "Init mouse/joystick: ";
    public const string MouseOnText = "mouse on";
    public const string MouseOffText = "mouse off";
    public const string DisableBothText = "disable both";

    private const int PartyCreate = 0;
    private static readonly string[] PartyCaptions =
    [
        "Create New Character", "Drop Character", "Modify Character", "Train Character", "Knight Change Order", "View Character",
        "Add Character to Party", "Remove Character from Party", "Load Saved Game", "Save Current Game", "Begin Adventuring",
        "Initialize Mouse/Joystick", "Exit to DOS",
    ];

    private bool partyUnsaved;

    /// <summary>saveload.pas:LoadGame: the host loads the saved game of the slot, and the menu is gone.</summary>
    public Action<char>? LoadRequested { get; set; }

    /// <summary>The player chose "Quick" in the load menu: load the quick save.</summary>
    public Action? QuickLoadRequested { get; set; }

    /// <summary>saveload.pas:SaveGame: the host saves the game to the slot the player picked.</summary>
    public Action<char>? SaveSlotRequested { get; set; }

    /// <summary>The Begin Adventuring choice with a party (chargen.pas:211-235): the host starts the game.</summary>
    public Action? BeginRequested { get; set; }

    /// <summary>gameio.pas:ExitGame, after the questions.</summary>
    public Action? ExitRequested { get; set; }

    /// <summary>GDVars.mousePresent: whether the mouse is on, as Initialize Mouse/Joystick shows it.</summary>
    public Func<bool> MouseOn { get; set; } = () => true;

    /// <summary>Initialize Mouse/Joystick turned the mouse on (true) or off (false).</summary>
    public Action<bool>? MouseSwitched { get; set; }

    /// <summary>Opens the party menu (chargen.pas:MainMenu).</summary>
    public void BeginParty(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        town = TownKind.Party;
        townReturn = state.Interface;
        state.Interface = InterfaceState.MainMenu;
        verticalClick.Interface = state.Interface;
        // saveload.pas: recentlySaved starts at 0, so a party that was not saved since it began asks before the game ends.
        partyUnsaved = true;
        IsOpen = true;
        flowEnd = EndParty;
        StartFlow(canvas, PartyFlow(canvas));
    }

    private void EndParty(IndexedCanvas canvas)
    {
        state.Interface = townReturn;
        verticalClick.Interface = townReturn;
        town = TownKind.None;
        IsOpen = false;
        flowEnd = null;
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        TownClosed?.Invoke();
    }

    // The enabled choices (chargen.pas:133-165), as indexes into the original's list of thirteen.
    private List<int> PartyChoices()
    {
        // Create (0), Add (6) and Exit (12) are always on, and View (5) needs a current member; Load (8) and Initialize
        // Mouse/Joystick (11) are on only while no one is current (chargen.pas:134-165).
        if (state.Current is null)
        {
            return [0, 6, 8, 11, 12];
        }
        // chargen.pas:139-140: Train (3) and Knight (4) are on while the zone's train mask is set (or testTrainMode, which is always 0 here).
        return state.TrainMask > 0 ? [0, 1, 2, 3, 4, 5, 6, 7, 9, 10, 12] : [0, 1, 2, 5, 6, 7, 9, 10, 12];
    }

    private IEnumerable<bool> PartyFlow(IndexedCanvas canvas)
    {
        var index = 0;
        while (true)
        {
            frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, state.MoonPhases);
            if (state.Current is not null)
            {
                panel.DisplayParty(canvas, state.Party, state.CurrentIndex, state.Interface, false);
            }
            var choices = PartyChoices();
            var rows = choices.Select(choice => new VerticalMenuRow(PartyCaptions[choice], false)).ToList();
            coinResult = -1;
            menu.Menu.EnableChoices(0);
            mode = Mode.Coin;
            if (vertical.Open(canvas, "", PartyKeyText, rows, 9, 12, 38, 22, false, 0, 0, index, true) is null)
            {
                yield return true;
            }
            if (coinResult < 0 || coinResult >= choices.Count)
            {
                continue;
            }
            index = coinResult;
            var chosen = choices[coinResult];
            if (chosen is not (9 or 12))
            {
                partyUnsaved = true;
            }
            switch (chosen)
            {
                case 0:
                    foreach (var step in CreateCharacterFlow(canvas))
                    {
                        yield return step;
                    }
                    sheet = null;
                    break;
                case 1:
                    foreach (var step in DropCharacterFlow(canvas))
                    {
                        yield return step;
                    }
                    break;
                case 2:
                    foreach (var step in ModifyCharacterFlow(canvas))
                    {
                        yield return step;
                    }
                    break;
                case 3:
                    foreach (var step in TrainCharacterFlow(canvas))
                    {
                        yield return step;
                    }
                    break;
                case 4:
                    foreach (var step in KnightOrderFlow(canvas))
                    {
                        yield return step;
                    }
                    break;
                case 5:
                    foreach (var step in PickCharacterFlow(canvas))
                    {
                        yield return step;
                    }
                    if (chosenMember >= 0)
                    {
                        // The view ends through Reopen, which brings the party menu back (ReopenTown).
                        StartView(canvas);
                        yield return true;
                    }
                    break;
                case 6:
                    foreach (var step in AddCharacterFlow(canvas))
                    {
                        yield return step;
                    }
                    break;
                case 7:
                    foreach (var step in RemoveCharacterFlow(canvas))
                    {
                        yield return step;
                    }
                    break;
                case 8:
                    foreach (var step in SlotFlow(canvas, saving: false))
                    {
                        yield return step;
                    }
                    if (slotQuick)
                    {
                        QuickLoadRequested?.Invoke();
                    }
                    else if (slotLetter is { } loadLetter)
                    {
                        LoadRequested?.Invoke(loadLetter);
                    }
                    break;
                case 9:
                    // chargen.pas:205: SaveGame asks for the slot; Escape leaves without saving.
                    foreach (var step in SlotFlow(canvas, saving: true))
                    {
                        yield return step;
                    }
                    if (slotLetter is { } saveLetter)
                    {
                        SaveSlotRequested?.Invoke(saveLetter);
                        partyUnsaved = false;
                    }
                    break;
                case 10:
                    if (state.Party.Count > 0)
                    {
                        // chargen.pas:225: the train mask is cleared on leaving the menu.
                        state.TrainMask = 0;
                        BeginRequested?.Invoke();
                        yield break;
                    }
                    break;
                case 11:
                    foreach (var step in MouseJoystickFlow(canvas))
                    {
                        yield return step;
                    }
                    break;
                case 12:
                    menu.OpenYesNo(canvas, QuitToDos, 1);
                    mode = Mode.Question;
                    yield return true;
                    if (!questionYes)
                    {
                        break;
                    }
                    if (state.Party.Count > 0 && partyUnsaved)
                    {
                        menu.OpenYesNo(canvas, QuitUnsavedQuery, 1);
                        mode = Mode.Question;
                        yield return true;
                        if (!questionYes)
                        {
                            // chargen.pas:241-246: No saves the game, and the game ends after it either way.
                            foreach (var step in SlotFlow(canvas, saving: true))
                            {
                                yield return step;
                            }
                            if (slotLetter is { } quitLetter)
                            {
                                SaveSlotRequested?.Invoke(quitLetter);
                            }
                        }
                    }
                    ExitRequested?.Invoke();
                    yield break;
            }
        }
    }

    // chargen.pas:2005-2147 InitMouseJoystick: "mouse on" or "mouse off" (the mouse's state now) and "disable both"; Select on the mouse
    // turns it over, "disable both" turns it off, and the menu comes back with the new word until Exit or Escape.
    // DECIDED (user, 2026-12-22; D7): the source's second row, "joystick on" or "joystick off" (chargen.pas:2043-2046, 2105-2133), is
    // left out, since the port has no joystick; "disable both" turns the mouse off.
    // PORT DEFECT: chargen.pas:2056-2102 and 2135-2145 rewrite the configuration file's input line (M or N) on every change; the host
    // keeps the choice in dkk-settings.json beside the saves (user decision, 2026-12-23), see DkkSettings.
    // PORT DEFECT: chargen.pas:2072 puts the pointer at 639,100 (the right edge) when the mouse is turned on; the port leaves the
    // pointer where the player's mouse is.
    private IEnumerable<bool> MouseJoystickFlow(IndexedCanvas canvas)
    {
        var index = 0;
        while (true)
        {
            var mouseOn = MouseOn();
            List<VerticalMenuRow> rows = [new(mouseOn ? MouseOnText : MouseOffText, false), new(DisableBothText, false)];
            coinResult = -1;
            menu.Menu.EnableChoices(0);
            mode = Mode.Coin;
            if (vertical.Open(canvas, InitInputQuery, PartyKeyText, rows, 9, 12, 38, 22, true, 0, 0, index, true) is null)
            {
                yield return true;
            }
            if (coinResult < 0 || coinResult >= rows.Count)
            {
                yield break;
            }
            index = coinResult;
            MouseSwitched?.Invoke(coinResult == 0 && !mouseOn);
        }
    }

    // viewchar.pas:1237-1260 PickCharacter: Up and Down move the current member, Escape leaves, Select takes it.
    private IEnumerable<bool> PickCharacterFlow(IndexedCanvas canvas)
    {
        targetQuery = PickCharacterQuery;
        if (state.CurrentIndex < 0)
        {
            chosenMember = -1;
            yield break;
        }
        foreach (var step in ChooseMemberFlow(canvas, state.CurrentIndex))
        {
            yield return step;
        }
        if (chosenMember >= 0)
        {
            state.SelectMember(chosenMember);
        }
        targetQuery = CastScreen.TargetQuery;
    }

    // chargen.pas:870-892 DropCharacterMenu.
    private IEnumerable<bool> DropCharacterFlow(IndexedCanvas canvas)
    {
        foreach (var step in PickCharacterFlow(canvas))
        {
            yield return step;
        }
        if (chosenMember < 0 || state.Current is not { } member)
        {
            yield break;
        }
        var name = member.Identity.Name;
        menu.OpenYesNo(canvas, DropPrefix + name + ForeverText, 1);
        mode = Mode.Question;
        yield return true;
        var drop = questionYes;
        if (drop)
        {
            menu.OpenYesNo(canvas, AreYouSureQuery, 1);
            mode = Mode.Question;
            yield return true;
            drop = questionYes;
        }
        if (drop)
        {
            BeginBottomLine(canvas, name + (member.Enabled ? PartyBidsFarewell : DumpedOutBack));
            yield return true;
            state.Roster?.Delete(member);
            state.RemoveCurrent();
        }
        else
        {
            BeginBottomLine(canvas, name + PartySighOfRelief);
            yield return true;
        }
    }

    // chargen.pas:195-210: the member goes back to its file and leaves; a non-player character is dropped instead.
    private IEnumerable<bool> RemoveCharacterFlow(IndexedCanvas canvas)
    {
        foreach (var step in PickCharacterFlow(canvas))
        {
            yield return step;
        }
        if (chosenMember < 0 || state.Current is not { } member)
        {
            yield break;
        }
        if (member.Identity.Npc < PartyAdditionRules.NonPlayer)
        {
            // PORT DEFECT: saveload.pas:360-369 asks before overwriting the file here too; the port overwrites it.
            state.Roster?.Save(member);
            state.RemoveCurrent();
            yield break;
        }
        // chargen.pas:207: the pick is not asked again.
        foreach (var step in DropCharacterFlow(canvas))
        {
            yield return step;
        }
    }

    // chargen.pas:1206-1270 AddCharacterMenu.
    private IEnumerable<bool> AddCharacterFlow(IndexedCanvas canvas)
    {
        DkkFrames.ClearBox(canvas, 1, 1, 38, 22);
        menu.Menu.EnableChoices(2);
        menu.Menu.SelectedChoice = 1;
        menu.Open(canvas, AddFromWhere, SourceGameMenu);
        mode = Mode.Choice;
        yield return true;
        var source = choiceExtended ? (choiceAnswer == Escape ? 2 : -1) : choiceAnswer;
        if (source is not (0 or 1) || state.Roster is not { } roster)
        {
            yield break;
        }
        var entries = roster.List(source == 0 ? RosterSource.Death : RosterSource.Champions);
        if (entries.Count == 0)
        {
            yield break;
        }
        // PORT DEFECT: chargen.pas:1206-1270 (DKK) marks with '*' only the characters picked in this menu; one already in the party from
        // earlier is listed unmarked and refused when picked. The port (user request, 2026-12-23) marks those too, so they cannot be picked.
        var added = entries.Select(entry => state.Party.Any(member => member.Identity.Name == entry.Character.Identity.Name
            && member.Identity.CreatureId == entry.Character.Identity.CreatureId)).ToArray();
        var index = 0;
        while (true)
        {
            var rows = entries.Select((entry, i) => new VerticalMenuRow((added[i] ? "* " : "") + entry.Name, false)).ToList();
            coinResult = -1;
            menu.Menu.EnableChoices(0);
            mode = Mode.Coin;
            if (vertical.Open(canvas, AddCharacterQuery, AddWord, rows, 1, 2, 38, 22, true, 0, 0, index, true) is null)
            {
                yield return true;
            }
            if (coinResult < 0)
            {
                yield break;
            }
            index = coinResult;
            if (added[coinResult])
            {
                continue;
            }
            added[coinResult] = true;
            var candidate = entries[coinResult].Character;
            var result = PartyLimits.CanAdd(state.Party, candidate);
            if (result == PartyAdditionFailure.None)
            {
                state.AddMember(candidate);
            }
            else if (result is PartyAdditionFailure.RangerLimit or PartyAdditionFailure.PaladinWithEvil or PartyAdditionFailure.EvilWithPaladin)
            {
                BeginBottomLine(canvas, result switch
                {
                    PartyAdditionFailure.RangerLimit => TooManyRangers,
                    PartyAdditionFailure.PaladinWithEvil => PartyAdditionRules.PaladinWithEvilText,
                    _ => PartyAdditionRules.NoEvilText(state.Party.First(member =>
                        member.Progression.ClassLevels[(int)CharacterClass.Paladin] > 0).Identity.Name),
                });
                yield return true;
            }
            var players = state.Party.Count(member => member.Identity.Npc < PartyAdditionRules.NonPlayer);
            if (players > 5 || state.Party.Count > 7)
            {
                yield break;
            }
        }
    }
}
