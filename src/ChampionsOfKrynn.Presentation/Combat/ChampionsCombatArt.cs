using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Formats.Presentation;
using ModernGoldBox.Presentation;

namespace ChampionsOfKrynn.Presentation.Combat;

/// <summary>Where CoK's combat pictures come from: the archives' entries and the three tile sets (any may be missing).</summary>
public sealed record ChampionsCombatPictures
{
    /// <summary>CHEAD, CBODY, CPIC and COMSPR entries.</summary>
    public Func<byte, DaxPicture>? Head { get; init; }

    public Func<byte, DaxPicture>? Body { get; init; }

    public Func<byte, DaxPicture>? Monster { get; init; }

    public Func<byte, DaxPicture>? Sprite { get; init; }

    /// <summary>DUNGCOM, WILDCOM and RANDCOM.</summary>
    public DaxPicture? DungeonTiles { get; init; }

    public DaxPicture? WildernessTiles { get; init; }

    public DaxPicture? RandomTiles { get; init; }
}

/// <summary>CoK's combat tiles and icons as the shared arena view draws them (maptiles.pas:LoadIconAnim, combatst.pas:LoadCombatTileSet).</summary>
public sealed class ChampionsCombatArt(ChampionsCombatPictures pictures) : ICombatArt
{
    private const int TilePixels = ChampionsCombatView.TilePixels;

    // RANDCOM's six tiles follow from this number.
    private const int FirstRandomTile = 34;
    private const int TileCount = 40;

    /// <summary>The arena's tiles by their numbers, with a black tile for a number that has none.</summary>
    public IReadOnlyList<byte[]> LoadTiles(bool wilderness)
    {
        var tiles = new byte[TileCount][];
        var blank = new byte[TilePixels * TilePixels];
        Array.Fill(tiles, blank);
        Copy(wilderness ? pictures.WildernessTiles : pictures.DungeonTiles, 0, wilderness ? 33 : 25);
        Copy(pictures.RandomTiles, FirstRandomTile, TileCount - FirstRandomTile);
        return tiles;

        void Copy(DaxPicture? set, int first, int count)
        {
            for (var index = 0; set is not null && index < count && index < set.Frames.Count; index++)
            {
                tiles[first + index] = set.Frames[index];
            }
        }
    }

    /// <summary>
    /// A creature's two poses: a CPIC picture for a monster (<paramref name="monsterPicture"/>) and for a party member added from a
    /// creature, else a head on a body in the character's colors. None when a picture is missing.
    /// </summary>
    public IconImage[] LoadIcon(CombatantState creature, byte monsterPicture)
    {
        ArgumentNullException.ThrowIfNull(creature);
        var character = creature.Character;
        var appearance = character.Appearance;
        var fromCreature = creature.IsPartyMember &&
            CombatPartySpriteIdResolver.UsesCreaturePicture(appearance.IconSize, character.Identity.CreatureId);
        var poses = new IconImage[2];
        for (var pose = 0; pose < 2; pose++)
        {
            var offset = (byte)(pose * 128);
            IconImage? image;
            if (creature.IsPartyMember && !fromCreature && appearance.IconSize is 1 or 2)
            {
                var body = Load(pictures.Body, CombatPartySpriteIdResolver.Resolve(appearance.IconBody, appearance.IconSize, offset));
                var head = Load(pictures.Head, CombatPartySpriteIdResolver.Resolve(appearance.IconHead, appearance.IconSize, offset));
                image = body is null
                    ? null
                    : Image(body, CombatSpriteCompositor.ComposeWithOpacity(
                        body, head, CombatPartySpriteAppearanceResolver.ResolveColors(appearance.IconColors)));
            }
            else
            {
                var id = fromCreature ? character.Identity.CreatureId : monsterPicture;
                var picture = Load(pictures.Monster, unchecked((byte)(id + offset)));
                image = picture is null ? null : Image(picture, CombatSpriteCompositor.ComposeCreatureIcon(picture));
            }

            if (image is null)
            {
                return [];
            }

            poses[pose] = image;
        }

        return poses;
    }

    // gameinit.pas:213-215 loads COMSPR 0 to 11 into slots 13 to 24 and picture 25 into slot 25. The shared view numbers its slots
    // as DKK does: 23 is the falling creature (CoK's slot 24), 24 the damage burst (CoK's 23) and 28 the cursor (CoK's 25).
    public IconImage? LoadCombatPose(byte cell, byte half)
    {
        var entry = cell switch
        {
            23 => 11,
            24 => 10,
            CombatView<CombatantState>.CursorSlot => 25,
            _ => cell - 13,
        };
        var picture = Load(pictures.Sprite, unchecked((byte)(entry + half * 128)));
        return picture is null ? null : Image(picture, CombatSpriteCompositor.ComposeWithOpacity(picture, null));
    }

    // CoK's clouds and bodies are terrain tiles.
    public IconImage? LoadCombatOverlay(byte code) => null;

    private static IconImage Image(DaxPicture picture, (byte[] Pixels, bool[] Opacity) composed)
    {
        var pixels = composed.Pixels.ToArray();
        for (var index = 0; index < pixels.Length; index++)
        {
            if (!composed.Opacity[index])
            {
                pixels[index] = IconImage.Transparent;
            }
        }

        return new(picture.PixelWidth, picture.Height, pixels);
    }

    // A missing or damaged picture is left out; the creature is still in the fight.
    private static DaxPicture? Load(Func<byte, DaxPicture>? loader, byte id)
    {
        try
        {
            return loader?.Invoke(id);
        }
        catch (Exception exception) when (
            exception is KeyNotFoundException or InvalidDataException or EndOfStreamException or FormatException or OverflowException)
        {
            return null;
        }
    }
}
