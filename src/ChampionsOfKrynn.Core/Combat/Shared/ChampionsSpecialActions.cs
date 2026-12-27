using ChampionsOfKrynn.Core.Characters;
using Krynn.Core.Characters;
using Krynn.Core.Combat;
using ModernGoldBox.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat.Shared;

/// <summary>Turning undead and the sweep (cbtacts.pas, CoK) on the shared rules, with CoK's characters, table and texts.</summary>
public sealed class ChampionsSpecialActions(ChampionsFight fight)
    : CombatSpecialActions<CombatantState>(
        (fight ?? throw new ArgumentNullException(nameof(fight))).Targets, fight.Dice)
{
    // DECIDED (user, 2026-12-24, CB-2): DKK's table (DKK gdconsts.pas:240).
    // DECIDED (user, 2026-12-25): in CoK only, undead of level 12 (the Skeletal Dragons) stay immune, as in CoK's table
    // (gdconsts.pas:146).
    private static readonly TurnUndeadTable ChampionsTable = TurnUndeadTable.Default.WithImmuneLevel(12);

    protected override TurnUndeadTable Table => ChampionsTable;

    protected override int TurnColumn(CombatantState creature) =>
        TurnUndeadRules.Column(creature.Character, creature.Character.Identity.Deity, ColumnOffset);

    protected override int UndeadLevel(CombatantState creature) => creature.UndeadLevel;

    protected override void TakeOutOfPlay(CombatantState creature) => creature.Character.InPlay = false;

    protected override bool MakeAttack(CombatantState attacker, CombatantState target) =>
        fight.Attacks.MakeAttack(attacker, target, false, null);
}
