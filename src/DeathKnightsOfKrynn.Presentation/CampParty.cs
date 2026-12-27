using Krynn.Core.Characters;
using Krynn.Presentation;
using ModernGoldBox.Core.Characters;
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

/// <summary>chargen.pas:MainMenu (99-258), the party menu, on the shared <see cref="PartyMenuScreen"/>.</summary>
public sealed partial class CampMenu
{
    public const string AddFromWhere = "add from where? ";
    public const string SourceGameMenu = "Death Champions Exit";
    public const string TooManyRangers = "too many rangers in your party";

    private PartyMenuScreen? partyMenu;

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
        partyMenu = null;
        IsOpen = true;
        flowEnd = EndParty;
        StartFlow(canvas, PartyFlow(canvas));
    }

    private void EndParty(IndexedCanvas canvas)
    {
        state.Interface = townReturn;
        verticalClick.Interface = townReturn;
        town = TownKind.None;
        partyMenu = null;
        IsOpen = false;
        flowEnd = null;
        CanvasText.ClearRect(canvas, 0, 24, 39, 24);
        TownClosed?.Invoke();
    }

    // Also entered again after View Character, with the menu waiting on it.
    private IEnumerable<bool> PartyFlow(IndexedCanvas canvas)
    {
        if (partyMenu is null)
        {
            partyMenu = new PartyMenuScreen(text, state.Interface, panel, new PartyHost(this, state, frames));
            partyMenu.Open(canvas);
        }
        else
        {
            partyMenu.Continue();
        }
        var party = partyMenu;
        while (party.IsOpen)
        {
            if (party.TakesInput)
            {
                modal = party;
                mode = Mode.Modal;
                yield return true;
                continue;
            }
            IEnumerable<bool> task = [];
            switch (party.Task)
            {
                case PartyMenuTask.Create:
                    task = CreateCharacterFlow(canvas);
                    break;
                case PartyMenuTask.Modify:
                    task = ModifyCharacterFlow(canvas);
                    break;
                case PartyMenuTask.Train:
                    task = TrainCharacterFlow(canvas);
                    break;
                case PartyMenuTask.Promote:
                    task = KnightOrderFlow(canvas);
                    break;
                case PartyMenuTask.View:
                    // The view ends through Reopen, which brings the party menu back (ReopenTown).
                    StartView(canvas);
                    yield return true;
                    break;
            }
            foreach (var step in task)
            {
                yield return step;
            }
            sheet = null;
            party.Continue();
        }
    }

    private sealed class PartyHost(CampMenu camp, ICampState state, DkkFrames frames) : IPartyMenuHost
    {
        private IReadOnlyList<RosterEntry> candidates = [];

        public IReadOnlyList<IPartyMember> Party => state.Party;

        public int CurrentIndex => state.Current is null ? -1 : state.CurrentIndex;

        private DeathKnightsCharacter Member => state.Current!;

        public void Select(int index) => state.SelectMember(index);

        public bool IsNonPlayer(int index) => state.Party[index].Identity.Npc >= PartyAdditionRules.NonPlayer;

        // chargen.pas:139-140: Train (3) and Knight (4) are on while the zone's train mask is set (or testTrainMode, which is always 0 here).
        public bool TrainingOffered => state.TrainMask > 0;

        public string PromotionCaption => KnightOrderScreen.MenuCaption;

        public string PickWords => PartyMenuScreen.SelectWord;

        public bool EscapeAsksExit => false;

        public double MessageMilliseconds => state.TextDelay * 100;

        // saveload.pas: recentlySaved starts at 0, so a party that was not saved since it began asks before the game ends.
        public bool RecentlySaved { get; set; }

        public void DrawWindow(IndexedCanvas canvas) =>
            frames.DrawWindowFrame(canvas, DkkFrames.WindowLayout.Full, state.MoonPhases);

        public string? DropCurrent()
        {
            state.Roster?.Delete(Member);
            state.RemoveCurrent();
            return null;
        }

        public string? SaveCurrent(bool overwrite) => state.Roster?.Save(Member, overwrite);

        public bool RenameCurrent(string name)
        {
            Member.Identity.Name = name;
            return true;
        }

        public string? SaveFailure => null;

        public void RemoveCurrent() => state.RemoveCurrent();

        public void Emptied() => state.ResetGame();

        public (string Query, string Words)? AddSources => (AddFromWhere, SourceGameMenu);

        public IReadOnlyList<PartyMenuCandidate> Candidates(int source)
        {
            candidates = state.Roster?.List(source == 0 ? RosterSource.Death : RosterSource.Champions) ?? [];
            return [.. candidates.Select(entry => new PartyMenuCandidate(entry.Name, state.Party.Any(member =>
                member.Identity.Name == entry.Character.Identity.Name
                && member.Identity.CreatureId == entry.Character.Identity.CreatureId)))];
        }

        public string? Add(int index)
        {
            var candidate = candidates[index].Character;
            switch (PartyLimits.CanAdd(state.Party, candidate))
            {
                case PartyAdditionFailure.None:
                    state.AddMember(candidate);
                    return null;
                case PartyAdditionFailure.RangerLimit:
                    return TooManyRangers;
                case PartyAdditionFailure.PaladinWithEvil:
                    return PartyAdditionRules.PaladinWithEvilText;
                case PartyAdditionFailure.EvilWithPaladin:
                    return PartyAdditionRules.NoEvilText(state.Party.First(member =>
                        member.Progression.ClassLevels[(int)CharacterClass.Paladin] > 0).Identity.Name);
                default:
                    return null;
            }
        }

        public bool PartyFull =>
            state.Party.Count(member => member.Identity.Npc < PartyAdditionRules.NonPlayer) > 5 || state.Party.Count > 7;

        public IReadOnlyList<char> ExistingSlots => camp.ExistingSlots?.Invoke() ?? [];

        public bool HasQuickSave => camp.QuickSaveExists?.Invoke() == true;

        public string? Load(char? slot)
        {
            if (slot is { } letter)
            {
                camp.LoadRequested?.Invoke(letter);
            }
            else
            {
                camp.QuickLoadRequested?.Invoke();
            }
            return null;
        }

        public string? Save(char slot)
        {
            camp.SaveSlotRequested?.Invoke(slot);
            return null;
        }

        public void Begin()
        {
            // chargen.pas:225: the train mask is cleared on leaving the menu.
            state.TrainMask = 0;
            camp.BeginRequested?.Invoke();
        }

        public void Exit() => camp.ExitRequested?.Invoke();

        public bool? MouseOn => camp.MouseOn();

        // DECIDED (user, 2026-12-23): the choice is kept in dkk-settings.json beside the saves (see DkkSettings), where chargen.pas:2056-2102
        // and 2135-2145 rewrite the configuration file's input line.
        // PORT DEFECT: chargen.pas:2072 puts the pointer at 639,100 (the right edge) when the mouse is turned on; the port leaves the
        // pointer where the player's mouse is.
        public void SwitchMouse(bool on) => camp.MouseSwitched?.Invoke(on);

        public string NoMouseSettingText => "";
    }
}
