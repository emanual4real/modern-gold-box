using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace ChampionsOfKrynn.MonoGame;

public sealed class KrynnGame : Game
{
    private readonly GraphicsDeviceManager graphics;
    private readonly MonoGameTextScreen screen = new();
    private readonly MonoGameMainMenu menu = new();
    private readonly byte[]? gameFont;
    private SpriteBatch? spriteBatch;
    private RenderTarget2D? framebuffer;

    public KrynnGame(byte[]? gameFont = null)
    {
        this.gameFont = gameFont?.ToArray();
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
        menu.Reset();
    }

    protected override void Update(GameTime gameTime)
    {
        menu.Update(Keyboard.GetState());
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
        menu.Draw(screen);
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
        screen.Dispose();
        framebuffer?.Dispose();
        spriteBatch?.Dispose();
        base.UnloadContent();
    }
}
