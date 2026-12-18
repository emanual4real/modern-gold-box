using ChampionsOfKrynn.Formats.Presentation;
using ChampionsOfKrynn.Formats.Scripting;

namespace ChampionsOfKrynn.Formats.Tests;

// Expectations come from portrait.pas:LoadPortraitBufs (lines 198-218),
// eclmenu.pas:DisplayPortrait (lines 370-377) and the slot resets in
// explore.pas:ResolveMovement (lines 539-543) and
// combatst.pas:CombatStart (lines 823-828).
public sealed class EclPortraitSlotsTests
{
    [Fact]
    public void TheSlotsStartEmpty()
    {
        // gameinit.pas, lines 130-131.
        var slots = new EclPortraitSlots();

        Assert.Equal(EclPortraitSlots.NoFile, slots.HeadFileId);
        Assert.Equal(EclPortraitSlots.NoFile, slots.BodyFileId);
        Assert.Null(slots.Head);
        Assert.Null(slots.Body);
    }

    [Fact]
    public void LoadFillsBothSlotsAndRecordsTheIds()
    {
        var loads = new List<string>();
        var slots = new EclPortraitSlots();

        var missing = slots.Load(
            0x45,
            0x44,
            Loader("head", loads),
            Loader("body", loads));

        Assert.False(missing);
        Assert.Equal(["head 69", "body 68"], loads);
        Assert.Equal((byte)0x45, slots.HeadFileId);
        Assert.Equal((byte)0x44, slots.BodyFileId);
        Assert.Equal((byte)0x45, slots.HeadId);
        Assert.Equal((byte)0x44, slots.BodyId);
        Assert.Equal(0x45, slots.Head!.OriginX);
        Assert.Equal(0x44, slots.Body!.OriginX);
    }

    [Fact]
    public void AnIdAlreadyLoadedIsNotLoadedAgain()
    {
        // Lines 204-205 and 211-212.
        var loads = new List<string>();
        var slots = new EclPortraitSlots();
        slots.Load(0x45, 0x44, Loader("head", loads), Loader("body", loads));
        var head = slots.Head;

        slots.Load(0x44, 0x44, Loader("head", loads), Loader("body", loads));

        Assert.Equal(["head 69", "body 68", "head 68"], loads);
        Assert.NotSame(head, slots.Head);
        Assert.Equal((byte)0x44, slots.HeadFileId);
    }

    [Fact]
    public void Id255KeepsTheSlotsPicture()
    {
        // Lines 203 and 210: an id of 255 is skipped, so the slot keeps
        // its picture; the recorded ids still change (eclmenu.pas,
        // lines 373-374).
        var loads = new List<string>();
        var slots = new EclPortraitSlots();
        slots.Load(0x45, 0x44, Loader("head", loads), Loader("body", loads));
        var head = slots.Head;

        slots.Load(255, 0x44, Loader("head", loads), Loader("body", loads));

        Assert.Same(head, slots.Head);
        Assert.Equal((byte)0x45, slots.HeadFileId);
        Assert.Equal((byte)255, slots.HeadId);
        Assert.Equal(2, loads.Count);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void AMissingPictureEmptiesItsSlotAndReportsHeadNotFound(
        bool headMissing)
    {
        // Lines 206-208 and 213-215: LoadPic frees the old picture first
        // (blit.pas, line 256), so the slot is left empty, and the id is
        // still recorded. SOURCE DEFECT: line 214 also says "head not
        // found" for a missing body.
        var loads = new List<string>();
        var slots = new EclPortraitSlots();
        slots.Load(0x45, 0x44, Loader("head", loads), Loader("body", loads));

        var missing = slots.Load(
            0x46,
            0x47,
            headMissing ? Missing : Loader("head", loads),
            headMissing ? Loader("body", loads) : Missing);

        Assert.True(missing);
        Assert.Equal("head not found", EclPortraitSlots.NotFoundMessage);
        Assert.Equal((byte)0x46, slots.HeadFileId);
        Assert.Equal((byte)0x47, slots.BodyFileId);
        Assert.Equal(headMissing, slots.Head is null);
        Assert.Equal(!headMissing, slots.Body is null);
    }

    [Fact]
    public void NoArchiveIsTreatedAsAMissingPicture()
    {
        var slots = new EclPortraitSlots();

        Assert.True(slots.Load(0x45, 0x44, null, null));
        Assert.Null(slots.Head);
        Assert.Null(slots.Body);
    }

    [Fact]
    public void ResetFreesBothSlotsAndKeepsTheRecordedIds()
    {
        var loads = new List<string>();
        var slots = new EclPortraitSlots();
        slots.Load(0x45, 0x44, Loader("head", loads), Loader("body", loads));

        slots.Reset();

        Assert.Null(slots.Head);
        Assert.Null(slots.Body);
        Assert.Equal(EclPortraitSlots.NoFile, slots.HeadFileId);
        Assert.Equal(EclPortraitSlots.NoFile, slots.BodyFileId);
        Assert.Equal((byte)0x45, slots.HeadId);
        Assert.Equal((byte)0x44, slots.BodyId);

        slots.Load(0x45, 0x44, Loader("head", loads), Loader("body", loads));
        Assert.Equal(4, loads.Count);
    }

    /// <summary>A loader whose picture's origin X is its id.</summary>
    private static Func<byte, DaxPicture> Loader(
        string name,
        List<string> loads) =>
        id =>
        {
            loads.Add($"{name} {id}");
            return new DaxPicture(1, 1, id, 0, [new byte[8]]);
        };

    private static DaxPicture Missing(byte id) =>
        throw new KeyNotFoundException($"No entry {id}.");
}
