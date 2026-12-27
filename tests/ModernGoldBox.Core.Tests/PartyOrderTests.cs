using ModernGoldBox.Core.Camp;

namespace ModernGoldBox.Core.Tests;

// camp.pas:OrderMoveUp and OrderMoveDown (CoK 734-790, DKK 700-755).
public sealed class PartyOrderTests
{
    [Fact]
    public void MovesWrapAround()
    {
        var list = new List<int> { 1, 2, 3 };
        Assert.Equal(1, PartyOrder.MoveUp(list, 2));
        Assert.Equal([1, 3, 2], list);
        Assert.Equal(2, PartyOrder.MoveUp(list, 0));
        Assert.Equal([3, 2, 1], list);
        Assert.Equal(0, PartyOrder.MoveDown(list, 2));
        Assert.Equal([1, 3, 2], list);
        Assert.Equal(1, PartyOrder.MoveDown(list, 0));
        Assert.Equal([3, 1, 2], list);
    }
}
