namespace ModernGoldBox.Core.Combat;

/// <summary>
/// The side a creature fights on (c_side.pas, both Krynn games: PLAYER = 0, ENEMY = 1; the field is CoK
/// <c>hostile</c> and DKK <c>side</c>).
/// </summary>
// PORT DEFECT: CoK's own CombatSide (ChampionsOfKrynn.Core.Combat.CombatSide) numbers the sides the other way
// round (Enemy = 0, Player = 1). The shared enum follows both Pascal sources, so CoK's values are translated when
// CoK moves onto the shared combatant.
public enum CombatSide : byte
{
    Player = 0,
    Enemy = 1,
}
