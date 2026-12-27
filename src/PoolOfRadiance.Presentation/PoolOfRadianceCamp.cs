using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;
using PoolOfRadiance.Core.Characters;

namespace PoolOfRadiance.Presentation;

/// <summary>What the camp draws of the area behind it.</summary>
public interface IPoolCampView
{
    /// <summary>The windows, the view, the party list and the location line.</summary>
    void DrawCamp(IndexedCanvas canvas, int current);

    void DrawLocation(IndexedCanvas canvas);
}

/// <summary>
/// The camp (OVL15.PAS:MakeCamp), on the shared <see cref="CampScreens"/>.
/// </summary>
// DECIDED (user, 2026-12-27): the Krynn games' camp menu. OVL15.PAS:857-900 has no Fix, its Alter menu has Pics
// (lines 809-855, the monster pictures and portraits switches) and no difficulty Level.
// Unimplemented: the camp picture, the Magic menu's Cast, Memorize, Scribe and Display, Fix, and Alter's Icon.
public sealed partial class PoolOfRadianceFrontEnd
{
    private const string NotPorted = "Not ported yet.";

    private readonly RestTime restTime = new();
    private readonly RestProgress restProgress = new();
    private PoolRestingParty? resting;
    private CampScreens? camp;
    private IPoolCampView? campView;

    /// <summary>The difficulty, 1 (Novice) to 5 (Champion).</summary>
    // DECIDED (user, 2026-12-27): a port addition from DKK (gameinit.pas:130 starts at 3).
    // Unimplemented: its effect on fights (phase 4).
    public byte Difficulty { get; private set; } = 3;

    /// <summary>The game speed, 0 (fastest) to 9 (slowest); a new game starts at 1 (OVL11.PAS:111).</summary>
    public byte GameSpeed { get; private set; } = 1;

    /// <summary>The party is in camp.</summary>
    public bool Camping => camp is not null;

    // RES06.PAS:550, DelayByGameSpeed waits 225 milliseconds for each step of speed; the shared screens count tenths.
    private byte TextDelay => (byte)(((GameSpeed * 225) + 50) / 100);

    /// <summary>The party makes camp.</summary>
    public void Encamp(IndexedCanvas canvas, IPoolCampView view)
    {
        campView = view;
        resting ??= new PoolRestingParty(party, restTime, () => exploration.Clock);
        resting.Camp();
        camp = new CampScreens(text, new HorizontalMenuView(text, new HorizontalMenu()), roster, new CampState(this), new CampHost(this));
        current = Math.Clamp(current, 0, party.Count - 1);
        campView.DrawCamp(canvas, current);
        camp.Begin(canvas);
        Pump(canvas);
    }

    private void CampKey(IndexedCanvas canvas, char key, bool extended) =>
        Outcome(canvas, camp!.PressKey(canvas, key, extended));

    private void Outcome(IndexedCanvas canvas, CampScreenResult result)
    {
        switch (result)
        {
            case CampScreenResult.Save:
                camp!.OpenSaveSlots(canvas);
                break;
            case CampScreenResult.SaveSlot:
                var failure = SaveGame(camp!.SaveSlot);
                if (failure is not null)
                {
                    CanvasText.ClearRect(canvas, 1, 17, 38, 22);
                    text.DisplayString(canvas, 1, 18, 10, 0, failure);
                }
                camp.OpenQuit(canvas);
                break;
            case CampScreenResult.View:
                view = new CharacterViewScreen(text, new ViewHost(this));
                view.Open(canvas);
                break;
            case CampScreenResult.Icon:
                camp!.OpenAlter(canvas);
                break;
            case CampScreenResult.Exit or CampScreenResult.Interrupted:
                // OVL15.PAS:MakeCamp, leaving: the message and prompt lines are cleared by the area screen.
                camp = null;
                break;
            case CampScreenResult.Quit:
                Exited = true;
                break;
        }
    }

    private string? SaveGame(char slot)
    {
        try
        {
            saves.Save(slot, new(
                exploration.Column, exploration.Row, exploration.Facing, exploration.Searching,
                exploration.Clock.Snapshot(), party, Difficulty, GameSpeed));
            return null;
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            return "Could not save";
        }
    }

    private sealed class CampState(PoolOfRadianceFrontEnd end) : ICampPartyState
    {
        public IReadOnlyList<IPartyMember> Party => end.party;

        public int CurrentIndex => end.current;

        public InterfaceState Interface => InterfaceState.Camping;

        // DECIDED (user, 2026-12-27): as in DKK, Up and Down choose a member and another key does nothing.
        // OVL19.PAS:1172-1204, UpdateSelectedCharacter, takes Home ('G') for the member before and End ('O') for the one
        // after, and any other key chooses the first.
        public void SelectAdjacent(byte key) => end.current = PartyOrder.Adjacent(end.party.Count, end.current, key);

        public void SelectMember(int index) => end.current = index;

        // OVL15.PAS:642-700.
        public void MoveCurrent(bool up) => end.current = up
            ? PartyOrder.MoveUp(end.party, end.current)
            : PartyOrder.MoveDown(end.party, end.current);

        public void RemoveCurrent() => end.RemoveMember();

        public byte Difficulty { get => end.Difficulty; set => end.Difficulty = value; }

        public byte TextDelay
        {
            get => end.GameSpeed;
            set => end.GameSpeed = value;
        }
    }

    private sealed class CampHost(PoolOfRadianceFrontEnd end) : ICampScreensHost, IRestScreenHost, ICastScreenHost
    {
        private CastScreen? cast;

        public IRestScreenHost RestHost => this;

        public void PrepareRest()
        {
        }

        public bool HasMember => end.current >= 0;

        public CastScreen CastScreen => cast ??= new CastScreen(end.text, end.roster, this);

        public ISpellPreparationHost NewPreparation() => new NoPreparation(end);

        public void DrawDisplayFrame(IndexedCanvas canvas) =>
            PoolOfRadianceFrame.Window(canvas, end.graphics, 1, 1, 38, 22);

        public IReadOnlyList<(string Text, bool Heading)> EffectRows => [(NotPorted, false)];

        public ICampRestTime Time => end.restTime;

        public byte TextDelay => end.TextDelay;

        public bool Remaining => !end.restTime.IsZero;

        // Unimplemented: the time the party's memorizing and scribing need (OVL15.PAS:106, StudyRestMinutes).
        public void BeginPreparationRest()
        {
            end.restTime.Clear();
            end.restProgress.Begin();
        }

        public bool BeginFix() => false;

        public void BeginFixRest()
        {
        }

        public IReadOnlyList<RestNotice> Step(out bool interrupted)
        {
            end.resting!.Notices.Clear();
            interrupted = end.restProgress.Step(end.resting, interactive: true);
            return [.. end.resting.Notices];
        }

        public IReadOnlyList<RestNotice> FinishHealingRest() => [];

        public IReadOnlyList<RestNotice> FinishCureRest() => [];

        // OVL15.PAS:314-330, RestParty: the rest time is cleared.
        public void End(bool fix, bool interrupted) => end.restTime.Clear();

        public void DrawParty(IndexedCanvas canvas) =>
            end.roster.DisplayParty(canvas, end.party, end.current, InterfaceState.Camping, false);

        public void DrawPositionAndTime(IndexedCanvas canvas) => end.campView!.DrawLocation(canvas);

        public void PlaySound(ushort command)
        {
        }

        public IReadOnlyList<IPartyMember> Party => end.party;

        public int CasterIndex => end.current;

        public InterfaceState Interface => InterfaceState.Camping;

        public string? Refusal() => NotPorted;

        public IReadOnlyList<VerticalMenuRow>? List() => null;

        public void DrawListFrame(IndexedCanvas canvas) => DrawDisplayFrame(canvas);

        public ICastSpell Pick(int entry) => throw new InvalidOperationException("There is no spell list.");

        public void ShowTarget(IndexedCanvas canvas, int member)
        {
        }
    }

    private sealed class NoPreparation(PoolOfRadianceFrontEnd end) : ISpellPreparationHost
    {
        public IPartyMember Member => end.party[end.current];

        public byte TextDelay => end.TextDelay;

        public string? MemorizeRefusal() => NotPorted;

        public string? ScribeRefusal() => NotPorted;

        public IReadOnlyList<VerticalMenuRow>? List(SpellPreparationList list) => null;

        public bool DrawSlots(IndexedCanvas canvas, CanvasText text) => false;

        public void DrawListFrame(IndexedCanvas canvas, bool memorize)
        {
        }

        public bool? Memorize(int entry) => null;

        public string? Scribe(int entry) => NotPorted;

        public void ResetMemorize()
        {
        }

        public void ResetScribe()
        {
        }
    }
}
