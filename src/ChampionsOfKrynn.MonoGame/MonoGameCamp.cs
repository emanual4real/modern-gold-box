using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Formats.Characters;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Magic;
using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Presentation.Camp;
using ChampionsOfKrynn.Presentation.Characters;
using ChampionsOfKrynn.Presentation.MainMenu;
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
    private readonly MonoGameCombatSpriteResources? spriteResources;
    private readonly Dictionary<string, Texture2D> appearanceTextures = [];
    private readonly TextRevealState characterViewConfirmation =
        new(60);
    private readonly PresentationPause restMessagePause = new();
    private Action<ushort>? soundCommand;
    private static readonly TextWindowLayout restMessageLayout = new();
    private readonly PresentationPause castMessagePause = new();
    private DaxPicture? pictureSource;
    private Texture2D? pictureTexture;
    private long pictureStartedAt;
    private CampScreenSession? session;
    private readonly InputEdgeTracker<Keys> input = new();
    private readonly MonoGameStatusToast viewToast = new();
    private CampScreenMode? lastUpdateMode;
    private bool textInputChangedMode;

    public bool Started => session is not null;

    public void SetSoundCommand(Action<ushort>? command) =>
        soundCommand = command;

    public bool ExitRequested =>
        session?.ExitRequested == true;

    public bool RestInterrupted =>
        session?.RestInterrupted == true;

    public bool QuitRequested =>
        session?.QuitRequested == true;

    public MonoGameCamp(
        DaxPicture? borderSymbols = null,
        Func<byte, DaxPicture>? pictureLoader = null,
        BaseItemCatalog? baseItems = null,
        MonoGameCombatSpriteResources? spriteResources = null)
    {
        frameRenderer = new(borderSymbols);
        this.pictureLoader = pictureLoader;
        this.baseItems = baseItems;
        this.spriteResources = spriteResources;
    }

    public void Start(
        CampSession camp,
        string? saveDirectory = null)
    {
        var directory =
            MonoGamePresentationHelpers.ResolveSaveDirectory(
                saveDirectory);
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
        lastUpdateMode = null;
        textInputChangedMode = false;
        viewToast.Reset();
        restMessagePause.Cancel();
        castMessagePause.Cancel();
    }

    public void Reset()
    {
        session = null;
        pictureSource = null;
        pictureTexture?.Dispose();
        pictureTexture = null;
        foreach (var texture in appearanceTextures.Values)
        {
            texture.Dispose();
        }
        appearanceTextures.Clear();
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
        if (textInputChangedMode)
        {
            // A typed hotkey (e.g. View's E for Exit) already ran and
            // changed the menu; its key must not also run the new
            // menu's hotkey (camp's E for Exit) on this frame.
            textInputChangedMode = false;
            input.Reset(keyboard.GetPressedKeys());
        }
        else
        {
            input.Update(keyboard.GetPressedKeys());
        }
        if (session is null)
        {
            return;
        }
        UpdateMode(gameTime, keyboard, lastUpdateMode);
        lastUpdateMode = session?.Mode;
        // The character view's messages (e.g. from Items) show as a
        // bottom-line toast, as on the main menu's View.
        viewToast.Update(
            session?.Mode == CampScreenMode.View
                ? session.CharacterView?.Status ?? string.Empty
                : string.Empty,
            gameTime.ElapsedGameTime.TotalSeconds);
    }

    private void UpdateMode(
        GameTime gameTime,
        KeyboardState keyboard,
        CampScreenMode? previousMode)
    {
        if (session is null)
        {
            return;
        }
        if (session.CastMessages.Count > 0)
        {
            if (!castMessagePause.IsWaiting)
            {
                castMessagePause.Start(
                    session.MessagePauseSeconds);
            }
            if (castMessagePause.Advance(
                    gameTime.ElapsedGameTime.TotalSeconds))
            {
                castMessagePause.Cancel();
                session.AdvanceCastMessage();
            }
            return;
        }
        if (session.Mode == CampScreenMode.Resting)
        {
            // The source flushes pending keys when a menu returns, so
            // the key that started or resumed the rest is ignored.
            if (previousMode == CampScreenMode.Resting)
            {
                if (Pressed(keyboard, Keys.Left))
                {
                    session.MoveSelection(-1);
                }
                else if (Pressed(keyboard, Keys.Right))
                {
                    session.MoveSelection(1);
                }
                else if (Pressed(keyboard, Keys.Enter))
                {
                    session.Activate();
                }
                else if (input.AnyPressed)
                {
                    session.InterruptRest();
                }
            }

            if (session.RestMessage is { } pendingMessage)
            {
                if (!restMessagePause.IsWaiting)
                {
                    // cbtmap.pas:530-531: CreatureDowned plays its sound,
                    // then pauses.
                    if (pendingMessage.Sound is { } sound)
                    {
                        soundCommand?.Invoke(sound);
                    }
                    restMessagePause.Start(
                        session.MessagePauseSeconds);
                }
                if (restMessagePause.Advance(
                        gameTime.ElapsedGameTime.TotalSeconds))
                {
                    restMessagePause.Cancel();
                    session.AdvanceRestMessage();
                }
                return;
            }

            // The source loop runs unthrottled; one step per frame
            // keeps its periodic rest-time redraw visible.
            session.TickRest();
            return;
        }
        if (session.Mode == CampScreenMode.RestStopConfirm)
        {
            if (Pressed(keyboard, Keys.Left))
            {
                session.MoveSelection(-1);
            }
            if (Pressed(keyboard, Keys.Right))
            {
                session.MoveSelection(1);
            }
            if (Pressed(keyboard, Keys.Enter))
            {
                session.Activate();
            }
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
        else if (session.Mode == CampScreenMode.RestMenu)
        {
            if (Pressed(keyboard, Keys.Left))
            {
                session.MoveRestAction(-1);
            }
            if (Pressed(keyboard, Keys.Right))
            {
                session.MoveRestAction(1);
            }
            if (Pressed(keyboard, Keys.Up))
            {
                session.AddRestTime();
            }
            if (Pressed(keyboard, Keys.Down))
            {
                session.SubtractRestTime();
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
        else if (session.Mode ==
            CampScreenMode.CopyProtection)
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
                if (session.Mode == CampScreenMode.Display)
                {
                    session.MoveDisplayAction(-1);
                }
                else if (session.Mode == CampScreenMode.Memorize)
                {
                    session.MoveMemorizeAction(-1);
                }
                else if (session.Mode == CampScreenMode.Scribe)
                {
                    session.MoveScribeAction(-1);
                }
                else if (session.Mode is CampScreenMode.CastSpell or
                         CampScreenMode.CastTarget)
                {
                    session.MoveCastAction(-1);
                }
                else
                {
                    session.MoveSelection(-1);
                }
            }
            if (Pressed(keyboard, Keys.Right))
            {
                if (session.Mode == CampScreenMode.Display)
                {
                    session.MoveDisplayAction(1);
                }
                else if (session.Mode == CampScreenMode.Memorize)
                {
                    session.MoveMemorizeAction(1);
                }
                else if (session.Mode == CampScreenMode.Scribe)
                {
                    session.MoveScribeAction(1);
                }
                else if (session.Mode is CampScreenMode.CastSpell or
                         CampScreenMode.CastTarget)
                {
                    session.MoveCastAction(1);
                }
                else
                {
                    session.MoveSelection(1);
                }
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
            if (Pressed(keyboard, Keys.PageUp))
            {
                session.MoveDisplayPage(-1);
            }
            if (Pressed(keyboard, Keys.PageDown))
            {
                session.MoveDisplayPage(1);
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
        if (session is null)
        {
            return;
        }
        var before = session.Mode;
        session.Type(args.Character);
        if (session.Mode != before)
        {
            textInputChangedMode = true;
        }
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
        // An effect item's combat-only prompt stays over the item sheet.
        var itemUseSheet = session.ItemUseSheet;
        var spellMenu = itemUseSheet is null && session.Mode is
            CampScreenMode.Memorize or
            CampScreenMode.MemorizePendingConfirm or
            CampScreenMode.MemorizeConfirm or
            CampScreenMode.ScribePendingConfirm or
            CampScreenMode.ScribeConfirm or
            CampScreenMode.Scribe or
            CampScreenMode.CastSpell or
            CampScreenMode.CastCombatOnly or
            CampScreenMode.CastFireShield;
        var displayMenu =
            session.Mode == CampScreenMode.Display;
        var iconMenu =
            session.Mode == CampScreenMode.Icon;
        // camp.pas:141 RuleBookCheck starts with
        // Border.DrawWindowFrame(True), clearing the camp picture and the
        // party roster.
        var ruleBook =
            session.Mode == CampScreenMode.CopyProtection;
        if (session.Mode != CampScreenMode.View &&
            itemUseSheet is null &&
            !spellMenu &&
            !displayMenu &&
            !iconMenu &&
            !ruleBook)
        {
            frameRenderer.DrawViewFrame(
                spriteBatch,
                screen,
                session.TopJunctions.First,
                session.TopJunctions.Second,
                session.TopJunctions.Third);
            DrawCampPicture(spriteBatch);
            DrawParty(screen);
        }
        else if (spellMenu && session.SpellMenuUsesTitleInset)
        {
            frameRenderer.DrawTitleInset(
                spriteBatch,
                screen,
                session.TopJunctions.First,
                session.TopJunctions.Second,
                session.TopJunctions.Third);
            DrawSpellMenuTitle(screen);
        }
        else if (spellMenu)
        {
            frameRenderer.DrawMemorizeFrame(
                spriteBatch,
                screen,
                session.TopJunctions.First,
                session.TopJunctions.Second,
                session.TopJunctions.Third);
            DrawSpellMenuTitle(screen);
        }
        else if (displayMenu || iconMenu || ruleBook)
        {
            frameRenderer.DrawWindowFrame(
                spriteBatch,
                screen,
                plainMiddle: true,
                junction0: session.TopJunctions.First,
                junction1: session.TopJunctions.Second,
                junction2: session.TopJunctions.Third);
        }

        if (session.Mode == CampScreenMode.Icon &&
            session.Appearance is { } appearance)
        {
            DrawCharacterAppearance(
                spriteBatch,
                screen,
                appearance);
        }
        else if ((session.Mode == CampScreenMode.View
                     ? session.CharacterView
                     : itemUseSheet) is { } characterView)
        {
            MonoGameMainMenu.DrawCharacterView(
                spriteBatch,
                screen,
                characterView,
                frameRenderer,
                session.Session.Party,
                characterViewConfirmation,
                baseItems,
                session.TopJunctions);
            viewToast.Draw(screen, 10);
        }

        else if (session.Mode ==
            CampScreenMode.CopyProtection &&
            session.CopyProtectionQuestion is { } question)
        {
            DrawRuleBookQuestion(screen, question);
        }
        else if (session.Mode is
                 CampScreenMode.RestMenu or
                 CampScreenMode.Resting or
                 CampScreenMode.RestStopConfirm)
        {
            DrawRestTime(screen);
        }
        else if (session.Mode == CampScreenMode.Display)
        {
            for (var index = 0;
                 index < session.DisplayPageLines.Count;
                 index++)
            {
                var selected =
                    index == session.DisplaySelectionRow;
                screen.Write(
                    1,
                    4 + index,
                    selected
                        ? (byte)0
                        : session.IsDisplayHeading(index)
                            ? (byte)11
                            : (byte)10,
                    selected ? (byte)15 : (byte)0,
                    session.DisplayPageLines[index]);
            }
        }
        else if (session.Mode is
                 CampScreenMode.CastSpell or
                 CampScreenMode.CastCombatOnly)
        {
            // SpellMenu's list stays up under the combat-only prompt.
            var row = 5;
            byte? lastLevel = null;
            foreach (var (cast, count, index) in
                     session.CastRows.Select(
                         (row, index) =>
                             (row.Selection, row.Count, index)))
            {
                var definition = KnownSpellDefinitions.All[
                    cast.Spell.Value - 1];
                if (lastLevel != definition.Level)
                {
                    screen.Write(
                        3,
                        row++,
                        13,
                        0,
                        SpellMenuRow.Header(
                            definition.Level).LevelName);
                    lastLevel = definition.Level;
                }
                screen.Write(
                    4,
                    row++,
                    index == session.CastListSelection
                        ? (byte)0
                        : (byte)10,
                    index == session.CastListSelection
                        ? (byte)15
                        : (byte)0,
                    count > 1
                        ? $"{definition.Name} ({count})"
                        : definition.Name);
                if (row > 15)
                {
                    break;
                }
            }
        }
        else if (session.Mode is
                 CampScreenMode.Memorize or
                 CampScreenMode.MemorizePendingConfirm or
                 CampScreenMode.MemorizeConfirm or
                 CampScreenMode.Scribe or
                 CampScreenMode.ScribePendingConfirm or
                 CampScreenMode.ScribeConfirm)
        {
            var row = 5;
            foreach (var spell in session.MemorizeSpellRows)
            {
                var active =
                    (session.Mode is CampScreenMode.Memorize or
                        CampScreenMode.Scribe) &&
                    !spell.IsHeader &&
                    spell.Entry == (session.Mode ==
                        CampScreenMode.Scribe
                        ? session.SpellEntries[
                            session.Selection]
                        : session.SelectedMemorizeEntry);
                screen.Write(
                    spell.IsHeader ? 3 : 4,
                    row++,
                    active
                        ? (byte)0
                        : spell.IsHeader
                            ? (byte)13
                            : (byte)10,
                    active ? (byte)15 : (byte)0,
                    Truncate(
                        spell.IsHeader
                            ? spell.LevelName
                            : KnownSpellDefinitions.All[
                                spell.Entry!.Spell.Value - 1].Name,
                        34));
                if (row > 15)
                {
                    break;
                }
            }
            if (session.Mode is CampScreenMode.Memorize or
                CampScreenMode.Scribe)
            {
                row = 18;
                foreach (var line in session.MemorizeSlotLines)
                {
                    screen.Write(
                        1,
                        row++,
                        10,
                        0,
                        Truncate(line, 38));
                }
            }
        }
        else
        {
            DrawOptions(screen);
        }

        if (session.Mode == CampScreenMode.Speed)
        {
            screen.Write(
                1,
                18,
                10,
                0,
                Truncate(session.Status, 38));
        }
        else if (session.Mode != CampScreenMode.Commands &&
                 session.Mode is not CampScreenMode.SaveSlot and not
                     CampScreenMode.ConfirmQuitAfterSave and not
                     CampScreenMode.View and not
                     CampScreenMode.Icon and not
                     CampScreenMode.Memorize and not
                     CampScreenMode.Display and not
                     CampScreenMode.CopyProtection)
        {
            screen.Write(
                1,
                20,
                10,
                0,
                Truncate(session.Status, 38));
        }
        if (session.RestMessage is { } restMessage)
        {
            DrawRestMessage(screen, restMessage);
        }
        if (session.CombatOnlyPrompt is { } prompt)
        {
            if (itemUseSheet is not null)
            {
                // viewchar.pas:791 cleared the message window after
                // "uses an item"; magic.pas:925-926 / 929-930 print here.
                screen.ClearArea(1, 18, 38, 5);
            }
            screen.Write(1, 19, 10, 0, Truncate(prompt.First, 38));
            screen.Write(1, 20, 10, 0, prompt.Second);
        }
        if (session.CastMessages.Count > 0)
        {
            var message =
                session.CastMessages[session.CastMessageIndex];
            if (session.Mode == CampScreenMode.View)
            {
                // charhlp.pas:PrintCreatureMessage clears the message
                // window (1,18)-(38,22) over the item sheet first.
                screen.ClearArea(1, 18, 38, 5);
            }
            screen.Write(
                1,
                19,
                11,
                0,
                message.Character);
            if (message.Cast)
            {
                screen.Write(
                    message.Character.Length + 2,
                    19,
                    10,
                    0,
                    message.Detail);
                screen.Write(
                    1,
                    20,
                    10,
                    0,
                    message.Spell);
            }
            else
            {
                screen.Write(
                    1,
                    20,
                    10,
                    0,
                    message.Detail);
            }
            if (message.Item is { } itemLine)
            {
                // viewchar.pas:790: PrintItemString(..., 1, 22, ...).
                screen.Write(
                    1,
                    22,
                    10,
                    0,
                    Truncate(itemLine, 38));
            }
        }
        if (session.Mode != CampScreenMode.View)
        {
            DrawBottomLine(screen);
        }
    }

    private void DrawCharacterAppearance(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen,
        CharacterAppearanceSession appearance)
    {
        screen.Write(8, 6, 15, 0, "old");
        screen.Write(3, 10, 15, 0, "ready   action");
        screen.Write(8, 12, 15, 0, "new");
        screen.Write(3, 16, 15, 0, "ready   action");
        DrawAppearanceSprite(
            spriteBatch,
            24,
            48,
            appearance.OriginalHead,
            appearance.OriginalBody,
            appearance.OriginalColors,
            appearance.OriginalSize,
            0);
        DrawAppearanceSprite(
            spriteBatch,
            96,
            48,
            appearance.OriginalHead,
            appearance.OriginalBody,
            appearance.OriginalColors,
            appearance.OriginalSize,
            1);
        DrawAppearanceSprite(
            spriteBatch,
            24,
            96,
            appearance.Character.Appearance.IconHead,
            appearance.Character.Appearance.IconBody,
            appearance.Character.Appearance.IconColors,
            appearance.Character.Appearance.IconSize,
            0);
        DrawAppearanceSprite(
            spriteBatch,
            96,
            96,
            appearance.Character.Appearance.IconHead,
            appearance.Character.Appearance.IconBody,
            appearance.Character.Appearance.IconColors,
            appearance.Character.Appearance.IconSize,
            1);
    }

    private void DrawAppearanceSprite(
        SpriteBatch spriteBatch,
        int x,
        int y,
        byte head,
        byte body,
        IReadOnlyList<byte> colors,
        byte size,
        int frame)
    {
        DrawAppearanceCursor(spriteBatch, x, y);
        if (spriteResources?.HeadLoader is null ||
            spriteResources.BodyLoader is null)
        {
            return;
        }
        var actionOffset = frame == 0 ? 0 : 128;
        var sizeOffset = size == 2 ? 64 : 0;
        var entryOffset = checked(actionOffset + sizeOffset);
        var key =
            $"{head}:{body}:{size}:{string.Join(',', colors)}:{frame}";
        if (!appearanceTextures.TryGetValue(key, out var texture))
        {
            try
            {
                var bodyPicture = spriteResources.BodyLoader(
                    checked((byte)(body + entryOffset)));
                var composed = CombatSpriteCompositor.ComposeWithOpacity(
                    bodyPicture,
                    spriteResources.HeadLoader(
                        checked((byte)(head + entryOffset))),
                    colors,
                    0);
                var pixels = new Color[composed.Pixels.Length];
                for (var index = 0;
                     index < composed.Pixels.Length;
                     index++)
                {
                    pixels[index] = composed.Opacity[index]
                        ? EgaPalette.Color(composed.Pixels[index])
                        : Color.Transparent;
                }
                texture = new(
                    spriteBatch.GraphicsDevice,
                    bodyPicture.PixelWidth,
                    bodyPicture.Height);
                texture.SetData(pixels);
                appearanceTextures[key] = texture;
            }
            catch (Exception exception) when (
                exception is KeyNotFoundException or
                    InvalidDataException or
                    EndOfStreamException or
                    FormatException or
                    OverflowException)
            {
                return;
            }
        }
        spriteBatch.Draw(
            texture,
            new Rectangle(x, y, texture.Width, texture.Height),
            Color.White);
    }

    private void DrawAppearanceCursor(
        SpriteBatch spriteBatch,
        int x,
        int y)
    {
        if (spriteResources?.GenericLoader is null)
        {
            return;
        }
        const string key = "cursor:25";
        if (!appearanceTextures.TryGetValue(key, out var texture))
        {
            try
            {
                var cursor = spriteResources.GenericLoader(25);
                var source = cursor.Frames[0];
                var pixels = source
                    .Select(color => color == 0
                        ? Color.Transparent
                        : EgaPalette.Color(color))
                    .ToArray();
                texture = new(
                    spriteBatch.GraphicsDevice,
                    cursor.PixelWidth,
                    cursor.Height);
                texture.SetData(pixels);
                appearanceTextures[key] = texture;
            }
            catch (Exception exception) when (
                exception is KeyNotFoundException or
                    InvalidDataException or
                    EndOfStreamException or
                    FormatException or
                    OverflowException)
            {
                return;
            }
        }
        spriteBatch.Draw(
            texture,
            new Rectangle(x, y, texture.Width, texture.Height),
            Color.White);
    }

    /// <summary>
    /// camp.pas:146-162: the RuleBookCheck question, in LightGreen.
    /// </summary>
    private static void DrawRuleBookQuestion(
        MonoGameTextScreen screen,
        RuleBookQuestion question)
    {
        const byte lightGreen = 10;
        screen.Write(3, 2, lightGreen, 0, " what is word # ");
        screen.Write(19, 2, lightGreen, 0, $"{question.WordNumber}    ");
        screen.Write(3, 4, lightGreen, 0, " after the heading ");
        screen.Write(3, 6, lightGreen, 0, $"\"{question.Heading}\"");
        screen.Write(
            3,
            8,
            lightGreen,
            0,
            question.Journal
                ? $" (journal, page {question.PageNumber})?     "
                : $" (rule book, page {question.PageNumber})?     ");
    }

    private void DrawRestTime(MonoGameTextScreen screen)
    {
        if (session!.RestTimeDisplay is not { } display)
        {
            return;
        }
        screen.Write(1, 17, 10, 0, "Rest Time:");
        screen.Write(
            12,
            17,
            RestTimeColor(display, RestTimeField.Days),
            0,
            display.Days);
        screen.Write(14, 17, 10, 0, ":");
        screen.Write(
            15,
            17,
            RestTimeColor(display, RestTimeField.Hours),
            0,
            display.Hours);
        screen.Write(17, 17, 10, 0, ":");
        screen.Write(
            18,
            17,
            RestTimeColor(display, RestTimeField.Minutes),
            0,
            display.Minutes);
    }

    private static byte RestTimeColor(
        RestTimeDisplay display,
        RestTimeField field) =>
        display.Highlight == field
            ? (byte)15
            : (byte)10;

    private static void DrawRestMessage(
        MonoGameTextScreen screen,
        CampRestMessage message)
    {
        if (message.Kind is CampRestMessageKind.CreatureMessage or
            CampRestMessageKind.Sound)
        {
            DrawRestCreatureMessage(screen, message);
            return;
        }
        if (message.Kind == CampRestMessageKind.BottomLine)
        {
            // charhlp.pas:965-971 PrintBottomLine: row 24 cleared, the text
            // in light green from column 0.
            screen.Write(0, 24, 0, 0, new string(' ', 40));
            screen.Write(0, 24, 10, 0, Truncate(message.Text, 40));
            return;
        }
        if (message.Kind != CampRestMessageKind.SpellCompleted)
        {
            screen.Write(
                1,
                19,
                message.Kind == CampRestMessageKind.Interrupted
                    ? (byte)15
                    : (byte)10,
                0,
                message.Text);
            return;
        }

        var name = message.Character ?? string.Empty;
        screen.Write(
            1,
            19,
            message.CharacterOutOfPlay
                ? (byte)12
                : (byte)11,
            0,
            name);
        screen.Write(name.Length + 2, 19, 10, 0, message.Text);
        screen.Write(
            1,
            20,
            10,
            0,
            message.Spell ?? string.Empty);
    }

    /// <summary>
    /// charhlp.pas:973-994 PrintCreatureMessage while resting: CampRest sets
    /// noBorder (gametime.pas:514), so the window top is row 18
    /// (charhlp.pas:982-985). Rows 18-22 are cleared, the name goes on row 19
    /// and the light-green text wraps from row 20.
    /// </summary>
    private static void DrawRestCreatureMessage(
        MonoGameTextScreen screen,
        CampRestMessage message)
    {
        const int width = 38;
        for (var row = 18; row <= 22; row++)
        {
            screen.Write(1, row, 0, 0, new string(' ', width));
        }
        screen.Write(
            1,
            19,
            message.CharacterOutOfPlay ? (byte)12 : (byte)11,
            0,
            Truncate(message.Character ?? string.Empty, width));
        var textRow = 20;
        foreach (var line in restMessageLayout.Wrap(message.Text, width))
        {
            if (textRow > 22)
            {
                break;
            }
            screen.Write(1, textRow++, 10, 0, line);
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
            CampScreenMode.SaveSlot or
            CampScreenMode.MemorizePendingConfirm or
            CampScreenMode.MemorizeConfirm or
            // SelectChar's choice is the roster plus a bottom-line menu.
            CampScreenMode.CastTarget;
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

    /// <summary>
    /// viewchar.pas:SpellMenu lines 1145-1146: the possessive name
    /// (charhlp.pas:DisplayCreatureName, lines 1004-1018: light red out
    /// of play, else light cyan outside combat) at (1,1), then the menu
    /// title in light green at column Length(name) + 4.
    /// </summary>
    private void DrawSpellMenuTitle(MonoGameTextScreen screen)
    {
        if (session!.SpellMenuTitle is not { } title ||
            session.Session.Party.Current is not { } character)
        {
            return;
        }
        var name = character.Identity.Name;
        var nameColor = character.InPlay ? (byte)11 : (byte)12;
        screen.Write(1, 1, nameColor, 0, Truncate(name, 34));
        screen.Write(1 + name.Length, 1, nameColor, 0, "'s");
        if (name.Length + 4 < 40)
        {
            screen.Write(
                name.Length + 4,
                1,
                10,
                0,
                Truncate(title, 40 - name.Length - 4));
        }
    }

    private void DrawParty(
        MonoGameTextScreen screen)
    {
        MonoGamePresentationHelpers.DrawPartyRoster(
            screen,
            session!.Session.Party,
            // charhlp.pas:SelectChar line 1700 redraws the roster with
            // the target cursor highlighted, not the caster.
            session.CastTargetHighlight ??
                session.Session.Party.Current,
            baseItems,
            panelColumn: 17);
        screen.Write(
            17,
            15,
            10,
            0,
            session.PositionAndTime);

        if (session.Mode == CampScreenMode.Commands &&
            session.CampEntryMessageVisible)
        {
            screen.Write(
                1,
                18,
                10,
                0,
                "The party makes camp...");
        }
    }

    private void DrawCampPicture(SpriteBatch spriteBatch)
    {
        if (pictureSource is null)
        {
            return;
        }
        pictureTexture ??=
            MonoGamePresentationHelpers.RenderPicture(
                spriteBatch.GraphicsDevice,
                pictureSource);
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

    private int CurrentPictureFrame()
    {
        if (pictureSource is null ||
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
        if (session!.Mode == CampScreenMode.CopyProtection)
        {
            // camp.pas:164 readString('Enter ', Yellow, Black, 20):
            // textrend.pas:420-431 writes the query at column 0 of the
            // prompt row and echoes each key in White from column
            // Length(query) + 1.
            const string query = "Enter ";
            screen.Write(0, 24, 14, 0, query);
            screen.Write(
                query.Length + 1,
                24,
                15,
                0,
                session.TextInput);
            return;
        }
        if (session!.Mode == CampScreenMode.Display)
        {
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                session.DisplayActions,
                session.DisplayActionSelection);
            return;
        }
        if (session!.Mode is CampScreenMode.RestMenu or
            CampScreenMode.Resting)
        {
            if (session.RestMenuVisible)
            {
                MonoGamePresentationHelpers.DrawHorizontalOptions(
                    screen,
                    session.Options,
                    session.RestActionSelection);
            }
            return;
        }
        if (session.Mode == CampScreenMode.RestStopConfirm)
        {
            const string query = "Stop Resting? ";
            screen.Write(0, 24, 13, 0, query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                session.Options,
                session.Selection,
                query.Length);
            return;
        }
        if (session!.Mode == CampScreenMode.Memorize)
        {
            screen.Write(
                0,
                24,
                13,
                0,
                "Choose Spell: ");
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                ["Memorize", "Exit"],
                session.MemorizeActionSelection,
                "Choose Spell: ".Length);
            return;
        }
        if (session.CombatOnlyPrompt is { } combatOnly)
        {
            // magic.pas:927/931 YesNoMenu(query, LightMagenta, ...).
            screen.ClearArea(0, 24, 40, 1);
            screen.Write(0, 24, 13, 0, combatOnly.Query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                session.Options,
                session.Selection,
                combatOnly.Query.Length);
            return;
        }
        if (session.Mode == CampScreenMode.CastTarget)
        {
            // charhlp.pas:SelectChar line 1704: MenuHorizontal(query +
            // ' ', 'Select Exit', LightMagenta, LightGreen, White, ...).
            const string query = CampScreenSession.CastTargetQuery;
            screen.Write(0, 24, 13, 0, query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                CampScreenSession.CastTargetActions,
                session.CastTargetActionSelection,
                query.Length);
            return;
        }
        if (session.Mode == CampScreenMode.CastSpell)
        {
            const string query = "Choose Spell: ";
            screen.Write(0, 24, 13, 0, query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                ["Cast", "Exit"],
                session.CastActionSelection,
                query.Length);
            return;
        }
        if (session!.Mode == CampScreenMode.SaveSlot)
        {
            const string query = "Save Which Game: ";
            screen.Write(0, 24, 13, 0, query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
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
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                session.Options,
                session.Selection,
                query.Length);
            return;
        }
        if (session.Mode is CampScreenMode.MemorizePendingConfirm or
            CampScreenMode.MemorizeConfirm or
            CampScreenMode.ScribePendingConfirm or
            CampScreenMode.ScribeConfirm)
        {
            var query = session.Mode is
                    CampScreenMode.ScribePendingConfirm or
                    CampScreenMode.ScribeConfirm
                ? "Scribe these spells? "
                : "Memorize these spells? ";
            screen.Write(0, 24, 14, 0, query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                session.Options,
                session.Selection,
                query.Length);
            return;
        }
        if (session.Mode == CampScreenMode.Icon &&
            session.Appearance is { } appearance)
        {
            if (appearance.Mode == CharacterAppearanceMode.Confirmation)
            {
                const string query = "Is this icon ok? ";
                screen.Write(0, 24, 13, 0, query);
                MonoGamePresentationHelpers.DrawHorizontalOptions(
                    screen,
                    appearance.Options,
                    appearance.Selection,
                    query.Length);
            }
            else
            {
                MonoGamePresentationHelpers.DrawHorizontalOptions(
                    screen,
                    appearance.Options,
                    appearance.Selection);
            }
            return;
        }
        if (session.Mode == CampScreenMode.Scribe)
        {
            const string query = "Choose Spell: ";
            screen.Write(0, 24, 13, 0, query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
                screen,
                ["Scribe", "Exit"],
                session.ScribeActionSelection,
                query.Length);
            return;
        }
        if (session.Mode == CampScreenMode.Speed)
        {
            const string query = "Game Speed: ";
            screen.Write(0, 24, 13, 0, query);
            MonoGamePresentationHelpers.DrawHorizontalOptions(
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
                    CampScreenMode.SaveSlot =>
                        "Save in slot A-J  Esc Cancel",
                    _ => "Select  Enter  Esc Exit",
                },
                38));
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
