using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Presentation.MainMenu;

namespace ChampionsOfKrynn.Presentation.Exploration;

/// <summary>One key's outcome in <see cref="LockedDoorMenuSession"/>.</summary>
/// <param name="Ended">True when MenuHorizontal returned.</param>
/// <param name="Action">
/// The door action the choice runs (explore.pas, lines 495-499 and
/// 516-520); null for Exit, Escape, Space or any other answer.
/// </param>
public readonly record struct LockedDoorMenuResult(
    bool Ended,
    DoorAction? Action = null);

/// <summary>
/// The locked-door menu of explore.pas:ResolveMovement (lines 480-521):
/// <c>MenuHorizontal('Locked. ', menuText, LightMagenta, LightGreen,
/// White, False, False, extendedKey)</c>, with menuText from
/// <see cref="LockedDoorPolicy.MenuText"/>.
/// </summary>
/// <remarks>
/// The highlight is the shared GDVars.horizontalChoice. The host shows
/// the menu only when more than Exit is offered (lines 491-492, 512-513)
/// and carries out the action; the session only reads the keys.
/// </remarks>
public sealed class LockedDoorMenuSession
{
    /// <summary>The query drawn before the options, in LightMagenta.</summary>
    public const string QueryText = "Locked. ";

    private readonly SharedHorizontalChoice highlight;
    private HorizontalMenuSession? menu;

    public LockedDoorMenuSession(SharedHorizontalChoice highlight)
    {
        this.highlight = highlight ??
            throw new ArgumentNullException(nameof(highlight));
    }

    /// <summary>True from <see cref="Begin"/> until a key ends the menu.</summary>
    public bool IsActive => menu is not null;

    /// <summary>
    /// The barrier type the menu was built for: 2 (locked) or 3 (held).
    /// </summary>
    public byte BarrierType { get; private set; }

    /// <summary>
    /// The menu on row 24, after <see cref="QueryText"/>, with its
    /// highlight from the shared choice (menucore.pas, lines 209-210); null
    /// when the menu is not up.
    /// </summary>
    public HorizontalMenuSession? CurrentMenu
    {
        get
        {
            if (menu is null)
            {
                return null;
            }
            menu.Select(highlight.ClampTo(menu.Options.Count));
            return menu;
        }
    }

    /// <summary>
    /// Builds the menu for <paramref name="options"/>. Returns false, and
    /// shows nothing, when only Exit is left: the source then calls
    /// ChangeBarrierImpassable (lines 491-492, 512-513), which returns at
    /// once (lines 53-66).
    /// </summary>
    public bool Begin(DoorOptions options, byte barrierType)
    {
        var text = LockedDoorPolicy.MenuText(options);
        if (text == LockedDoorPolicy.ExitOnlyMenuText)
        {
            menu = null;
            return false;
        }
        BarrierType = barrierType;
        menu = new HorizontalMenuSession(text);
        return true;
    }

    /// <summary>
    /// Applies one key with <c>reinterpret = False</c>: Left/Right and
    /// '4'/'6' move the highlight, a hotkey on the menu or Enter chooses,
    /// Space and Escape end with no action, other letters and digits are
    /// ignored, and every other extended key ends the menu with no action
    /// (menucore.pas, lines 247-421).
    /// </summary>
    public LockedDoorMenuResult HandleKey(MenuKey key)
    {
        if (CurrentMenu is not { } current)
        {
            throw new InvalidOperationException(
                "The locked-door menu is not up; call Begin first.");
        }
        var answer = MenuHorizontalInput.Route(
            current,
            key,
            reinterpret: false);
        highlight.Value = current.Selection;
        if (answer is not { } chosen)
        {
            return new(false);
        }
        menu = null;
        // SOURCE DEFECT: explore.pas, lines 495-499 and 516-520 test the
        // choice without extendedKey, and MenuHorizontal returns an
        // extended key's scan code as the choice (menucore.pas, line 265),
        // so Down (80, 'P') and F8 (66, 'B') run Pick and Bash.
        // PORT DEFECT: (user override, explore.pas, lines 495-499 and
        // 516-520) an extended key runs no door action; it ends the menu
        // as Exit does.
        var action = key.Extended ? null : chosen.Choice switch
        {
            'B' => DoorAction.Bash,
            'P' => DoorAction.Pick,
            'K' => DoorAction.Knock,
            _ => (DoorAction?)null,
        };
        return new(true, action);
    }
}
