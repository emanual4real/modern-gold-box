namespace ModernGoldBox.Core.Combat;

/// <summary>
/// What the combat menus carry out on a player's turn (combat.pas:ManualControl with CombatMenu, MoveMenu and the aim menu). A game's
/// <see cref="ManualActions{TCreature}"/> implements it; the members are those of its methods of the same names.
/// </summary>
public interface ICombatCommands<TCreature>
    where TCreature : CombatCreature
{
    bool TurnOver { get; }

    TCreature? Foe { get; }

    IReadOnlyList<int> CommandChoices(TCreature creature);

    void BeginCommand();

    ManualActions<TCreature>.MoveStart BeginMove(TCreature creature);

    void Undo(TCreature creature, ManualActions<TCreature>.MoveStart start);

    MoveOutcome Move(TCreature creature, int direction);

    bool Flee(TCreature creature);

    AttackOutcome MeleeAttack(TCreature attacker, TCreature foe, bool allyConfirmed);

    AttackOutcome AimAttack(TCreature attacker, TCreature target, bool allyConfirmed);

    (IReadOnlyList<TCreature> Targets, int Selected) AimTargets(TCreature creature);

    byte AimRange(TCreature creature);

    int Distance(TCreature creature, TCreature target);

    bool CanAimAt(TCreature creature, TCreature target);

    ManualActions<TCreature>.CursorCell CursorAt(TCreature creature, int x, int y, byte range, bool attackMode, bool emptyOk, bool creatureOk);

    bool Guard(TCreature creature);

    bool End(TCreature creature);

    bool Bandage(TCreature creature);

    void Quick(TCreature creature);

    void QuickAll(TCreature creature);

    void Delay(TCreature creature);

    void StopQuickFighting();

    /// <summary>The developer's cheat: the fight is won.</summary>
    void VictoryCheat();

    IReadOnlyList<TCreature> Yell(TCreature creature);

    /// <summary>After the character sheet: the attacks left are worked out again.</summary>
    void AfterView(TCreature creature);

    bool CanTurnUndead(TCreature creature);

    IReadOnlyList<ManualActions<TCreature>.TurnedCreature> TurnUndead(TCreature creature);

    /// <summary>The spells the creature has memorized and not yet cast, each once.</summary>
    IReadOnlyList<byte> CastableSpells(TCreature creature);

    bool CanCastInCombat(byte spell);

    byte SpellRange(TCreature creature, byte spell);

    ManualActions<TCreature>.CastStep Cast(TCreature creature, byte spell, IReadOnlyList<ManualActions<TCreature>.CastAnswer> answers);

    /// <summary>What is said of the creature as its cast begins (PrintCastSpellMsg).</summary>
    string CastMessage => "casts a spell";

    bool MayUseItems(TCreature creature);

    IReadOnlyList<byte> ItemSpells(TCreature creature, int itemIndex);

    bool MayCastFromItem(TCreature creature, int itemIndex);

    ManualActions<TCreature>.CastStep UseItem(TCreature creature, int itemIndex, byte spell, IReadOnlyList<ManualActions<TCreature>.CastAnswer> answers);

    /// <summary>The readied weapon's name, or null.</summary>
    string? WeaponName(TCreature creature);
}
