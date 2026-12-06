using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Formats.Scripting;
using ChampionsOfKrynn.Formats.Maps;
using ChampionsOfKrynn.Presentation.Combat;
using Microsoft.Xna.Framework.Input;
using ModernGoldBox.Engine;
using ChampionsOfKrynn.Core.Items;
using ChampionsOfKrynn.Formats.Presentation;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using ModernGoldBox.Presentation;
using ChampionsOfKrynn.Presentation.Audio;

namespace ChampionsOfKrynn.MonoGame;

public sealed class MonoGameCombat
{
    private CombatScreenSession? session;
    private readonly InputEdgeTracker<Keys> input = new();
    private GraphicsDevice? graphics;
    private Texture2D? dungeonTileAtlas;
    private Texture2D? randomTileAtlas;
    private DaxPicture? dungeonTiles;
    private DaxPicture? randomTiles;
    private MonoGameCombatSpriteResources? sprites;
    private readonly Dictionary<string, Texture2D>
        spriteCache = [];
    private readonly HashSet<string> missingSprites = [];
    private string? spriteLoadError;
    private int automaticFrames;
    private bool automatic;
    private Action<ushort>? soundCommand;
    private int presentedActionCount;
    private double animationRemaining;
    private double animationDuration = 0.35;
    private CharacterId? animationActor;
    private CharacterId? animationTarget;
    private bool targetDowned;
    private bool projectile;
    private CharacterId? projectileActor;
    private byte projectilePictureId;
    private byte projectileFrameCount;
    private double projectilePaceSeconds;
    private bool projectileMirrorHorizontally;
    private Texture2D? pixel;
    private readonly CombatPresentationCueService presentationCues =
        new();
    private readonly TextRevealState statusText =
        new(33);
    private readonly InputBindings<CombatPresentationAction, Keys>
        controls = new(
        [
            (CombatPresentationAction.Previous,
                new[] { Keys.Up }),
            (CombatPresentationAction.Next,
                new[] { Keys.Down }),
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

    public void Start(
        Party party,
        EclEncounterState encounter,
        IEclCreatureCatalog? catalog,
        ExplorationMapState mapState,
        BaseItemCatalog? itemCatalog,
        KeyboardState keyboard,
        bool automatic = false)
    {
        session = new(
            party,
            encounter,
            catalog ?? new SyntheticCreatureCatalog(),
            new SystemRandom(),
            mapState,
            itemCatalog,
            automatic);
        this.automatic = automatic;
        automaticFrames = 0;
        presentedActionCount = 0;
        animationRemaining = 0;
        animationActor = null;
        animationTarget = null;
        targetDowned = false;
        projectile = false;
        projectileActor = null;
        projectilePictureId = 0;
        projectileFrameCount = 0;
        projectilePaceSeconds = 0;
        projectileMirrorHorizontally = false;
        input.Reset(keyboard.GetPressedKeys());
        spriteLoadError = null;
        missingSprites.Clear();
    }

    public void SetTiles(
        DaxPicture? dungeon,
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
        randomTiles = random;
    }

    public void SetSprites(
        MonoGameCombatSpriteResources? resources) =>
        sprites = resources;

    public void Reset()
    {
        session = null;
        statusText.SetText(string.Empty);
        statusText.CompleteImmediately();
        automatic = false;
        automaticFrames = 0;
        presentedActionCount = 0;
        animationRemaining = 0;
        animationActor = null;
        animationTarget = null;
        targetDowned = false;
        projectile = false;
        projectileActor = null;
        projectilePictureId = 0;
        projectileFrameCount = 0;
        projectilePaceSeconds = 0;
        projectileMirrorHorizontally = false;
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
        if (session is null)
        {
            return;
        }
        statusText.SetText(session.Status);
        statusText.Advance(
            gameTime.ElapsedGameTime.TotalSeconds);
        if (animationRemaining > 0)
        {
            animationRemaining = Math.Max(
                0,
                animationRemaining -
                gameTime.ElapsedGameTime.TotalSeconds);
            if (animationRemaining == 0)
            {
                animationActor = null;
                animationTarget = null;
                targetDowned = false;
                projectile = false;
                projectileActor = null;
                projectilePictureId = 0;
                projectileFrameCount = 0;
                projectilePaceSeconds = 0;
                projectileMirrorHorizontally = false;
            }
        }
        input.Update(keyboard.GetPressedKeys());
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
        if (session.Mode == CombatScreenMode.ManualTarget)
        {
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
        else if (session.Completed)
        {
            if (Pressed(CombatPresentationAction.Previous))
            {
                session.MoveAction(-1);
            }
            if (Pressed(CombatPresentationAction.Next))
            {
                session.MoveAction(1);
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
        screen.Write(
            2,
            1,
            14,
            0,
            "ECL COMBAT");
        screen.Write(
            2,
            2,
            10,
            0,
            session.Current is { } current
                ? $"ROUND {session.Round}  " +
                  $"TURN {current.Character.Identity.Name}"
                : session.Round > 0
                    ? $"ROUND {session.Round}"
                    : "ENCOUNTER READY");
        if (session.Result is { } result)
        {
            screen.Write(
                2,
                3,
                10,
                0,
                $"OUTCOME {result.Outcome.Outcome}  " +
                $"P{result.Outcome.PlayerSurvivors}/" +
                $"E{result.Outcome.EnemySurvivors}");
            screen.Write(
                2,
                4,
                7,
                0,
                $"ROUNDS {result.Rounds.Count}  " +
                $"ACTIONS {result.Actions.Count}");
            screen.Write(
                2,
                17,
                7,
                0,
                $"{session.ActionSelection + 1,3}/" +
                $"{result.Actions.Count,-3} " +
                Truncate(session.ActionSummary, 30));
        }
        else
        {
            screen.Write(
                2,
                4,
                10,
                0,
                $"ENEMIES {session.EnemyCount}");
        }
        if (session.Combatants.Count > 0)
        {
            DrawBattlefield(spriteBatch, screen);
        }
        if (!session.Completed && session.Options.Count > 0)
        {
            DrawOptions(screen);
        }
        screen.Write(
            2,
            22,
            10,
            0,
            Truncate(
                spriteLoadError ??
                statusText.VisibleText,
                36));
        screen.Write(
            2,
            24,
            8,
            0,
            session.Completed
                ? "UP/DOWN LOG  ENTER CONTINUE"
                : session.Mode == CombatScreenMode.ManualTarget
                    ? "ARROWS MOVE CURSOR  ENTER TARGET  ESC BACK"
                    : session.Options.Count > 0
                    ? "UP/DOWN SELECT  ENTER ACTIVATE  ESC BACK"
                    : "ENTER CONTINUE");
    }

    private void DrawBattlefield(
        SpriteBatch spriteBatch,
        MonoGameTextScreen screen)
    {
        if (session is null)
        {
            return;
        }

        const int width = 34;
        const int height = 10;
        var cells = new char[width, height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (TryTerrainTile(
                        x,
                        y,
                        width,
                        height,
                        out var atlas,
                        out var source,
                        out var visible))
                {
                    spriteBatch.Draw(
                        atlas,
                        new Rectangle(
                            (3 + x) *
                            MonoGameTextScreen.CharacterWidth,
                            (6 + y) *
                            MonoGameTextScreen.CharacterHeight,
                            MonoGameTextScreen.CharacterWidth,
                            MonoGameTextScreen.CharacterHeight),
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
        foreach (var combatant in session.Combatants)
        {
            var x = Math.Min(
                width - 1,
                combatant.Position.X * width /
                (CombatPosition.MaximumX + 1));
            var y = Math.Min(
                height - 1,
                combatant.Position.Y * height /
                (CombatPosition.MaximumY + 1));
            cells[x, y] = combatant.IsPartyMember
                ? '@'
                : combatant.Character.InPlay
                    ? '#'
                    : 'x';
            if (SpriteTexture(combatant) is { } sprite)
            {
                spriteBatch.Draw(
                    sprite,
                    new Rectangle(
                        (3 + x) *
                        MonoGameTextScreen.CharacterWidth - 4,
                        (6 + y) *
                        MonoGameTextScreen.CharacterHeight - 4,
                        16,
                        16),
                        null,
                        Color.White,
                        0,
                        Vector2.Zero,
                        (int)combatant.Facing > 3
                            ? SpriteEffects.FlipHorizontally
                            : SpriteEffects.None,
                        0);
                cells[x, y] = ' ';
            }
        }
        DrawFocusCursor(
            spriteBatch,
            width,
            height);
        DrawTargetPulse(
            spriteBatch,
            width,
            height);
        DrawProjectile(
            spriteBatch,
            width,
            height);
        DrawDownedAnimation(
            spriteBatch,
            width,
            height);
        var hasTileArt =
            dungeonTiles is not null ||
            randomTiles is not null;
        for (var y = 0; y < height; y++)
        {
            if (hasTileArt)
            {
                for (var x = 0; x < width; x++)
                {
                    if (cells[x, y] == ' ')
                    {
                        continue;
                    }
                    screen.Write(
                        3 + x,
                        6 + y,
                        7,
                        0,
                        cells[x, y].ToString());
                }
            }
            else
            {
                var row = new string(
                    Enumerable.Range(0, width)
                        .Select(x => cells[x, y])
                        .ToArray());
                screen.Write(
                    3,
                    6 + y,
                    7,
                    0,
                    row);
            }
        }
        screen.Write(
            2,
            16,
            10,
            0,
            " @ PARTY  # ENEMY  x DOWN  + DOOR");
    }

    private bool TryTerrainTile(
        int displayX,
        int displayY,
        int width,
        int height,
        out Texture2D atlas,
        out Rectangle source,
        out char fallback)
    {
        var arena = session?.Arena;
        if (arena is null)
        {
            atlas = null!;
            source = default;
            fallback = ' ';
            return false;
        }

        var startX = displayX * CombatArenaState.Width / width;
        var endX = (displayX + 1) *
            CombatArenaState.Width / width;
        var startY = displayY * CombatArenaState.Height / height;
        var endY = (displayY + 1) *
            CombatArenaState.Height / height;
        var glyph = '.';
        byte? tileId = null;
        for (var y = startY; y < endY; y++)
        {
            for (var x = startX; x < endX; x++)
            {
                var terrain = SourceCombatTerrainCatalog.Get(
                    arena.GetTerrainId(new(x, y)));
                tileId ??= terrain.TileId;
                if (terrain.MovementCost == byte.MaxValue)
                {
                    tileId = terrain.TileId;
                    glyph = '#';
                    break;
                }
                if (terrain.TileId == 8)
                {
                    tileId = terrain.TileId;
                    glyph = '+';
                }
                var kind = arena.GetTerrain(new(x, y));
                if (kind == CombatTerrainKind.StinkingCloud)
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
            }
            if (glyph == '#')
            {
                break;
            }
        }
        fallback = glyph;
        if (tileId is null ||
            !TryTileAtlas(
                tileId.Value,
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

    private Texture2D? SpriteTexture(
        CombatantState combatant)
    {
        if (sprites is null ||
            session is not { } activeSession)
        {
            return null;
        }

        var frameOffset =
            animationRemaining > 0 &&
            animationActor ==
                combatant.Character.Identity.Id
                ? (byte)128
                : (byte)0;
        DaxPicture? body = null;
        DaxPicture? head = null;
        string key;
        if (combatant.IsPartyMember)
        {
            var headId = combatant.Character.Appearance.IconHead;
            var bodyId = combatant.Character.Appearance.IconBody;
            body = LoadSprite(
                sprites.BodyLoader,
                ActionFrameId(bodyId, frameOffset),
                "B");
            head = LoadSprite(
                sprites.HeadLoader,
                ActionFrameId(headId, frameOffset),
                "H");
            key = $"P:{headId}:{bodyId}:{frameOffset}";
        }
        else
        {
            var pictureId =
                activeSession.CombatPictureId(
                    combatant.Character.Identity.Id);
            body = LoadSprite(
                sprites.EnemyLoader,
                ActionFrameId(pictureId, frameOffset),
                "E");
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
                combatant.IsPartyMember
                    ? combatant.Character.Appearance.IconColors
                    : null);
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
        IReadOnlyList<byte>? iconColors)
    {
        var width = body.PixelWidth;
        var height = body.Height;
        var source = CombatSpriteCompositor.Compose(
            body,
            head,
            iconColors);
        var pixels = new Color[width * height];
        for (var index = 0; index < pixels.Length; index++)
        {
            var color = source[index];
            pixels[index] = color == 0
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

    private void DrawOptions(MonoGameTextScreen screen)
    {
        for (var index = 0;
             index < session!.Options.Count;
             index++)
        {
            var selected = index == session.Selection;
            screen.Write(
                3,
                17 + index,
                selected ? (byte)0 : (byte)10,
                selected ? (byte)15 : (byte)0,
                Truncate(session.Options[index], 34));
        }
    }

    private void DrawFocusCursor(
        SpriteBatch spriteBatch,
        int displayWidth,
        int displayHeight)
    {
        var target = session?.FocusedPosition;
        if (target is not { } position)
        {
            return;
        }
        DrawCellCursor(
            spriteBatch,
            position,
            displayWidth,
            displayHeight,
            Color.Yellow);
    }

    private void DrawTargetPulse(
        SpriteBatch spriteBatch,
        int displayWidth,
        int displayHeight)
    {
        if (animationRemaining <= 0 ||
            animationTarget is not { } target ||
            session?.Combatants.FirstOrDefault(
                combatant =>
                    combatant.Character.Identity.Id == target)
                is not { } targetCombatant)
        {
            return;
        }
        DrawCellCursor(
            spriteBatch,
            targetCombatant.Position,
            displayWidth,
            displayHeight,
            targetDowned ? Color.Red : Color.White,
            thickness: 2);
    }

    private void DrawProjectile(
        SpriteBatch spriteBatch,
        int displayWidth,
        int displayHeight)
    {
        if (!projectile ||
            animationRemaining <= 0 ||
            projectileActor is not { } actorId ||
            animationTarget is not { } targetId ||
            session is not { } activeSession ||
            activeSession.Combatants.FirstOrDefault(
                combatant =>
                    combatant.Character.Identity.Id ==
                    actorId) is not { } actor ||
            activeSession.Combatants.FirstOrDefault(
                combatant =>
                    combatant.Character.Identity.Id ==
                    targetId) is not { } target)
        {
            return;
        }
        var progress = Math.Clamp(
            1 - animationRemaining / animationDuration,
            0,
            1);
        var start = DisplayCellCenter(
            actor.Position,
            displayWidth,
            displayHeight);
        var end = DisplayCellCenter(
            target.Position,
            displayWidth,
            displayHeight);
        var current = new Vector2(
            start.X + (end.X - start.X) * (float)progress,
            start.Y + (end.Y - start.Y) * (float)progress);
        var frame =
            projectileFrameCount == 0 ||
            projectilePaceSeconds == 0
                ? (byte)(progress < 0.5 ? 0 : 1)
                : (byte)(((int)(
                    (animationDuration - animationRemaining) /
                    projectilePaceSeconds)) %
                    2);
        var texture =
            ProjectileTexture(
                projectilePictureId,
                frame);
        if (texture is not null)
        {
            var size = Math.Max(
                8,
                Math.Min(
                    texture.Width,
                    MonoGameTextScreen.CharacterWidth * 2));
            spriteBatch.Draw(
                texture,
                new Rectangle(
                    (int)current.X - size / 2,
                    (int)current.Y - size / 2,
                    size,
                    size),
                null,
                Color.White,
                0,
                Vector2.Zero,
                projectileMirrorHorizontally
                    ? SpriteEffects.FlipHorizontally
                    : SpriteEffects.None,
                0);
            return;
        }
        if (pixel is not null)
        {
            spriteBatch.Draw(
                pixel,
                new Rectangle(
                    (int)current.X - 2,
                    (int)current.Y - 2,
                    4,
                    4),
                Color.LightYellow);
        }
    }

    private void DrawDownedAnimation(
        SpriteBatch spriteBatch,
        int displayWidth,
        int displayHeight)
    {
        if (!targetDowned ||
            animationRemaining <= 0 ||
            animationTarget is not { } targetId ||
            session?.Combatants.FirstOrDefault(
                combatant =>
                    combatant.Character.Identity.Id ==
                    targetId)
                is not { } target ||
            ProjectileTexture(
                25,
                (byte)(((int)(
                    (animationDuration -
                     animationRemaining) /
                    0.01)) % 2)) is not { } texture)
        {
            return;
        }
        var center = DisplayCellCenter(
            target.Position,
            displayWidth,
            displayHeight);
        var size = Math.Max(
            12,
            Math.Min(
                texture.Width,
                MonoGameTextScreen.CharacterWidth * 3));
        spriteBatch.Draw(
            texture,
            new Rectangle(
                (int)center.X - size / 2,
                (int)center.Y - size / 2,
                size,
                size),
            Color.White);
    }

    private static Vector2 DisplayCellCenter(
        CombatPosition position,
        int displayWidth,
        int displayHeight)
    {
        var x = Math.Min(
            displayWidth - 1,
            position.X * displayWidth /
            (CombatPosition.MaximumX + 1));
        var y = Math.Min(
            displayHeight - 1,
            position.Y * displayHeight /
            (CombatPosition.MaximumY + 1));
        return new(
            (3 + x) *
                MonoGameTextScreen.CharacterWidth +
            MonoGameTextScreen.CharacterWidth / 2,
            (6 + y) *
                MonoGameTextScreen.CharacterHeight +
            MonoGameTextScreen.CharacterHeight / 2);
    }

    private Texture2D? ProjectileTexture(
        byte pictureId,
        byte frame)
    {
        if (sprites?.GenericLoader is not { } loader)
        {
            return null;
        }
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
                null);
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

    private void DrawCellCursor(
        SpriteBatch spriteBatch,
        CombatPosition position,
        int displayWidth,
        int displayHeight,
        Color color,
        int thickness = 1)
    {
        if (pixel is null)
        {
            return;
        }
        var x = Math.Min(
            displayWidth - 1,
            position.X * displayWidth /
            (CombatPosition.MaximumX + 1));
        var y = Math.Min(
            displayHeight - 1,
            position.Y * displayHeight /
            (CombatPosition.MaximumY + 1));
        var left =
            (3 + x) *
                MonoGameTextScreen.CharacterWidth -
            5;
        var top =
            (6 + y) *
                MonoGameTextScreen.CharacterHeight -
            5;
        const int size = 18;
        spriteBatch.Draw(
            pixel,
            new Rectangle(left, top, size, thickness),
            color);
        spriteBatch.Draw(
            pixel,
            new Rectangle(
                left,
                top + size - thickness,
                size,
                thickness),
            color);
        spriteBatch.Draw(
            pixel,
            new Rectangle(left, top, thickness, size),
            color);
        spriteBatch.Draw(
            pixel,
            new Rectangle(
                left + size - thickness,
                top,
                thickness,
                size),
            color);
    }

    private void ObserveActions()
    {
        if (session is null ||
            presentedActionCount >= session.Actions.Count)
        {
            return;
        }
        var action =
            session.Actions[presentedActionCount];
        while (++presentedActionCount <
               session.Actions.Count)
        {
            action = session.Actions[
                presentedActionCount];
        }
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
            : (byte)CombatGeometry.DirectionToward(
                actorCombatant.Position,
                target.Position);
        var cue = presentationCues.Create(
            action,
            actorCombatant.PrimaryWeapon,
            direction);
        animationTarget = cue.Target;
        targetDowned = cue.TargetDowned;
        projectile = cue.Projectile;
        projectileActor =
            cue.Projectile ? action.Actor : null;
        projectilePictureId =
            cue.ProjectilePictureId ?? 0;
        projectileFrameCount =
            cue.ProjectileFrameCount;
        projectilePaceSeconds =
            cue.ProjectilePaceSeconds;
        projectileMirrorHorizontally =
            cue.ProjectileMirrorHorizontally;
        animationDuration =
            cue.TargetDowned
                ? 0.09
                : cue.Projectile && target is not null
                ? Math.Max(
                    0.35,
                    Math.Max(
                        1,
                        CombatGeometry.ChebyshevDistance(
                            actorCombatant.Position,
                            target.Position)) *
                    cue.ProjectileFrameCount *
                    cue.ProjectilePaceSeconds)
                : 0.35;
        animationActor = null;
        animationRemaining = 0;
        if (cue.AnimationActor is { } actor)
        {
            animationActor = actor;
            animationRemaining = animationDuration;
        }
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

    private static string Truncate(
        string value,
        int maximum) =>
        value.Length <= maximum
            ? value
            : value[..maximum];

    private sealed class SyntheticCreatureCatalog :
        IEclCreatureCatalog
    {
        public Character Create(
            byte creatureId,
            int encounterIndex) =>
            new(
                new(
                    new(1_000 + encounterIndex),
                    $"Creature {creatureId}",
                    Race.Monster,
                    CharacterClass.Fighter,
                    0,
                    0)
                {
                    CreatureId = creatureId,
                },
                new(),
                new())
            {
                Status = CreatureStatus.Okay,
                CurrentHitPoints = 8,
                MaximumHitPoints = 8,
                Progression = new()
                {
                    BaseThac0 = 20,
                    BaseArmorClass = 10,
                    MovementBase = 6,
                    ExperienceAward = 100,
                    RolledHitPoints = 8,
                },
            };
    }
}
