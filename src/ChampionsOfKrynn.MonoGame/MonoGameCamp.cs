using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Presentation.Camp;
using ChampionsOfKrynn.Presentation.Characters;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using Microsoft.Xna.Framework.Graphics;
using ModernGoldBox.Engine;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameCamp
{
    private readonly MonoGameFrameRenderer frameRenderer;
    private readonly Func<byte, DaxPicture>? pictureLoader;
    private readonly BaseItemCatalog? baseItems;
    private readonly TextRevealState characterViewConfirmation =
        new(60);
    private DaxPicture? pictureSource;
    private Texture2D? pictureTexture;
    private long pictureStartedAt;
    private CampScreenSession? session;
    private readonly InputEdgeTracker<Keys> input = new();

    public bool Started => session is not null;

    public bool ExitRequested =>
        session?.ExitRequested == true;

    public bool RestInterrupted =>
        session?.RestInterrupted == true;

    public bool QuitRequested =>
        session?.QuitRequested == true;

    public MonoGameCamp(
        DaxPicture? borderSymbols = null,
        Func<byte, DaxPicture>? pictureLoader = null,
        BaseItemCatalog? baseItems = null)
    {
        frameRenderer = new(borderSymbols);
        this.pictureLoader = pictureLoader;
        this.baseItems = baseItems;
    }

    public void Start(
        CampSession camp,
        string? saveDirectory = null)
    {
        var directory = string.IsNullOrWhiteSpace(
            saveDirectory)
            ? Path.Combine(
                Environment.CurrentDirectory,
                "saves")
            : Path.GetFullPath(saveDirectory);
        var saves = new PartySaveService(directory);
        session = new(
            camp,
            new SystemRandom(),
            services: new(saves.Save),
            baseItems: baseItems);
        try
        {
            pictureSource = pictureLoader?.Invoke(59);
        }
        catch (Exception exception) when (
            exception is IOException or InvalidDataException or
                FormatException or KeyNotFoundException or
                OverflowException or ArgumentException)
        {
            pictureSource = null;
            Console.Error.WriteLine(
                $"Could not load Camp picture 59: " +
                $"{exception.Message}");
        }
        pictureTexture?.Dispose();
        pictureTexture = null;
        pictureStartedAt = Environment.TickCount64;
        input.Reset([]);
    }

    public void Reset()
    {
        session = null;
        pictureSource = null;
        pictureTexture?.Dispose();
        pictureTexture = null;
        input.Reset([]);
    }

    public void SuppressHeldInput(KeyboardState keyboard)
    {
        input.Reset(keyboard.GetPressedKeys());
    }

    public void Update(
        GameTime gameTime,
        KeyboardState keyboard)
    {
        input.Update(keyboard.GetPressedKeys());
        if (session is null)
        {
            return;
        }
        if (session.CharacterView is { } characterView &&
            characterView.Mode ==
                CharacterViewMode.Confirmation &&
            characterView.SelectedItem is not null)
        {
            characterViewConfirmation.SetText(
                characterView.ConfirmationMessage);
            characterViewConfirmation.Advance(
                gameTime.ElapsedGameTime.TotalSeconds);
            if (!characterViewConfirmation.Complete)
            {
                return;
            }
        }
        else
        {
            characterViewConfirmation.SetText(string.Empty);
        }

        if (session.Mode == CampScreenMode.View)
        {
            if (Pressed(keyboard, Keys.Left))
            {
                session.MoveViewActionSelection(-1);
            }
            if (Pressed(keyboard, Keys.Right))
            {
                session.MoveViewActionSelection(1);
            }
            if (Pressed(keyboard, Keys.Up))
            {
                session.MoveSelection(-1);
            }
            if (Pressed(keyboard, Keys.Down))
            {
                session.MoveSelection(1);
            }
            if (Pressed(keyboard, Keys.Back))
            {
                session.Backspace();
            }
            if (Pressed(keyboard, Keys.Enter) ||
                Pressed(keyboard, Keys.Space))
            {
                session.Activate();
            }
            if (Pressed(keyboard, Keys.Escape))
            {
                session.Cancel();
            }
        }
        else if (session.Mode is
            CampScreenMode.CopyProtection or
            CampScreenMode.RestElapsed)
        {
            if (Pressed(keyboard, Keys.Back))
            {
                session.Backspace();
            }
            if (Pressed(keyboard, Keys.Enter))
            {
                session.Activate();
            }
            if (Pressed(keyboard, Keys.Escape))
            {
                session.Cancel();
            }
        }
        else
        {
            for (var key = Keys.A; key <= Keys.Z; key++)
            {
                if (input.IsPressed(key) &&
                    session.ActivateHotkey(
                        (char)('A' + (int)key - (int)Keys.A)))
                {
                    return;
                }
            }
            if (Pressed(keyboard, Keys.Left))
            {
                session.MoveSelection(-1);
            }
            if (Pressed(keyboard, Keys.Right))
            {
                session.MoveSelection(1);
            }
            if (Pressed(keyboard, Keys.Up))
            {
                if (session.SupportsExtendedPartyNavigation)
                {
                    session.SelectPrevious();
                }
                else
                {
                    session.MoveSelection(-1);
                }
            }
            if (Pressed(keyboard, Keys.Down))
            {
                if (session.SupportsExtendedPartyNavigation)
                {
                    session.SelectNext();
                }
                else
                {
                    session.MoveSelection(1);
                }
            }
            if (Pressed(keyboard, Keys.Enter) ||
                Pressed(keyboard, Keys.Space))
            {
                session.Activate();
            }
            if (Pressed(keyboard, Keys.Escape))
            {
                session.Cancel();
            }
        }

    }

    public void OnTextInput(
        object? sender,
        TextInputEventArgs args)
    {
        session?.Type(args.Character);
    }

    public void Draw(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen)
    {
        if (session is null)
        {
            return;
        }

        screen.Clear();
        if (session.Mode != CampScreenMode.View)
        {
            frameRenderer.DrawViewFrame(spriteBatch, screen);
            DrawCampPicture(spriteBatch);
            DrawParty(screen);
        }

        if (session.Mode == CampScreenMode.View &&
            session.CharacterView is { } characterView)
        {
            MonoGameMainMenu.DrawCharacterView(
                spriteBatch,
                screen,
                characterView,
                frameRenderer,
                session.Session.Party,
                characterViewConfirmation,
                baseItems);
        }

        else if (session.Mode ==
            CampScreenMode.CopyProtection &&
            session.CopyProtectionQuestion is { } question)
        {
            screen.Write(
                2,
                6,
                13,
                0,
                $"WHAT IS WORD #{question.WordNumber}");
            screen.Write(
                2,
                8,
                10,
                0,
                $"OF JOURNAL ENTRY #{question.EntryNumber}");
            screen.Write(
                2,
                9,
                10,
                0,
                $"(JOURNAL, PAGE {question.PageNumber})?");
            screen.Write(
                2,
                11,
                7,
                0,
                $"> {session.TextInput}");
        }
        else if (session.Mode ==
            CampScreenMode.RestElapsed)
        {
            screen.Write(
                2,
                7,
                13,
                0,
                "MINUTES COMPLETED");
            screen.Write(
                2,
                9,
                7,
                0,
                $"> {session.TextInput}");
        }
        else if (session.Mode == CampScreenMode.Display)
        {
            for (var index = 0;
                 index < session.DisplayLines.Count &&
                 index < 17;
                 index++)
            {
                screen.Write(
                    2,
                    4 + index,
                    session.DisplayLines[index].StartsWith(
                        " ",
                        StringComparison.Ordinal)
                        ? (byte)7
                        : (byte)11,
                    0,
                    session.DisplayLines[index]);
            }
        }
        else
        {
            DrawOptions(screen);
        }

        if (session.Mode != CampScreenMode.Commands &&
            session.Mode is not CampScreenMode.SaveSlot and not
                CampScreenMode.ConfirmQuitAfterSave and not
                CampScreenMode.View)
        {
            screen.Write(
                1,
                20,
                10,
                0,
                Truncate(session.Status, 38));
        }
        if (session.Mode != CampScreenMode.View)
        {
            DrawBottomLine(screen);
        }
    }

    public void Dispose()
    {
        pictureTexture?.Dispose();
        pictureTexture = null;
        frameRenderer.Dispose();
    }

    private void DrawOptions(MonoGameTextScreen screen)
    {
        var horizontal = session!.Mode is
            CampScreenMode.Commands or
            CampScreenMode.Magic or
            CampScreenMode.Alter or
            CampScreenMode.PartyOrder or
            CampScreenMode.Difficulty or
            CampScreenMode.Speed or
            CampScreenMode.Pictures or
            CampScreenMode.DropConfirm or
            CampScreenMode.QuitConfirm or
            CampScreenMode.ConfirmQuitAfterSave or
            CampScreenMode.SaveSlot;
        if (horizontal)
        {
            return;
        }

        for (var index = 0; index < session.Options.Count; index++)
        {
            var active = index == session.Selection;
            screen.Write(
                3,
                5 + index,
                active ? (byte)0 : (byte)10,
                active ? (byte)15 : (byte)0,
                $"{index + 1,2} {session.Options[index]}");
        }
    }

    private void DrawParty(
        MonoGameTextScreen screen)
    {
        if (baseItems is not null)
        {
            var equipment =
                new EquipmentRecalculationService(baseItems);
            foreach (var member in session!.Session.Party.Members)
            {
                equipment.Recalculate(member);
            }
        }
        screen.Write(17, 2, 15, 0, "Name");
        screen.Write(33, 2, 15, 0, "AC  HP");
        var row = 4;
        foreach (var character in session!.Session.Party.Members)
        {
            var active =
                ReferenceEquals(character, session.Session.Party.Current);
            screen.Write(
                17,
                row,
                active ? (byte)15 : (byte)11,
                0,
                Truncate(character.Identity.Name, 15));
            var armorText = FormatRosterArmorClass(character);
            screen.Write(
                35 - armorText.Length,
                row,
                10,
                0,
                armorText);
            var hitPoints =
                character.CurrentHitPoints.ToString();
            screen.Write(
                39 - hitPoints.Length,
                row,
                character.CurrentHitPoints <
                character.MaximumHitPoints
                    ? (byte)14
                    : (byte)10,
                0,
                hitPoints);
            row++;
        }

        if (session.Mode == CampScreenMode.Commands)
        {
            screen.Write(
                1,
                18,
                10,
                0,
                "The party makes camp...");
        }
    }

    private static string FormatRosterArmorClass(
        ChampionsOfKrynn.Core.Characters.Character character)
    {
        var armor =
            character.Runtime.FrontArmorClass ??
            character.Progression.BaseArmorClass;
        return armor < 0
            ? $"-{Math.Abs(armor)}"
            : armor.ToString();
    }

    private void DrawCampPicture(SpriteBatch spriteBatch)
    {
        if (pictureSource is null)
        {
            return;
        }
        pictureTexture ??=
            RenderPicture(spriteBatch.GraphicsDevice, pictureSource);
        var frameIndex = CurrentPictureFrame();
        spriteBatch.Draw(
            pictureTexture,
            new Rectangle(
                3 * MonoGameTextScreen.CharacterWidth,
                3 * MonoGameTextScreen.CharacterHeight,
                pictureSource.PixelWidth,
                pictureSource.Height),
            new Rectangle(
                frameIndex * pictureSource.PixelWidth,
                0,
                pictureSource.PixelWidth,
                pictureSource.Height),
            Color.White);
    }

    private static Texture2D RenderPicture(
        GraphicsDevice device,
        DaxPicture picture)
    {
        if (picture.Frames.Count == 0)
        {
            throw new InvalidDataException(
                "The Camp picture must contain a frame.");
        }
        var pixels = new Color[
            picture.PixelWidth *
            picture.Frames.Count *
            picture.Height];
        for (var frameIndex = 0;
             frameIndex < picture.Frames.Count;
             frameIndex++)
        {
            var frame = picture.Frames[frameIndex];
            for (var y = 0; y < picture.Height; y++)
            {
                for (var x = 0;
                     x < picture.PixelWidth;
                     x++)
                {
                    pixels[
                        y * picture.PixelWidth *
                            picture.Frames.Count +
                        frameIndex * picture.PixelWidth +
                        x] = EgaPalette.Color(
                            frame[y * picture.PixelWidth + x]);
                }
            }
        }
        var texture = new Texture2D(
            device,
            picture.PixelWidth * picture.Frames.Count,
            picture.Height);
        texture.SetData(pixels);
        return texture;
    }

    private int CurrentPictureFrame()
    {
        if (pictureSource is null ||
            !session!.Session.Options.AnimationsEnabled ||
            pictureSource.Frames.Count < 2)
        {
            return 0;
        }

        var durations = pictureSource.FrameDurations;
        var elapsed =
            Environment.TickCount64 - pictureStartedAt;
        long cycle = 0;
        for (var index = 0;
             index < pictureSource.Frames.Count;
             index++)
        {
            var duration = durations is not null
                ? Math.Max(1, durations[index])
                : 10;
            cycle += duration * 10;
        }
        if (cycle > 0)
        {
            elapsed %= cycle;
        }
        for (var index = 0;
             index < pictureSource.Frames.Count;
             index++)
        {
            var duration = durations is not null
                ? Math.Max(1, durations[index])
                : 10;
            elapsed -= duration * 10;
            if (elapsed < 0)
            {
                return index;
            }
        }
        return 0;
    }

    private void DrawBottomLine(MonoGameTextScreen screen)
    {
        if (session!.Mode == CampScreenMode.SaveSlot)
        {
            const string query = "Save Which Game: ";
            screen.Write(0, 24, 13, 0, query);
            DrawHorizontalOptions(
                screen,
                session.Options,
                session.Selection,
                query.Length);
            return;
        }
        if (session.Mode == CampScreenMode.ConfirmQuitAfterSave)
        {
            const string query = "Quit TO DOS ";
            screen.Write(0, 24, 14, 0, query);
            DrawHorizontalOptions(
                screen,
                session.Options,
                session.Selection,
                query.Length);
            return;
        }
        var horizontal = session!.Mode is
            CampScreenMode.Commands or
            CampScreenMode.Magic or
            CampScreenMode.Alter or
            CampScreenMode.PartyOrder or
            CampScreenMode.Difficulty or
            CampScreenMode.Speed or
            CampScreenMode.Pictures or
            CampScreenMode.DropConfirm or
            CampScreenMode.QuitConfirm or
            CampScreenMode.ConfirmQuitAfterSave or
            CampScreenMode.SaveSlot;
        if (horizontal)
        {
            var column = 0;
            for (var index = 0; index < session.Options.Count; index++)
            {
                var option = session.Options[index];
                if (column + option.Length > 39)
                {
                    break;
                }

                if (index == session.Selection)
                {
                    screen.Write(
                        column,
                        24,
                        0,
                        15,
                        option);
                }
                else
                {
                    screen.Write(
                        column,
                        24,
                        15,
                        0,
                        option[..1]);
                    if (option.Length > 1)
                    {
                        screen.Write(
                            column + 1,
                            24,
                            10,
                            0,
                            option[1..]);
                    }
                }
                column += option.Length + 1;
            }
            return;
        }

        screen.Write(
            2,
            24,
            10,
            0,
            Truncate(session.Mode == CampScreenMode.View
                ? "Select  Exit"
                : session.Mode switch
                {
                    CampScreenMode.CopyProtection =>
                        "Type answer Enter Submit Esc Cancel",
                    CampScreenMode.SaveSlot =>
                        "Save in slot A-J  Esc Cancel",
                    CampScreenMode.RestInterruption =>
                        "Interrupted? Yes No",
                    CampScreenMode.RestElapsed =>
                        "Type minutes Enter Continue",
                    _ => "Select  Enter  Esc Exit",
                },
                38));
    }

    private static void DrawHorizontalOptions(
        MonoGameTextScreen screen,
        IReadOnlyList<string> options,
        int selection,
        int startColumn)
    {
        var column = startColumn;
        for (var index = 0; index < options.Count; index++)
        {
            var option = options[index];
            if (column + option.Length > 39)
            {
                break;
            }
            if (index == selection)
            {
                screen.Write(column, 24, 0, 15, option);
            }
            else
            {
                screen.Write(column, 24, 15, 0, option[..1]);
                if (option.Length > 1)
                {
                    screen.Write(
                        column + 1,
                        24,
                        10,
                        0,
                        option[1..]);
                }
            }
            column += option.Length + 1;
        }
    }

    private bool Pressed(
        KeyboardState _,
        Keys key) =>
        input.IsPressed(key);

    private static string Truncate(
        string value,
        int length) =>
        value.Length <= length
            ? value
            : value[..length];
}
