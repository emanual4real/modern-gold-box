using ChampionsOfKrynn.Core.Characters;
using Krynn.Core.Moons;
using Krynn.Core.SavingThrows;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Camp;

/// <summary>
/// What a script's DAMAGE (eclvm.pas:1484-1574) does to a party member outside a fight, on the shared effect engine
/// (<see cref="CampEffects"/>).
/// </summary>
public sealed class ScriptDamageRules(Party party, IRandom random, IRobeMoonSource? moon = null)
{
    /// <summary>RollSavingThrow (fxengine.pas:589-616), with <paramref name="current"/> as curChar.</summary>
    public SavingThrowResult Save(Character target, Character current, byte saveType, byte modifier) =>
        CampEffects.ScriptSave(target, current, party.Members, saveType, modifier, random, moon);

    /// <summary>AttackRollNoAttacker (fxengine.pas:547-560), with <paramref name="current"/> as curChar.</summary>
    public bool Attack(Character defender, Character current, byte sixtyMinusThac0) =>
        CampEffects.ScriptAttack(defender, current, party.Members, sixtyMinusThac0, random);

    /// <summary>InflictDamage (charhlp.pas:1308-1339).</summary>
    public static void Inflict(Character target, byte damage) => CampEffects.InflictDamage(target, damage);
}
