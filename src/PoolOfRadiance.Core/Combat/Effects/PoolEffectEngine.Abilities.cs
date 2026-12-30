using ModernGoldBox.Core.Characters;
using ModernGoldBox.Core.Combat;
using ModernGoldBox.Core.Magic;
using PoolOfRadiance.Core.Characters;
using PoolOfRadiance.Core.Magic;

namespace PoolOfRadiance.Core.Combat;

/// <summary>The handlers of the conditions, attacks and abilities of the game's own.</summary>
public sealed partial class PoolEffectEngine
{
    private const byte AnimatedPlayer = 0xB3;
    private const byte LastPlayerNpc = 0x7F;

    private void RegisterAbilities()
    {
        // OVL12.PAS, IgnoreAffectShared and the empty handlers.
        foreach (var number in new byte[] { 0x05, 0x0D, 0x10, 0x13, 0x18, 0x1B, 0x36, 0x37, 0x3C, 0x3F, 0x5C,
            0x7F })
        {
            On(number, (_, _, _) => { });
        }

        On(0x28, (creature, node, _) => host.ClearCloud(creature, node?.Strength ?? 0));

        On(0x04, (creature, _, _) =>
        {
            Say(creature, "starts to train");
            Add(creature, 0x07, 43200, 0xFF, true);
        });
        On(0x07, (creature, _, _) => TrainConstitution(creature));
        On(0x0B, CharmPerson);

        // ApplyStrengthAffect (Strength and Enlarge), and SetCharismaFromAffect.
        On(0x0C, EndStrength);
        On(0x26, EndStrength);
        On(0x0E, (creature, node, _) =>
        {
            if (node is not null)
            {
                creature.Member.Abilities[(int)Ability.Charisma] = node.Strength;
            }
        });

        // ShowSilenceAndStopCasting.
        // DECIDED (user, 2026-12-29): OVL12.PAS, ShowSilenceAndStopCasting leaves a spell being cast; it is lost, as in the
        // Krynn games.
        On(0x15, (creature, _, _) =>
        {
            if (creature.CanUseItem)
            {
                Say(creature, "is silenced");
            }

            creature.CanUseItem = false;
            creature.CanCast = false;
            if (InCombat && creature.SpellCast > 0)
            {
                Messages.SpellLost(creature, PoolEffectTables.Tables.Texts.LostSpell);
                Host.RemoveSpell(creature, creature.SpellCast);
                Host.EndActions(creature);
            }
        });

        // DieIfPoisoned, at the end of Slow Poison.
        // DECIDED (user, 2026-12-29): OVL12.PAS, DieIfPoisoned kills; the poisoned collapse, as in the Krynn games.
        On(0x16, (creature, _, _) =>
        {
            if (Find(creature, (byte)EffectKind.Poisoned) is not null)
            {
                KillCreature(creature, CreatureStatus.Unconscious, PoolEffectTables.HandlerTexts.PoisonCollapse);
            }

            State.EffectLock = 1;
            RemoveEffect(creature, PoolEffectTables.Id(0x0F));
            State.EffectLock = 0;
        });

        On(0x1C, MirrorImage);
        On(0x1E, (creature, _, _) => Cough(creature));

        // EndAffectedCombatantTurn: helpless, held, asleep and the like.
        foreach (var number in new byte[] { 0x1F, 0x33, 0x34, 0x35 })
        {
            On(number, (creature, _, _) => Host.EndActions(creature));
        }

        On(0x20, CollapseAndChangeSide);
        On(0x22, (creature, node, removed) =>
        {
            CallHandler(PoolEffectTables.Id(0x2B), creature, node, removed);
            CallHandler(PoolEffectTables.Id(0x2C), creature, node, removed);
        });
        On(0x2B, Weaken);
        On(0x2C, Sicken);

        // AddHealingBlockAndHeal and AddTrainedOutAndHeal: the affect puts itself back and heals a hit point.
        On(0x32, (creature, node, _) => RenewAndHeal(creature, 0x32, node?.Strength ?? 0, 14400));
        On(0x3E, (creature, node, _) => RenewAndHeal(creature, 0x3E, node?.Strength ?? 0, 60));

        // GiveInvisibilityForOneRound and CamouflageGivesInvisibility.
        On(0x38, (creature, _, _) => Add(creature, 0x19, 1, 0x0C, false));
        On(0x48, (creature, _, _) =>
        {
            if (Roll(1, 100) <= 95)
            {
                Add(creature, 0x19, 1, 0x0C, false);
            }
        });

        On(0x39, Rot);

        // StopMovement.
        On(0x3A, (creature, _, _) =>
        {
            creature.Movement = 0;
            State.AdjustedAttackRate = 0;
            State.MovementRate = 0;
        });

        // GiveRegainHitPointsAffect.
        On(0x3B, (creature, _, _) => Add(creature, 0x62, 0, 0xFF, false));

        // The poisonous bites, by the bonus on the save.
        On(0x40, (creature, _, _) => PoisonTarget(creature, 0));
        On(0x41, (creature, _, _) => PoisonTarget(creature, 4));
        On(0x42, (creature, _, _) => PoisonTarget(creature, 2));
        On(0x46, (creature, _, _) => PoisonTarget(creature, -2));

        // The paralyzing attacks.
        On(0x43, (creature, _, _) => ParalyzeTarget(creature, Roll(2, 8)));
        On(0x44, (creature, _, _) =>
        {
            if (Foe(creature) is { } target && target.Member.Race != Race.Elf)
            {
                // DECIDED (user, 2026-12-29): OVL12.PAS holds for $3F minutes; 100, as in the Krynn games.
                ParalyzeTarget(creature, 100);
            }
        });
        On(0x45, (creature, _, _) => ParalyzeTarget(creature, (ushort)(Roll(1, 9) + 10)));

        On(0x49, (creature, _, _) => Rake(creature));
        On(0x4A, ForcedAttack);
        On(0x4B, DrainBlood);
        On(0x4C, (creature, _, _) =>
        {
            if (Foe(creature) is { } target)
            {
                Add(creature, 0x4B, 0xCF, host.IndexOf(target), true);
                HoldFast(target);
            }
        });

        // HoldWeakTargetFast.
        On(0x4D, (creature, _, _) =>
        {
            if (Foe(creature) is { } target && target.Member.Score(Ability.Strength) < 0x13)
            {
                Add(creature, 0x4A, 0, host.IndexOf(target), true);
                HoldFast(target);
                Say(target, "is held fast");
            }
        });

        // ReviveOrRetryRevival.
        On(0x4E, (creature, node, _) =>
        {
            if (!host.Revive(creature, creature.Member.CurrentHitPoints))
            {
                AddUnlessRemoving(creature, 0x4E, node?.Strength ?? 0, 1);
            }
        });

        // FireAttackTargetFor2d10 and AcidAttackTargetFor1d4.
        On(0x4F, (creature, _, _) => Burn(creature, Fire | Magic, 2, 10));
        On(0x50, (creature, _, _) => Burn(creature, Acid, 1, 4));

        On(0x51, (creature, _, _) => FrightenSide(creature));
        On(0x52, (creature, _, _) => ParalyzeSide(creature));
        On(0x53, (creature, _, _) => StoneGaze(creature));
        On(0x54, (creature, _, _) => CharmGaze(creature));
        On(0x55, (creature, _, _) => DrainTargetLevels(creature, 1));
        On(0x56, (creature, _, _) => DrainTargetLevels(creature, 2));

        // CauseRotOnAttackTarget.
        On(0x57, (creature, _, _) =>
        {
            if (Foe(creature) is { } target && Affect(target, 0x32) is null)
            {
                Add(target, 0x32, 14400, 0xFF, true);
                Add(target, 0x39, 43200, unchecked((byte)((Roll(1, 6) * 0x10) + 0x0F)), true);
                Say(target, "is Diseased");
            }
        });

        // RegainHitPoints: 3 a round.
        On(0x62, (creature, _, _) => creature.Member.CurrentHitPoints =
            (byte)Math.Min(creature.Member.CurrentHitPoints + 3, creature.Member.MaximumHitPoints));

        On(0x63, ReviveDying);

        // The troll: GiveAffectUnlessFireOrAcid, GiveRegeneratingUnlessAffected and RetryRevivalAtFullHitPoints.
        On(0x64, (creature, _, _) =>
        {
            if ((State.ElementMask & (Fire | Acid)) == 0)
            {
                Add(creature, 0x66, Roll(3, 6), 0xFF, true);
            }
        });
        On(0x65, (creature, _, _) =>
        {
            if (Affect(creature, 0x62) is null && Affect(creature, 0x3B) is null)
            {
                Add(creature, 0x3B, 3, 0xFF, true);
            }
        });
        On(0x66, (creature, node, _) =>
        {
            if (!host.Revive(creature, creature.Member.MaximumHitPoints))
            {
                AddUnlessRemoving(creature, 0x66, node?.Strength ?? 0, 1);
            }
        });

        // TurnGaseousAndEscape; DropCombatant takes only one still standing.
        On(0x67, (creature, _, _) =>
        {
            if (creature.InPlay)
            {
                Say(creature, "Turns gaseous and escapes");
                creature.Member.Status = CreatureStatus.Running;
                host.Leave(creature);
            }
        });

        // FallDeadIfInFight.
        On(0x5F, (creature, _, _) =>
        {
            if (creature.InPlay)
            {
                KillCreature(creature, CreatureStatus.Dead, "Falls dead");
            }
        });

        On(0x79, (creature, node, _) => SpitAcid(creature, node));
    }

    private void TrainConstitution(PoolCreature creature)
    {
        var member = creature.Member;
        Say(creature, "is hardier");
        var constitution = ++member.Abilities[(int)Ability.Constitution];
        if (constitution >= 20)
        {
            Add(creature, 0x3E, 60, 0xFF, true);
            return;
        }

        if (constitution < 15)
        {
            return;
        }

        var weight = 0;
        for (var which = 0; which < PoolCharacter.ClassCount; which++)
        {
            int level = member.ClassLevels[which];
            if (level > 0)
            {
                weight += which == (int)CharacterClass.Fighter ? (constitution - 15) * level
                    : constitution > 15 ? level * 2 : level;
            }
        }

        var gain = (byte)(unchecked((byte)(member.MaximumHitPoints - member.RolledHitPoints)) /
            Math.Max(1, (int)unchecked((byte)weight)));
        if (constitution < 17 || member.Level(CharacterClass.Fighter) > 0)
        {
            member.MaximumHitPoints = unchecked((byte)(member.MaximumHitPoints + gain));
            member.CurrentHitPoints = unchecked((byte)(member.CurrentHitPoints + gain));
        }
    }

    // ApplyCharmPerson.
    // DECIDED (user, 2026-12-29): OVL12.PAS, ApplyCharmPerson leaves a member on quick fight when the charm ends; it is
    // taken off, as in the Krynn games.
    private void CharmPerson(PoolCreature creature, Effect? node, bool removed)
    {
        if (node is null)
        {
            return;
        }

        var member = creature.Member;
        if (removed)
        {
            creature.Side = (CombatSide)((node.Strength & 0x40) / 0x40);
            if (member.Npc == AnimatedPlayer)
            {
                member.Npc = 0;
                member.QuickFight = false;
            }

            return;
        }

        if ((node.Strength & 0x20) == 0)
        {
            var data = unchecked((byte)(node.Strength + 0x20 + ((int)creature.Side * 0x40)));
            ChangeData(creature, node, data);
            creature.Side = (CombatSide)(data / 0x80);
            member.QuickFight = true;
            if (member.Npc <= LastPlayerNpc)
            {
                member.Npc = AnimatedPlayer;
            }

            creature.Target = null;
        }

        State.MoraleValue = 100;
    }

    private void EndStrength(PoolCreature creature, Effect? node, bool removed)
    {
        if (node is not null)
        {
            PoolStrength.End(creature.Member, node);
        }
    }

    // ImageAbsorbsHit.
    // DECIDED (user, 2026-12-29): OVL12.PAS, ImageAbsorbsHit asks for a spell being cast (CastingSpell > 0,
    // OVL22.PAS:585-587), so no image ever takes a weapon's blow; images take them, as in the Krynn games.
    private void MirrorImage(PoolCreature creature, Effect? node, bool removed)
    {
        if (node is null || Roll(1, unchecked((byte)(node.Strength + 1))) <= 1 ||
            (State.CurrentSpellIndex != 0 && State.AreaSpellActive != 0))
        {
            return;
        }

        NullifyAttack(0);
        Say(creature, "lost an image");
        var images = unchecked((byte)(node.Strength - 1));
        var changed = ChangeData(creature, node, images);
        if (images == 0)
        {
            RemoveEffect(creature, PoolEffectTables.Id(0x1C), changed);
        }
    }

    // CollapseAndChangeSide: the animated dead fall, and get up for the side in the affect's data.
    private void CollapseAndChangeSide(PoolCreature creature, Effect? node, bool removed)
    {
        if (node is null)
        {
            return;
        }

        if (State.EffectLock == 0)
        {
            KillCreature(creature, CreatureStatus.Dead, "collapses");
        }

        var member = creature.Member;
        creature.Side = (CombatSide)(node.Strength / 0x10);
        member.QuickFight = true;
        member.UndeadRank = 0;
        creature.SweepTargets = member.Level(CharacterClass.Fighter);
        member.Movement = 12;
        if (member.Npc == AnimatedPlayer)
        {
            member.Npc = 0;
        }

        member.CreatureType = 0;
    }

    private void Weaken(PoolCreature creature, Effect? node, bool removed)
    {
        if (!AddUnlessRemoving(creature, 0x2B, node?.Strength ?? 0, 60))
        {
            return;
        }

        if (creature.Member.Score(Ability.Strength) > 3)
        {
            Say(creature, "is weakened");
            creature.Member.Abilities[(int)Ability.Strength]--;
        }
        else
        {
            MakeHelpless(creature);
        }
    }

    private void Sicken(PoolCreature creature, Effect? node, bool removed)
    {
        if (!AddUnlessRemoving(creature, 0x2C, node?.Strength ?? 0, 10))
        {
            return;
        }

        if (creature.Member.CurrentHitPoints > 1)
        {
            State.ElementMask = 0;
            InflictNonWeaponDamage(creature, 1, 0, false);
        }
        else
        {
            MakeHelpless(creature);
        }
    }

    private void MakeHelpless(PoolCreature creature)
    {
        if (Affect(creature, 0x1F) is null)
        {
            Add(creature, 0x1F, 0, 0xFF, false);
        }
    }

    private void RenewAndHeal(PoolCreature creature, byte number, byte data, ushort minutes)
    {
        if (AddUnlessRemoving(creature, number, data, minutes) && RestoreHitPoints(creature, 1, true))
        {
            var member = creature.Member;
            Say(creature, member.CurrentHitPoints == member.MaximumHitPoints
                ? Texts.FullyHealed
                : Texts.PartiallyHealed);
        }
    }

    // ProgressRot: 2 Charisma each time, down to 3, until the last stage takes the creature.
    private void Rot(PoolCreature creature, Effect? node, bool removed)
    {
        if (State.EffectLock != 0 || node is null)
        {
            return;
        }

        Say(creature, "Rots...");
        var charisma = creature.Member.Score(Ability.Charisma);
        creature.Member.Abilities[(int)Ability.Charisma] = (byte)Math.Max(3, charisma - 2);
        if (node.Strength / 0x10 > 1)
        {
            AddUnlessRemoving(creature, 0x39, (byte)(node.Strength - 0x10), 43200);
        }
        else
        {
            KillCreature(creature, CreatureStatus.Gone, "Dies rots away");
        }
    }

    // OVL13.PAS:2036-2051, RakeAttack: with both of the first form's attacks home, two more of 2d4.
    private void Rake(PoolCreature creature)
    {
        if (host.FirstFormHits == 2 && creature.Target is PoolCreature { InPlay: true } target)
        {
            Say(creature, "Rakes...");
            host.AttackWithForm(creature, target, 2, 2, 4, 2, false);
        }
    }

    // OVL13.PAS:2063-2091, ForcedAttack: the holder strikes the held one, from behind, until either is out of the fight.
    private void ForcedAttack(PoolCreature creature, Effect? node, bool removed)
    {
        if (node is null || host.CreatureAt(node.Strength) is not { } target)
        {
            return;
        }

        var held = PoolEffectTables.Id(0x4A);
        if (removed || !creature.InPlay || !target.InPlay)
        {
            RemoveEffect(target, PoolEffectTables.Id(0x3A));
            if (!removed)
            {
                node.OnRemove = 0;
                RemoveEffect(creature, held, node);
            }

            return;
        }

        host.AttackWithForm(creature, target, 1, 3, 4, 1, true);
        if (!target.InPlay)
        {
            RemoveEffect(creature, held, node);
        }
    }

    private void HoldFast(PoolCreature target)
    {
        Add(target, 0x3A, 0, 0xFF, false);
        CallHandler(PoolEffectTables.Id(0x3A), target, null, false);
    }

    // DrainBloodFromCombatant: a d4 a turn from the one held, for as many points as the affect has left.
    private void DrainBlood(PoolCreature creature, Effect? node, bool removed)
    {
        if (node is null || host.CreatureAt(node.Strength) is not { } target)
        {
            return;
        }

        if (removed || !creature.InPlay || !target.InPlay)
        {
            RemoveEffect(target, PoolEffectTables.Id(0x3A));
            if (!removed)
            {
                Drop(creature, node);
            }

            if (creature.InPlay && target.InPlay)
            {
                creature.Fleeing = true;
            }

            return;
        }

        Say(creature, "Sucks some Blood");
        var dice = RollDamageDice(1, 4);
        State.ElementMask = 0;
        InflictNonWeaponDamage(target, dice, 0, false);
        Host.EndActions(creature);
        if (target.InPlay && node.Duration / 16 > dice)
        {
            ChangeNode(creature, node, node.With(copy => copy.Duration = (ushort)(node.Duration - (dice * 16))));
        }
        else
        {
            RemoveEffect(creature, PoolEffectTables.Id(0x4B), node);
        }
    }

    private void Burn(PoolCreature creature, byte element, byte count, byte sides)
    {
        if (Foe(creature) is { } target)
        {
            State.ElementMask = element;
            InflictNonWeaponDamage(target, RollDamageDice(count, sides), 0, false);
        }
    }

    private List<PoolCreature> Opponents(PoolCreature creature) =>
        [.. Host.Party.Where(other => other.InPlay && other.Side != creature.Side)];

    // FrightenSideWithFear: the weak of the other side are paralyzed, those of level 4 and 5 cursed.
    private void FrightenSide(PoolCreature creature)
    {
        foreach (var target in Opponents(creature))
        {
            var saved = Host.RollSavingThrow(target, 4, 0);
            if (target.Member.HighestLevel <= 3)
            {
                ApplyAffect(target, 0x34, 0, 0x0C, false, true, saved, "is paralyzed with fear");
            }
            else if (target.Member.HighestLevel <= 5)
            {
                ApplyAffect(target, 0x02, 0, 0x0C, false, true, saved, "is weakened by fear");
            }
        }
    }

    // ParalyzeSideWithFear, once: the affect goes from everyone.
    private void ParalyzeSide(PoolCreature creature)
    {
        var opponents = Opponents(creature);
        foreach (var other in Host.Party.ToList())
        {
            RemoveEffect(other, PoolEffectTables.Id(0x52));
        }

        foreach (var target in opponents)
        {
            var bonus = (host.SideCount((int)target.Side) >= 6 ? 1 : 0) + (target.Member.Race == Race.Human ? 2 : 0);
            var saved = Host.RollSavingThrow(target, 0, (byte)bonus);
            ApplyAffect(target, 0x34, Roll(1, 4), 0x0C, false, true, saved, "is paralyzed with fear");
        }
    }

    // GazeStonesTarget: a mirror turns a reflectable gaze back.
    private void StoneGaze(PoolCreature creature)
    {
        if (Foe(creature) is not { } target)
        {
            return;
        }

        Messages.CreatureMessage(creature, "gazes...", false);
        host.ShowRay(creature, target, false);
        if (Affect(creature, 0x7F) is not null &&
            target.Member.Items.Any(item => item.Equipped && item.NameIds.Contains((byte)0x76)))
        {
            Messages.CreatureMessage(target, "reflects it!", false);
            host.ShowRay(target, creature, false);
            target = creature;
        }

        if (!Host.RollSavingThrow(target, 1, 0))
        {
            KillCreature(target, CreatureStatus.Stoned, "is Stoned");
        }
    }

    // GazeCharmsTarget.
    private void CharmGaze(PoolCreature creature)
    {
        if (Foe(creature) is not { } target || !host.CanGazeAt(creature, target))
        {
            return;
        }

        Messages.CreatureMessage(creature, "Gazes...", false);
        host.ShowRay(creature, target, false);
        // SpellCharmPerson (10).
        State.CurrentSpellIndex = (byte)PoolMagicIds.ToSpellKind(10);
        var saved = Host.RollSavingThrow(target, 4, 254);
        ApplyAffect(
            target, 0x0B, 0, unchecked((byte)(((int)creature.Side * 0x80) + 0x0C)), true, true, saved, "is charmed");
        if (Affect(target, 0x0B) is { } charm)
        {
            CallHandler(PoolEffectTables.Id(0x0B), target, charm, false);
        }
    }

    private void DrainTargetLevels(PoolCreature creature, int levels)
    {
        if (Foe(creature) is { } target)
        {
            DrainLevels(target, levels);
        }
    }

    /// <summary>OVL12.PAS:1586-1690, DrainLevels: levels and their share of the hit points are gone.</summary>
    public void DrainLevels(PoolCreature creature, int levels)
    {
        ArgumentNullException.ThrowIfNull(creature);
        var member = creature.Member;
        Say(creature, "is drained " + (levels > 1 ? levels + " levels" : "a level"));
        if (member.Status == CreatureStatus.Animated)
        {
            KillCreature(creature, CreatureStatus.Gone, "is dead forever");
            member.MaximumHitPoints = 0;
            return;
        }

        var experience = 0;

        // The class of the highest level, the dearest of them; it sets the experience the loss leaves.
        int Highest()
        {
            var (best, bestLevel, chosen) = (0, 0, 0);
            for (var which = 0; which < PoolCharacter.ClassCount; which++)
            {
                int level = member.ClassLevels[which];
                var needed = level > 1 ? PoolTraining.NextLevel((CharacterClass)which, level - 1) : 0;
                if (level >= bestLevel && needed >= best)
                {
                    (best, bestLevel, chosen) = (needed, level, which);
                }
            }

            experience = best;
            return chosen;
        }

        for (var step = 0; step < levels && member.Status != CreatureStatus.Gone; step++)
        {
            member.DrainedLevels++;
            var total = member.ClassLevels.Sum(level => level);

            // SOURCE DEFECT (C# requirement): OVL12.PAS divides by the sum of the levels, which a creature with none does
            // not have.
            var share = total == 0 ? 0 : member.MaximumHitPoints / total;
            for (var point = 0; point < share; point++)
            {
                member.MaximumHitPoints = Less(member.MaximumHitPoints);
                member.RolledHitPoints = Less(member.RolledHitPoints);
                member.CurrentHitPoints = Less(member.CurrentHitPoints);
                member.LostHitPoints++;
            }

            if (member.HighestLevel < 2)
            {
                KillCreature(creature, CreatureStatus.Gone, "is dead forever");
                member.MaximumHitPoints = 0;
                if (member.ClassLevels[Highest()] > 0 && levels == 2)
                {
                    member.ClassLevels[Highest()] = 0;
                }
            }
            else
            {
                var drained = Highest();
                member.ClassLevels[drained] = Less(member.ClassLevels[drained]);
                if (member.CurrentHitPoints == 0 && member.Status != CreatureStatus.Dead)
                {
                    KillCreature(creature, CreatureStatus.Dead, "is killed");
                }

                ClassStatistics.Recalculate(member);
            }

            member.HighestLevel = member.ClassLevels[Highest()];
            member.Experience = experience;
            host.RecalcStats(creature);
        }

        static byte Less(byte value) => (byte)Math.Max(0, value - 1);
    }

    private void ReviveDying(PoolCreature creature, Effect? node, bool removed)
    {
        var status = creature.Member.Status;
        var hitPoints = status switch
        {
            CreatureStatus.Dying when creature.DyingTurns < 6 => 6 - creature.DyingTurns,
            CreatureStatus.Unconscious => 6,
            _ => 0,
        };
        if (hitPoints > 0 && host.Revive(creature, (byte)hitPoints))
        {
            Add(creature, 0x5F, (ushort)(Roll(1, 4) + 1), 0xFF, true);
            if (node is not null)
            {
                Drop(creature, node);
            }
        }
    }

    private void SpitAcid(PoolCreature creature, Effect? node)
    {
        if (Foe(creature) is not { } target || Roll(1, 100) > 25 || Host.Distance(creature, target) >= 4)
        {
            return;
        }

        Host.EndActions(creature);
        Say(creature, "Spits Acid");
        host.ShowRay(creature, target, true);
        var damage = RollDamageDice(8, 4);
        InflictNonWeaponDamage(target, damage, 2, Host.RollSavingThrow(target, 3, 0));
        RemoveEffect(creature, PoolEffectTables.Id(0x79), node);
        RemoveEffect(creature, PoolEffectTables.Id(0x50));
    }

    // Takes an affect off without running its handler.
    private void Drop(PoolCreature creature, Effect node) =>
        RemoveEffect(creature, node.Id, ChangeNodeAndReturn(creature, node, node.With(copy => copy.OnRemove = 0)));

    private Effect ChangeNodeAndReturn(PoolCreature creature, Effect node, Effect replacement)
    {
        ChangeNode(creature, node, replacement);
        return replacement;
    }

    private Effect ChangeData(PoolCreature creature, Effect node, byte data) =>
        ChangeNodeAndReturn(creature, node, node.With(copy => copy.Strength = data));
}
