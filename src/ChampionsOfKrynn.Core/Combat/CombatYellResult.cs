using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Combat;

/// <param name="Taunted">The creatures that took effect 91, in creature
/// list order.</param>
/// <param name="Messages">"&lt;name&gt; wants to kill &lt;yeller&gt;" for
/// each of them.</param>
public sealed record CombatYellResult(
    IReadOnlyList<CharacterId> Taunted,
    IReadOnlyList<string> Messages);
