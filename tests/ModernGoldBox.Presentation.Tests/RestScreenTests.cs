using ModernGoldBox.Core.Camp;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;

namespace ModernGoldBox.Presentation.Tests;

public sealed class RestScreenTests
{
    private sealed class Member : IPartyMember
    {
        public string Name => "Sturm";
        public bool InPlay => true;
        public bool ReadyToTrain => false;
        public bool IsOpponent => false;
        public int ArmorClass => 50;
        public int CurrentHitPoints => 8;
        public int MaximumHitPoints => 8;
    }

    private sealed class Host : IRestScreenHost
    {
        public int Drawn { get; private set; }
        public ICampRestTime Time => throw new NotSupportedException();
        public byte TextDelay => 4;
        public bool Remaining => true;
        public void BeginPreparationRest() => throw new NotSupportedException();
        public bool BeginFix() => true;
        public void BeginFixRest() { }

        public IReadOnlyList<RestNotice> Step(out bool interrupted)
        {
            interrupted = false;
            return [new RestNotice.Creature(new Member(), "is fully healed", true)];
        }

        public IReadOnlyList<RestNotice> FinishHealingRest() => [];
        public IReadOnlyList<RestNotice> FinishCureRest() => [];
        public void End(bool fix, bool interrupted) { }
        public void DrawParty(IndexedCanvas canvas) => Drawn++;
        public void DrawPositionAndTime(IndexedCanvas canvas) { }
        public void PlaySound(ushort command) { }
    }

    // DKK charhlp.pas:AnnounceHealStatus (1360-1362): after the message the party list is drawn again.
    [Fact]
    public void AMembersMessageDrawsThePartyListAgain()
    {
        var text = new CanvasText(new byte[CanvasText.GlyphCount * 8]);
        var host = new Host();
        var screen = new RestScreen(text, new PartyRosterPanel(text), host);
        var canvas = new IndexedCanvas(320, 200);
        screen.OpenFix(canvas);

        screen.Advance(canvas, 16);

        Assert.IsType<RestNotice.Creature>(screen.Shown);
        Assert.Equal(1, host.Drawn);
    }
}
