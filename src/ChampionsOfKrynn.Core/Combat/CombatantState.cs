using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Magic;

namespace ChampionsOfKrynn.Core.Combat;

public sealed class CombatantState
{
    public CombatantState(
        Character character,
        CombatSide side,
        CombatPosition position,
        bool isPartyMember)
    {
        Character = character ?? throw new ArgumentNullException(nameof(character));
        Side = side;
        Position = position;
        IsPartyMember = isPartyMember;
        Movement = CalculateRoundMovement(character.Progression.MovementBase);
    }

    public Character Character { get; }
    public CombatSide Side { get; }
    public CombatPosition Position { get; private set; }
    public bool IsPartyMember { get; }
    public SpellId? QueuedSpell { get; set; }
    public bool CanCast { get; set; }
    public bool ItemUseAllowed { get; set; }
    public int Initiative { get; set; }
    public int InitiativeModifier { get; set; }
    public byte AttackPhase { get; set; }
    public byte SweepBudget { get; set; }
    public byte Movement { get; set; }
    public bool Guarding { get; set; }
    public bool MadeAttack { get; set; }
    public CombatFacing Facing { get; set; }
    public CharacterId? Target { get; set; }
    public byte Overkill { get; set; }
    public byte FlankCount { get; set; }
    public bool Turned { get; set; }
    public byte TurnUses { get; set; }
    public byte FlankSpread { get; set; }
    public bool Fleeing { get; set; }
    public byte ArtificialIntelligenceStance { get; set; }

    public bool IsInPlay => Character.InPlay;

    public void MoveTo(CombatPosition position) => Position = position;

    public static byte CalculateRoundMovement(byte movementBase) =>
        checked((byte)((movementBase is >= 1 and <= 96 ? movementBase : 1) * 2));
}
