using ModernGoldBox.Core.Characters;

namespace ModernGoldBox.Core.Combat;

/// <summary>The sounds of an attack's report: a hit, an attack that hit nothing, and a creature going down.</summary>
public readonly record struct AttackSounds(ushort Hit, ushort Miss, ushort Downed);

/// <summary>
/// What a screen is told of an attack and of a creature going down, as cues: cbtacts.pas:ProcessAttackResult (DKK 330-397, CoK
/// 299-362) and cbtmap.pas:CreatureDowned (DKK 544-592, CoK 516-574).
/// </summary>
// DECIDED (user, 2026-12-26): both games use DKK's words (gdconsts.pas:751-755 and 1065-1081). CoK's cbtacts.pas:306-356 writes
// "Attacks", "-Backstabs-", "and Misses", "(from behind) " and "and is Dying"; CoK changes when its fights run on this.
/// <param name="dyingText">The line under "goes down" of a creature left dying, where a game words it its own way.</param>
public sealed class AttackReport<TCreature>(
    CombatCueLog<TCreature> cues, AttackSounds sounds, string dyingText = ", and is dying")
    where TCreature : CombatCreature
{
    private const string GoesDownText = "goes down";
    private const string KilledText = "is killed";

    // The row after the defender's message (GDVars.currentRow + 1, cbtacts.pas:367).
    private int row = 14;

    /// <summary>
    /// The attacker's name and what it does, the defender's name, and how the attack went; <paramref name="manner"/> is 1 from
    /// behind, 2 a backstab and 3 the slaying of a helpless creature.
    /// </summary>
    // cbtacts.pas:803, 849 and 864: a hit sounds as it lands, and an attack that hit nothing sounds as damage.
    public void Attack(TCreature attacker, TCreature defender, int manner, byte shownDamage, bool hit)
    {
        cues.Add(new CombatCue<TCreature>(null, string.Empty, false, false, false, hit ? sounds.Hit : sounds.Miss));
        cues.Add(new CombatCue<TCreature>(attacker, manner switch { 2 => "-backstabs-", 3 => "slays helpless", _ => "attacks" }, false, false, false));
        var message = manner == 1 ? "(from behind)" : string.Empty;
        if (hit)
        {
            message = manner == 3
                ? "with one cruel blow"
                : $"{message}Hitting for {shownDamage}{(shownDamage == 1 ? " point " : " points ")} of damage";
        }
        else
        {
            message += "and misses";
        }

        // The defender's name is on row 12 and its message in the box under it, rows 13 to 16 (cbtacts.pas:343-366).
        cues.Add(new CombatCue<TCreature>(defender, message, false, false, true, 0, Row: 12, LastRow: 16, ClearFirst: false));
        row = 13 + Math.Min(4, WrappedLines(message, 16));
    }

    /// <summary>
    /// "goes down" under the attack's message and, unless <paramref name="statusHidden"/>, the dying line or "is killed" two rows
    /// lower (cbtacts.pas:379-389).
    /// </summary>
    public void GoesDown(TCreature creature, bool statusHidden)
    {
        cues.Add(new CombatCue<TCreature>(creature, GoesDownText, false, false, false, 0, Row: (byte)Math.Min(row, 19)));
        if (statusHidden)
        {
            return;
        }

        var status = creature.Character.Status;
        var under = (byte)Math.Min(row + 2, 20);
        if (status == CreatureStatus.Dying)
        {
            cues.Add(new CombatCue<TCreature>(null, dyingText, false, false, false, 0, Row: under, Plain: true));
        }
        else if (status is CreatureStatus.Dead or CreatureStatus.Stoned or CreatureStatus.Gone)
        {
            cues.Add(new CombatCue<TCreature>(creature, KilledText, false, false, false, 0, Row: under));
        }
    }

    /// <summary>The creature leaves the arena: its sound, and its cell shows the falling picture (nothing is written).</summary>
    public void Fall(TCreature creature, CombatMap<TCreature> map)
    {
        ArgumentNullException.ThrowIfNull(creature);
        ArgumentNullException.ThrowIfNull(map);
        var inFight = map.IsInFight;
        var size = creature.IconSize;
        map.CreatureDowned(creature);
        cues.Add(new CombatCue<TCreature>(inFight ? creature : null, string.Empty, false, false, false, sounds.Downed, Down: inFight, DownSize: size));
    }

    private static int WrappedLines(string message, int width)
    {
        var lines = 1;
        var used = 0;
        foreach (var word in message.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            if (used > 0 && used + 1 + word.Length > width)
            {
                lines++;
                used = word.Length;
            }
            else
            {
                used += (used > 0 ? 1 : 0) + word.Length;
            }
        }

        return lines;
    }
}
