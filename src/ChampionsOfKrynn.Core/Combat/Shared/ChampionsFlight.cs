using ChampionsOfKrynn.Core.Items;
using ModernGoldBox.Core;

namespace ChampionsOfKrynn.Core.Combat.Shared;

/// <summary>Something to be seen flying or bursting in a CoK fight; the screen gives it its pictures and path.</summary>
public abstract record ChampionsFlight;

/// <summary>cbtacts.pas:AnimateMissile: a weapon thrown or shot.</summary>
public sealed record WeaponFlight(CombatantState Attacker, CombatantState Defender, Item Weapon) : ChampionsFlight;

/// <summary>magic.pas:CastSpell: a spell's bolt.</summary>
public sealed record SpellBoltFlight(SpellBolt Bolt, bool InDungeon) : ChampionsFlight;

/// <summary>magic.pas:LightningPath: one stretch of a lightning bolt.</summary>
public sealed record LightningStretch(GridPoint From, GridPoint To) : ChampionsFlight;

/// <summary>effhndlr.pas:EffImmolate: a creature bursting into flame.</summary>
public sealed record ImmolationFlight(CombatantState Creature) : ChampionsFlight;
