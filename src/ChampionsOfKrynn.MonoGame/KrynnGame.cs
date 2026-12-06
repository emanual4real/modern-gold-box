using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Core.Combat;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace ChampionsOfKrynn.MonoGame;

public sealed class KrynnGame : Game
{
    private readonly GraphicsDeviceManager graphics;
    private readonly MonoGameTextScreen screen = new();
    private readonly MonoGameMainMenu menu = new();
    private readonly MonoGameExploration exploration = new();
    private readonly MonoGameCamp camp = new();
    private readonly MonoGameCombat combat = new();
    private readonly MonoGamePostCombat postCombat = new();
    private readonly byte[]? gameFont;
    private readonly MonoGameExplorationStart? explorationStart;
    private readonly MonoGameTitleSequence titleSequence;
    private SpriteBatch? spriteBatch;
    private RenderTarget2D? framebuffer;

    public KrynnGame(
        byte[]? gameFont = null,
        IReadOnlyList<DaxPicture>? titlePictures = null,
        MonoGameExplorationStart? explorationStart = null)
    {
        this.gameFont = gameFont?.ToArray();
        titleSequence = new(titlePictures);
        this.explorationStart = explorationStart;
        graphics = new GraphicsDeviceManager(this);
        Content.RootDirectory = "Content";
        IsMouseVisible = true;
        Window.Title = "Champions of Krynn";
        graphics.PreferredBackBufferWidth =
            MonoGameTextScreen.Width * 2;
        graphics.PreferredBackBufferHeight =
            MonoGameTextScreen.Height * 2;
    }

    public MonoGameTextScreen Screen => screen;

    protected override void Initialize()
    {
        Window.AllowUserResizing = true;
        Window.TextInput += menu.OnTextInput;
        Window.TextInput += exploration.OnTextInput;
        Window.TextInput += camp.OnTextInput;
        base.Initialize();
    }

    protected override void LoadContent()
    {
        spriteBatch = new SpriteBatch(GraphicsDevice);
        framebuffer = new RenderTarget2D(
            GraphicsDevice,
            MonoGameTextScreen.Width,
            MonoGameTextScreen.Height);
        screen.Initialize(GraphicsDevice, gameFont);
        titleSequence.Initialize(GraphicsDevice);
        exploration.Initialize(GraphicsDevice);
        combat.Initialize(GraphicsDevice);
        menu.Reset();
    }

    protected override void Update(GameTime gameTime)
    {
        var keyboard = Keyboard.GetState();
        if (!titleSequence.Complete)
        {
            titleSequence.Update(gameTime, keyboard);
            if (titleSequence.Complete)
            {
                menu.Reset(keyboard);
            }
        }
        else if (combat.Started)
        {
            combat.Update(keyboard);
            if (combat.ReturnRequested)
            {
                menu.EnterPostCombat();
                postCombat.Start(
                    exploration.CombatParty,
                    combat.Result,
                    combat.Combatants,
                    keyboard);
                combat.Reset();
            }
            return;
        }
        else if (postCombat.Started)
        {
            postCombat.Update(keyboard);
            if (postCombat.ReturnRequested)
            {
                var outcome = postCombat.Outcome;
                menu.CompletePostCombat(outcome);
                if (!menu.ExitRequested)
                {
                    exploration.ResolveCombat(outcome);
                }
                postCombat.Reset();
            }
            return;
        }
        else if (menu.AdventureRequested)
        {
            if (!exploration.Started)
            {
                exploration.Start(
                    menu.CampSession,
                    explorationStart);
            }
            if (exploration.CampRequested)
            {
                exploration.AcknowledgeCamp();
                menu.EnterCamp();
                camp.Start(menu.CampSession);
                return;
            }
            if (exploration.CombatRequested)
            {
                menu.EnterCombat();
                combat.Start(
                    exploration.CombatParty,
                    exploration.CombatEncounter,
                    exploration.CreatureCatalog,
                    exploration.CombatMapState,
                    exploration.ItemCatalog,
                    keyboard);
                combat.SetTiles(
                    exploration.DungeonCombatTiles,
                    exploration.RandomCombatTiles);
                combat.SetSprites(
                    exploration.CombatSprites);
                return;
            }
            exploration.Update(keyboard);
            if (exploration.ExitRequested)
            {
                menu.Quit();
            }
        }
        else if (menu.CampActive)
        {
            if (!camp.Started)
            {
                camp.Start(menu.CampSession);
            }
            camp.Update(keyboard);
            if (camp.ExitRequested)
            {
                var interrupted = camp.RestInterrupted;
                menu.LeaveCamp();
                camp.Reset();
                if (interrupted)
                {
                    exploration.RunCampInterrupted();
                }
            }
        }
        else
        {
            menu.Update(keyboard);
        }
        if (menu.ExitRequested)
        {
            Exit();
        }
        base.Update(gameTime);
    }

    protected override void Draw(GameTime gameTime)
    {
        if (spriteBatch is null || framebuffer is null)
        {
            return;
        }

        GraphicsDevice.SetRenderTarget(framebuffer);
        GraphicsDevice.Clear(Color.Black);
        spriteBatch.Begin(
            samplerState: SamplerState.PointClamp);
        if (titleSequence.Complete && combat.Started)
        {
            combat.Draw(spriteBatch, screen);
        }
        else if (titleSequence.Complete && postCombat.Started)
        {
            postCombat.Draw(screen);
        }
        else if (titleSequence.Complete && menu.CampActive)
        {
            camp.Draw(screen);
        }
        else if (titleSequence.Complete && menu.AdventureRequested)
        {
            exploration.Draw(spriteBatch, screen);
        }
        else if (titleSequence.Complete)
        {
            menu.Draw(screen);
        }
        else
        {
            titleSequence.Draw(spriteBatch, screen);
        }
        screen.Draw(spriteBatch);
        spriteBatch.End();

        GraphicsDevice.SetRenderTarget(null);
        GraphicsDevice.Clear(Color.Black);
        spriteBatch.Begin(
            samplerState: SamplerState.PointClamp);
        spriteBatch.Draw(
            framebuffer,
            new Rectangle(
                0,
                0,
                GraphicsDevice.Viewport.Width,
                GraphicsDevice.Viewport.Height),
            Color.White);
        spriteBatch.End();
        base.Draw(gameTime);
    }

    protected override void UnloadContent()
    {
        Window.TextInput -= menu.OnTextInput;
        Window.TextInput -= exploration.OnTextInput;
        Window.TextInput -= camp.OnTextInput;
        titleSequence.Dispose();
        exploration.Dispose();
        screen.Dispose();
        combat.Dispose();
        framebuffer?.Dispose();
        spriteBatch?.Dispose();
        base.UnloadContent();
    }
}
