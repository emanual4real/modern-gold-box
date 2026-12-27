using ModernGoldBox.Core;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Formats;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Formats.Characters;

namespace PoolOfRadiance.Presentation;

/// <summary>
/// The party menu between the titles and the game (OVL16.PAS:162, RunCharacterMenu), with Create New Character and View
/// Character, all on the shared screens.
/// </summary>
// DECIDED (user, 2026-12-27): the shared screens with DKK's words.
// Unimplemented: Modify, Train, Load and Save of games, and the Items and Spells of View; the menu goes on without them.
public sealed class PoolOfRadianceFrontEnd
{
    private const int MaximumPlayers = 6;
    private const double MessageMilliseconds = 1000;

    private readonly IRandom random;
    private readonly PoolOfRadianceGraphics graphics;
    private readonly CanvasText text;
    private readonly PartyRosterPanel roster;
    private readonly CharacterSheetPanel sheet;
    private readonly PoolCharacterFiles files;
    private readonly List<PoolCharacter> party = [];
    private readonly PartyMenuScreen menu;
    private CharacterCreationScreen? creation;
    private CharacterViewScreen? view;
    private int current = -1;

    public PoolOfRadianceFrontEnd(IRandom random, PoolOfRadianceGraphics graphics, CanvasText text, PoolCharacterFiles files)
    {
        this.random = random;
        this.graphics = graphics;
        this.text = text;
        this.files = files;
        roster = new PartyRosterPanel(text);
        sheet = new CharacterSheetPanel(text, roster);
        menu = new PartyMenuScreen(text, InterfaceState.MainMenu, roster, new MenuHost(this));
    }

    public IReadOnlyList<PoolCharacter> Party => party;

    /// <summary>Begin Adventuring was chosen.</summary>
    public bool Begun { get; private set; }

    /// <summary>Exit was chosen.</summary>
    public bool Exited { get; private set; }

    /// <summary>A typed line is being read, so the host passes characters rather than menu keys.</summary>
    public bool TakesText => creation?.TakesText ?? menu.TakesText;

    public void Start(IndexedCanvas canvas)
    {
        menu.Open(canvas);
        Pump(canvas);
    }

    public void PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        if (creation is not null)
        {
            creation.PressKey(canvas, key, extended);
        }
        else if (view is not null)
        {
            view.PressKey(canvas, key, extended);
        }
        else
        {
            menu.PressKey(canvas, key, extended);
        }
        Pump(canvas);
    }

    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        if (creation is not null)
        {
            creation.Advance(canvas, elapsedMilliseconds);
        }
        else if (view is not null)
        {
            view.Advance(canvas, elapsedMilliseconds);
        }
        else
        {
            menu.Advance(canvas, elapsedMilliseconds);
        }
        Pump(canvas);
    }

    // Runs what the menu asks for, and gives it back when that is over.
    private void Pump(IndexedCanvas canvas)
    {
        while (!Begun && !Exited)
        {
            if (creation is { IsOpen: false })
            {
                creation = null;
                menu.Continue();
            }
            else if (view is { Request: CharacterViewRequest.Closed })
            {
                view = null;
                menu.Continue();
            }
            else if (view is { Request: not CharacterViewRequest.None })
            {
                view.Continue(canvas);
            }
            else if (creation is null && view is null && menu.Task == PartyMenuTask.Create)
            {
                creation = new CharacterCreationScreen(
                    text, InterfaceState.MainMenu, new PoolOfRadianceCreationHost(random, graphics, sheet, files));
                creation.Open(canvas);
            }
            else if (creation is null && view is null && menu.Task == PartyMenuTask.View)
            {
                view = new CharacterViewScreen(text, new ViewHost(this));
                view.Open(canvas);
            }
            else if (creation is null && view is null && menu.Task != PartyMenuTask.None)
            {
                menu.Continue();
            }
            else
            {
                return;
            }
        }
    }

    private void DrawSheet(IndexedCanvas canvas)
    {
        PoolOfRadianceFrame.Window(canvas, graphics, 1, 1, 38, 22);
        sheet.Draw(canvas, PoolOfRadianceSheet.Contents(party[current]), InterfaceState.MainMenu);
    }

    private void RemoveMember()
    {
        party.RemoveAt(current);
        current = party.Count == 0 ? -1 : Math.Max(0, current - 1);
    }

    private sealed class MenuHost(PoolOfRadianceFrontEnd end) : IPartyMenuHost
    {
        private IReadOnlyList<(string Stem, PoolCharacter Character)> candidates = [];

        public IReadOnlyList<IPartyMember> Party => end.party;

        public int CurrentIndex => end.current;

        public void Select(int index) => end.current = index;

        public bool IsNonPlayer(int index) => false;

        public bool TrainingOffered => false;

        public string PromotionCaption => "";

        public string PickWords => PartyMenuScreen.SelectWord;

        public bool EscapeAsksExit => false;

        public double MessageMilliseconds => PoolOfRadianceFrontEnd.MessageMilliseconds;

        public bool RecentlySaved { get; set; }

        public void DrawWindow(IndexedCanvas canvas) =>
            PoolOfRadianceFrame.Window(canvas, end.graphics, 1, 1, 38, 22);

        public string? DropCurrent()
        {
            try
            {
                end.files.Delete(end.party[end.current]);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
            {
                return "Could not delete";
            }
            end.RemoveMember();
            return null;
        }

        public string? SaveCurrent(bool overwrite)
        {
            SaveFailure = null;
            try
            {
                return end.files.Save(end.party[end.current], overwrite);
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                SaveFailure = "Could not save";
                return null;
            }
        }

        public bool RenameCurrent(string name)
        {
            if (CharacterFileStem.Create(name).Length == 0)
            {
                return false;
            }
            end.party[end.current].Name = name;
            return true;
        }

        public string? SaveFailure { get; private set; }

        public void RemoveCurrent() => end.RemoveMember();

        public void Emptied()
        {
        }

        public (string Query, string Words)? AddSources => null;

        public IReadOnlyList<PartyMenuCandidate> Candidates(int source)
        {
            candidates = end.files.List();
            return [.. candidates.Select(entry => new PartyMenuCandidate(
                entry.Character.Name, end.party.Any(member => Same(member, entry.Character))))];
        }

        // OVL16.PAS:AddSavedCharacters: six player characters; joining works the class statistics out again
        // (OVL17.PAS:575, AddPartyMember).
        // DECIDED (user, 2026-12-27): the Krynn games' refusals too: no evil beside a paladin, and three rangers at most.
        public string? Add(int index)
        {
            var character = candidates[index].Character;
            var failure = PartyAdditionRules.Check(
                Candidate(character), [.. end.party.Select(Candidate)], end.party.Count);
            switch (failure)
            {
                case PartyAdditionFailure.None:
                    ClassStatistics.Recalculate(character);
                    end.party.Add(character);
                    end.current = end.party.Count - 1;
                    return null;
                case PartyAdditionFailure.RangerLimit:
                    return PartyAdditionRules.TooManyRangersText;
                case PartyAdditionFailure.PaladinWithEvil:
                    return PartyAdditionRules.PaladinWithEvilText;
                case PartyAdditionFailure.EvilWithPaladin:
                    return PartyAdditionRules.NoEvilText(
                        end.party.First(member => member.Level(CharacterClass.Paladin) > 0).Name);
                default:
                    return null;
            }
        }

        private static PartyCandidate Candidate(PoolCharacter character) => new(
            character.Name, character.RandomTag, 0, (sbyte)character.Alignment,
            character.Level(CharacterClass.Paladin) > 0, character.Level(CharacterClass.Ranger) > 0);

        public bool PartyFull => end.party.Count >= MaximumPlayers;

        public IReadOnlyList<char> ExistingSlots => [];

        public bool HasQuickSave => false;

        public string? Load(char? slot) => "Not ported yet.";

        public string? Save(char slot) => "Not ported yet.";

        public void Begin() => end.Begun = true;

        public void Exit() => end.Exited = true;

        public bool MouseOn => false;

        public void SwitchMouse(bool on)
        {
        }

        private static bool Same(PoolCharacter one, PoolCharacter other) =>
            one.Name == other.Name && one.RandomTag == other.RandomTag;
    }

    private sealed class ViewHost(PoolOfRadianceFrontEnd end) : ICharacterViewHost
    {
        private PoolCharacter Member => end.party[end.current];

        public IReadOnlyList<IPartyMember> Party => end.party;

        public int CurrentIndex => end.current;

        public InterfaceState Interface => InterfaceState.MainMenu;

        public byte TextDelay => (byte)(MessageMilliseconds / 100);

        public ViewCharacterOffer Offer => new(
            HasItems: false, HasSpells: false, HasMoney: Member.Coins.Any(amount => amount > 0),
            MayTrade: end.party.Count > 1, InVault: false,
            // Unimplemented: Cure Disease, which waits for the game's diseases.
            CanHeal: PaladinRules.CanLayOnHands(
                Member.Classes == ClassCombination.Paladin, CreatureStatus.Okay, false, Member.LayOnHandsWait > 0),
            CanCure: false);

        public void DrawSheet(IndexedCanvas canvas) => end.DrawSheet(canvas);

        public void DrawMoney(IndexedCanvas canvas) =>
            end.sheet.PrintMoney(canvas, PoolOfRadianceSheet.Contents(Member));

        public IReadOnlyList<SheetMoney> Coins =>
            [.. PoolOfRadianceSheet.Contents(Member).Money.Where(coin => coin.Amount > 0)];

        public void DropCoins(int coin, ushort amount)
        {
            var kind = Kind(coin);
            Member.Coins[kind] -= Math.Min(amount, Member.Coins[kind]);
        }

        // Unimplemented: the weight a character can carry.
        public bool TradeCoins(int coin, int member, ushort amount)
        {
            var kind = Kind(coin);
            var moved = Math.Min(amount, Member.Coins[kind]);
            if (end.party[member].Coins[kind] + moved > ushort.MaxValue)
            {
                return false;
            }
            Member.Coins[kind] -= moved;
            end.party[member].Coins[kind] += moved;
            return true;
        }

        public int TradeTarget { get; set; }

        public void ShowTarget(IndexedCanvas canvas, int member) =>
            end.roster.DisplayParty(canvas, end.party, member, InterfaceState.MainMenu, false);

        // The Krynn games' Lay on Hands (PaladinRules): twice the paladin's level, once a day.
        public string LayOnHands(int member)
        {
            var target = end.party[member];
            var healed = target.CurrentHitPoints < target.MaximumHitPoints;
            if (healed)
            {
                target.CurrentHitPoints = (byte)Math.Min(
                    target.MaximumHitPoints,
                    target.CurrentHitPoints + PaladinRules.LayOnHandsHitPoints(Member.Level(CharacterClass.Paladin)));
            }
            Member.LayOnHandsWait = PaladinRules.LaidOnHandsMinutes;
            return target.Name + (healed ? " feels better" : " is unaffected");
        }

        // The place among the coins the member holds, as Coins lists them.
        private int Kind(int coin) =>
            Enumerable.Range(0, Member.Coins.Length).Where(kind => Member.Coins[kind] > 0).ElementAt(coin);
    }
}
