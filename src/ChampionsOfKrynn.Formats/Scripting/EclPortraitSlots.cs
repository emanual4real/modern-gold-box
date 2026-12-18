using ChampionsOfKrynn.Formats.Presentation;

namespace ChampionsOfKrynn.Formats.Scripting;

/// <summary>
/// The two portrait slots, GDVars.portraits[1..2] (head and body), as
/// portrait.pas:LoadPortraitBufs (lines 198-218) fills them, with the
/// last ids eclmenu.pas:DisplayPortrait (lines 370-377) asked for
/// (GDVars.portraitHeadId and portraitBodyId).
/// </summary>
public sealed class EclPortraitSlots
{
    /// <summary>
    /// The message LoadPortraitBufs shows when a picture is missing
    /// (lines 207 and 214). SOURCE DEFECT: portrait.pas:LoadPortraitBufs,
    /// line 214 shows it for a missing body too.
    /// </summary>
    public const string NotFoundMessage = "head not found";

    /// <summary>The empty slot's file id (gameinit.pas, line 130).</summary>
    public const byte NoFile = 255;

    /// <summary>portraits[1].fileId.</summary>
    public byte HeadFileId { get; private set; } = NoFile;

    /// <summary>portraits[1].pic: the HEAD picture, or null.</summary>
    public DaxPicture? Head { get; private set; }

    /// <summary>portraits[2].fileId.</summary>
    public byte BodyFileId { get; private set; } = NoFile;

    /// <summary>portraits[2].pic: the BODY picture, or null.</summary>
    public DaxPicture? Body { get; private set; }

    /// <summary>
    /// GDVars.portraitHeadId: the head DisplayPortrait last asked for
    /// (line 373), zero before any.
    /// </summary>
    public byte HeadId { get; private set; }

    /// <summary>GDVars.portraitBodyId (line 374).</summary>
    public byte BodyId { get; private set; }

    /// <summary>
    /// DisplayPortrait's loading (eclmenu.pas, lines 373-375): records the
    /// ids, then loads each slot whose id is not 255 and differs from the
    /// one loaded (portrait.pas, lines 203-216). An id of 255 keeps what
    /// the slot holds. A picture that cannot be loaded leaves its slot
    /// empty but takes the id, as Blit.LoadPic frees the old picture
    /// first (blit.pas, lines 256-258).
    /// </summary>
    /// <param name="headId">The HEAD id: the picture-loading word's byte.</param>
    /// <param name="bodyId">The BODY id: the picture's id.</param>
    /// <param name="headLoader">Reads HEAD&lt;disk&gt;.DAX, or null.</param>
    /// <param name="bodyLoader">Reads BODY&lt;disk&gt;.DAX, or null.</param>
    /// <returns>True when a picture was missing ("head not found").</returns>
    public bool Load(
        byte headId,
        byte bodyId,
        Func<byte, DaxPicture>? headLoader,
        Func<byte, DaxPicture>? bodyLoader)
    {
        HeadId = headId;
        BodyId = bodyId;
        var missing = false;
        if (headId != NoFile && HeadFileId != headId)
        {
            Head = TryLoad(headLoader, headId);
            missing |= Head is null;
            HeadFileId = headId;
        }
        if (bodyId != NoFile && BodyFileId != bodyId)
        {
            Body = TryLoad(bodyLoader, bodyId);
            missing |= Body is null;
            BodyFileId = bodyId;
        }
        return missing;
    }

    /// <summary>
    /// Frees both slots (explore.pas:ResolveMovement, lines 540-543;
    /// combatst.pas:CombatStart, lines 823-828). The ids DisplayPortrait
    /// recorded stay.
    /// </summary>
    public void Reset()
    {
        Head = null;
        Body = null;
        HeadFileId = NoFile;
        BodyFileId = NoFile;
    }

    // PORT DEFECT: daxio.pas:LoadDax on a missing archive is not modeled;
    // the port treats an unconfigured archive (the game ships no HEAD1 or
    // BODY1) like a missing entry.
    private static DaxPicture? TryLoad(Func<byte, DaxPicture>? loader, byte id)
    {
        if (loader is null)
        {
            return null;
        }
        try
        {
            return loader(id);
        }
        catch (KeyNotFoundException)
        {
            return null;
        }
    }
}
