using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Camp;
using ChampionsOfKrynn.Presentation.Characters;
using ModernGoldBox.Core.Characters;
using ModernGoldBox.Presentation;
using ModernGoldBox.Presentation.Menus;

namespace ChampionsOfKrynn.Presentation.Camp;

/// <summary>What the shared Alter menu (<see cref="CampAlterMenu"/>) changes in a CoK camp: its party, difficulty and game delay.</summary>
// The source's picture and animation flags (camp.pas:916-960) keep their loaded values so saves round-trip; nothing reads them.
public sealed class CampAlterState(CampSession camp) : ICampPartyState
{
    private const byte Up = 72;

    public IReadOnlyList<IPartyMember> Party =>
        camp.Party.Members.Select(member => (IPartyMember)new PartyMemberView(member)).ToArray();

    public int CurrentIndex
    {
        get
        {
            for (var index = 0; index < camp.Party.Members.Count; index++)
            {
                if (ReferenceEquals(camp.Party.Members[index], camp.Party.Current))
                {
                    return index;
                }
            }
            return -1;
        }
    }

    public InterfaceState Interface => InterfaceState.Camping;

    public void SelectAdjacent(byte key)
    {
        if (key == Up)
        {
            camp.Party.SelectPrevious();
        }
        else
        {
            camp.Party.SelectNext();
        }
    }

    public void SelectMember(int index) => camp.Party.TrySelectIndex(index);

    public void MoveCurrent(bool up)
    {
        if (up)
        {
            camp.Party.MoveCurrentUp();
        }
        else
        {
            camp.Party.MoveCurrentDown();
        }
    }

    public void RemoveCurrent() => camp.Party.RemoveCurrent();

    public byte Difficulty
    {
        get => (byte)camp.Options.Difficulty;
        set => camp.SetDifficulty((Difficulty)value);
    }

    public byte TextDelay
    {
        get => camp.Options.GameDelay;
        set
        {
            // SpeedUp lowers the delay and SlowDown raises it; both keep the world state's copy in step.
            while (camp.Options.GameDelay > value)
            {
                camp.SpeedUp();
            }
            while (camp.Options.GameDelay < value)
            {
                camp.SlowDown();
            }
        }
    }
}
