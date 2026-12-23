using Krynn.Core.Moons;
using ChampionsOfKrynn.Core.Magic;
using Shared = Krynn.Core.Magic.CasterLevelRules;

namespace ChampionsOfKrynn.Core.Characters;

public static class CasterLevelRules
{
    // PORT DEFECT (user override 2026-12-23): charhlp.pas:1457-1508 take 8 off the knight level for a cleric spell
    // and 8 off the ranger level for a mage spell. Both games now follow DKK's charhlp.pas:1464-1509, which does not,
    // so CoK Knights and Rangers cast those spells at a higher level than the source gives them.
    // PORT DEFECT (user override 2026-12-23): charhlp.pas:1457-1508 add the earlier class levels (classLevels2) while
    // EarlierClassActive; they are not counted here, since no CoK code ever sets them and dual classing never occurs.
    // PORT DEFECT (fix): the robed mage's moon adjustment of charhlp.pas:1501-1508 was not ported; it is applied now
    // (user decision 2026-12-23).
    public static int Calculate(
        Character character,
        SpellDefinition spell,
        IRobeMoonSource? moon = null,
        bool usedItem = false)
    {
        ArgumentNullException.ThrowIfNull(character);
        ArgumentNullException.ThrowIfNull(spell);
        return Shared.ForItem(Shared.Calculate(character, spell.CastClass, moon), spell.CastClass, usedItem);
    }
}
