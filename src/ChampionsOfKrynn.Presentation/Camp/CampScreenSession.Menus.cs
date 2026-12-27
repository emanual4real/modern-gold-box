using ChampionsOfKrynn.Core.Camp;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Camp;

// The camp session as the host of the shared camp screens (CampScreens).
// DECIDED (user, 2026-12-24): DKK's menus for both games (compare/camp.md CA-8, CA-10, CA-11): no Pics toggle, DKK's wording, the
// mouse works. CoK camp.pas:916-960 has Pics and animation choices.
public sealed partial class CampScreenSession
{
    private const byte Left = 75;
    private const byte Right = 77;

    private CampScreens? screens;
    private HorizontalMenuView? menuView;
    private CastScreen? menuCast;
    private IndexedCanvas? canvas;
    // The menu to draw when the camp screens are next up; the canvas may still hold another screen until then.
    private Action<CampScreens, IndexedCanvas>? pendingMenu;
    // The save's questions only use row 24, so the message window still holds what the camp menu had there.
    private bool keepMessageWindow;

    /// <summary>Puts up the camp menu on <paramref name="target"/>; the camp itself needs this before it takes keys.</summary>
    public void AttachScreens(CanvasText text, IndexedCanvas target)
    {
        ArgumentNullException.ThrowIfNull(text);
        canvas = target ?? throw new ArgumentNullException(nameof(target));
        var panel = new PartyRosterPanel(text);
        menuView = new HorizontalMenuView(text, new HorizontalMenu());
        menuCast = new CastScreen(text, panel, CastScreenHost);
        screens = new CampScreens(text, menuView, panel, new CampAlterState(Session), new ScreensHost(this));
        pendingMenu = (menus, on) => menus.Begin(on);
        Refresh();
    }

    /// <summary>Which shared screen is up, or null when the camp screens are not.</summary>
    public CampShown? MenuShown => Mode == CampScreenMode.Menus ? screens?.Shown : null;

    /// <summary>The camp's Cast screen, while <see cref="MenuShown"/> is Cast.</summary>
    public CastScreen? MenuCastScreen => menuCast;

    /// <summary>The camp's Rest and Fix screen, while <see cref="MenuShown"/> is Rest.</summary>
    public RestScreen? RestScreen => screens?.Rest;

    /// <summary>The Memorize or Scribe screen, while <see cref="MenuShown"/> is Preparation.</summary>
    public SpellPreparationScreen? PreparationScreen => screens?.Preparation;

    /// <summary>
    /// The camp menu's highlight as the camp is left (camp.pas:1158-1160), which the map menu starts on next; null when the camp
    /// did not end on that menu.
    /// </summary>
    public int? CommandHighlight => MapCommand is null && MenuShown == CampShown.Commands ? (int?)screens!.CommandWord : null;

    /// <summary>Draws the menu waiting to be shown, once the screen before it is gone.</summary>
    public void Refresh()
    {
        if (Mode != CampScreenMode.Menus || screens is null || pendingMenu is not { } open)
        {
            return;
        }
        pendingMenu = null;
        CanvasText.ClearRect(canvas!, 1, 1, 38, keepMessageWindow ? 16 : 22);
        CanvasText.ClearRect(canvas!, 0, 24, 39, 24);
        keepMessageWindow = false;
        open(screens, canvas!);
    }

    public void PressKey(char key, bool extended) =>
        Input(menus => menus.PressKey(canvas!, key, extended), extended && key is (char)Left or (char)Right);

    /// <summary>A click at a character cell.</summary>
    public void PressClick(int column, int row) =>
        Input(menus => menus.PressClick(
            canvas!, column, row, new MenuClickContext { Interface = InterfaceState.Camping }), false);

    /// <summary>Time passes on the camp screens: a message's pause, or a rest.</summary>
    public void Advance(double elapsedMilliseconds)
    {
        Refresh();
        if (Mode == CampScreenMode.Menus && screens is not null)
        {
            Apply(screens.Advance(canvas!, elapsedMilliseconds));
        }
    }

    private void Input(Func<CampScreens, CampScreenResult> send, bool insideMenu)
    {
        Refresh();
        if (Mode != CampScreenMode.Menus || screens is null)
        {
            return;
        }
        var answers = menuView!.Answers;
        var result = send(screens);
        // A menu that answered is called again, which restarts the picture's frame timer; left and right stay inside the call.
        if (menuView.Answers != answers && !insideMenu)
        {
            RestartPictureTimer();
        }
        Apply(result);
    }

    private void Apply(CampScreenResult result)
    {
        switch (result)
        {
            case CampScreenResult.Save:
                BeginSave();
                break;
            case CampScreenResult.SaveSlot:
                TrySave(screens!.SaveSlot, overwrite: true);
                return;
            case CampScreenResult.View:
                BeginView();
                break;
            case CampScreenResult.Icon:
                BeginAlterIcon();
                break;
            case CampScreenResult.Exit:
                Session.Exit();
                return;
            case CampScreenResult.Quit:
                QuitFromDrop();
                return;
            case CampScreenResult.Interrupted:
                // The rest's host has left the camp.
                return;
        }
        Settle();
    }

    // The interface is drawn every frame, so a screen that waits for it goes on at once.
    private void Settle()
    {
        while (Mode == CampScreenMode.Menus && screens!.RedrawRequested)
        {
            if (screens.Shown != CampShown.Cast)
            {
                CanvasText.ClearRect(canvas!, 1, 1, 38, 22);
            }
            screens.InterfaceRedrawn(canvas!);
        }
        if (MenuShown != CampShown.Preparation)
        {
            ListFrame = SpellListFrame.None;
        }
    }

    private void ShowCampMenu(bool keepMessage = false)
    {
        keepMessageWindow = keepMessage;
        Mode = CampScreenMode.Menus;
        pendingMenu = (menus, on) => menus.Open(on);
        RestartPictureTimer();
    }

    private void ShowAlterMenu()
    {
        Mode = CampScreenMode.Menus;
        pendingMenu = (menus, on) => menus.OpenAlter(on);
        RestartPictureTimer();
    }

    private sealed class ScreensHost(CampScreenSession owner) : ICampScreensHost
    {
        public IRestScreenHost RestHost => owner.RestScreenHost;

        // CoK's rest host reads the session itself.
        public void PrepareRest()
        {
        }

        public bool HasMember => owner.Session.Party.Current is not null;

        public CastScreen CastScreen
        {
            get
            {
                // An item's cast before it leaves its own kind behind.
                owner.CastKind = CampCastKind.Memory;
                return owner.menuCast!;
            }
        }

        public ISpellPreparationHost NewPreparation() => owner.SpellPreparation;

        // The frame's border is the text grid's; the list's inside starts blank.
        public void DrawDisplayFrame(IndexedCanvas canvas) => CanvasText.ClearRect(canvas, 1, 1, 38, 22);

        public IReadOnlyList<(string Text, bool Heading)> EffectRows => owner.DisplayRows;
    }
}
