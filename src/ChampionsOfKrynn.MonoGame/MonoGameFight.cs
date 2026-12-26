using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Items;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.Combat;
using ChampionsOfKrynn.Presentation.Frames;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.MonoGame;

/// <summary>
/// The window's side of a fight on the shared screens (<see cref="ChampionsFightScreen"/>): the canvases it is drawn on, the keys and
/// the mouse, and the character sheet and item list of the creature whose turn it is (combat.pas:ManualControl, View and Use).
/// </summary>
// Unimplemented: a reflected spell is not shown over the reflecting creature (ChampionsFight.Reflections).
internal sealed class MonoGameFight(DaxPicture? borderSymbols) : IDisposable
{
    private readonly ChampionsFrames frames = new(borderSymbols);
    private readonly CanvasLayer layer = new();

    // The sheet's frame is under it; the sheet and its menus are drawn here and let the frame show through.
    private readonly CanvasLayer viewLayer = new();
    private readonly CanvasLayer frameLayer = new();
    private readonly InputEdgeTracker<Keys> input = new();
    private readonly ScreenPointerMapper pointerMapper = new();
    private ButtonState previousLeft;
    private ButtonState previousRight;
    private ChampionsFightScreen? screen;
    private ChampionsEncounterFight? encounter;
    private CanvasText? text;
    private Party? party;
    private BaseItemCatalog? baseItems;
    private CharacterViewSession? view;
    private CharacterViewCanvas? viewCanvas;
    private bool viewShowsItems;
    private Item? picked;
    private Action<ushort>? soundCommand;
    private bool demo;
    private bool antiMagic;
    private byte textDelay;

    public bool Started => screen is not null;

    public bool ReturnRequested => screen?.Finished == true;

    /// <summary>A testing aid, not source behavior: the fight's timers run this many times slower.</summary>
    public double PresentationSlowdown { get; init; } = 1;

    public CombatEncounterResult Result => Session.Result;

    public IReadOnlyList<CombatantState> Combatants => Session.Creatures;

    public byte GameDelay => Started ? textDelay : throw new InvalidOperationException("Combat has not started.");

    public bool SessionAttackedAlly => Session.Fight.State.AttackedAlly;

    private Core.Combat.Shared.ChampionsFightSession Session =>
        encounter?.Session ?? throw new InvalidOperationException("Combat has not started.");

    public void SetSoundCommand(Action<ushort>? command) => soundCommand = command;

    /// <summary>combatst.pas CombatStart, then the fight's screen.</summary>
    public void Start(
        ChampionsEncounterSetup setup,
        ChampionsCombatPictures pictures,
        CanvasText canvasText,
        KeyboardState keyboard,
        byte gameDelay,
        bool developerUnlocked,
        (int First, int Second, int Third) topJunctions,
        Func<(int First, int Second, int Third)> advanceTopJunctions)
    {
        Reset();
        text = canvasText;
        party = setup.Party;
        baseItems = setup.BaseItems;
        demo = setup.DemoMode;
        antiMagic = setup.AntiMagic;
        textDelay = gameDelay > 9 ? (byte)9 : gameDelay;
        frames.Junctions = topJunctions;
        encounter = ChampionsEncounter.Create(setup);
        var monsterPictures = encounter.MonsterPictures;
        screen = new ChampionsFightScreen(
            encounter.Session,
            new ChampionsFightScreenSetup
            {
                Pictures = pictures,
                Wilderness = setup.Overland,
                MonsterPicture = creature => monsterPictures.TryGetValue(creature.Character.Identity.Id, out var picture)
                    ? picture
                    : creature.Character.Identity.CreatureId,
                DrawCombatFrame = frames.DrawCombatFrame,
                DrawListFrame = frames.DrawTitleInset,
                DrawWindow = frames.DrawTitleInset,
                BaseItems = setup.BaseItems,
                TextDelay = textDelay,
                Sound = id => soundCommand?.Invoke(id),
            },
            layer.Canvas,
            canvasText,
            new PartyRosterPanel(canvasText));
        var control = screen.Control;
        control.DeveloperUnlocked = developerUnlocked;
        control.ViewSheet = (creature, mayUse, use) => Sheet(creature, mayUse, use, itemsOnly: false);
        control.PickItem = (creature, mayUse, use) => Sheet(creature, mayUse, use, itemsOnly: true);
        var delayChanged = control.TextDelayChanged;
        control.TextDelayChanged = delay =>
        {
            textDelay = delay;
            delayChanged?.Invoke(delay);
        };
        encounter.Session.Services.HourCarried = () => frames.Junctions = advanceTopJunctions();
        if (demo)
        {
            // The demo is played by the computer, and asks nothing.
            encounter.Session.Services.ManualTurn = null;
            encounter.Session.Services.ContinueBattle = null;
        }

        // combatst.pas:831: the opening line stays on row 24 under the combat screen.
        canvasText.DisplayString(layer.Canvas, 0, 24, CombatOpeningLine.Color, 0, CombatOpeningLine.Text);
        input.Reset(keyboard.GetPressedKeys());
        previousLeft = previousRight = ButtonState.Pressed;
    }

    public void Reset()
    {
        screen?.Dispose();
        screen = null;
        encounter = null;
        view = null;
        viewCanvas = null;
        picked = null;
        input.Reset([]);
    }

    public void OnTextInput(object? sender, TextInputEventArgs args)
    {
        if (view?.AcceptsTextInput == true)
        {
            Handle(view.Type(args.Character));
        }
    }

    public void Update(GameTime gameTime, KeyboardState keyboard, MouseState mouse, (int X, int Y, int Width, int Height) frame)
    {
        if (screen is null)
        {
            return;
        }

        input.Update(keyboard.GetPressedKeys());
        var left = mouse.LeftButton == ButtonState.Pressed && previousLeft == ButtonState.Released;
        var right = mouse.RightButton == ButtonState.Pressed && previousRight == ButtonState.Released;
        previousLeft = mouse.LeftButton;
        previousRight = mouse.RightButton;
        if (view is not null)
        {
            UpdateView(mouse, frame, right);
        }
        else if (!demo)
        {
            if (FightKey(keyboard) is var (key, extended))
            {
                screen.PressKey(key, extended);
            }
            else if (right)
            {
                // gameio.pas:TranslateMouse: the right button is Escape.
                screen.PressKey((char)27, false);
            }
            else if (left && pointerMapper.TryMap(mouse.X, mouse.Y, frame.X, frame.Y, frame.Width, frame.Height, out var column, out var row))
            {
                screen.PressClick(column, row);
            }
        }

        // The sheet waits inside the player's turn, so the fight stands still while it is up.
        if (view is null)
        {
            screen.Advance(gameTime.ElapsedGameTime.TotalMilliseconds / PresentationSlowdown);
        }
    }

    /// <summary>Draws the fight over the text grid.</summary>
    public void Draw(GraphicsDevice device, SpriteBatch spriteBatch)
    {
        if (screen is null)
        {
            return;
        }

        if (view is null)
        {
            layer.DrawRegion(device, spriteBatch, 0, 0, layer.Canvas.Width, layer.Canvas.Height);
            return;
        }

        DrawViewFrame(viewLayer.Canvas.Width, viewLayer.Canvas.Height);
        frameLayer.DrawRegion(device, spriteBatch, 0, 0, frameLayer.Canvas.Width, frameLayer.Canvas.Height);
        viewLayer.DrawRegion(device, spriteBatch, 0, 0, viewLayer.Canvas.Width, viewLayer.Canvas.Height, transparent: true);
    }

    public void Dispose()
    {
        Reset();
        layer.Dispose();
        viewLayer.Dispose();
        frameLayer.Dispose();
    }

    // The frame and the headings under the sheet and the item list.
    private void DrawViewFrame(int width, int height)
    {
        var canvas = frameLayer.Canvas;
        CanvasText.ClearRect(canvas, 0, 0, width / 8 - 1, height / 8 - 1);
        if (view is null)
        {
            return;
        }

        if (viewShowsItems)
        {
            frames.DrawTitleInset(canvas);
            var name = view.Character.Identity.Name;
            text!.DisplayString(canvas, 1, 1, (byte)view.CreatureNameColor, 0, name + "'s");
            text.DisplayString(canvas, Math.Min(38, name.Length + 4), 1, 10, 0, "ITEMS");
            text.DisplayString(canvas, 1, 3, 15, 0, "READY ITEM");
            var message = view.Mode == CharacterViewMode.Confirmation ? view.ConfirmationMessage : view.Status;
            if (message.Length > 0)
            {
                text.DisplayString(canvas, 1, 22, 14, 0, message.Length > 38 ? message[..38] : message);
            }
        }
        else
        {
            frames.DrawCharacterSheetFrame(canvas);
        }
    }

    private IEnumerable<bool> Sheet(CombatantState creature, bool mayUse, Action<int> use, bool itemsOnly)
    {
        if (!party!.Members.Contains(creature.Character))
        {
            yield break;
        }

        picked = null;
        view = new CharacterViewSession(
            party, creature.Character, baseItems, inCombat: true, itemUseAllowed: mayUse, itemMenuOnly: itemsOnly,
            antiMagic: antiMagic);
        viewShowsItems = itemsOnly;
        CanvasText.ClearRect(viewLayer.Canvas, 0, 0, 39, 24);
        viewCanvas = new CharacterViewCanvas(
            viewLayer.Canvas, text, InterfaceState.InCombat, () => view, () => view is not null, () => true,
            () => Handle(view!.Activate()),
            () =>
            {
                if (view!.Cancel())
                {
                    view = null;
                }
            });
        SyncView();
        while (view is not null)
        {
            yield return true;
        }

        viewCanvas = null;
        screen!.Open();
        CanvasText.ClearRect(layer.Canvas, 0, 24, 39, 24);
        if (picked is not null)
        {
            var index = creature.Character.Inventory.ToList().IndexOf(picked);
            if (index >= 0)
            {
                use(index);
            }
        }
    }

    private void Handle(CharacterViewResult result)
    {
        if (result.Kind == CharacterViewResultKind.UseItem)
        {
            picked = result.Item;
            view = null;
        }
        else if (result.Kind == CharacterViewResultKind.Exit)
        {
            view = null;
        }
    }

    // Keeps the view's menus and sheet on its canvas; a change between the sheet and the item list starts the canvas afresh.
    private bool SyncView()
    {
        if (view is null || viewCanvas is null)
        {
            return false;
        }

        var items = view.Mode switch
        {
            CharacterViewMode.Items => true,
            CharacterViewMode.Sheet or CharacterViewMode.MoneyTypes or CharacterViewMode.MoneyAmount => false,
            _ => viewShowsItems,
        };
        if (items != viewShowsItems)
        {
            viewShowsItems = items;
            CanvasText.ClearRect(viewLayer.Canvas, 0, 0, 39, 24);
        }

        // Trade's "with whom" takes the list's place: the party's names, the chosen one highlighted.
        var choosing = view.Mode is CharacterViewMode.ItemTarget or CharacterViewMode.MoneyTarget;
        if (choosing)
        {
            CanvasText.ClearRect(viewLayer.Canvas, 1, 3, 38, 22);
        }

        var menuUp = viewCanvas.Sync();
        viewCanvas.DrawSheet();
        if (choosing)
        {
            for (var index = 0; index < view.Options.Count; index++)
            {
                var chosen = index == view.Selection;
                text!.DisplayString(
                    viewLayer.Canvas, 2, 4 + index, (byte)(chosen ? 0 : 10), (byte)(chosen ? 15 : 0), view.Options[index]);
            }
        }
        return menuUp;
    }

    private void UpdateView(MouseState mouse, (int X, int Y, int Width, int Height) frame, bool right)
    {
        viewCanvas!.TrackPointer(mouse);
        if (SyncView())
        {
            viewCanvas.Update(input.IsPressed, mouse, frame.X, frame.Y, frame.Width, frame.Height);
        }
        else if (input.IsPressed(Keys.Enter))
        {
            Handle(view!.Activate());
        }

        if (view is not null && right && view.Cancel())
        {
            view = null;
        }

        SyncView();
    }

    // gameio.pas:ReadGameKey: one key a frame, as the shared menus read it.
    private (char Key, bool Extended)? FightKey(KeyboardState keyboard)
    {
        if (keyboard.IsKeyDown(Keys.LeftAlt) || keyboard.IsKeyDown(Keys.RightAlt))
        {
            // c_keys.pas: the extended scan codes of Alt-Q, Alt-A, Alt-X and Alt-M (combat.pas:346-358).
            return input.IsPressed(Keys.Q) ? ((char)16, true)
                : input.IsPressed(Keys.A) ? ((char)30, true)
                : input.IsPressed(Keys.X) ? ((char)45, true)
                : input.IsPressed(Keys.M) ? ((char)50, true)
                : null;
        }

        if (!keyboard.NumLock)
        {
            // The number pad with Num Lock off sends the arrows, Home, End, Page Up and Page Down.
            foreach (var (pad, code) in NumberPad)
            {
                if (input.IsPressed(pad))
                {
                    return ((char)code, true);
                }
            }
        }

        if (input.IsPressed(Keys.Back))
        {
            return ('\b', false);
        }

        return SharedMenuKeys.Of(input.IsPressed);
    }

    private static readonly (Keys Key, byte Code)[] NumberPad =
    [
        (Keys.NumPad8, 72), (Keys.NumPad2, 80), (Keys.NumPad4, 75), (Keys.NumPad6, 77),
        (Keys.NumPad9, 73), (Keys.NumPad3, 81), (Keys.NumPad7, 71), (Keys.NumPad1, 79),
    ];
}
