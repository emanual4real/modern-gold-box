# Temple Port Status

## Scope

This is the headless rule slice for
`origin source/champions-of-krynn/src/temple.pas`. It implements explicit
service requests in `ChampionsOfKrynn.Core/Temple`; it does not draw menus or
perform overlay loading.

## Implemented behavior

| Behavior | C# owner | Status | Evidence/tests |
|---|---|---|---|
| Prices and payment | `TempleService` | Partial | `temple.pas:49-78`; `TempleServiceTests` covers all ten prices, character-first payment, pool fallback, no combining, and confirmation order |
| Blindness cure | `TempleService` | Implemented | `temple.pas:82-98`; effect present/absent cases |
| Disease cure | `TempleService` | Partial | `temple.pas:102-130`, `gdconsts.pas:73-77`; removes the six listed effects and recalculates Strength, but general effect handlers remain |
| Wound healing and Heal | `TempleService` | Partial | `temple.pas:135-183`, `fxengine.pas:167-175`; source dice, prices, byte-overflow HP restoration, and disease removal callbacks are tested. Damage condition dispatch and other removal callbacks remain incomplete |
| Raise Dead | `TempleService` | Implemented | `temple.pas:193-258`; tests cover valid raise, Constitution/max-HP loss, and the restricted-elf confirmation/payment no-op |
| Neutralize Poison | `TempleService` | Implemented | `temple.pas:264-291`; poison removal and revival state are tested |
| Remove Curse | `TempleService` | Partial | `temple.pas:298-327`, `magic.pas:1707-1727`; curse effect and item selection/unequip are ported; special-item callbacks and recalculation are not |
| Stone to Flesh | `TempleService` | Implemented | `temple.pas:330-352`; status, in-play, and HP restoration are tested |

`TempleService.Execute` receives payment and unnecessary-cure decisions from
its caller. This preserves the source ordering without embedding unported
prompt or menu behavior. Payment uses the character's steel value if it covers
the whole fee; otherwise it uses the pool if the pool covers the whole fee.
The two balances are not combined.

The source's RestoreHitPoints behavior adds into a byte before capping at
maximum HP. The C# port preserves that wrap, covered by a synthetic boundary
test. The source also charges for an accepted cure that has no applicable
condition; those calls return `NoEffect` after payment.

## Deferred or partial behavior

- `TempleMainMenu` and `HealMenu`: menu selection, view/take/pool/share/appraise
  delegation, exit-with-pool prompt, and display refresh remain presentation
  work.
- `PrimeTemple`: DOS overlay priming has no current .NET equivalent.
- `ConfirmCureAnyway` and `ConfirmCureCost`: decisions and payment are modeled;
  original text, keys, and display timing are not.
- `CureDisease`: Strength is recalculated after the six removal attempts,
  including when an unnecessary cure is accepted. `effhndlr.pas:726-732`
  suppresses disease effects 43/44 while the source lock is set, but the
  general C# callback lifecycle and other removal handlers remain incomplete.
  An unsupported equipped item variant is rejected before payment or removal.
- Heal calls removal without the disease lock. Effects 34, 43 and 44 therefore
  renew and apply their Strength/HP effects before the original node is
  removed; newly appended effects can survive the subsequent first-match
  removals. The simplified damage path honors damage-canceling effect 59 but
  does not dispatch other source damage conditions or combat interruption,
  and other removal callbacks remain incomplete. Intelligence/Wisdom
  recalculations are also unported.
- Item-based Remove Curse stops at unequipping the first cursed item. Source
  calls the special-item handler and recalculates abilities when the item has
  a special effect; those behaviors are not connected to this path.
- Appraisal, treasure/menu state, and character-navigation behavior are not
  owned by `TempleService`.

## Validation

Focused synthetic tests:

```sh
dotnet test tests/ChampionsOfKrynn.Core.Tests/ChampionsOfKrynn.Core.Tests.csproj --filter "FullyQualifiedName~TempleServiceTests"
```

No reference-game comparison has been performed; this slice is not **Verified**.
