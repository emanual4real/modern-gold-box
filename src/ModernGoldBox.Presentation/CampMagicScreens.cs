using ModernGoldBox.Presentation.Menus;

namespace ModernGoldBox.Presentation;

/// <summary>What the shared Magic screens need from a game's camp.</summary>
public interface ICampMagicHost
{
    /// <summary>True when there is a member for the menus to act on.</summary>
    bool HasMember { get; }

    /// <summary>The screen Cast opens.</summary>
    CastScreen CastScreen { get; }

    /// <summary>What a new Memorize or Scribe screen reads.</summary>
    ISpellPreparationHost NewPreparation();

    /// <summary>The frame Display's list is shown in.</summary>
    void DrawDisplayFrame(IndexedCanvas canvas);

    /// <summary>The spell effects on each member, as Display lists them.</summary>
    IReadOnlyList<(string Text, bool Heading)> EffectRows { get; }
}

/// <summary>Where the camp goes after the Magic screens took an answer.</summary>
public enum CampMagicResult
{
    /// <summary>The Magic menu or one of its screens is still up.</summary>
    Stay,

    /// <summary>Exit or Escape: back to the camp menu.</summary>
    Exit,

    /// <summary>Rest: the host runs its rest screen, then calls <see cref="CampMagicScreens.Open"/>.</summary>
    Rest,
}

/// <summary>
/// The camp's Magic menu and the screens under it (camp.pas:CampMagicMenu, DKK 671-697, CoK 709-731): Cast, Memorize, Scribe and
/// Display, each coming back to the menu. The host feeds it keys, clicks and time, and draws the interface when
/// <see cref="RedrawRequested"/> asks, then calls <see cref="InterfaceRedrawn"/>.
/// </summary>
public sealed class CampMagicScreens(
    CanvasText text, HorizontalMenuView menu, PartyRosterPanel panel, ICampPartyState state, ICampMagicHost host)
{
    private enum Screen
    {
        Menu,
        Cast,
        Preparation,
        Display,

        /// <summary>A screen ended over the interface; the menu follows the host's redraw.</summary>
        Redraw,
    }

    private readonly CampMagicMenu magic = new(menu, panel, state);
    private readonly MenuClickContext listClick = new() { Interface = InterfaceState.Camping };
    private VerticalMenuView? list;
    private SpellPreparationScreen? preparation;
    private Screen screen;

    private VerticalMenuView List => list ??= new VerticalMenuView(text, menu, listClick);

    /// <summary>True while the Magic menu itself is up, over the camp's party list.</summary>
    public bool OnMenu => screen == Screen.Menu;

    /// <summary>The Cast screen, the Memorize or Scribe screen, the effect list, or the menu itself.</summary>
    public CampShown Shown => screen switch
    {
        Screen.Cast => CampShown.Cast,
        Screen.Preparation => CampShown.Preparation,
        Screen.Display => CampShown.Display,
        Screen.Redraw => CampShown.Redraw,
        _ => CampShown.Magic,
    };

    /// <summary>The Memorize or Scribe screen while it is up.</summary>
    public SpellPreparationScreen? Preparation => preparation;

    /// <summary>True when the interface is to be drawn again (CharHlp.DisplayNoncombatInterface).</summary>
    public bool RedrawRequested { get; private set; }

    /// <summary>Enters from the camp menu: the first word is selected.</summary>
    public void Begin(IndexedCanvas canvas)
    {
        screen = Screen.Menu;
        RedrawRequested = false;
        magic.Begin(canvas);
    }

    /// <summary>The menu again, on the word last chosen.</summary>
    public void Open(IndexedCanvas canvas)
    {
        screen = Screen.Menu;
        RedrawRequested = false;
        magic.Open(canvas);
    }

    public CampMagicResult PressKey(IndexedCanvas canvas, char key, bool extended)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        switch (screen)
        {
            case Screen.Menu:
                return menu.PressKey(canvas, key, extended) is { } answer
                    ? Answer(canvas, answer, menu.Menu.ExtendedKey)
                    : CampMagicResult.Stay;
            case Screen.Cast:
                host.CastScreen.PressKey(canvas, key, extended);
                CastAnswered(canvas);
                break;
            case Screen.Preparation:
                preparation!.PressKey(canvas, key, extended);
                PreparationAnswered(canvas);
                break;
            case Screen.Display:
                if (List.PressKey(canvas, key, extended) is not null)
                {
                    RequestRedraw();
                }
                break;
        }
        return CampMagicResult.Stay;
    }

    /// <summary>A click at a character cell; on the menu, a click on the party list picks that member.</summary>
    public CampMagicResult PressClick(IndexedCanvas canvas, int column, int row, MenuClickContext context)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        ArgumentNullException.ThrowIfNull(context);
        switch (screen)
        {
            case Screen.Menu:
                // menucore.pas:HandlePartyClick: the party list's rows start at 4.
                context.PartyCount = state.Party.Count;
                context.CurrentIndex = state.CurrentIndex;
                context.PartyPanel = (17, 38, 4, 3 + state.Party.Count);
                if (menu.PressClick(canvas, column, row, context) is not { } click)
                {
                    break;
                }
                if (click.PartyIndex is { } member)
                {
                    panel.DisplayRoster(canvas, state.Party, state.CurrentIndex, false, state.Interface, false);
                    state.SelectMember(member);
                    panel.DisplayRoster(canvas, state.Party, state.CurrentIndex, true, state.Interface, false);
                    magic.Open(canvas);
                    break;
                }
                return Answer(canvas, click.Value, click.Extended);
            case Screen.Cast:
                host.CastScreen.PressClick(canvas, column, row);
                CastAnswered(canvas);
                break;
            case Screen.Preparation:
                preparation!.PressClick(canvas, column, row);
                PreparationAnswered(canvas);
                break;
            case Screen.Display:
                if (List.PressClick(canvas, column, row, context) is not null)
                {
                    RequestRedraw();
                }
                break;
        }
        return CampMagicResult.Stay;
    }

    /// <summary>Time passes: a message's pause runs out.</summary>
    public void Advance(IndexedCanvas canvas, double elapsedMilliseconds)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        if (screen == Screen.Cast && !RedrawRequested)
        {
            host.CastScreen.Advance(canvas, elapsedMilliseconds);
            CastAnswered(canvas);
        }
        else if (screen == Screen.Preparation)
        {
            preparation!.Advance(canvas, elapsedMilliseconds);
            PreparationAnswered(canvas);
        }
    }

    /// <summary>The host has drawn the interface after <see cref="RedrawRequested"/>.</summary>
    public void InterfaceRedrawn(IndexedCanvas canvas)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        RedrawRequested = false;
        if (screen == Screen.Cast)
        {
            host.CastScreen.InterfaceRedrawn(canvas);
            CastAnswered(canvas);
        }
        else if (screen == Screen.Redraw)
        {
            Open(canvas);
        }
    }

    private CampMagicResult Answer(IndexedCanvas canvas, byte answer, bool extended)
    {
        switch (magic.Answer(canvas, answer, extended))
        {
            case CampMagicChoice.Cast:
                // camp.pas:271-299 NoncombatCastMenu.
                if (!host.HasMember)
                {
                    magic.Open(canvas);
                    break;
                }
                screen = Screen.Cast;
                host.CastScreen.Open(canvas);
                CastAnswered(canvas);
                break;
            case CampMagicChoice.Memorize:
                StartPreparation(canvas, false);
                break;
            case CampMagicChoice.Scribe:
                StartPreparation(canvas, true);
                break;
            case CampMagicChoice.Display:
                // camp.pas:572-667 CampDisplayMenu: any end of the list draws the interface again.
                host.DrawDisplayFrame(canvas);
                screen = Screen.Display;
                if (EffectListScreen.Open(List, menu.Menu, canvas, host.EffectRows) is not null)
                {
                    RequestRedraw();
                }
                break;
            case CampMagicChoice.Rest:
                return CampMagicResult.Rest;
            case CampMagicChoice.Exit:
                return CampMagicResult.Exit;
        }
        return CampMagicResult.Stay;
    }

    // camp.pas:435 and 500: with no member there is nothing to do.
    private void StartPreparation(IndexedCanvas canvas, bool scribe)
    {
        if (!host.HasMember)
        {
            magic.Open(canvas);
            return;
        }
        preparation = new SpellPreparationScreen(text, panel, host.NewPreparation());
        screen = Screen.Preparation;
        if (scribe)
        {
            preparation.OpenScribe(canvas);
        }
        else
        {
            preparation.OpenMemorize(canvas);
        }
        PreparationAnswered(canvas);
    }

    private void CastAnswered(IndexedCanvas canvas)
    {
        var cast = host.CastScreen;
        if (cast.WantsInterface)
        {
            RedrawRequested = true;
        }
        else if (!cast.IsOpen)
        {
            if (cast.NeedsRedraw)
            {
                RequestRedraw();
            }
            else
            {
                Open(canvas);
            }
        }
    }

    private void PreparationAnswered(IndexedCanvas canvas)
    {
        if (preparation is not { IsOpen: false } closed)
        {
            return;
        }
        preparation = null;
        if (closed.NeedsRedraw)
        {
            RequestRedraw();
        }
        else
        {
            Open(canvas);
        }
    }

    private void RequestRedraw()
    {
        screen = Screen.Redraw;
        RedrawRequested = true;
    }
}
