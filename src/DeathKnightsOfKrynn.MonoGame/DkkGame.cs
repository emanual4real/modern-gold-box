using DeathKnightsOfKrynn.Core.Input;
using DeathKnightsOfKrynn.Formats.Saves;
using DeathKnightsOfKrynn.Formats.Scripting;
using DeathKnightsOfKrynn.Presentation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Formats;
using ModernGoldBox.MonoGame;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.MonoGame;

/// <summary>The Death Knights of Krynn window.</summary>
public sealed class DkkGame : GoldBoxHost
{
    private readonly DkkOptions options;
    private DkkSession session;
    private readonly IndexedCanvas canvas = new(DkkViewRenderer.ScreenWidth, DkkViewRenderer.ScreenHeight);
    private readonly DkkViewRenderer renderer = new();
    private readonly Color[] colors = new Color[DkkViewRenderer.ScreenWidth * DkkViewRenderer.ScreenHeight];
    private Texture2D? texture;
    private readonly CanvasText? text;
    private readonly ExplorationMenus? menus;
    private readonly NoncombatInterface? interfaces;
    private readonly DkkInput input;

    private readonly string contentDirectory;
    private readonly ScriptPlayer? player;
    private IEnumerable<ScriptEvent>? pendingOpening;
    private bool interfaceDrawn;
    private bool wasActive;

    public DkkGame(string contentDirectory, DkkOptions options, DkkSession session)
        : base("Death Knights of Krynn", "death-knights-of-krynn", LoadFont(contentDirectory))
    {
        this.contentDirectory = contentDirectory;
        this.options = options;
        this.session = session;
        if (LoadFont(contentDirectory) is { } font)
        {
            text = new CanvasText(font);
            menus = new ExplorationMenus(new HorizontalMenuView(text, new HorizontalMenu()));
            interfaces = new NoncombatInterface(renderer, new PartyPanel(text));
            player = new ScriptPlayer(text)
            {
                Other = OnScriptEvent,
                Failed = message => Console.Error.WriteLine($"A script stopped: {message}"),
            };
        }
        input = new DkkInput(new GameKeyState { MousePresent = true, ExitGame = Exit });
        Window.TextInput += (_, e) => input.Type(e.Character);
        Attach(session);
    }

    // The session's scripts play through the player, so the story's text and questions are shown and answered.
    private void Attach(DkkSession attached)
    {
        session = attached;
        interfaceDrawn = false;
        pendingOpening = attached.Opening;
        attached.Opening = null;
        if (player is not null)
        {
            attached.Host = events => player.Start(canvas, events);
        }
    }

    // What the player does not show itself (eclvm.pas:EclPicture 502-533, EclClearBox 1272-1284, EclLoadFiles).
    // Unimplemented: pictures other than 255 (the portraits, A5), the fight and the shops.
    private void OnScriptEvent(ScriptEvent item)
    {
        switch (item)
        {
            case WallSetsEvent wallSets:
                session.Graphics.Apply(wallSets);
                break;
            case PictureEvent { Id: 255 }:
                RedrawView();
                break;
            case CommandEvent { Opcode: 0x3D }:
                DrawInterface();
                break;
        }
    }

    // CharHlp.DisplayNoncombatInterface, VIEW_3D: the frame, the view, the party and the position line.
    private void DrawInterface()
    {
        interfaceDrawn = true;
        if (session.Scene is { } scene && interfaces is not null)
        {
            interfaces.DrawView3D(canvas, session.Graphics, scene, session.Party, session.CurrentCharacter, input.State.TraceActive);
        }
    }

    // MapView.DisplayMapView and the position line, after a step or a picture.
    private void RedrawView()
    {
        if (!interfaceDrawn)
        {
            DrawInterface();
        }
        else if (session.Scene is { } scene && interfaces is not null)
        {
            interfaces.RedrawView(canvas, session.Graphics, scene, session.Party, session.CurrentCharacter, input.State.TraceActive);
        }
    }

    // The script has ended: the interface is there, and the map menu comes back under the last text.
    private void ScriptEnded()
    {
        if (interfaceDrawn)
        {
            RedrawView();
        }
        else
        {
            DrawInterface();
        }
        if (menus is not null)
        {
            menus.Overland = session.Movement.Overland && session.Movement.WildernessOn;
            menus.Open(canvas);
        }
    }

    private void Settle()
    {
        var active = player?.Active ?? false;
        if (wasActive && !active)
        {
            ScriptEnded();
        }
        wasActive = active;
    }

    protected override void Update(GameTime gameTime)
    {
        var keyboard = Keyboard.GetState();
        UpdateKeys(keyboard);
        if (KeyPresses.IsPressed(Keys.F5))
        {
            Save();
        }
        else if (KeyPresses.IsPressed(Keys.F7))
        {
            Load();
        }
        if (menus is not null && text is not null && player is not null)
        {
            if (pendingOpening is { } opening)
            {
                pendingOpening = null;
                wasActive = true;
                player.Start(canvas, opening);
                Settle();
            }
            else if (!wasActive && !interfaceDrawn)
            {
                // A game loaded with no script to play.
                DrawInterface();
                menus.Open(canvas);
            }
            player.Advance(canvas, gameTime.ElapsedGameTime.TotalMilliseconds);
            Settle();
            foreach (var press in input.Poll(keyboard, Mouse.GetState(), FrameBounds()))
            {
                if (player.Active)
                {
                    if (press.IsClick)
                    {
                        player.PressClick(canvas, press.ClickColumn!.Value, press.ClickRow!.Value);
                    }
                    else
                    {
                        player.PressKey(canvas, press.Key, press.Extended);
                    }
                    Settle();
                    continue;
                }
                if (press.Key == '\u001b' && !press.Extended && !press.IsClick && !menus.ExtendedMode)
                {
                    // Escape in the main menu leaves the game; the original's Escape there does nothing.
                    Exit();
                    break;
                }
                var command = press.IsClick
                    ? menus.PressClick(canvas, press.ClickColumn!.Value, press.ClickRow!.Value, text)
                    : menus.PressKey(canvas, press.Key, press.Extended, text);
                if (command is { } move)
                {
                    // explore.pas:213: MapMainMenu clears the message window when a script wrote in it.
                    if (!player.BottomClear)
                    {
                        CanvasText.ClearRect(canvas, 1, 17, 38, 22);
                        player.BottomClear = true;
                    }
                    wasActive = true;
                    Apply(move);
                    Settle();
                }
            }
        }
        base.Update(gameTime);
    }

    private void Apply(ExplorationCommand command)
    {
        switch (command)
        {
            case ExplorationCommand.MoveForward:
                session.Step();
                break;
            case ExplorationCommand.TurnLeft:
                session.Movement.TurnLeft();
                break;
            case ExplorationCommand.TurnRight:
                session.Movement.TurnRight();
                break;
            case ExplorationCommand.TurnAround:
                session.Movement.TurnAround();
                break;
            case ExplorationCommand.ToggleSearch:
                session.ToggleSearch();
                break;
            case ExplorationCommand.Look:
                session.Look();
                break;
            case ExplorationCommand.StepOverland:
                session.StepOverland(menus!.OverlandDirection);
                break;
            case ExplorationCommand.Encamp:
                // Unimplemented: the camp (eclvm.pas:EnterCamp), which waits for the camp screens (D1).
                break;
        }
    }

    /// <summary>F5: writes the game to the save directory.</summary>
    private void Save()
    {
        try
        {
            Directory.CreateDirectory(options.SaveDirectory);
            var path = Path.Combine(options.SaveDirectory, DeathKnightsOfKrynnApp.QuickSaveName);
            File.WriteAllBytes(path, new DkkGameSaveCodec().Write(session.ToSave()));
            Console.WriteLine($"Saved the game to {path}.");
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            Console.Error.WriteLine($"Could not save the game: {exception.Message}");
        }
    }

    /// <summary>F7: continues from the last F5 save.</summary>
    private void Load()
    {
        var path = Path.Combine(options.SaveDirectory, DeathKnightsOfKrynnApp.QuickSaveName);
        try
        {
            player?.Cancel();
            Attach(DeathKnightsOfKrynnApp.Start(contentDirectory, options with { LoadPath = path }));
            wasActive = false;
        }
        catch (Exception exception) when (
            exception is IOException or UnauthorizedAccessException or InvalidDataException)
        {
            Console.Error.WriteLine($"Could not load the game: {exception.Message}");
        }
    }

    protected override void DrawFrame(SpriteBatch spriteBatch)
    {
        texture ??= new Texture2D(GraphicsDevice, canvas.Width, canvas.Height);
        for (var index = 0; index < colors.Length; index++)
        {
            colors[index] = EgaPalette.Color(canvas.Pixels[index]);
        }
        texture.SetData(colors);
        spriteBatch.Draw(texture, Vector2.Zero, Color.White);
    }

    protected override void UnloadContent()
    {
        texture?.Dispose();
        base.UnloadContent();
    }

    private static byte[]? LoadFont(string contentDirectory)
    {
        var path = Path.Combine(contentDirectory, "8X8D1.DAX");
        return File.Exists(path) ? new GameFontCodec().Read(File.ReadAllBytes(path)) : null;
    }
}
