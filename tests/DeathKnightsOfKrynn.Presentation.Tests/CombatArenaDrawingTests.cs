using DeathKnightsOfKrynn.Core.Combat;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Presentation;

namespace DeathKnightsOfKrynn.Presentation.Tests;

// Expectations come from cbtmap.pas (DKK) DrawTerrainCell 180-224, DrawCursorCell 226-250, DisplayMapViewCentered 628-640,
// maptiles.pas DrawIconAnimSprite 98-112, blit.pas MirrorPic, and charhlp.pas DisplayCombatInterface 1576-1581 and ScatterCombatIcon
// 1808-1853. The art is made so that each pixel says which picture it came from.
public sealed class CombatArenaDrawingTests
{
    private const byte Floor = 22;
    private const byte LeftHalf = 100;
    private const byte RightHalf = 101;
    private const byte Posed = 102;
    private const byte Overlaid = 110;
    private const byte Cursor = 120;

    private sealed class Art : ICombatArt
    {
        public IconImage? LoadCombatPose(byte cell, byte half) => Solid(cell == CombatView<RoundCreature>.CursorSlot ? Cursor : (byte)130);

        public IconImage? LoadCombatOverlay(byte code) => Solid(Overlaid);
    }

    private sealed class Scene(ModernGoldBox.Core.Combat.CombatMap<RoundCreature> map, CombatArena arena, IReadOnlyList<RoundCreature> creatures) : ICombatScene<RoundCreature>
    {
        public IReadOnlyList<RoundCreature> Creatures => creatures;

        public ModernGoldBox.Core.Combat.CombatMap<RoundCreature> Map => map;

        public CombatArenaGrid Arena => arena;
    }

    private sealed class View(ICombatArt art) : CombatView<RoundCreature>(art)
    {
        protected override byte OutsideTerrain => 21;

        protected override ushort StepSound => 0;

        protected override bool HasOverlay(byte terrain) => terrain is >= 28 and <= 31;

        public void Start(IndexedCanvas canvas, ICombatScene<RoundCreature> fight, Func<int, IconImage[]> icons, Action frame) =>
            Open(canvas, fight, [.. Enumerable.Range(0, 256).Select(code => Solid((byte)code).Pixels)], icons, frame);
    }

    private static IconImage Solid(byte colour) => new(24, 24, [.. Enumerable.Repeat(colour, 24 * 24)]);

    private static IconImage Halves(byte left, byte right) =>
        new(24, 24, [.. Enumerable.Range(0, 24 * 24).Select(at => at % 24 < 12 ? left : right)]);

    private static RoundCreature At(int x, int y, byte size = 1) =>
        new(PartyPanelTests.Member("Sturm")) { X = x, Y = y, IconSize = size };

    // The map needs no movement rules to be drawn.
    private static Scene Fight(CombatArena arena, RoundCreature[] creatures) =>
        new(new ModernGoldBox.Core.Combat.CombatMap<RoundCreature>(
            new CombatState(arena, [], [], [], []) { InCombat = true }, creatures, null!, _ => false), arena, creatures);

    private static (View View, Scene Scene, IndexedCanvas Canvas) Open(params RoundCreature[] creatures) => Open(_ => { }, creatures);

    private static (View View, Scene Scene, IndexedCanvas Canvas) Open(Action<byte[]> paint, params RoundCreature[] creatures)
    {
        var cells = Enumerable.Repeat(Floor, CombatArena.Width * CombatArena.Height).ToArray();
        paint(cells);
        var arena = new CombatArena(cells);
        var scene = Fight(arena, creatures);
        var view = new View(new Art());
        var canvas = new IndexedCanvas(320, 200);
        view.Start(canvas, scene, _ => [Halves(LeftHalf, RightHalf), Solid(Posed)], () => { });
        return (view, scene, canvas);
    }

    // The colour of a pixel of the view's cell; the view starts one cell in from the screen's corner.
    private static byte Pixel(IndexedCanvas canvas, int column, int row, int x = 0, int y = 0) =>
        canvas.Pixels[(8 + row * 24 + y) * 320 + 8 + column * 24 + x];

    private static byte Ground(Scene scene, byte terrain) => scene.Arena.Policy.GetTerrain(terrain).TileId;

    [Fact]
    public void OpeningLoadsEveryIconDrawsTheFrameAndThenTheArena()
    {
        var order = new List<string>();
        var cells = Enumerable.Repeat(Floor, CombatArena.Width * CombatArena.Height).ToArray();
        var arena = new CombatArena(cells);
        RoundCreature[] creatures = [At(3, 3), At(4, 3)];
        var scene = Fight(arena, creatures);
        var view = new View(new Art());
        var canvas = new IndexedCanvas(320, 200);

        view.Start(canvas, scene, slot => { order.Add("icon " + slot); return [Halves(LeftHalf, RightHalf)]; }, () => order.Add("frame"));

        Assert.Equal(["icon 0", "icon 1", "frame"], order);
        Assert.Equal(LeftHalf, Pixel(canvas, 3, 3));
        Assert.Equal(Ground(scene, Floor), Pixel(canvas, 2, 3));
    }

    // maptiles.pas:104: facings past 3 are drawn mirrored.
    [Theory]
    [InlineData(0, LeftHalf)]
    [InlineData(3, LeftHalf)]
    [InlineData(4, RightHalf)]
    [InlineData(7, RightHalf)]
    public void AnIconIsMirroredPastSoutheast(int facing, byte left)
    {
        var creature = At(3, 3);
        creature.Facing = (ModernGoldBox.Core.GridDirection)facing;

        var (_, _, canvas) = Open(creature);

        Assert.Equal(left, Pixel(canvas, 3, 3));
        Assert.Equal(left == LeftHalf ? RightHalf : LeftHalf, Pixel(canvas, 3, 3, 23));
    }

    [Fact]
    public void AnAttackerIsDrawnInItsSecondPose()
    {
        var creature = At(3, 3);
        var (view, scene, canvas) = Open(creature);

        view.Posed = [creature];
        view.Draw(canvas, scene);

        Assert.Equal(Posed, Pixel(canvas, 3, 3));
    }

    // cbtmap.pas:DisplayMapViewCentered: the view moves when the creature is more than delta cells from its middle.
    [Fact]
    public void TheViewGoesToACreatureFarFromItsMiddle()
    {
        var near = At(4, 4);
        var far = At(20, 12);
        var (view, scene, canvas) = Open(near, far);

        view.ScrollTo(canvas, scene, near);
        Assert.Equal((0, 0), (scene.Map.ViewOriginX, scene.Map.ViewOriginY));
        view.ScrollTo(canvas, scene, far);

        Assert.Equal((17, 9), (scene.Map.ViewOriginX, scene.Map.ViewOriginY));
        Assert.Equal(LeftHalf, Pixel(canvas, 3, 3));
    }

    // cbtmap.pas:DrawCursorCell: the cursor on every cell the size covers.
    [Fact]
    public void TheCursorIsTheSizeItIsGiven()
    {
        var (view, scene, canvas) = Open(At(0, 0));

        view.DrawCursor(canvas, scene, 3, 3, size: 4);

        foreach (var (column, row) in new[] { (3, 3), (4, 3), (3, 4), (4, 4) })
        {
            Assert.Equal(Cursor, Pixel(canvas, column, row));
        }
        Assert.Equal(Ground(scene, Floor), Pixel(canvas, 5, 3));
    }

    [Fact]
    public void TheCreatureUnderTheCursorIsDrawnOverIt()
    {
        var (view, scene, canvas) = Open(At(3, 3));

        view.DrawCursor(canvas, scene, 3, 3);

        Assert.Equal(LeftHalf, Pixel(canvas, 3, 3));
    }

    // cbtmap.pas:193-216: a cloud is the ground beneath with the cloud's picture over it.
    [Fact]
    public void ACloudIsDrawnOverTheGroundBeneathIt()
    {
        var (_, _, canvas) = Open(cells => cells[1 * CombatArena.Width + 1] = 28, At(3, 3));

        Assert.Equal(Overlaid, Pixel(canvas, 1, 1));
    }

    [Fact]
    public void NothingOfAnIconLeavesTheView()
    {
        var (_, _, canvas) = Open(At(3, 3), At(6, 3, 2));

        Assert.Equal(0, canvas.Pixels[(8 + 3 * 24) * 320 + 8 + 7 * 24]);
    }

    // charhlp.pas:ScatterCombatIcon (1822-1852): the view is centred on the target, the sound goes out, and pictures are strewn round it.
    [Fact]
    public void ABurstCentresTheViewAndScattersItsPictures()
    {
        var (view, scene, canvas) = Open(At(3, 3));
        var sounds = new List<ushort>();
        view.Sound = sounds.Add;

        view.BeginFlight(canvas, scene, new FlightPath([], 0, [], [], new ScatterBurst(18, 1, 20, 12, 7)));
        Assert.Equal((17, 9), (scene.Map.ViewOriginX, scene.Map.ViewOriginY));
        var before = canvas.Pixels.ToArray().Count(pixel => pixel == 130);
        Assert.True(view.AdvanceFlight(canvas, scene, 0));
        var during = canvas.Pixels.ToArray().Count(pixel => pixel == 130);
        while (view.AdvanceFlight(canvas, scene, CombatView<RoundCreature>.RingMilliseconds))
        {
        }

        Assert.Equal([7], sounds);
        Assert.Equal((0, true), (before, during > 0));
        Assert.False(view.Flying);
        Assert.DoesNotContain((byte)130, canvas.Pixels.ToArray());
    }
}
