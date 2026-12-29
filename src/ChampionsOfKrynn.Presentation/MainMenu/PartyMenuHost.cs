using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Presentation.Characters;
using Krynn.Core.Characters;
using Krynn.Presentation;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.MainMenu;

public sealed partial class StartupMenuSession
{
    private sealed class MenuHost(StartupMenuSession session) : IPartyMenuHost
    {
        private IReadOnlyList<string> stems = [];
        private IReadOnlyList<string> labels = [];
        private string? originalName;

        public IReadOnlyList<IPartyMember> Party =>
            [.. session.Party.Members.Select(member => (IPartyMember)new PartyMemberView(member))];

        public int CurrentIndex =>
            session.Party.Current is { } current ? session.Party.Members.ToList().IndexOf(current) : -1;

        private Character Member => session.Party.Current!;

        public void Select(int index) => session.Party.TrySelectIndex(index);

        // chargen.pas:147.
        public bool TrainingOffered => session.GameLoop.TrainingMask > 0 || session.freeTraining;

        // DECIDED (user, 2026-12-29): chargen.pas:237 takes the switch only with the debug password on the command line;
        // the port takes it in developer mode, as Alt-X in a fight.
        public string? TrainingCheat()
        {
            if (!session.DeveloperUnlocked)
            {
                return null;
            }

            session.freeTraining = !session.freeTraining;
            return session.freeTraining ? "Free training on" : "Free training off";
        }

        public string PromotionCaption => KnightOrderScreen.MenuCaption;

        public string PickWords => "Select Exit";

        // SOURCE DEFECT (C# requirement): chargen.pas:180-182 dereferences a nil selection on Escape; the port asks to exit.
        public bool EscapeAsksExit => true;

        public double MessageMilliseconds => session.MessageMilliseconds;

        public bool RecentlySaved
        {
            get => session.Camp.RecentlySaved;
            set => session.Camp.RecentlySaved = value;
        }

        // The window frame is the host's text grid, behind the canvas.
        public void DrawWindow(IndexedCanvas canvas)
        {
            CanvasText.ClearRect(canvas, 0, 0, 39, 24);
            if (session.baseItems is { } items)
            {
                var equipment = new EquipmentRecalculationService(items);
                foreach (var member in session.Party.Members)
                {
                    equipment.Recalculate(member);
                }
            }
        }

        public string? DropCurrent()
        {
            if (session.services is not { } services)
            {
                return NoServices;
            }
            try
            {
                services.DeleteCharacter(Member, CharacterSaveFileName.CreateStem(Member.Identity.Name));
            }
            catch (Exception exception) when (IsSaveException(exception))
            {
                return $"Drop failed: {exception.Message}";
            }
            RemoveCurrent();
            return null;
        }

        public string? SaveCurrent(bool overwrite)
        {
            SaveFailure = null;
            if (session.services is not { } services)
            {
                SaveFailure = NoServices;
                return null;
            }
            originalName ??= Member.Identity.Name;
            var stem = CharacterSaveFileName.CreateStem(Member.Identity.Name);
            try
            {
                services.SaveCharacter(Member, stem, overwrite);
            }
            catch (CharacterSaveConflictException)
            {
                return stem;
            }
            catch (Exception exception) when (IsSaveException(exception))
            {
                // The member stays in the party under the name it had.
                Member.Identity.Rename(originalName);
                SaveFailure = $"Save failed: {exception.Message}";
            }
            originalName = null;
            return null;
        }

        public bool RenameCurrent(string name)
        {
            if (CharacterSaveFileName.CreateStem(name).Length == 0)
            {
                return false;
            }
            Member.Identity.Rename(name);
            return true;
        }

        public string? SaveFailure { get; private set; }

        public void RemoveCurrent() => session.Party.RemoveCurrentCreature();

        public void Emptied() => session.ResetGame();

        public (string Query, string Words)? AddSources => null;

        public IReadOnlyList<PartyMenuCandidate> Candidates(int source)
        {
            stems = [];
            if (session.services is not { } services)
            {
                return [];
            }
            try
            {
                stems = services.DiscoverCharacters();
                labels = services.SavedCharacterDisplayName is { } display ? [.. stems.Select(display)] : stems;
            }
            catch (Exception exception) when (IsSaveException(exception))
            {
                session.Status = $"Could not list saved characters: {exception.Message}";
                stems = [];
                return [];
            }
            // The match is by name, the only thing the list knows of a character before it is read.
            return [.. labels.Select(label => new PartyMenuCandidate(
                label,
                session.Party.Members.Any(member => string.Equals(member.Identity.Name, label, StringComparison.Ordinal))))];
        }

        public string? Add(int index)
        {
            var stem = stems[index];
            try
            {
                return PartyAdditionRules.Message(
                    session.services!.AddCharacter(session.Party, stem),
                    () => session.Party.Members.First(member => member.Progression.ClassLevels[3] > 0).Identity.Name);
            }
            catch (Exception exception) when (IsSaveException(exception))
            {
                return $"Could not load {stem}: {exception.Message}";
            }
        }

        // chargen.pas:1240: six players, or eight members.
        public bool PartyFull =>
            session.Party.Members.Count >= Core.Characters.Party.MaximumMembers ||
            session.Party.Members.Count(member => member.Identity.Npc < PartyAdditionRules.NonPlayer) >= 6;

        public IReadOnlyList<char> ExistingSlots
        {
            get
            {
                try
                {
                    return session.services?.DiscoverPartySaves() ?? [];
                }
                catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
                {
                    session.Status = $"Could not list party saves: {exception.Message}";
                    return [];
                }
            }
        }

        public bool HasQuickSave => false;

        public string? Load(char? slot)
        {
            try
            {
                var loaded = session.services!.LoadParty(slot!.Value);
                if (loaded.Party.Members.Count == 0 || loaded.Party.Current is null)
                {
                    throw new InvalidDataException("The selected save contains no selected party member.");
                }
                session.Camp = loaded;
                session.Party = loaded.Party;
                session.Camp.RecentlySaved = false;
                return null;
            }
            catch (Exception exception) when (IsLoadException(exception))
            {
                return $"Load failed: {exception.Message}";
            }
        }

        // saveload.pas:SaveGame asks nothing before it overwrites a used slot.
        public string? Save(char slot)
        {
            if (session.services is not { } services)
            {
                return NoServices;
            }
            try
            {
                try
                {
                    services.SaveParty(session.Camp, slot, false);
                }
                catch (PartySaveConflictException)
                {
                    services.SaveParty(session.Camp, slot, true);
                }
                return null;
            }
            catch (Exception exception) when (IsSaveException(exception) || exception is PartySaveConflictException)
            {
                return $"Save failed: {exception.Message}";
            }
        }

        public void Begin()
        {
            session.GameLoop.BeginAdventuring();
            session.Mode = StartupMenuMode.Adventure;
        }

        public void Exit() => session.GameLoop.Quit();

        public bool MouseOn => session.services?.MouseOn?.Invoke() ?? true;

        // PORT DEFECT: chargen.pas:InitMouseJoystick (CoK 1995-2147) puts the pointer at 639,100 (the right edge) when the mouse is turned
        // on; the port leaves the pointer where the player's mouse is.
        public void SwitchMouse(bool on) => session.services?.SwitchMouse?.Invoke(on);

        private const string NoServices = "Save services are not configured.";
    }
}
