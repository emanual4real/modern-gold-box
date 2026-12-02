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
| Disease cure | `TempleService` | Partial | `temple.pas:102-130`, `gdconsts.pas:73-77`; removes the six listed effects, but strength recalculation and effect handlers remain |
| Wound healing and Heal | `TempleService` | Partial | `temple.pas:135-183`, `fxengine.pas:167-175`; source dice, prices, byte-overflow HP restoration, and direct Heal removals are tested. Disease `OnRemove` handler lifecycle is not represented |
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
- `CureDisease`: Strength recalculation is implemented separately but not
  connected to this path. The source effect lock and the effect handlers from
  `effhndlr.pas` also have no matching general C# callback lifecycle.
- Heal's disease-effect removal is therefore partial: the source calls
  `RemoveEffect` without setting the effect lock, while effect 34 delegates to
  effects 43/44, whose handlers can re-add effects or alter state. This port
  does not guess those callbacks.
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
