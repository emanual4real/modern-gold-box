namespace DeathKnightsOfKrynn.Core.Combat;

// magic.pas (DKK): the protection spells. All but Bless, Fire Shield, Mirror Image and Prayer only resolve the spell on its targets.
// Unimplemented: the messages they print ("is Protected", "is Shielded", "is Bless", "is cold resistant", "is blinking", "duplicated", "praying", the
// Fire Shield's "is protected") and the Fire Shield menu (MenuCore.EnableChoices, MenuHorizontal, YesNoMenu), which are the callbacks
// <see cref="FlameChoice"/> and <see cref="ConfirmFlameAbort"/>.
public sealed partial class SpellCaster
{
    private const byte FireShieldHot = 50;
    private const byte FireShieldCold = 54;
    private const byte ShockAttacker = 112;
    private const byte FireShield = 85;

    /// <summary>
    /// The Fire Shield menu (GDConsts.flameTypeMenu): 0 for the hot shield, 1 for the cold one, anything else (the player left the menu)
    /// asks <see cref="ConfirmFlameAbort"/>. With no menu set, the spell is abandoned.
    /// </summary>
    public Func<int>? FlameChoice { get; set; }

    /// <summary>The "abort the spell" question of the Fire Shield menu; true ends the loop.</summary>
    public Func<bool>? ConfirmFlameAbort { get; set; }

    private void RegisterProtection()
    {
        foreach (var spell in new byte[] { 1, 105 })
        {
            Register(spell, SpellBless);
        }

        Register(2, SpellBarkskin);
        foreach (var spell in new byte[] { 6, 16, 52, 54, 69, 101, 112 })
        {
            Register(spell, SpellProtection);
        }

        Register(8, SpellResistCold);
        Register(19, SpellShield);
        Register(24, SpellResistFire);
        Register(32, SpellMirrorImage);
        Register(42, SpellPrayer);
        Register(45, SpellBlink);
        Register(63, SpellGlobeOfInvulnerability);
        Register(85, SpellFireShield);
        Register(88, SpellMinorGlobeOfInvulnerability);
        Register(90, SpellIronSkin);
        Register(95, SpellImmuneBreath);
    }

    private void ResolveCurrent(byte strength = 0, string message = "") => ResolveSpell(State.CurrentSpellIndex, strength, false, 0, 0, message);

    /// <summary>magic.pas:SpellBless: the caster's own side only.</summary>
    public void SpellBless() => CastOneSide(Caster.Character.Combat.Side, engine.Combat.InCombat, CombatMessageText.Blessed);

    /// <summary>magic.pas:SpellBarkskin.</summary>
    public void SpellBarkskin() => ResolveCurrent();

    /// <summary>magic.pas:SpellProtection (the protection from evil, good and the like).</summary>
    public void SpellProtection() => ResolveCurrent(0, CombatMessageText.IsProtected);

    /// <summary>magic.pas:SpellShield.</summary>
    public void SpellShield() => ResolveCurrent(0, CombatMessageText.Shielded);

    /// <summary>magic.pas:SpellIronSkin.</summary>
    public void SpellIronSkin() => ResolveCurrent(0, CombatMessageText.IsProtected);

    /// <summary>magic.pas:SpellResistCold.</summary>
    public void SpellResistCold() => ResolveCurrent(0, CombatMessageText.ColdResistant);

    /// <summary>magic.pas:SpellResistFire.</summary>
    public void SpellResistFire() => ResolveCurrent(0, CombatMessageText.FireResistant);

    /// <summary>magic.pas:SpellGlobeOfInvulnerability.</summary>
    public void SpellGlobeOfInvulnerability() => ResolveCurrent(0, CombatMessageText.IsProtected);

    /// <summary>magic.pas:SpellMinorGlobeOfInvulnerability.</summary>
    public void SpellMinorGlobeOfInvulnerability() => ResolveCurrent(0, CombatMessageText.IsProtected);

    /// <summary>magic.pas:SpellBlink.</summary>
    public void SpellBlink() => ResolveCurrent(0, CombatMessageText.Blinking);

    /// <summary>magic.pas:SpellImmuneBreath: resolved with no message.</summary>
    public void SpellImmuneBreath() => ResolveCurrent();

    /// <summary>magic.pas:SpellMirrorImage: 1d4 images in the high nibble of the strength and the casting level in the low one.</summary>
    public void SpellMirrorImage()
    {
        var value = unchecked((byte)(engine.Roll(1, 4) << 4));
        value |= engine.Services.CasterLevel(State.CurrentSpellIndex);
        ResolveCurrent(value, CombatMessageText.Duplicated);
    }

    /// <summary>magic.pas:SpellPrayer: the casting level plus 16 for the caster's side (bit 4).</summary>
    public void SpellPrayer() =>
        ResolveCurrent(unchecked((byte)(engine.Services.CasterLevel(State.CurrentSpellIndex) + Caster.Character.Combat.Side * 16)));

    /// <summary>
    /// magic.pas:SpellFireShield: the caster picks a hot or a cold shield (a quick-fight character rolls 1d2 - 1), and gets the shield's
    /// effect and Shock attacker for the spell's duration; any other choice asks whether to abort, and asks again until the player does.
    /// </summary>
    // SOURCE DEFECT (C# requirement): magic.pas loops until the player picks a shield or answers yes to the abort question; with no menu
    // set (the screens are not ported) the spell is abandoned instead of waiting for an answer that cannot come.
    public void SpellFireShield()
    {
        var caster = Caster;
        var done = false;
        while (!done)
        {
            var choice = caster.Character.Combat.QuickFight != 0
                ? engine.Roll(1, 2) - 1
                : FlameChoice?.Invoke() ?? -1;
            if (choice is 0 or 1)
            {
                var duration = Magic.SpellRules.CalcSpellDuration(FireShield, engine.Services.CasterLevel(FireShield), engine.Roll);
                engine.AddEffectWithMessage(caster, choice == 0 ? FireShieldHot : FireShieldCold, duration, 0, false, false, false);
                engine.AddEffectWithMessage(caster, ShockAttacker, duration, 0, false, false, false);
                done = true;
            }
            else
            {
                done = ConfirmFlameAbort?.Invoke() ?? true;
            }
        }
    }
}
