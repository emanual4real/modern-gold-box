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
| Remove Curse | `TempleService` / `RemoveCurseService` | Partial | `temple.pas:298-327`, `magic.pas:1707-1727`; curse effect and first cursed-item unequipping are ported. Supported special-item callbacks and ability recalculation are connected; unsupported callback kinds and presentation remain |
| Stone to Flesh | `TempleService` | Implemented | `temple.pas:330-352`; status, in-play, and HP restoration are tested |
| Headless temple composition | `TempleSession` | Partial | Repeated service calls, shared payment/pool updates, and pool/share state are covered by `TempleSessionTests` |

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

- `TempleMainMenu` and `HealMenu`: service dispatch and shared pool state now
  live in `TempleSession`; only original menu selection, prompts, redraw, and
  display timing remain presentation work.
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
- Item-based Remove Curse unequips the first cursed item and uses the shared
  item-effect removal callback path, followed by all six ability
  recalculations. Unknown item variants fail explicitly; callback-bearing
  handlers outside the implemented effect registry remain unported.
- Appraisal, treasure/menu state, and character-navigation behavior are not
  owned by `TempleService`.

The headless prerequisite slice is complete for every source temple command:
payment, repeated-service composition, cure/raise/poison/curse/stone-to-flesh
requests, and shared pool state are owned and tested. Remaining rule gaps are
the broader effect-removal/ability-recalculation prerequisite; remaining
original interaction work is presentation.

## Validation

Focused synthetic tests:

```sh
dotnet test tests/ChampionsOfKrynn.Core.Tests/ChampionsOfKrynn.Core.Tests.csproj --filter "FullyQualifiedName~TempleServiceTests|FullyQualifiedName~TempleSessionTests"
```

No reference-game comparison has been performed; this slice is not **Verified**.
