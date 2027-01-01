using DeathKnightsOfKrynn.Audio;
using DeathKnightsOfKrynn.Core.Audio;
using DeathKnightsOfKrynn.Core.Combat;
using DeathKnightsOfKrynn.Presentation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Audio;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Core.Developer;
using ModernGoldBox.Emulation.Audio.Effects;
using ModernGoldBox.Formats;
using ModernGoldBox.MonoGame;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Developer;

namespace DeathKnightsOfKrynn.MonoGame;

/// <summary>The Death Knights of Krynn window: the keys, sound and screen of a <see cref="DkkGameController"/>.</summary>
public sealed class DkkGame : GoldBoxHost
{
    private const string SettingsFile = "dkk-settings.json";

    private readonly DkkOptions options;
    private readonly string contentDirectory;
    private readonly DkkGameController game;
    private readonly DkkInput input;
    private readonly Color[] colors = new Color[DkkViewRenderer.ScreenWidth * DkkViewRenderer.ScreenHeight];
    private Texture2D? texture;
    private DkkSoundEffects? effects;
    private DkkMusic? music;
    private IDkkSound? sound;

    // Developer tool: not present in the Pascal source; null unless developer mode is unlocked.
    private readonly MonoGameDeveloperConsole? developerConsole;
    private readonly DeveloperConsole? developerSession;
    private int developerChanges;

    public DkkGame(string contentDirectory, DkkOptions options, QuickFightMagic quickFightMagic)
        : base("Death Knights of Krynn", "death-knights-of-krynn", LoadFont(contentDirectory))
    {
        this.contentDirectory = contentDirectory;
        this.options = options;
        StartSound();
        var mouse = new MouseSettings(options.SaveDirectory, SettingsFile);
        game = new DkkGameController(
            new DkkSessionOptions(
                options.PartyPath,
                options.LoadPath,
                options.SaveDirectory,
                options.SkipIntro,
                options.SkipCopyProtection,
                options.DeveloperUnlocked,
                options.ForeignImporters),
            (session, demo) => DkkSessionStart.Start(contentDirectory, session, quickFightMagic, demo),
            quickFightMagic,
            LoadFont(contentDirectory) is { } font ? new CanvasText(font) : null,
            sound,
            Exit,
            mouse.SaveMouse,
            mouse.MouseOn(),
            KeySoundMode(options));
        input = new DkkInput(game.KeyState);
        game.ClickTraced = trace => input.LastClick += trace;
        if (options.DeveloperUnlocked)
        {
            developerSession = new DeveloperConsole(game.RunDeveloperCommand);
            developerConsole = new MonoGameDeveloperConsole(developerSession);
        }
        Window.TextInput += (sender, e) =>
        {
            if (developerConsole is { IsOpen: true })
            {
                developerConsole.OnTextInput(sender, e);
            }
            else if (developerConsole is null || e.Character is not ('`' or '~'))
            {
                input.Type(e.Character);
            }
        };
    }

    /// <summary>
    /// GDVars.soundMode as gameboot.pas:187-194 leaves it, for the key that toggles it: Off, Tandy, Speaker, or one of the cards whose
    /// mode the key cannot turn back on (CMS and AdLib).
    /// </summary>
    // PORT DEFECT: gameio.pas:129-135 turn sound back on only from a saved Tandy or speaker mode, so a game on CMS or AdLib is muted for good
    // by one Ctrl-S; user decision 2026-12-23: Ctrl-S works for every card (see GameKeyRules.Apply).
    // SOURCE DEFECT: gameio.pas:136-141 flip musicOn, which nothing else reads (gameinit.pas:208): Ctrl-U only shuts the music driver
    // down, and the music that follows plays as before; kept.
    // SOURCE DEFECT: gameio.pas:131-132 and 135 name the commands soundOff (0) and soundOn (1), but sounddrv.pas:57-58 and 51-53 make 0 the
    // output-enable byte (sounddrv.asm:816-828, 436, 472) and 1 the silencing of both voices, so Ctrl-S off does not cut a sound that is
    // playing and Ctrl-S on silences the voices; kept.
    private static DeathKnightsOfKrynn.Core.Input.SoundMode KeySoundMode(DkkOptions options) =>
        options.Sound == ModernGoldBox.Emulation.Audio.Effects.SoundMode.Off
            ? DeathKnightsOfKrynn.Core.Input.SoundMode.Off
            : options.Sound == ModernGoldBox.Emulation.Audio.Effects.SoundMode.Tandy
                ? DeathKnightsOfKrynn.Core.Input.SoundMode.Tandy
                : options.Music is DeathKnightsOfKrynn.Audio.DeathKnightsMusicCard.AdLib or DeathKnightsOfKrynn.Audio.DeathKnightsMusicCard.Cms
                    ? DeathKnightsOfKrynn.Core.Input.SoundMode.Other
                    : DeathKnightsOfKrynn.Core.Input.SoundMode.Speaker;

    // sounddrv.pas:StartSound (76-84): with the sound mode OFF there are no effects.
    private void StartSound()
    {
        if (options.Sound == ModernGoldBox.Emulation.Audio.Effects.SoundMode.Off && options.Music is null)
        {
            return;
        }
        try
        {
            effects = new DkkSoundEffects(options.Sound);
            effects.Send(SoundCommands.Silence);
            music = DkkMusic.Open(contentDirectory, options.Music);
            sound = new DkkSoundDrivers(effects, music);
        }
        catch (NoAudioHardwareException exception)
        {
            Console.Error.WriteLine($"Native audio is unavailable: {exception.Message}");
            sound = null;
        }
    }

    protected override string DebugInfo => $"{input.LastClick} {input.ClickTrace} {game.DebugState}";

    protected override void Update(GameTime gameTime)
    {
        var keyboard = Keyboard.GetState();
        UpdateKeys(keyboard);
        // The console is not open over the introduction or the play-demo menu.
        if (game.InOpening || !UpdateDeveloperConsole(keyboard))
        {
            game.Update(
                gameTime.ElapsedGameTime.TotalMilliseconds,
                () => input.Poll(keyboard, WindowPointer.GetState(), FrameBounds()),
                KeyPresses.IsPressed(Keys.F5),
                KeyPresses.IsPressed(Keys.F7));
        }
        base.Update(gameTime);
    }

    // The backtick opens and closes the console; the game stands still while it is open.
    private bool UpdateDeveloperConsole(KeyboardState keyboard)
    {
        if (developerConsole is null)
        {
            return false;
        }
        var wasOpen = developerConsole.IsOpen;
        if (KeyPresses.IsPressed(MonoGameDeveloperConsole.ToggleKey))
        {
            if (wasOpen)
            {
                developerConsole.Close();
            }
            else
            {
                developerConsole.Open(keyboard);
                return true;
            }
        }
        else if (wasOpen)
        {
            developerConsole.Update(keyboard);
        }
        if (!wasOpen)
        {
            return false;
        }
        if (!developerConsole.IsOpen)
        {
            // Keys still held (Escape, the backtick) are not the game's.
            input.Reset(keyboard, WindowPointer.GetState());
            if (developerSession!.ChangeCount != developerChanges)
            {
                game.PartyEdited();
            }
            developerChanges = developerSession.ChangeCount;
        }
        return true;
    }

    protected override void DrawFrame(SpriteBatch spriteBatch)
    {
        game.UpdateMoons();
        var canvas = game.Canvas;
        texture ??= new Texture2D(GraphicsDevice, canvas.Width, canvas.Height);
        for (var index = 0; index < colors.Length; index++)
        {
            colors[index] = EgaPalette.Color(canvas.Pixels[index]);
        }
        texture.SetData(colors);
        spriteBatch.Draw(texture, Vector2.Zero, Color.White);
        DrawPointer(spriteBatch, game.KeyState.MousePresent);
        developerConsole?.Draw(spriteBatch, Screen);
    }

    protected override void UnloadContent()
    {
        effects?.Dispose();
        music?.Dispose();
        sound = null;
        texture?.Dispose();
        base.UnloadContent();
    }

    private static byte[]? LoadFont(string contentDirectory)
    {
        var path = Path.Combine(contentDirectory, "8X8D1.DAX");
        return File.Exists(path) ? new GameFontCodec().Read(File.ReadAllBytes(path)) : null;
    }
}
