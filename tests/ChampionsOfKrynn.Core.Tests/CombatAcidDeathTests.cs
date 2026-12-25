using ModernGoldBox.Core.Characters;
using Krynn.Core.Characters;
using ChampionsOfKrynn.Core.Characters;
using ChampionsOfKrynn.Core.Combat;
using ChampionsOfKrynn.Core.Combat.Events;
using ChampionsOfKrynn.Core.Magic;
using ModernGoldBox.Core;
using Xunit;
namespace ChampionsOfKrynn.Core.Tests;
public class CombatAcidDeathTests
{
    sealed class R : IRandom { public int Next(int a, int b) => a; }
    static CombatantState C(int id, CombatSide s, CombatPosition p, bool party) => new(
        new Character(new CharacterIdentity(new(id), "K" + id, Race.Human, CharacterClass.Fighter, 0, 0), new(), new())
        { CurrentHitPoints = 10, MaximumHitPoints = 10 }, s, p, party);
    // effhndlr.pas:1575 prints before CreatureDowned; lines 1788-1797 leave
    // a corpse only for a recorded body, which an enemy never has
    // (cbtmap.pas:554).
    [Fact]
    public void DrainedEnemyPoolLeavesNoCorpse()
    {
        var ally = C(1, CombatSide.Player, new(1, 1), true);
        var kapak = C(2, CombatSide.Enemy, new(3, 3), false);
        kapak.Character.AddEffect(new(KnownEffectIds.CreateAcidPool, 0, 255, 0));
        var session = new CombatSession([ally, kapak], new R());
        session.Start();

        session.KillCreature(kapak, CreatureStatus.Dead, "dies");

        var events = session.TakeEvents().ToList();
        var dissolves = events.FindIndex(e => e is
            CombatCreatureMessageEvent { Text: "dissolves into acid!" });
        var downed = events.FindIndex(e => e is CombatCreatureDownedEvent);
        Assert.InRange(dissolves, 0, downed - 1);
        Assert.True(session.DrainAcidPool(kapak.Character.Identity.Id, 0));
        Assert.Equal(
            CombatTerrainKind.Normal,
            session.Terrain.GetTerrain(kapak.Position));
    }
}
