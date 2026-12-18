using ChampionsOfKrynn.Core.Characters;

namespace ChampionsOfKrynn.Core.Magic;

public static class EffectHandlerDispatcher
{
    private static readonly bool[] RegisteredHandlers =
        CreateRegisteredHandlers();

    public static bool CanDispatch(EffectId id) =>
        (uint)id.Value < RegisteredHandlers.Length &&
        RegisteredHandlers[id.Value];

    public static bool CanHandleRemoval(EffectId id) =>
        CanDispatch(id) &&
        (IsRemovalHandledWithoutStateChange(id) ||
         id == KnownEffectIds.Friends ||
         id == KnownEffectIds.StrengthBonus ||
         id == KnownEffectIds.StrengthBonusTwelve ||
         SideEffectRemovalHandler.CanHandle(id));

    public static bool RemovalNeedsOuterLayer(EffectId id) =>
        CanDispatch(id) && !CanHandleRemoval(id) ||
        id == KnownEffectIds.Charm ||
        id == KnownEffectIds.ClearStinkingCloud ||
        id == KnownEffectIds.SpiritualHammer ||
        id == KnownEffectIds.ConfusedBerserk ||
        id == KnownEffectIds.Silence ||
        id == KnownEffectIds.Coughing ||
        IsCombatActionEffect(id) ||
        id == KnownEffectIds.Fear ||
        id == KnownEffectIds.ExplodeOnRemoval ||
        // SOURCE DEFECT (effhndlr.pas:2086-2097): EffDisruption ignores the
        // removed flag, so unreadying a Mace of Disruption in combat
        // (viewchar.pas:598-602) tests the wielder's current or last target
        // and, when it is undead with a nonzero levelUndead, kills it with
        // 'is disrupted'; otherwise it doubles the scratch currentDamage.
        // CombatSession.ApplyItemRemovalOuterLayer runs that combat part.
        id == KnownEffectIds.Disruption;

    /// <summary>
    /// <see cref="RemovalNeedsOuterLayer"/> for a removal outside combat.
    /// The outer layer of these ids is combat state only, which a removal
    /// outside combat has nothing to act on, so the portable handler
    /// completes them:
    /// - 11 EffCharm and 107 EffConfusedBerserk (effhndlr.pas:835-843,
    ///   2011-2014) restore only the character on removal; the combat
    ///   layer moves the port's CombatantState.Side to match.
    /// - 21 EffSilence and 30's combat half (effhndlr.pas:916-922,
    ///   1023-1025), 27, 31, 51, 52, 53 and 106 through EndActions
    ///   (charhlp.pas:1439-1446), and 111 EffFear's 'turned' (effhndlr.pas:
    ///   2044) write through combatAddr^. SOURCE DEFECT: outside combat
    ///   that pointer is nil or stale; C# has no such pointer, so nothing is
    ///   written (see SideEffectRemovalHandler).
    /// - 40 EffClearStinkingCloud (effhndlr.pas:1138-1160) exits on the
    ///   empty cloud list CombatDoneCleanup leaves (combat.pas:71-75).
    /// - 117 EffDisruption does nothing outside combat (see
    ///   RemovalNeedsOuterLayer).
    /// 23 EffSpiritualHammer and 30 EffCoughing still need RecalcStats
    /// (effhndlr.pas:982, 1026), and 60 EffExplodeOnRemoval its kill
    /// (effhndlr.pas:1365); CampSession supplies those.
    /// </summary>
    public static bool NoncombatRemovalNeedsOuterLayer(EffectId id) =>
        RemovalNeedsOuterLayer(id) && !IsCombatOnlyOuterLayer(id);

    private static bool IsCombatOnlyOuterLayer(EffectId id) =>
        id == KnownEffectIds.Charm ||
        id == KnownEffectIds.ConfusedBerserk ||
        id == KnownEffectIds.Silence ||
        IsCombatActionEffect(id) ||
        id == KnownEffectIds.Fear ||
        id == KnownEffectIds.ClearStinkingCloud ||
        id == KnownEffectIds.Disruption;

    public static bool Call(
        Character character,
        EffectId id,
        ActiveEffect? node,
        bool removed)
    {
        ArgumentNullException.ThrowIfNull(character);

        if (character.EffectHandlerOverride is { } overrideHandler)
        {
            return overrideHandler(character, id, node, removed);
        }

        if (!CanDispatch(id))
        {
            return false;
        }

        if (node is null)
        {
            return false;
        }

        if (!removed)
        {
            return Apply(character, id, node);
        }

        if (IsRemovalHandledWithoutStateChange(id))
        {
            return true;
        }

        if (id == KnownEffectIds.Friends)
        {
            if (removed)
            {
                new AbilityRecalculationService()
                    .Recalculate(character, Ability.Charisma);
            }
            return true;
        }

        if (id == KnownEffectIds.StrengthBonus ||
            id == KnownEffectIds.StrengthBonusTwelve)
        {
            if (removed)
            {
                new AbilityRecalculationService()
                    .Recalculate(character, Ability.Strength);
            }
            return true;
        }

        return SideEffectRemovalHandler.TryApply(
            character,
            id,
            node.Strength);
    }

    // Effects 89, 114, 115 and 117 reach removal through the items that
    // grant them (viewchar.pas:598-602, effhndlr.pas:2111-2120 with onRemove
    // True). Their handlers ignore the removed flag:
    // - 89 EffDisplaced (effhndlr.pas:1887-1895) masks the strength of the
    //   node RemoveEffect frees next (fxengine.pas:288-296), or sets
    //   gAttackRoll to -1, which the next attack roll overwrites
    //   (fxengine.pas:552, 568) and combat start clears (combatst.pas:836).
    // - 114 EffDragonlance and 115 EffTypeDamageBonus (effhndlr.pas:
    //   2067-2082) change currentDamage, which each attack sets before it
    //   is read (cbtacts.pas:274-282, 793).
    // - 117 EffDisruption (effhndlr.pas:2086-2097) does nothing outside
    //   combat; in combat see RemovalNeedsOuterLayer.
    // PORT DEFECT (effhndlr.pas:1887-1895): an effect 89 removal in combat
    // whose node had bit $10 cleared leaves gAttackRoll at -1 until the
    // next attack roll; the port keeps no gAttackRoll global. Nothing can
    // observe the stale value: the only reader that is not preceded by an
    // assignment is EffDisplaced's 'gAttackRoll = 0' test (effhndlr.pas:
    // 1889), and effect 89 runs only for condition 8 at combat start, after
    // combatst.pas:836 has reset the global (combatst.pas:859), and for
    // condition 16, after every roll has overwritten it (fxengine.pas:
    // 552-555, 568-572). The Blink check (effhndlr.pas:1116-1122) only
    // writes it. So the omission changes no behavior.
    // SOURCE DEFECT (effhndlr.pas:2070, 2079): 114 and 115 read
    // combatAddr^.target, which outside combat is a stale or nil pointer;
    // C# has no such pointer, and the only write is to currentDamage, so the
    // port skips the read.
    // Effects no shipped item grants, whose handlers ignore the removed
    // flag and write only per-attack scratch (effhndlr.pas): gAttackRoll,
    // saveRoll, currentDamage and currentEffectId, which each roll or
    // attack sets before it is read (fxengine.pas:552, 568, 594, 1042;
    // cbtacts.pas:274-282, 793). They draw no dice, print nothing and keep
    // no lasting state, so a removal outside the combat layer has nothing
    // to run:
    // - 26 EffDwarfHitBonus (effhndlr.pas:994-1002), 47 EffDwarfGiantDefense
    //   (1270-1276), 75 EffDragonSlayer (1637-1644) and 105
    //   EffRangerDamageBonus (1982-1987) change gAttackRoll or
    //   currentDamage from a target or curChar.
    // - 29 EffEnfeeble (1016-1019), 59 EffCancelDamage (1350-1354), 61
    //   EffRingFireRes (1382-1393), 63 EffMinorGlobe (1402-1406), 93
    //   EffHalfPierceBash (1899-1905), 100 EffHalfSlashPierce (1953-1961),
    //   101 EffHolyWater (1963-1969) and 103 EffNeedMagicWeapon (1973-1980)
    //   change currentDamage or nullify the attack.
    // - 45 and 46 EffProtEvil and EffProtGood (809-825), 49 EffPrayer
    //   (1296-1306), 50 and 54 the fire and cold vulnerabilities (1308-
    //   1322), 94 EffConSpellSave (1907-1920) and 96-99 the immunities
    //   (1930-1951) adjust saveRoll or gAttackRoll or nullify the attack.
    // - 33 EffBlind (effhndlr.pas:1056-1062) also lowers acCur[0] and
    //   acCur[1] by 4, which lasts until the next RecalcStats. Every host
    //   recalculates straight after an item comes off (the character view
    //   and combat AI, viewchar.pas:565 and combatai.pas:869, 893; the ECL
    //   item removals, eclvm.pas:1885; Remove Curse), and the port applies
    //   Blind's armor class as a read-time modifier of the effect, so the
    //   node's removal leaves nothing to run. PORT DEFECT: the -4 that
    //   would show between the handler and that recalculation is not kept.
    // - 37 EffBlinking (effhndlr.pas:1116-1122) sets movementFlags[1] and
    //   gAttackRoll to -1 when combatAddr^.initiative is 0. CanTarget
    //   clears movementFlags[1] before its target-veto trigger reads it
    //   (cbtacts.pas:665-673), and the -1 is as unobservable as effect
    //   89's (see the PORT DEFECT above).
    // - 42 EffSlow (effhndlr.pas:1240-1243) halves moveAttackMultiplier.
    //   Every reader sets it first and then triggers MOVE_ATTACK_RATE
    //   (cbtacts.pas:223-226, 252-255, 565-578), so a stale value is never
    //   read.
    // - 73 EffImmuneBreath (effhndlr.pas:1624-1630) tests GDVars.elementMask for bit $20 and, when
    //   set, nullifies the attack and prints 'is unaffected'. Only a
    //   monster breath weapon sets that bit without clearing it again
    //   (magic.pas:2423, 2452, 2484, 2537-2544), and the next attack or
    //   spell resets it (cbtacts.pas:286, magic.pas:873, fxengine.pas:1115).
    //   PORT DEFECT: the port keeps no such global; it reads mask 0, the
    //   value those resets leave (as CombatAdjacencyEffectService does), so
    //   the message that a removal straight after a breath would print is
    //   not shown.
    // - 57 EffCombatBonus (effhndlr.pas:1331-1336) adds 2 to gAttackRoll
    //   (unobservable, as for 89) and to acCur[0] and acCur[1], which lasts
    //   until the next RecalcStats that every host runs after an item
    //   comes off. The port applies the +2 as a read-time modifier
    //   (EffectModifierService.cs:73-74). PORT DEFECT: the +2 that would
    //   show between the handler and that recalculation is not kept.
    // SOURCE DEFECT (those that read combatAddr^.target, curChar or
    // spellTbl[currentSpell]): outside combat these are nil, stale or
    // out-of-range reads; C# has none, and the only writes are scratch, so
    // the port skips them. EffConSpellSave also leaves bonus uninitialized
    // for a Constitution outside 4..20.
    // Outside combat (the camp and post-combat character views, which do
    // not call CombatSession.ApplyItemRemovalOuterLayer) the flagged
    // handlers are not run. The source runs them there with combat state
    // that does not exist; each is left as follows:
    // - 3 EffSticksToSnakes (effhndlr.pas:767-781) may remove another
    //   effect 3, then EndActions (charhlp.pas:1439-1446) writes
    //   combatAddr^, a nil or stale pointer outside combat.
    //   SOURCE DEFECT; Unimplemented: the lasting effect 3 removal.
    // - 13 EffReviveAsMad (860-873) revives a wielder whose status is not
    //   Okay through ReviveDeadCreature, which outside combat always
    //   succeeds (IsValidCreatureLoc, cbtmap.pas:586, 616). The death
    //   path runs it (NoncombatHitPointZeroEffects).
    //   Unimplemented: the revival when the item comes off outside combat.
    // - 15 EffSlowPoisonHit (879-888) adds a fresh effect 15 and inflicts
    //   1 damage, which is lasting state. Unimplemented outside combat
    //   (no non-combat InflictNonWeaponDamage path yet).
    // - 18 and 95 EffHalfElfResistance and EffElfResistance (900-906,
    //   1922-1928), 28 EffMirrorImage (1004-1013) and 71 EffReflectSpell
    //   (1579-1597) spend a die and print a message or change scratch only
    //   (71 also reads spellTbl[currentSpell], stale outside a spell;
    //   SOURCE DEFECT). Unimplemented outside combat: the die and message.
    // - 76 EffGateInDeadAllies (1646-1724), 79 EffEvilStench (1747-1765),
    //   82 EffFrightenAllEnemies (1839-1865) and 112 EffZapAttacker
    //   (2048-2063) read the combat arena, target list or curChar. Outside
    //   combat the party list holds only the party (82 has no enemy to
    //   frighten); 76, 79 and 112 read nil or stale arena data. SOURCE
    //   DEFECT; nothing observable is ported.
    // - 80 EffRemoveAcidPool (1767-1800) finds no pool in an empty
    //   acidPoolHead and exits at once: complete outside combat.
    // - 81, 86, 87 and 88 (1832-1836, 1866-1884) read the wielder's
    //   combatAddr^.target, nil or stale outside combat. SOURCE DEFECT.
    // - 117: see above.
    // Not covered here: effects whose handler rolls dice, prints a message,
    // changes armor class, movement or morale scratch, or adds, removes or
    // damages anything. They stay HandlerIncomplete, and
    // CombatSession.ApplyItemRemovalOuterLayer runs every one of them in
    // combat (none is left unported).
    private static bool IsRemovalHandledWithoutStateChange(EffectId id) =>
        id.Value is 1 or 2 or 5 or 6 or 7 or 8 or 9 or 10 or
            16 or 17 or 19 or 20 or 24 or 25 or 26 or 29 or 33 or 36 or 37 or 42 or 45 or
            46 or 47 or 49 or 50 or 54 or 55 or 57 or 59 or 61 or 63 or 73 or 75 or
            89 or 91 or 92 or 93 or 94 or 96 or 97 or 98 or 99 or 100 or
            101 or 102 or 103 or 105 or 109 or 113 or 114 or 115 or 116 or
            117;

    private static bool IsCombatActionEffect(EffectId id) =>
        id.Value is 27 or 31 or 51 or 52 or 53 or 106;

    private static bool[] CreateRegisteredHandlers()
    {
        var registered = new bool[120];
        foreach (var id in new byte[]
        {
            1, 2, 3, 5, 7, 8, 9, 10, 11, 12,
            13, 14, 15, 16, 17, 18, 19, 20,
            21, 22, 23, 24, 25, 26, 27, 28,
            29, 30, 31, 32, 33, 34, 35, 36,
            37, 38, 39, 40, 41, 42, 43, 44,
            45, 46, 47, 48, 49, 50, 51, 52,
            53, 54, 55, 56, 57, 58, 59, 60,
            61, 62, 63, 64, 65, 66, 67, 68,
            69, 70, 71, 72, 73, 74, 75, 76,
            77, 79, 80, 81, 82, 86, 87, 88,
            89, 91, 92, 93, 94, 95, 96, 97,
            98, 99, 100, 101, 102, 103, 105,
            106, 107, 108, 109, 110, 111, 112,
            113, 114, 115, 116, 117, 118, 119,
        })
        {
            registered[id] = true;
        }
        return registered;
    }

    private static bool Apply(
        Character character,
        EffectId id,
        ActiveEffect node)
    {
        if (id == KnownEffectIds.Charm)
        {
            // effhndlr.pas:854: every call but a removal sets morale to
            // 100, marked or not.
            // PORT DEFECT: the source writes the global
            // GDVars.effectScratch.morale (effhndlr.pas:854), the scratch
            // CheckMorale (combatai.pas:677-689) and the movement test
            // (combatai.pas:390) read; the port keeps it per character in
            // Runtime.Morale. CombatEffectConditionService sets its own
            // morale for condition 17.
            character.Runtime.Morale = 100;
            if ((node.Strength & 0x20) != 0)
            {
                return true;
            }

            // effhndlr.pas:842-851. combatAddr^.target := nil and
            // CountTeams (lines 849-850) need the combat state; the cast's
            // combat adapter is CombatSpellEffectDispatcher
            // .DispatchCharmPerson.
            // Unimplemented: the same target and side update for EffCharm
            // calls outside that cast (conditions 15 and 19 in
            // CombatEffectConditionService, Charm Monsters).
            var strength = unchecked((byte)(
                node.Strength + 0x20 +
                character.Runtime.Hostile * 64));
            character.ReplaceEffectNode(node, node with
            {
                Strength = strength,
            });
            character.Runtime.Hostile =
                unchecked((sbyte)(strength / 128));
            character.Runtime.QuickFight = 1;
            if (character.Identity.Npc <= 0x7F)
            {
                character.Identity.SetNpc(0xB3);
            }
            return true;
        }

        if (id == KnownEffectIds.Friends)
        {
            new AbilityRecalculationService()
                .Recalculate(character, Ability.Charisma);
            return true;
        }

        if (id == KnownEffectIds.StrengthBonus ||
            id == KnownEffectIds.StrengthBonusTwelve)
        {
            new AbilityRecalculationService()
                .Recalculate(character, Ability.Strength);
            return true;
        }

        if (id == new EffectId(17))
        {
            // effhndlr.pas:894-895: a stored acCur[0] below 57 becomes 57.
            // The port keeps the decoded armor class (60 - acCur[0]), so
            // an armor class above 3 becomes 3.
            character.Runtime.FrontArmorClass = Math.Min(
                character.Runtime.FrontArmorClass ??
                    character.Progression.BaseArmorClass,
                60 - 57);
            return true;
        }

        // effhndlr.pas:951-954 EffSpiritualHammer only removes the hammer
        // when removed is True; adding never takes it away. The spell
        // handler grants it explicitly (magic.pas:1413).
        if (id == KnownEffectIds.SpiritualHammer)
        {
            return true;
        }

        if (id.Value is 1 or 2 or 5 or 6 or 7 or 8 or 19 or 24 or 25 or 36 or 92 or 102 or 109)
        {
            return true;
        }

        return SideEffectRemovalHandler.TryApply(
            character,
            id,
            node.Strength);
    }
}
