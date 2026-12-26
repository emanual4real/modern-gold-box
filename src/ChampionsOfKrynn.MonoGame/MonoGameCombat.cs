using Krynn.Core.Combat;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Presentation.Combat;
using ChampionsOfKrynn.Presentation.MainMenu;
using ChampionsOfKrynn.Presentation.Characters;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Core;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Core.Exploration;
using ChampionsOfKrynn.Formats.Presentation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ModernGoldBox.Presentation;
using ChampionsOfKrynn.Core.Audio;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameCombat
{
    private readonly MonoGameFrameRenderer frameRenderer;
    private CombatScreenSession? session;
    // Kept for as long as the game runs (CS-6).
    private readonly QuickFightMagic quickFightMagic = new();
    private readonly InputEdgeTracker<Keys> input = new();
    private GraphicsDevice? graphics;
    private Texture2D? dungeonTileAtlas;
    private Texture2D? wildernessTileAtlas;
    private Texture2D? randomTileAtlas;
    private DaxPicture? dungeonTiles;
    private DaxPicture? wildernessTiles;
    private DaxPicture? randomTiles;
    private bool activeWilderness;
    private MonoGameCombatSpriteResources? sprites;
    private readonly Dictionary<string, Texture2D>
        spriteCache = [];
    private readonly HashSet<string> missingSprites = [];
    private string? spriteLoadError;
    private int automaticFrames;
    private bool automatic;
    private readonly CombatOpeningLine openingLine = new();
    private Action<ushort>? soundCommand;
    private int presentedActionCount;
    private int presentedRoundEventCount;
    // Creatures out of play in the rules whose icon the presentation still
    // draws: until their CreatureDowned step starts (cbtmap.pas:541 erases
    // the icon first), or until their PutOutOfPlayWithStatus message ends
    // (fxengine.pas:670).
    private readonly HashSet<CharacterId> heldIcons = [];
    // Movers the rules have already stepped whose attacks of opportunity
    // are still being shown: drawn on the cell they leave until their
    // move step starts (combat.pas:484-488, cbtacts.pas:420-425).
    private readonly Dictionary<CharacterId, DeferredStep> deferredSteps = [];
    // The terrain a party body covers, shown until its CreatureDowned step
    // ends: the corpse is drawn only after PauseOnly (cbtmap.pas:556-565).
    private readonly Dictionary<CharacterId, (CombatPosition Position, byte TerrainId)> heldTerrain = [];
    private double animationRemaining;
    private CombatMovingIconPlan? currentFlight;
    private CombatFireBurst? currentBurst;
    private readonly IRandom burstRandom = new SystemRandom();
    private readonly CombatCreatureInfoPanel infoPanel = new();
    private object? livePanelKey;
    private (Keys Key, bool Alternate)? bufferedComputerTurnKey;
    private (int First, int Second, int Third) topJunctions;

    public MonoGameCombat(DaxPicture? borderSymbols = null)
    {
        frameRenderer = new(borderSymbols);
    }
    private Texture2D? pixel;
    private readonly CombatPresentationCueService presentationCues =
        new();
    private readonly CombatViewportState viewport = new();
    private readonly TextRevealState statusText =
        new(33);
    private readonly TextWindowLayout textLayout = new();
    private readonly TextRevealState characterViewConfirmation =
        new(60);
    private readonly MonoGameStatusToast viewToast = new();
    private readonly Queue<QueuedAction> pendingActions = new();
    private CombatEncounterAction? heldAction;
    private double presentationHold;
    private readonly Queue<CombatMessageStep> pendingMessages = new();
    private CombatMessageStep? currentMessage;
    private string? bottomLine;
    private double bottomLineRemaining;
    private double messageRemaining;
    private double messageElapsed;
    private BaseItemCatalog? baseItems;
    private readonly InputBindings<CombatPresentationAction, Keys>
        controls = new(
        [
            // menucore.pas:253-263: horizontal menus cycle the
            // highlighted option with LEFT/RIGHT, wrapping at both ends.
            (CombatPresentationAction.Previous,
                new[] { Keys.Up, Keys.Left }),
            (CombatPresentationAction.Next,
                new[] { Keys.Down, Keys.Right }),
            (CombatPresentationAction.Activate,
                new[] { Keys.Enter }),
            (CombatPresentationAction.Cancel,
                new[] { Keys.Escape }),
            (CombatPresentationAction.ManualAim,
                new[] { Keys.Space }),
            (CombatPresentationAction.CursorUp,
                new[] { Keys.Up, Keys.W }),
            (CombatPresentationAction.CursorDown,
                new[] { Keys.Down, Keys.S }),
            (CombatPresentationAction.CursorLeft,
                new[] { Keys.Left, Keys.A }),
            (CombatPresentationAction.CursorRight,
                new[] { Keys.Right, Keys.D }),
        ]);

    public bool Started => session is not null;

    public bool ReturnRequested =>
        session?.ReturnRequested == true;

    public CombatOutcome Outcome =>
        session?.Outcome ??
        throw new InvalidOperationException(
            "Combat has not produced an outcome.");

    public void Initialize(GraphicsDevice device)
    {
        graphics =
            device ?? throw new ArgumentNullException(nameof(device));
        pixel = new(device, 1, 1);
        pixel.SetData([Color.White]);
    }

    public void SetSoundCommand(
        Action<ushort>? command) =>
        soundCommand = command;

    public void SetInputBinding(
        CombatPresentationAction action,
        params Keys[] keys) =>
        controls.Set(action, keys);

    public void SetStatusCharactersPerSecond(
        double charactersPerSecond) =>
        statusText.SetCharactersPerSecond(
            charactersPerSecond);

    public CombatEncounterResult Result =>
        session?.Result ??
        throw new InvalidOperationException(
            "Combat has not produced a result.");

    public IReadOnlyList<CombatantState> Combatants =>
        session?.Combatants ??
        throw new InvalidOperationException(
            "Combat has not started.");

    /// <summary>
    /// A testing aid, not source behavior: presentation timers run this
    /// many times slower (developer.combatPresentationSlowdown).
    /// </summary>
    public double PresentationSlowdown
    {
        get => presentationSlowdown;
        init => presentationSlowdown = value is >= 1 and <= 20
            ? value
            : throw new ArgumentOutOfRangeException(
                nameof(value),
                value,
                "The presentation slowdown must be from 1 to 20.");
    }

    private readonly double presentationSlowdown = 1;

    public byte GameDelay =>
        session?.GameDelay ??
        throw new InvalidOperationException(
            "Combat has not started.");

    public bool SessionAttackedAlly =>
        session?.AttackedAlly ??
        throw new InvalidOperationException(
            "Combat has not started.");

    public void Start(
        Party party,
        EclEncounterState encounter,
        IEclCreatureCatalog catalog,
        ExplorationMapState mapState,
        BaseItemCatalog? itemCatalog,
        KeyboardState keyboard,
        bool automatic = false,
        byte gameDelay = 0,
        byte hostileMoraleBase = 0,
        byte partyMovementModifier = 0,
        bool overland = false,
        OverlandFacing overlandFacing = OverlandFacing.North,
        (int First, int Second, int Third) topJunctions =
            default,
        GameClock? clock = null,
        Func<(int First, int Second, int Third)>? advanceTopJunctions =
            null,
        bool developerUnlocked = false,
        bool antiMagic = false,
        ZoneThac0Modifiers zoneThac0 = default)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        // combatst.pas:829-830 (ClearBottomLine and pauseOnly) ran before
        // Start (KrynnGame, CombatStartPause). Line 831 prints the
        // opening line, which stays on row 24 under the combat screen.
        // PORT DEFECT: combatst.pas:831-851: the source shows the line over
        // the screen before the battle while the combat tiles, creatures
        // and placement load. The port loads within one frame, so the line
        // first shows on the combat screen.
        openingLine.Begin();
        session = new(
            party,
            encounter,
            catalog,
            new SystemRandom(),
            mapState,
            itemCatalog,
            automatic,
            gameDelay,
            hostileMoraleBase,
            partyMovementModifier,
            overland,
            overlandFacing,
            clock,
            advanceTopJunctions is null
                ? null
                : () => this.topJunctions = advanceTopJunctions(),
            developerUnlocked,
            antiMagic,
            quickFightMagic,
            zoneThac0);
        activeWilderness = overland;
        baseItems = itemCatalog;
        viewToast.Reset();
        characterViewConfirmation.SetText(string.Empty);
        this.topJunctions = topJunctions;
        // Computer turns are shown one pass at a time so keys pressed
        // during them reach CheckKeystroke (combatai.pas:606-648).
        session.PaceComputerTurns = !automatic;
        session.Activate();
        this.automatic = automatic;
        automaticFrames = 0;
        presentedActionCount = 0;
        presentedRoundEventCount = 0;
        heldIcons.Clear();
        heldTerrain.Clear();
        deferredSteps.Clear();
        pendingActions.Clear();
        heldAction = null;
        presentationHold = 0;
        pendingMessages.Clear();
        currentMessage = null;
        bottomLine = null;
        bottomLineRemaining = 0;
        messageRemaining = 0;
        messageElapsed = 0;
        animationRemaining = 0;
        currentFlight = null;
        infoPanel.Reset();
        livePanelKey = null;
        viewport.Reset();
        input.Reset(keyboard.GetPressedKeys());
        spriteLoadError = null;
        missingSprites.Clear();
        // The same picture id is another picture on another disk.
        foreach (var sprite in spriteCache.Values)
        {
            sprite.Dispose();
        }
        spriteCache.Clear();
    }

    public void SetTiles(
        DaxPicture? dungeon,
        DaxPicture? wilderness,
        DaxPicture? random)
    {
        if (!ReferenceEquals(dungeonTiles, dungeon))
        {
            dungeonTileAtlas?.Dispose();
            dungeonTileAtlas = null;
        }
        if (!ReferenceEquals(randomTiles, random))
        {
            randomTileAtlas?.Dispose();
            randomTileAtlas = null;
        }
        dungeonTiles = dungeon;
        if (!ReferenceEquals(wildernessTiles, wilderness))
        {
            wildernessTileAtlas?.Dispose();
            wildernessTileAtlas = null;
        }
        wildernessTiles = wilderness;
        randomTiles = random;
    }

    public void SetSprites(
        MonoGameCombatSpriteResources? resources) =>
        sprites = resources;

    public void Reset()
    {
        openingLine.Overwritten();
        session = null;
        baseItems = null;
        viewToast.Reset();
        characterViewConfirmation.SetText(string.Empty);
        statusText.SetText(string.Empty);
        statusText.CompleteImmediately();
        automatic = false;
        automaticFrames = 0;
        presentedActionCount = 0;
        presentedRoundEventCount = 0;
        heldIcons.Clear();
        heldTerrain.Clear();
        deferredSteps.Clear();
        pendingActions.Clear();
        heldAction = null;
        presentationHold = 0;
        pendingMessages.Clear();
        currentMessage = null;
        bottomLine = null;
        bottomLineRemaining = 0;
        messageRemaining = 0;
        messageElapsed = 0;
        animationRemaining = 0;
        currentFlight = null;
        infoPanel.Reset();
        livePanelKey = null;
        viewport.Reset();
        input.Reset([]);
        spriteLoadError = null;
    }

    public void Dispose()
    {
        dungeonTileAtlas?.Dispose();
        randomTileAtlas?.Dispose();
        foreach (var sprite in spriteCache.Values)
        {
            sprite.Dispose();
        }
        spriteCache.Clear();
        dungeonTileAtlas = null;
        randomTileAtlas = null;
        pixel?.Dispose();
        pixel = null;
        graphics = null;
    }

    public void Update(
        GameTime gameTime,
        KeyboardState keyboard)
    {
        UpdateCombat(gameTime, keyboard);
        // Any input can act and end the turn. Queue what it did before
        // the next Draw: until then nothing counts as presenting, and the
        // view would jump to the next creature ahead of the animations.
        ObserveActions();
    }

    private void UpdateCombat(
        GameTime gameTime,
        KeyboardState keyboard)
    {
        if (session is null)
        {
            return;
        }
        statusText.SetText(session.Status);
        statusText.Advance(
            gameTime.ElapsedGameTime.TotalSeconds);
        input.Update(keyboard.GetPressedKeys());
        // The original prints and animates each action before reading the
        // next key, so input waits while actions are being presented.
        // Every input path (the command menu, the character sheet's Use,
        // automatic play) can add actions, so look for them each frame.
        QueueNewActions();
        var alternateHeld =
            keyboard.IsKeyDown(Keys.LeftAlt) ||
            keyboard.IsKeyDown(Keys.RightAlt);
        if (session.ComputerTurnWaiting &&
            FirstBufferedKey() is { } typed &&
            session.PressComputerTurnKey(
                ComputerTurnKey(typed, alternateHeld)))
        {
            // Keys typed while a computer turn is shown wait in the
            // keyboard buffer for its next CheckKeystroke. Keep the raw
            // key: if no check reads it, the command menu does.
            bufferedComputerTurnKey = (typed, alternateHeld);
        }
        var presentationSeconds =
            gameTime.ElapsedGameTime.TotalSeconds / presentationSlowdown;
        if (AdvancePresentation(presentationSeconds))
        {
            // combat.pas:309-312: once a command that did not end the turn
            // is done, the panel shows the creature again.
            livePanelKey = null;
            return;
        }
        if (AdvanceBottomLine(presentationSeconds))
        {
            livePanelKey = null;
            return;
        }
        if (session.Completed)
        {
            // eclvm.pas:957: PostCombat follows the battle with no key
            // press, once its last actions and messages have played.
            session.Activate();
            return;
        }
        if (session.ComputerTurnWaiting)
        {
            // The pass shown is over: the computer takes its next one.
            session.AdvanceComputerTurn();
            ObserveActions();
            return;
        }
        UpdateLivePanel();
        if (automatic)
        {
            if (++automaticFrames >= 18)
            {
                automaticFrames = 0;
                session.AdvanceAutomatic();
                ObserveActions();
            }
            return;
        }
        if (session.Mode == CombatScreenMode.View)
        {
            UpdateView(gameTime);
            return;
        }
        var alternate =
            keyboard.IsKeyDown(Keys.LeftAlt) ||
            keyboard.IsKeyDown(Keys.RightAlt);
        if (session.Mode == CombatScreenMode.Commands &&
            session.TakeMenuKey() != CombatAiKey.None &&
            bufferedComputerTurnKey is { } waiting)
        {
            // combat.pas:354: MenuHorizontal reads the key still waiting
            // from the computer turn as its first key.
            bufferedComputerTurnKey = null;
            input.Inject(waiting.Key);
            alternate |= waiting.Alternate;
        }
        if (session.Mode == CombatScreenMode.Commands)
        {
            if (alternate &&
                (input.IsPressed(Keys.Q) ||
                 input.IsPressed(Keys.A)))
            {
                session.EnablePartyQuickFight();
                ObserveActions();
            }
            else if (alternate &&
                     input.IsPressed(Keys.M))
            {
                session.ToggleMagic();
            }
            else if (alternate &&
                     input.IsPressed(Keys.X))
            {
                // combat.pas:300-305.
                session.TryVictoryCheat();
                ObserveActions();
            }
            else if (input.IsPressed(Keys.Space))
            {
                session.ReleasePartyQuickFight();
            }
        }
        if (!alternate &&
            PressedHotkey() is { } hotkey &&
            session.ActivateHotkey(hotkey))
        {
            // MenuHorizontal returns on the hotkey; the next menu waits
            // for a fresh key, so nothing else reads this frame's keys.
            ObserveActions();
            return;
        }
        if (session.Mode == CombatScreenMode.ManualTarget)
        {
            // cbtacts.pas:1694-1706: the arrows, Home/PgUp/PgDn/End and
            // (reinterpret True) the digits 1 to 9 step the cursor; Space
            // and 5 (a space) recenter the view on it.
            if (PressedMoveDigit() is { } digit)
            {
                if (digit == '5')
                {
                    RecenterOnFocus();
                }
                else
                {
                    session.MoveByDigit(digit);
                }
            }
            if (input.IsPressed(Keys.Space))
            {
                RecenterOnFocus();
            }
            if (input.IsPressed(Keys.Home))
            {
                session.MoveManualTarget(-1, -1);
            }
            if (input.IsPressed(Keys.PageUp))
            {
                session.MoveManualTarget(1, -1);
            }
            if (input.IsPressed(Keys.PageDown))
            {
                session.MoveManualTarget(1, 1);
            }
            if (input.IsPressed(Keys.End))
            {
                session.MoveManualTarget(-1, 1);
            }
            if (Pressed(CombatPresentationAction.CursorUp))
            {
                session.MoveManualTarget(0, -1);
            }
            if (Pressed(CombatPresentationAction.CursorDown))
            {
                session.MoveManualTarget(0, 1);
            }
            if (Pressed(CombatPresentationAction.CursorLeft))
            {
                session.MoveManualTarget(-1, 0);
            }
            if (Pressed(CombatPresentationAction.CursorRight))
            {
                session.MoveManualTarget(1, 0);
            }
        }
        else if (session.Mode == CombatScreenMode.Move)
        {
            if (PressedMoveDigit() is { } digit)
            {
                session.MoveByDigit(digit);
            }
            else if (input.IsPressed(Keys.Home))
            {
                session.MoveCurrent(-1, -1);
            }
            else if (input.IsPressed(Keys.PageUp))
            {
                session.MoveCurrent(1, -1);
            }
            else if (input.IsPressed(Keys.PageDown))
            {
                session.MoveCurrent(1, 1);
            }
            else if (input.IsPressed(Keys.End))
            {
                session.MoveCurrent(-1, 1);
            }
            else if (Pressed(CombatPresentationAction.CursorUp))
            {
                session.MoveCurrent(0, -1);
            }
            else if (Pressed(CombatPresentationAction.CursorDown))
            {
                session.MoveCurrent(0, 1);
            }
            else if (Pressed(CombatPresentationAction.CursorLeft))
            {
                session.MoveCurrent(-1, 0);
            }
            else if (Pressed(CombatPresentationAction.CursorRight))
            {
                session.MoveCurrent(1, 0);
            }
        }
        else if (session.CastSpellMenu is not null)
        {
            // magic.pas:SpellSelection runs MenuVertical: Up/Down move
            // through the spells, Left/Right through the command row.
            if (input.IsPressed(Keys.Up))
            {
                session.MoveSelection(-1);
            }
            if (input.IsPressed(Keys.Down))
            {
                session.MoveSelection(1);
            }
            if (input.IsPressed(Keys.Left))
            {
                session.MoveCastAction(-1);
            }
            if (input.IsPressed(Keys.Right))
            {
                session.MoveCastAction(1);
            }
        }
        else if (session.Options.Count > 0)
        {
            if (Pressed(CombatPresentationAction.Previous))
            {
                session.MoveSelection(-1);
            }
            if (Pressed(CombatPresentationAction.Next))
            {
                session.MoveSelection(1);
            }
        }
        if (session.Mode is
                (CombatScreenMode.Target or
                 CombatScreenMode.CastTarget or
                 CombatScreenMode.UseTarget) &&
            Pressed(CombatPresentationAction.ManualAim))
        {
            session.BeginManualTarget();
        }
        if (Pressed(CombatPresentationAction.Activate))
        {
            session.Activate();
            ObserveActions();
        }
        if (Pressed(CombatPresentationAction.Cancel))
        {
            session.Cancel();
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
        if (session.Mode == CombatScreenMode.View &&
            session.CharacterView is { } view)
        {
            MonoGameMainMenu.DrawCharacterView(
                spriteBatch,
                screen,
                view,
                frameRenderer,
                session.Party,
                characterViewConfirmation,
                baseItems,
                topJunctions);
            viewToast.Draw(screen, 10);
            return;
        }
        if (session.CastSpellMenu is not null)
        {
            // Cast's SpellMenu(0, 1) and a scroll Use's SpellMenu(2, 1).
            DrawCastSpellMenu(spriteBatch, screen);
            return;
        }
        frameRenderer.DrawCombatFrame(
            spriteBatch,
            screen,
            topJunctions.First,
            topJunctions.Second,
            topJunctions.Third);
        // The session's action log (CombatScreenSession.ActionLog) is kept
        // but not drawn: the source shows no list once a battle ends.
        if (session.Combatants.Count > 0)
        {
            DrawBattlefield(spriteBatch, screen);
        }
        DrawMessage(screen);
        DrawAgingPage(screen);
        var rowLine = bottomLine is not null ||
            currentMessage?.BottomLine is not null ||
            session.ComputerMoveLine is not null;
        if (!Presenting &&
            session.ComputerTurnWaiting)
        {
            // combatai.pas:73: a computer creature's turn starts with
            // ClearBottomLine.
            openingLine.Overwritten();
        }
        if (!session.Completed &&
            (rowLine ||
             (session.Options.Count > 0 && !Presenting)))
        {
            // Row 24 also carries PrintBottomLine messages and a computer
            // creature's move line while no menu is up.
            openingLine.Overwritten();
            DrawOptions(screen);
        }
        else if (!session.Completed && openingLine.Visible)
        {
            // combatst.pas:831, still on row 24 (CombatOpeningLine).
            BottomLine.Clear(screen);
            screen.Write(
                0,
                BottomLine.Row,
                CombatOpeningLine.Color,
                0,
                CombatOpeningLine.Text);
        }
        else if (!session.Completed && session.AgingPage is null)
        {
            // menucore.pas:ClearBottomLine. The source clears row 24 when
            // a menu ends, and actions then play with the row blank apart
            // from their own bottom-line messages:
            // - combat.pas:358, CombatMenu's epilogue;
            // - combat.pas:296-297, the party quick fight, and 569-571,
            //   Done's Auto, each before Delay(200);
            // - combatai.pas:73, CombatAiControl's start;
            // - cbtacts.pas:690-691, before Turn Undead's pauseOnly.
            // Input waits while actions are presented (Update), so the
            // next command menu is not drawn until they are done.
            BottomLine.Clear(screen);
        }
        if (spriteLoadError is { } error)
        {
            screen.Write(
                23,
                21,
                10,
                0,
                Truncate(error, 14));
        }
    }

    private void DrawBattlefield(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen)
    {
        if (session is null)
        {
            return;
        }

        SyncViewport();
        const int size = CombatViewportState.ViewSize;
        var cells = new char[size, size];
        for (var y = 0; y < size; y++)
        {
            for (var x = 0; x < size; x++)
            {
                var arenaPosition = new CombatPosition(
                    viewport.OriginX + x,
                    viewport.OriginY + y);
                if (TryTerrainTile(
                        arenaPosition,
                        out var atlas,
                        out var source,
                        out var visible))
                {
                    spriteBatch.Draw(
                        atlas,
                        new Rectangle(
                            (1 + x * 3) *
                            MonoGameTextScreen.CharacterWidth,
                            (1 + y * 3) *
                            MonoGameTextScreen.CharacterHeight,
                            24,
                            24),
                        source,
                        Color.White);
                    cells[x, y] = ' ';
                }
                else
                {
                    cells[x, y] = visible;
                }
            }
        }
        // cbtmap.pas:DrawCursorCell, lines 182-214: the cursor goes over the
        // terrain and under the creature's icon.
        DrawFocusCursor(spriteBatch);
        foreach (var combatant in session.Combatants)
        {
            // cbtmap.pas:566 CreatureDowned, fxengine.pas:672
            // PutOutOfPlayWithStatus (and combatst.pas:776) zero the icon
            // size; ScrollView draws in-play and Exploded icons
            // (cbtmap.pas:398). The rules run ahead of the presentation,
            // so an icon stays until its downed or removed step erases it.
            if (!CombatCreatureGrid.OccupiesArena(combatant) &&
                !heldIcons.Contains(combatant.Character.Identity.Id))
            {
                continue;
            }
            var iconSize = NormalizeIconSize(combatant);
            var drawnAt = deferredSteps.TryGetValue(
                    combatant.Character.Identity.Id,
                    out var deferred)
                ? deferred.From
                : combatant.Position;
            if (!viewport.CombatIconVisible(
                    drawnAt,
                    iconSize,
                    requireWholeIcon: false))
            {
                continue;
            }
            var x =
                drawnAt.X - viewport.OriginX;
            var y =
                drawnAt.Y - viewport.OriginY;
            var baseCell =
                viewport.ToView(drawnAt);
            if (baseCell is { } visibleCell)
            {
                cells[visibleCell.X, visibleCell.Y] =
                    combatant.IsPartyMember
                        ? '@'
                        : '#';
            }
            if (SpriteTexture(combatant) is { } sprite)
            {
                // maptiles.pas:DrawIconAnimSprite, line 145: a large icon
                // is clipped to the view (BlitTileClipped).
                DrawClippedToView(
                    spriteBatch,
                    sprite,
                    new Rectangle(
                        (1 + x * 3) *
                            MonoGameTextScreen.CharacterWidth,
                        (1 + y * 3) *
                            MonoGameTextScreen.CharacterHeight,
                        sprite.Width,
                        sprite.Height),
                    (int)combatant.Facing > 3);
                if (baseCell is { } drawnCell)
                {
                    cells[drawnCell.X, drawnCell.Y] = ' ';
                }
            }
        }
        DrawProjectile(
            spriteBatch,
            size,
            size);
        DrawFireBurst(spriteBatch);
        DrawDownedAnimation(
            spriteBatch,
            size,
            size);
        DrawEffectFlash(spriteBatch);
        var hasTileArt =
            dungeonTiles is not null ||
            wildernessTiles is not null ||
            randomTiles is not null;
        for (var y = 0; y < size; y++)
        {
            if (hasTileArt)
            {
                for (var x = 0; x < size; x++)
                {
                    if (cells[x, y] == ' ')
                    {
                        continue;
                    }
                    screen.Write(
                        1 + x * 3,
                        1 + y * 3,
                        7,
                        0,
                        cells[x, y].ToString());
                }
            }
            else
            {
                for (var x = 0; x < size; x++)
                {
                    screen.Write(
                        1 + x * 3,
                        1 + y * 3,
                        7,
                        0,
                        cells[x, y].ToString());
                }
            }
        }
        // charhlp.pas:606-641 CombatPrintCreatureInfo: the last creature
        // printed, as it was printed.
        foreach (var line in infoPanel.Lines)
        {
            screen.Write(
                line.Column,
                line.Row,
                line.Color,
                0,
                line.Text);
        }
    }

    private bool TryTerrainTile(
        CombatPosition position,
        out Texture2D atlas,
        out Rectangle source,
        out char fallback)
    {
        var heldTerrainId = heldTerrain.Values
            .Where(held => held.Position == position)
            .Select(held => (byte?)held.TerrainId)
            .FirstOrDefault();
        if ((heldTerrainId ?? session?.TerrainIdAt(position)) is not { } terrainId)
        {
            atlas = null!;
            source = default;
            fallback = ' ';
            return false;
        }

        var terrain = SourceCombatTerrainCatalog.Get(terrainId);
        var glyph = terrain.MovementCost ==
            byte.MaxValue
                ? '#'
                : terrain.TileId == 8
                    ? '+'
                    : '.';
        var kind = terrainId switch
        {
            29 => CombatTerrainKind.AcidPool,
            30 => CombatTerrainKind.StinkingCloud,
            ChampionsCombatPolicy.CloudkillTerrainId => CombatTerrainKind.Cloudkill,
            31 => CombatTerrainKind.Corpse,
            _ => CombatTerrainKind.Normal,
        };
        if (kind is CombatTerrainKind.StinkingCloud or CombatTerrainKind.Cloudkill)
        {
            glyph = '~';
        }
        else if (kind == CombatTerrainKind.AcidPool)
        {
            glyph = '*';
        }
        else if (kind == CombatTerrainKind.Corpse)
        {
            glyph = 'x';
        }
        fallback = glyph;
        if (!TryTileAtlas(
                terrain.TileId,
                out atlas,
                out var frame))
        {
            atlas = null!;
            source = default;
            return false;
        }
        source = new(
            frame * 24,
            0,
            24,
            24);
        return true;
    }

    /// <summary>
    /// TURN THE PARTY OUTLINE ON HERE: set to true to draw party members
    /// with a black outline (CombatSpriteCompositor.Outline). Off by the
    /// user's choice (2026-12-21), which matches the source.
    /// </summary>
    private static readonly bool OutlinePartyIcons = false;

    private Texture2D? SpriteTexture(
        CombatantState combatant)
    {
        if (sprites is null ||
            session is not { } activeSession)
        {
            return null;
        }

        // MakeAttack's attack frame (cbtacts.pas:912-957), carried by the
        // message steps it spans.
        var frameOffset =
            currentMessage?.AttackFrameActor ==
                combatant.Character.Identity.Id
                ? (byte)128
                : (byte)0;
        DaxPicture? body = null;
        DaxPicture? head = null;
        var creatureIcon = false;
        string key;
        // saveload.pas:AddCreatureToParty, line 590: a party member added
        // from a creature (the demo's party) is drawn from its CPIC
        // picture, as an enemy is, not from head and body parts.
        var creaturePartyMember =
            combatant.IsPartyMember &&
            CombatPartySpriteIdResolver.UsesCreaturePicture(
                combatant.Character.Appearance.IconSize,
                combatant.Character.Identity.CreatureId);
        if (combatant.IsPartyMember && !creaturePartyMember)
        {
            var appearance = combatant.Character.Appearance;
            var headId =
                CombatPartySpriteIdResolver.Resolve(
                    appearance.IconHead,
                    appearance.IconSize,
                    frameOffset);
            var bodyId =
                CombatPartySpriteIdResolver.Resolve(
                    appearance.IconBody,
                    appearance.IconSize,
                    frameOffset);
            body = LoadSprite(
                sprites.BodyLoader,
                bodyId,
                "B");
            head = LoadSprite(
                sprites.HeadLoader,
                headId,
                "H");
            key =
                $"P:{combatant.Character.Identity.Id.Value}:" +
                $"{headId}:{bodyId}";
        }
        else
        {
            var pictureId = creaturePartyMember
                ? combatant.Character.Identity.CreatureId
                : activeSession.CombatPictureId(
                    combatant.Character.Identity.Id);
            body = LoadSprite(
                sprites.EnemyLoader,
                ActionFrameId(pictureId, frameOffset),
                "E");
            creatureIcon = body is not null;
            key = $"E:{pictureId}:{frameOffset}";
        }

        if (body is null)
        {
            body = LoadSprite(
                sprites.GenericLoader,
                frameOffset == 0
                    ? (byte)0
                    : (byte)128,
                "G");
            key = $"G:{frameOffset}";
        }
        if (body is null)
        {
            return null;
        }
        if (missingSprites.Contains(key))
        {
            return null;
        }
        if (spriteCache.TryGetValue(key, out var texture))
        {
            return texture;
        }

        try
        {
            texture = RenderSprite(
                body,
                head,
                combatant.IsPartyMember && !creaturePartyMember
                    ? CombatPartySpriteAppearanceResolver.ResolveColors(
                        combatant.Character.Appearance.IconColors)
                    : null,
                creatureIcon,
                outline: OutlinePartyIcons && combatant.IsPartyMember);
        }
        catch (Exception exception) when (
            exception is InvalidDataException or
                FormatException or ArgumentException or
                IndexOutOfRangeException)
        {
            spriteLoadError =
                "SPRITE COULD NOT BE COMPOSITED; USING FALLBACK";
            missingSprites.Add(key);
            return null;
        }
        spriteCache.Add(key, texture);
        return texture;
    }

    private static byte ActionFrameId(
        byte baseId,
        byte offset)
    {
        var id = baseId + offset;
        return id <= byte.MaxValue
            ? (byte)id
            : baseId;
    }

    private DaxPicture? LoadSprite(
        Func<byte, DaxPicture>? loader,
        byte id,
        string kind)
    {
        if (loader is null)
        {
            return null;
        }
        var key = $"{kind}:{id}";
        if (missingSprites.Contains(key))
        {
            return null;
        }
        try
        {
            return loader(id);
        }
        catch (Exception exception) when (
            exception is KeyNotFoundException or
                InvalidDataException or
                EndOfStreamException or
                FormatException or
                OverflowException)
        {
            spriteLoadError =
                $"SPRITE {id} UNAVAILABLE; USING FALLBACK";
            missingSprites.Add(key);
            return null;
        }
    }

    private Texture2D RenderSprite(
        DaxPicture body,
        DaxPicture? head,
        IReadOnlyList<byte>? iconColors,
        bool creatureIcon,
        bool outline)
    {
        var width = body.PixelWidth;
        var height = body.Height;
        var (source, opacity) = creatureIcon
            ? CombatSpriteCompositor.ComposeCreatureIcon(body)
            : CombatSpriteCompositor.ComposeWithOpacity(
                body,
                head,
                iconColors);
        if (outline)
        {
            CombatSpriteCompositor.Outline(source, opacity, width);
        }
        var pixels = new Color[width * height];
        for (var index = 0; index < pixels.Length; index++)
        {
            var color = source[index];
            pixels[index] = !opacity[index]
                ? Color.Transparent
                : EgaPalette.Color(color);
        }
        var texture = new Texture2D(
            graphics ??
                throw new InvalidOperationException(
                    "Combat has not been initialized."),
            width,
            height);
        texture.SetData(pixels);
        return texture;
    }

    private bool TryTileAtlas(
        byte tileId,
        out Texture2D atlas,
        out int frame)
    {
        if (activeWilderness &&
            tileId <= 32 &&
            wildernessTiles is not null)
        {
            atlas = wildernessTileAtlas ??=
                RenderFrameAtlas(wildernessTiles);
            frame = tileId;
            return true;
        }
        if (tileId <= 24 &&
            dungeonTiles is not null)
        {
            atlas = dungeonTileAtlas ??=
                RenderFrameAtlas(dungeonTiles);
            frame = tileId;
            return true;
        }
        if (tileId is >= 34 and <= 39 &&
            randomTiles is not null)
        {
            atlas = randomTileAtlas ??=
                RenderFrameAtlas(randomTiles);
            frame = tileId - 34;
            return true;
        }
        atlas = null!;
        frame = 0;
        return false;
    }

    private Texture2D RenderFrameAtlas(
        DaxPicture pictures)
    {
        var frameCount = pictures.Frames.Count;
        var pixels = new Color[
            frameCount * pictures.PixelWidth *
            pictures.Height];
        for (var frame = 0;
             frame < frameCount;
             frame++)
        {
            var image = pictures.Frames[frame];
            for (var y = 0; y < pictures.Height; y++)
            {
                for (var x = 0;
                     x < pictures.PixelWidth;
                     x++)
                {
                    var color = image[
                        y * pictures.PixelWidth + x];
                    pixels[
                        y * frameCount *
                        pictures.PixelWidth +
                        frame * pictures.PixelWidth +
                        x] = EgaPalette.Color(color);
                }
            }
        }
        var texture = new Texture2D(
            graphics ??
                throw new InvalidOperationException(
                    "Combat has not been initialized."),
            frameCount * pictures.PixelWidth,
            pictures.Height);
        texture.SetData(pixels);
        return texture;
    }

    /// <summary>
    /// cbtacts.pas:CastSpellCombat line 1270, viewchar.pas:SpellMenu(0, 1)
    /// (lines 1137-1147): the title inset frame, the caster's possessive
    /// name (charhlp.pas:DisplayCreatureName 1004-1018: light red out of
    /// play, else light cyan) at (1,1) and 'Spells in Memory' in light
    /// green at column Length(name) + 4. magic.pas:SpellSelection
    /// (lines 489-546) runs MenuVertical over (1,5)-(38,22): level labels
    /// in light magenta at column 1, spells as '  ' + name in light green,
    /// the highlighted name trimmed and inverse white
    /// (menucore.pas:DrawPage/HighlightLine), and 'Choose Spell: ' with
    /// 'Cast [Next] [Prev] Exit' on the bottom row.
    /// </summary>
    private void DrawCastSpellMenu(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen)
    {
        frameRenderer.DrawTitleInset(
            spriteBatch,
            screen,
            topJunctions.First,
            topJunctions.Second,
            topJunctions.Third);
        if (session!.Current?.Character is { } caster &&
            session.SpellMenuTitle is { } title)
        {
            var name = caster.Identity.Name;
            var nameColor = CreatureNameColor.For(caster);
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

        if (session.CastSpellMenu is { } menu)
        {
            const int left = 1;
            const int top = 5;
            const int width = 38;
            var visible = menu.VisibleMembers;
            for (var row = 0; row < visible.Count; row++)
            {
                var member = visible[row];
                var text = Truncate(member.Text, width);
                if (menu.FirstVisible + row == menu.Selection)
                {
                    // HighlightLine: the text without its leading and
                    // trailing spaces, inverse in the highlight color.
                    var start = text.Length - text.TrimStart().Length;
                    screen.Write(
                        left + start,
                        top + row,
                        0,
                        15,
                        text.Trim());
                    continue;
                }
                screen.Write(
                    left,
                    top + row,
                    member.IsLabel ? (byte)13 : (byte)10,
                    0,
                    text);
            }
        }

        if (bottomLine is { } line)
        {
            // CharHlp.PrintBottomLine: row 24 in light green while it
            // pauses, then the menu again.
            screen.Write(0, 24, 10, 0, Truncate(line, 40));
            return;
        }
        const string query = CombatScreenSession.CastSpellQuery;
        screen.Write(0, 24, 13, 0, query);
        if (session.CastSpellCommands is { } commands)
        {
            var commandText = commands.Text;
            for (var column = 0;
                 column < Math.Min(
                     commandText.Length,
                     40 - query.Length);
                 column++)
            {
                var (foreground, background) =
                    commands.ColorAt(column, 10, 15);
                screen.Write(
                    query.Length + column,
                    24,
                    foreground,
                    background,
                    commandText[column].ToString());
            }
        }
    }

    private void DrawOptions(MonoGameTextScreen screen)
    {
        // menucore.pas:184-201 (MenuHorizontal.DisplayOption): the menu
        // is drawn on C_Screen.PROMPT_ROW (24) starting at the query's
        // length; combat.pas:354/545 pass an empty query, so column 0.
        const int promptRow = 24;
        if (session!.AimRangeLine is { } range)
        {
            // cbtacts.pas:1515-1516, 1638-1643: "Range = n" on row 23
            // in LightGreen during a weapon aim.
            screen.Write(0, promptRow - 1, 10, 0, range);
        }
        if ((bottomLine ?? currentMessage?.BottomLine ??
                session.ComputerMoveLine) is { } line)
        {
            screen.Write(0, promptRow, 10, 0, Truncate(line, 40));
            return;
        }
        var queryLength = 0;
        if (session!.MenuQuery is { } query)
        {
            // menucore.pas MenuHorizontal: the query in qCol LightMagenta
            // (combat.pas:450-452, 476; cbtacts.pas CheckAttackAlly).
            query = Truncate(query, 39);
            screen.Write(0, promptRow, 13, 0, query);
            queryLength = query.Length;
        }
        if (session.HotkeyMenu)
        {
            // combat.pas:354/545, cbtacts.pas:1535: mCol LightGreen,
            // hlCol White; capital hotkeys white, selection inverse.
            var menu = new HorizontalMenuSession(
                string.Join(' ', session.Options));
            menu.Select(Math.Clamp(
                session.Selection,
                0,
                menu.Options.Count - 1));
            var length = Math.Min(
                menu.Text.Length,
                40 - queryLength);
            for (var at = 0; at < length; at++)
            {
                var (foreground, background) =
                    menu.ColorAt(at, 10, 15);
                screen.Write(
                    queryLength + at,
                    promptRow,
                    foreground,
                    background,
                    menu.Text[at].ToString());
            }
            return;
        }
        var column = 0;
        for (var index = 0;
             index < session!.Options.Count;
             index++)
        {
            var selected = index == session.Selection;
            var option = session.Options[index];
            var available = Math.Max(0, 40 - column);
            if (available == 0)
            {
                break;
            }
            option = Truncate(option, available);
            screen.Write(
                column,
                promptRow,
                selected ? (byte)0 : (byte)10,
                selected ? (byte)15 : (byte)0,
                option);
            column += option.Length + 1;
        }
    }

    /// <summary>
    /// True while queued actions are still being shown. Their creatures
    /// own the view then; the turn's cursor returns when they are done.
    /// </summary>
    private bool Presenting =>
        presentationHold > 0 ||
        heldAction is not null ||
        animationRemaining > 0 ||
        currentMessage is not null ||
        pendingMessages.Count > 0 ||
        pendingActions.Count > 0;

    private void SyncViewport()
    {
        if (session is null ||
            (Presenting && viewport.Initialized))
        {
            return;
        }
        if (viewport.Initialized &&
            session.TakeViewRecenter() is { } recenter)
        {
            // cbtacts.pas:1716, 1874-1890: the aim menus' ScrollView(x, y,
            // 0, 8); the menu's own DisplayMapViewCentered(target, 3)
            // follows on its next pass (line 1531).
            viewport.ScrollTo(recenter, 0);
        }
        if (session.FocusedPosition is not
            { } focus)
        {
            return;
        }
        if (!viewport.Initialized)
        {
            viewport.Initialize(focus);
            return;
        }
        viewport.ScrollTo(
            focus,
            session.Mode == CombatScreenMode.ManualTarget
                ? (byte)2
                : (byte)3);
    }

    private void RecenterOnFocus()
    {
        if (session?.FocusedPosition is { } focus &&
            viewport.Initialized)
        {
            viewport.ScrollTo(focus, 0);
        }
    }

    /// <summary>
    /// The cursor icon (COMSPR 25, gameinit.pas:215) on each cell of the
    /// focused creature's footprint (cbtmap.pas:DisplayMapViewCentered,
    /// lines 619-627); the free cursor covers one cell (cbtacts.pas:1619).
    /// PORT DEFECT: the Move menu shows no cursor. The source leaves the
    /// command menu's cursor up until the creature first turns or steps
    /// (combat.pas:MoveMenu, lines 449-495).
    /// </summary>
    private void DrawFocusCursor(SpriteBatch spriteBatch)
    {
        if (session?.FocusedPosition is not { } position ||
            session.Mode == CombatScreenMode.Move ||
            Presenting ||
            ProjectileTexture(CombatIconSlot.Cursor, 0) is not { } texture)
        {
            return;
        }
        var iconSize =
            session.Mode != CombatScreenMode.ManualTarget &&
            session.FocusedCombatant is { } focused
                ? NormalizeIconSize(focused)
                : (byte)1;
        foreach (var tile in GridIconFootprint.GetTiles(
                     new(position.X, position.Y),
                     iconSize))
        {
            var x = tile.X - viewport.OriginX;
            var y = tile.Y - viewport.OriginY;
            if (x is < 0 or >= CombatViewportState.ViewSize ||
                y is < 0 or >= CombatViewportState.ViewSize)
            {
                continue;
            }
            spriteBatch.Draw(
                texture,
                new Rectangle(
                    (1 + x * 3) * MonoGameTextScreen.CharacterWidth,
                    (1 + y * 3) * MonoGameTextScreen.CharacterHeight,
                    24,
                    24),
                Color.White);
        }
    }

    private static Rectangle CombatViewArea =>
        new(
            MonoGameTextScreen.CharacterWidth,
            MonoGameTextScreen.CharacterHeight,
            CombatViewportState.ViewSize * 3 *
                MonoGameTextScreen.CharacterWidth,
            CombatViewportState.ViewSize * 3 *
                MonoGameTextScreen.CharacterHeight);

    /// <summary>
    /// blit.pas:BlitTileClipped: draws only the part of the picture inside
    /// the combat view, so nothing covers the frame around it.
    /// </summary>
    private static void DrawClippedToView(
        SpriteBatch spriteBatch,
        Texture2D texture,
        Rectangle destination,
        bool mirror)
    {
        var visible = Rectangle.Intersect(destination, CombatViewArea);
        if (visible.IsEmpty)
        {
            return;
        }
        var scaleX = texture.Width / (float)destination.Width;
        var scaleY = texture.Height / (float)destination.Height;
        var sourceLeft = mirror
            ? destination.Right - visible.Right
            : visible.Left - destination.Left;
        var source = new Rectangle(
            (int)(sourceLeft * scaleX),
            (int)((visible.Top - destination.Top) * scaleY),
            (int)(visible.Width * scaleX),
            (int)(visible.Height * scaleY));
        spriteBatch.Draw(
            texture,
            visible,
            source,
            Color.White,
            0,
            Vector2.Zero,
            mirror
                ? SpriteEffects.FlipHorizontally
                : SpriteEffects.None,
            0);
    }

    /// <summary>
    /// The current CombatAnimateMovingIcon blit (charhlp.pas:1146-1149):
    /// the icon at its third-of-a-cell view position, clipped to the view
    /// as BlitTileClipped clips it.
    /// </summary>
    private void DrawProjectile(
        SpriteBatch spriteBatch,
        int displayWidth,
        int displayHeight)
    {
        if (currentMessage?.Missile is not { } flight ||
            currentFlight is not { } plan ||
            CurrentFlightFrame(plan) is not { } frame)
        {
            return;
        }
        var (half, mirror) = CombatMovingIconFacing.Resolve(
            flight.FrameCount,
            frame.Frame,
            flight.MirrorHorizontally,
            flight.Half);
        var destination = new Rectangle(
            (1 + frame.PixelX) * MonoGameTextScreen.CharacterWidth,
            (1 + frame.PixelY) * MonoGameTextScreen.CharacterHeight,
            3 * MonoGameTextScreen.CharacterWidth,
            3 * MonoGameTextScreen.CharacterHeight);
        if (!destination.Intersects(CombatViewArea))
        {
            return;
        }
        if (ProjectileTexture(flight.PictureId, half) is { } texture)
        {
            DrawClippedToView(spriteBatch, texture, destination, mirror);
            return;
        }
        if (pixel is not null)
        {
            spriteBatch.Draw(
                pixel,
                new Rectangle(
                    destination.Center.X - 2,
                    destination.Center.Y - 2,
                    4,
                    4),
                Color.LightYellow);
        }
    }

    // EH-12, MG-11: the pictures of the burst so far.
    private void DrawFireBurst(SpriteBatch spriteBatch)
    {
        if (currentBurst is not { } burst)
        {
            return;
        }
        foreach (var picture in burst.PicturesAt(messageElapsed))
        {
            if (ProjectileTexture(
                    currentMessage?.SpellBurst?.IconSlot ?? CombatFireBurst.IconSlot,
                    picture.Half)
                is not { } texture)
            {
                continue;
            }
            DrawClippedToView(
                spriteBatch,
                texture,
                new Rectangle(
                    (1 + picture.ThirdX) * MonoGameTextScreen.CharacterWidth,
                    (1 + picture.ThirdY) * MonoGameTextScreen.CharacterHeight,
                    3 * MonoGameTextScreen.CharacterWidth,
                    3 * MonoGameTextScreen.CharacterHeight),
                picture.Mirror);
        }
    }

    /// <summary>
    /// The flight's blit shown <see cref="messageElapsed"/> seconds in:
    /// each blit stays for its Delay.
    /// </summary>
    private CombatMovingIconFrame? CurrentFlightFrame(
        CombatMovingIconPlan plan)
    {
        var elapsedMilliseconds = messageElapsed * 1000;
        var at = 0.0;
        foreach (var frame in plan.Frames)
        {
            at += frame.DelayMilliseconds;
            if (elapsedMilliseconds < at)
            {
                return frame;
            }
        }
        return plan.Frames.Count > 0 ? plan.Frames[^1] : null;
    }

    /// <summary>
    /// cbtmap.pas:544-554 CreatureDowned: iconAnims[DOWNED_ANIMATION,
    /// frame mod 2] blitted on each of the icon's footprint tiles that lies
    /// in the view, over the terrain the erased icon left.
    /// </summary>
    private void DrawDownedAnimation(
        SpriteBatch spriteBatch,
        int displayWidth,
        int displayHeight)
    {
        if (currentMessage?.DownedCreature is not { } targetId ||
            session?.Combatants.FirstOrDefault(
                combatant =>
                    combatant.Character.Identity.Id ==
                    targetId)
                is not { } target ||
            ProjectileTexture(
                CombatIconSlot.Downed,
                CombatDownedAnimation.Frame(messageElapsed))
                is not { } texture)
        {
            return;
        }
        foreach (var tile in CombatCreatureGrid.GetFootprint(
                     target,
                     target.Position))
        {
            if (!CombatCreatureGrid.IsOnArena(tile.X, tile.Y) ||
                viewport.ToView(new(tile.X, tile.Y)) is not { } view)
            {
                continue;
            }
            spriteBatch.Draw(
                texture,
                new Rectangle(
                    (1 + view.X * 3) * MonoGameTextScreen.CharacterWidth,
                    (1 + view.Y * 3) * MonoGameTextScreen.CharacterHeight,
                    texture.Width,
                    texture.Height),
                Color.White);
        }
    }

    /// <summary>
    /// charhlp.pas:973-994 PrintCreatureMessage in combat: the name at
    /// (23, row 10) in its side colour (DisplayCreatureName, lines
    /// 1004-1018) and the message in light green from row 11 to 21. While a
    /// non-scroll item is used, row 23 shows "Item:" and its name
    /// (viewchar.pas:784-786); after a cast line, "Spell:" and the spell's
    /// name (magic.pas:2609-2610).
    /// </summary>
    // combat.pas:AgingDeaths (DKK 148-178): the warning and death notices in the panel on the right, each until a key.
    private void DrawAgingPage(MonoGameTextScreen screen)
    {
        if (Presenting || session?.AgingPage is not { } page)
        {
            return;
        }
        for (var clear = 10; clear <= 21; clear++)
        {
            screen.Write(23, clear, 10, 0, new string(' ', 16));
        }
        var row = 14;
        byte color = page.Kind == AgingPageKind.Witness ? (byte)14 : (byte)15;
        if (page.Kind == AgingPageKind.Creature)
        {
            screen.Write(
                23,
                10,
                CreatureNameColor.For(page.Creature.Character, false),
                0,
                Truncate(page.Creature.Character.Identity.Name, 16));
            row = 11;
            color = 10;
        }
        foreach (var line in textLayout.Wrap(page.Text, 16))
        {
            screen.Write(23, row++, color, 0, line);
        }
        BottomLine.Clear(screen);
        // gdconsts.pas:pressToContinue (DKK 404), in light magenta.
        screen.Write(0, BottomLine.Row, 13, 0, "Press button or enter to continue");
    }

    private void DrawMessage(MonoGameTextScreen screen)
    {
        if (currentMessage is not { } message ||
            session is not { } activeSession)
        {
            return;
        }
        if (message.ItemLine is { } item)
        {
            screen.Write(0, 23, 10, 0, "Item:");
            screen.Write(5, 23, 10, 0, Truncate(item, 35));
        }
        else if (message.SpellLine is { } spellName)
        {
            // magic.pas:2610: displayString(0, 23, LightGreen, Black,
            // 'Spell:' + spellNames[id]).
            screen.Write(0, 23, 10, 0, Truncate("Spell:" + spellName, 40));
        }
        if (message.Lines is { } lines)
        {
            foreach (var line in lines)
            {
                screen.Write(
                    line.Column,
                    line.Row,
                    line.Color,
                    0,
                    line.Text);
            }
            return;
        }
        var creature = activeSession.Combatants.FirstOrDefault(
            combatant =>
                combatant.Character.Identity.Id ==
                message.Creature);
        if (creature is not null)
        {
            screen.Write(
                23,
                10,
                CreatureNameColor.For(
                    creature.Character,
                    !creature.IsPartyMember),
                0,
                Truncate(creature.Character.Identity.Name, 16));
        }
        var row = 11;
        foreach (var line in textLayout
                     .Wrap(message.Message, 16)
                     .Take(11))
        {
            screen.Write(23, row++, 10, 0, line);
        }
    }

    /// <summary>
    /// charhlp.pas:1257-1287 PrintNameStringAnim: icon slot 22 (an effect)
    /// or 23 (damage) built into four frames (BuildIconFacings, lines
    /// 1036-1042: half 0 straight and mirrored, then half 1 mirrored and
    /// straight), each shown 70 ms over the creature. The effect flash
    /// repeats gameDelay + 1 times; the damage flash plays once and the
    /// creature is shown plain through the PauseOnly after it.
    /// </summary>
    private void DrawEffectFlash(SpriteBatch spriteBatch)
    {
        if (currentMessage is not { } message ||
            !(message.EffectAnimation ||
                message.DamageAnimation &&
                messageElapsed <
                    4 * CombatActionMessageBuilder.EffectFrameSeconds) ||
            session?.Combatants.FirstOrDefault(
                combatant =>
                    combatant.Character.Identity.Id ==
                    message.Creature) is not { } creature ||
            DisplayCellCenter(creature.Position, 0, 0)
                is not { } center)
        {
            return;
        }
        var frame = (int)(messageElapsed /
            CombatActionMessageBuilder.EffectFrameSeconds) % 4;
        var slot = message.DamageAnimation
            ? CombatIconSlot.DamageFlash
            : CombatIconSlot.EffectFlash;
        if (ProjectileTexture(slot, frame < 2 ? (byte)0 : (byte)1)
            is not { } texture)
        {
            return;
        }
        var size = MonoGameTextScreen.CharacterWidth * 3;
        spriteBatch.Draw(
            texture,
            new Rectangle(
                (int)center.X - size / 2,
                (int)center.Y - size / 2,
                size,
                size),
            null,
            Color.White,
            0,
            Vector2.Zero,
            frame is 1 or 2
                ? SpriteEffects.FlipHorizontally
                : SpriteEffects.None,
            0);
    }

    private Vector2? DisplayCellCenter(
        CombatPosition position,
        int displayWidth,
        int displayHeight)
    {
        var view = viewport.ToView(position);
        if (view is not { } cell)
        {
            return null;
        }
        return new(
            (1 + cell.X * 3) *
                MonoGameTextScreen.CharacterWidth +
            12,
            (1 + cell.Y * 3) *
                MonoGameTextScreen.CharacterHeight +
            12);
    }

    private Texture2D? ProjectileTexture(
        byte slot,
        byte frame)
    {
        if (sprites?.GenericLoader is not { } loader)
        {
            return null;
        }
        // The cues name icon slots; COMSPR numbers its pictures from 0.
        var pictureId = CombatIconSlot.ComsprPicture(slot);
        var id = frame == 0
            ? pictureId
            : checked((byte)(pictureId + 128));
        var key = $"M:{id}";
        if (spriteCache.TryGetValue(
                key,
                out var texture))
        {
            return texture;
        }
        var picture = LoadSprite(
            loader,
            id,
            "M");
        if (picture is null)
        {
            return null;
        }
        try
        {
            texture = RenderSprite(
                picture,
                null,
                null,
                creatureIcon: false,
                outline: false);
        }
        catch (Exception exception) when (
            exception is InvalidDataException or
                FormatException or ArgumentException or
                IndexOutOfRangeException)
        {
            spriteLoadError =
                "MISSILE SPRITE COULD NOT BE COMPOSITED; USING FALLBACK";
            missingSprites.Add(key);
            return null;
        }
        spriteCache.Add(key, texture);
        return texture;
    }

    /// <summary>
    /// The side-panel prints made while the player chooses: combat.pas:
    /// 208-210 at the start of the turn and 309-312 back at the command
    /// menu (the current creature); cbtacts.pas:1530-1534 AimTargetMenu
    /// (the target, each time the menu shows); and lines 1644-1659
    /// ManualAimCursor (the creature or body under the cursor, else
    /// ClearBox). Each marks the panel dirty first.
    /// </summary>
    private void UpdateLivePanel()
    {
        if (session is not { } activeSession)
        {
            return;
        }
        var mode = activeSession.Mode;
        CombatantState? creature;
        switch (mode)
        {
            case CombatScreenMode.Commands:
                creature = activeSession.Current;
                break;
            case CombatScreenMode.Target or
                CombatScreenMode.CastTarget or
                CombatScreenMode.UseTarget:
                creature = activeSession.FocusedCombatant;
                break;
            case CombatScreenMode.ManualTarget:
                creature = activeSession.ManualCursorCreature;
                break;
            default:
                livePanelKey = (mode, (CharacterId?)null);
                return;
        }
        var key = (
            mode,
            creature?.Character.Identity.Id,
            activeSession.Current?.Character.Identity.Id,
            activeSession.Round,
            mode == CombatScreenMode.ManualTarget
                ? activeSession.ManualAimPosition
                : (CombatPosition?)null);
        if (Equals(livePanelKey, key))
        {
            return;
        }
        livePanelKey = key;
        if (creature is null)
        {
            if (mode == CombatScreenMode.ManualTarget)
            {
                infoPanel.ClearBox();
            }
            return;
        }
        infoPanel.MarkDirty();
        infoPanel.Print(activeSession.CreatureInfoLines(
            CombatCreatureInfoSnapshot.Capture(creature)));
    }

    /// <summary>
    /// A buffered key as combatai.pas:612-645 CheckKeystroke tells it
    /// apart: Space, Alt-M (scan code 50) and
    /// Alt-X (45). SOURCE DEFECT: the case ignores the extended-key prefix,
    /// so an unprefixed '2' (character 50) toggles magic and '-' (45) tries
    /// the cheat. A modifier pressed on its own puts nothing in the
    /// keyboard buffer.
    /// </summary>
    private static CombatAiKey ComputerTurnKey(
        Keys key,
        bool alternate) =>
        key switch
        {
            Keys.Space => CombatAiKey.ReturnToManual,
            Keys.M when alternate => CombatAiKey.ToggleMagic,
            Keys.D2 when !alternate => CombatAiKey.ToggleMagic,
            Keys.X when alternate => CombatAiKey.VictoryCheat,
            Keys.OemMinus or Keys.Subtract when !alternate =>
                CombatAiKey.VictoryCheat,
            _ => CombatAiKey.Other,
        };

    /// <summary>
    /// The key that reaches the keyboard buffer first this frame. Keys
    /// CheckKeystroke tells apart come first, in the order the case tests
    /// them; a modifier pressed on its own puts nothing in the buffer.
    /// </summary>
    private Keys? FirstBufferedKey()
    {
        Keys[] distinguished =
        [
            Keys.Space,
            Keys.M,
            Keys.D2,
            Keys.X,
            Keys.OemMinus,
            Keys.Subtract,
        ];
        foreach (var key in distinguished)
        {
            if (input.IsPressed(key))
            {
                return key;
            }
        }
        foreach (var key in input.Pressed)
        {
            if (key is not (
                    Keys.LeftAlt or Keys.RightAlt or
                    Keys.LeftShift or Keys.RightShift or
                    Keys.LeftControl or Keys.RightControl))
            {
                return key;
            }
        }
        return null;
    }

    private void ObserveActions()
    {
        QueueNewActions();
        AdvancePresentation(0);
    }

    private void QueueNewActions()
    {
        if (session is null)
        {
            return;
        }
        while (true)
        {
            // A round's end events follow the round's last action.
            while (presentedRoundEventCount < session.RoundEvents.Count &&
                   session.RoundEvents[presentedRoundEventCount].ActionCount <=
                       presentedActionCount)
            {
                var block = session.RoundEvents[presentedRoundEventCount++];
                HoldIcons(block.Events);
                pendingActions.Enqueue(new(null, 0, block.Events));
            }
            if (presentedActionCount >= session.Actions.Count)
            {
                break;
            }
            var index = presentedActionCount++;
            HoldIcons(session.Actions[index].Events);
            pendingActions.Enqueue(new(
                session.Actions[index],
                session.PresentationHoldBefore(index)));
        }
    }

    /// <summary>
    /// Keeps the icons (and the terrain under a party body or acid pool) of
    /// creatures the events take off the arena until their steps are shown.
    /// </summary>
    private void HoldIcons(IReadOnlyList<CombatEvent> events)
    {
        foreach (var combatEvent in events)
        {
            var id = combatEvent switch
            {
                CombatCreatureDownedEvent downed => downed.Creature,
                CombatCreatureRemovedEvent removed => removed.Creature,
                _ => (CharacterId?)null,
            };
            if (id is not { } creature)
            {
                continue;
            }
            heldIcons.Add(creature);
            if (combatEvent is CombatCreatureDownedEvent &&
                !heldTerrain.ContainsKey(creature) &&
                session?.HeldTerrainIdAt(creature) is { } held)
            {
                heldTerrain[creature] = held;
            }
        }
    }

    /// <summary>
    /// An action, or a round's end events, waiting to be shown after a
    /// hold of <paramref name="HoldBefore"/> seconds.
    /// </summary>
    /// <summary>
    /// A mover drawn on <paramref name="From"/> until its move step;
    /// <paramref name="Drawn"/> is false for a computer step the view does
    /// not follow (combatai.pas:443-445).
    /// </summary>
    private readonly record struct DeferredStep(
        CombatPosition From,
        bool ComputerControlled,
        bool Drawn);

    private readonly record struct QueuedAction(
        CombatEncounterAction? Action,
        double HoldBefore,
        IReadOnlyList<CombatEvent>? Events = null);

    /// <summary>
    /// Plays the queued actions one at a time: each action's cue, then its
    /// timed steps (side-panel messages, the attack frame, missile flights,
    /// the skull flash). Every step lasts as long as the source's Delay and
    /// PauseOnly calls; a step with none stays up for one display frame.
    /// Returns true while anything is still shown.
    /// </summary>
    private bool AdvancePresentation(double seconds)
    {
        if (presentationHold > 0)
        {
            presentationHold = Math.Max(0, presentationHold - seconds);
            if (presentationHold > 0)
            {
                return true;
            }
        }
        if (animationRemaining > 0)
        {
            animationRemaining = Math.Max(
                0,
                animationRemaining - seconds);
            if (animationRemaining > 0)
            {
                return true;
            }
        }
        if (currentMessage is not null)
        {
            messageElapsed += seconds;
            messageRemaining -= seconds;
            if (currentFlight is { } flight)
            {
                ShowFlightView(flight);
            }
            if (messageRemaining > 0)
            {
                return true;
            }
            if (currentFlight is { } finished)
            {
                // The view the flight's scrolls left behind.
                viewport.ShowOrigin(
                    finished.FinalOriginX,
                    finished.FinalOriginY);
                currentFlight = null;
            }
            if (currentMessage.DownedCreature is { } downedId)
            {
                // cbtmap.pas:565: the cell is redrawn with its corpse or
                // acid pool.
                heldTerrain.Remove(downedId);
            }
            if (currentMessage.RemovedCreature is { } removedId)
            {
                // fxengine.pas:670-671: the icon is erased.
                heldIcons.Remove(removedId);
            }
            currentMessage = null;
        }
        while (true)
        {
            if (pendingMessages.TryDequeue(out var message))
            {
                StartMessage(message);
                return true;
            }
            ClearActionCue();
            CombatEncounterAction action;
            if (heldAction is { } held)
            {
                action = held;
                heldAction = null;
            }
            else
            {
                if (!pendingActions.TryDequeue(out var queued))
                {
                    return false;
                }
                if (queued.Action is null)
                {
                    PresentEvents(queued.Events ?? []);
                    continue;
                }
                if (queued.HoldBefore > 0)
                {
                    // combat.pas:297 and 571: Delay(200) before the
                    // computer takes over.
                    presentationHold = queued.HoldBefore;
                    heldAction = queued.Action;
                    return true;
                }
                action = queued.Action;
            }
            PresentAction(action);
            if (animationRemaining > 0)
            {
                return true;
            }
        }
    }

    private void StartMessage(CombatMessageStep message)
    {
        foreach (var print in message.CreatureInfo ?? [])
        {
            if (print.MarkDirty)
            {
                infoPanel.MarkDirty();
            }
            infoPanel.Print(session!.CreatureInfoLines(print.Info));
        }
        currentMessage = message;
        messageElapsed = 0;
        currentFlight = null;
        currentBurst = null;
        var seconds = message.Seconds;
        if (message.FireBurst is { } burstId &&
            session?.Combatants.FirstOrDefault(
                combatant =>
                    combatant.Character.Identity.Id ==
                    burstId) is { } burning)
        {
            // ScatterCombatIcon centres the view on the cell first.
            viewport.ScrollTo(burning.Position, byte.MaxValue);
            currentBurst = CombatFireBurst.Plan(
                burning.Position,
                viewport.OriginX,
                viewport.OriginY,
                burstRandom);
        }
        if (message.SpellBurst is { } spellBurst)
        {
            viewport.ScrollTo(spellBurst.Center, byte.MaxValue);
            currentBurst = CombatFireBurst.Plan(
                spellBurst.Center,
                viewport.OriginX,
                viewport.OriginY,
                burstRandom,
                spellBurst.Radius);
        }
        if (message.Missile is { } missile)
        {
            if (!viewport.Initialized)
            {
                viewport.Initialize(missile.From);
            }
            currentFlight = CombatMovingIconAnimation.Plan(
                new(missile.From.X, missile.From.Y),
                new(missile.To.X, missile.To.Y),
                missile.FrameCount,
                missile.PaceMilliseconds,
                viewport.OriginX,
                viewport.OriginY);
            seconds = currentFlight.Seconds;
            ShowFlightView(currentFlight);
        }
        if (message.MoveStep is { } moveStep &&
            deferredSteps.Remove(moveStep.Creature, out var step))
        {
            // cbtacts.pas:420-425 CombatMoveCreature after the attacks of
            // opportunity: the icon leaves its cell and the view follows.
            if (!step.ComputerControlled)
            {
                viewport.ScrollTo(moveStep.To, 1);
            }
            else if (step.Drawn)
            {
                CombatComputerViewRules.ScrollForStep(
                    viewport,
                    moveStep.From,
                    moveStep.To);
            }
        }
        // Keep a zero-delay step up for one display frame.
        messageRemaining = Math.Max(seconds, 1e-6);
        if (message.SoundCommand is { } stepSound)
        {
            soundCommand?.Invoke(stepSound);
        }
        if (message.DownedCreature is { } erasedId)
        {
            // cbtmap.pas:541: the icon is erased before the flash.
            heldIcons.Remove(erasedId);
        }
        if (message.RemovedCreature is { } removedId &&
            session?.Combatants.FirstOrDefault(
                combatant =>
                    combatant.Character.Identity.Id ==
                    removedId) is { } removedCombatant &&
            viewport.Initialized)
        {
            // fxengine.pas:664 DisplayMapViewCentered(cr, 3, False).
            viewport.ScrollTo(removedCombatant.Position, 3);
        }
        if (message.DownedCreature is { } downedId &&
            session?.Combatants.FirstOrDefault(
                combatant =>
                    combatant.Character.Identity.Id ==
                    downedId) is { } downed &&
            viewport.Initialized &&
            !viewport.CombatIconVisible(
                downed.Position,
                NormalizeIconSize(downed),
                requireWholeIcon: true))
        {
            // cbtmap.pas:540-541 CreatureDowned: scroll to a
            // creature whose icon is not wholly in view.
            viewport.ScrollTo(downed.Position, 3);
        }
        if (message.EffectAnimation || message.DamageAnimation)
        {
            // charhlp.pas:1266-1267 PrintNameStringAnim: scroll
            // to a creature whose icon is not wholly in view.
            if (session?.Combatants.FirstOrDefault(
                    combatant =>
                        combatant.Character.Identity.Id ==
                        message.Creature) is { } creature &&
                viewport.Initialized &&
                !viewport.CombatIconVisible(
                    creature.Position,
                    NormalizeIconSize(creature),
                    requireWholeIcon: true))
            {
                viewport.ScrollTo(creature.Position, 3);
            }
            if (message.EffectAnimation)
            {
                // Lines 1268-1271: soundIds[0] for an effect; the damage
                // step carries damageSnd as its own sound.
                soundCommand?.Invoke(
                    KrynnSoundCommands.EffectMessage);
            }
        }
    }

    /// <summary>
    /// The view under the flight's current blit: CombatAnimateMovingIcon
    /// scrolls it as the icon goes (charhlp.pas:1131, 1189, 1231).
    /// </summary>
    private void ShowFlightView(CombatMovingIconPlan flight)
    {
        if (CurrentFlightFrame(flight) is { } frame)
        {
            viewport.ShowOrigin(frame.ViewOriginX, frame.ViewOriginY);
        }
    }

    /// <summary>
    /// charhlp.pas:965-971 PrintBottomLine: the message holds row 24 for
    /// PauseOnly (gameDelay * 100 ms) and input waits.
    /// </summary>
    private bool AdvanceBottomLine(double seconds)
    {
        if (bottomLine is not null)
        {
            bottomLineRemaining -= seconds;
            if (bottomLineRemaining > 0)
            {
                return true;
            }
            bottomLine = null;
        }
        if (session?.TakeBottomLine() is not { } line)
        {
            return false;
        }
        bottomLine = line;
        // Keep a zero-delay message up for one frame.
        bottomLineRemaining = Math.Max(
            CombatActionMessageBuilder.PauseSeconds(session.GameDelay),
            1e-6);
        return true;
    }

    private void ClearActionCue()
    {
    }

    /// <summary>
    /// A round's end events, such as a creature downed by its terrain or
    /// effects, or an explosion (combat.pas:120-127).
    /// </summary>
    private void PresentEvents(IReadOnlyList<CombatEvent> events)
    {
        var session = this.session!;
        CombatantState? Find(CharacterId id) =>
            session.Combatants.FirstOrDefault(combatant =>
                combatant.Character.Identity.Id == id);
        foreach (var step in CombatAttackMessageBuilder.Build(
                     events,
                     id => Find(id)?.Character.Identity.Name,
                     id => Find(id)?.Side == CombatSide.Enemy,
                     session.GameDelay,
                     id => Find(id)?.Position,
                     id => Find(id) is { } found &&
                         CharacterTrainingService.IsReadyToTrain(
                             found.Character)))
        {
            pendingMessages.Enqueue(step);
        }
    }

    private void PresentAction(CombatEncounterAction action)
    {
        // A creature acts: its turn has begun, which wrote row 24 (the
        // command menu, or combatai.pas:73's ClearBottomLine).
        openingLine.Overwritten();
        var session = this.session!;
        var actorCombatant = session.Combatants.First(
            combatant =>
                combatant.Character.Identity.Id ==
                action.Actor);
        var target = action.Decision.Target is { } targetId
            ? session.Combatants.FirstOrDefault(
                combatant =>
                    combatant.Character.Identity.Id ==
                    targetId)
            : null;
        var direction = target is null
            ? (byte)0
            : (byte)CombatPositionGeometry.DirectionToward(
                actorCombatant.Position,
                target.Position);
        var cue = presentationCues.Create(
            action,
            actorCombatant.PrimaryWeapon,
            direction);
        CombatantState? Find(CharacterId id) =>
            session.Combatants.FirstOrDefault(combatant =>
                combatant.Character.Identity.Id == id);
        var deferredStep = false;
        foreach (var step in CombatActionMessageBuilder.Build(
                     action,
                     id => Find(id)?.Character.Identity.Name,
                     session.GameDelay,
                     id => Find(id)?.Side == CombatSide.Enemy,
                     id => Find(id)?.Position,
                     id => Find(id) is { } found &&
                         CharacterTrainingService.IsReadyToTrain(
                             found.Character)))
        {
            deferredStep |= step.MoveStep is not null;
            pendingMessages.Enqueue(step);
        }
        if (deferredStep &&
            action.Movement is { From: { } leaving })
        {
            // combat.pas:484-488 and combatai.pas:446-453: the attacks of
            // opportunity are shown with the mover still on its cell; its
            // step comes with the message step that carries it.
            var drawn = !action.ComputerControlled ||
                CombatComputerViewRules.ScrollForFacing(
                    viewport,
                    leaving,
                    NormalizeIconSize(actorCombatant),
                    actorCombatant.Side == CombatSide.Player,
                    action.StaleInRange);
            deferredSteps[action.Actor] = new(
                leaving,
                action.ComputerControlled,
                drawn);
            ClearActionCue();
            animationRemaining = 0;
            return;
        }
        if (action.Decision.Intent == CombatAiIntent.Move &&
            session.Mode == CombatScreenMode.Move &&
            session.Current?.Character.Identity.Id == action.Actor)
        {
            // combat.pas:486-488 MoveMenu: the player's own step moves at
            // once with its step sound (CombatMoveCreature,
            // cbtacts.pas:391-430, no delay) and the move prompt returns
            // for the next key; the creature cursor stays on the mover.
            ClearActionCue();
            animationRemaining = 0;
            if (cue.SoundCommand is { } stepSound)
            {
                soundCommand?.Invoke(stepSound);
            }
            viewport.ScrollTo(actorCombatant.Position, 1);
            return;
        }
        if (action.ComputerControlled &&
            action.Movement is { Moved: true, From: { } from, To: { } to })
        {
            // combatai.pas:443-455 AiMoveStep with SetCreatureFacing and
            // CombatMoveCreature's scrolls (CombatComputerViewRules); a
            // step that is not drawn leaves the view where it was.
            if (!CombatComputerViewRules.ScrollForMove(
                    viewport,
                    from,
                    to,
                    NormalizeIconSize(actorCombatant),
                    actorCombatant.Side == CombatSide.Player,
                    action.StaleInRange))
            {
                ClearActionCue();
                animationRemaining = 0;
                return;
            }
        }
        else if (action.Decision.Intent == CombatAiIntent.Move)
        {
            if (!actorCombatant.IsPartyMember &&
                !viewport.CombatIconVisible(
                    actorCombatant.Position,
                    NormalizeIconSize(actorCombatant),
                    requireWholeIcon: false))
            {
                ClearActionCue();
                animationRemaining = 0;
                return;
            }
            viewport.ScrollTo(actorCombatant.Position, 3);
        }
        var weaponAttack =
            (action.Attack ?? action.Ranged?.Attack) is not null ||
            action.Sweep is not null;
        if (weaponAttack &&
            action.ComputerControlled &&
            target is not null)
        {
            // combatai.pas:558-560: the computer's attack (or sweep) scrolls
            // the view to the attacker, aimed one cell toward its target,
            // whether or not it was on screen. The player's attacks do not
            // move the view: MoveMenu's bump attack has no ScrollView and
            // ConfirmAttackTarget scrolls to the view's own centre
            // (cbtacts.pas:1561).
            CombatComputerViewRules.ScrollForAttack(
                viewport,
                actorCombatant.Position,
                target.Position);
        }
        else if (!weaponAttack &&
                 cue.Target is not null &&
                 target is not null)
        {
            viewport.ScrollTo(
                target.Position,
                cue.TargetDowned ? (byte)3 : (byte)2);
        }
        // The attack frame, missiles and swings are timed by the message
        // steps (CombatAttackMessageBuilder). A drawn computer move holds for
        // ComputerStepSeconds; other moves show for one display frame.
        // Nothing else waits here.
        animationRemaining =
            action.Decision.Intent != CombatAiIntent.Move
                ? 0
                : action.ComputerControlled
                    ? Math.Max(
                        1e-6,
                        CombatTiming.ComputerStepSeconds(
                            GameDelay))
                    : 1e-6;
        if (cue.SoundCommand is { } sound)
        {
            soundCommand?.Invoke(sound);
        }
    }

    private bool Pressed(
        CombatPresentationAction action) =>
        controls.IsPressed(
            action,
            input.IsPressed);

    /// <summary>
    /// View (combat.pas:251-255): the character sheet's own menus, as in
    /// camp and after combat.
    /// </summary>
    private void UpdateView(GameTime gameTime)
    {
        var activeSession = session!;
        viewToast.Update(
            activeSession.CharacterView?.Status ?? string.Empty,
            gameTime.ElapsedGameTime.TotalSeconds);
        if (activeSession.CharacterView is { } characterView &&
            characterView.Mode == CharacterViewMode.Confirmation &&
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

        // The sheet's menus take their hotkeys (viewchar.pas:ViewCharMenu
        // and UseItemMenu through MenuHorizontal). Amount entry gets its
        // digits from OnTextInput instead, so they are not typed twice.
        if (activeSession.CharacterView?.AcceptsTextInput != true &&
            PressedHotkey() is { } hotkey)
        {
            activeSession.Type(hotkey);
            return;
        }

        if (input.IsPressed(Keys.Left))
        {
            activeSession.MoveViewHorizontal(-1);
        }
        if (input.IsPressed(Keys.Right))
        {
            activeSession.MoveViewHorizontal(1);
        }
        if (input.IsPressed(Keys.Up))
        {
            activeSession.MoveViewVertical(-1);
        }
        if (input.IsPressed(Keys.Down))
        {
            activeSession.MoveViewVertical(1);
        }
        if (input.IsPressed(Keys.Back))
        {
            activeSession.Backspace();
        }
        if (input.IsPressed(Keys.Enter) ||
            input.IsPressed(Keys.Space))
        {
            activeSession.Activate();
        }
        else if (input.IsPressed(Keys.Escape))
        {
            activeSession.Cancel();
        }
    }

    public void OnTextInput(
        object? sender,
        TextInputEventArgs args)
    {
        if (session?.Mode == CombatScreenMode.View &&
            session.CharacterView?.AcceptsTextInput == true)
        {
            session.Type(args.Character);
        }
    }

    /// <summary>A newly pressed letter or digit, as its character.</summary>
    /// <summary>
    /// The number pad with Num Lock on, or the digit row: MoveMenu reads
    /// both as the digits 1 to 9 (menucore.pas:412-421).
    /// </summary>
    private char? PressedMoveDigit()
    {
        for (var digit = 1; digit <= 9; digit++)
        {
            if (input.IsPressed(Keys.NumPad0 + digit) ||
                input.IsPressed(Keys.D0 + digit))
            {
                return (char)('0' + digit);
            }
        }
        return null;
    }

    private char? PressedHotkey()
    {
        for (var key = Keys.A; key <= Keys.Z; key++)
        {
            if (input.IsPressed(key))
            {
                return (char)('A' + (key - Keys.A));
            }
        }
        for (var key = Keys.D0; key <= Keys.D9; key++)
        {
            if (input.IsPressed(key))
            {
                return (char)('0' + (key - Keys.D0));
            }
        }
        return null;
    }

    private static string Truncate(
        string value,
        int maximum) =>
        value.Length <= maximum
            ? value
            : value[..maximum];

    private static byte NormalizeIconSize(
        CombatantState combatant)
    {
        var size = (byte)(
            combatant.Character.Appearance.IconDimensions &
            0x07);
        return size == 0 ? (byte)1 : size;
    }

}
