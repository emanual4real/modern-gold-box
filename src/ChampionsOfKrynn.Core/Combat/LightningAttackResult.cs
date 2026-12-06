namespace ChampionsOfKrynn.Core.Combat;

public sealed record LightningAttackResult(
    bool Blocked,
    CombatantState? Target,
    int Damage);
