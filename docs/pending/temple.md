# Temple: pending work

Related: [completed](../completed/temple.md), [notes and defects](../reference/temple-notes.md).

## Partially implemented

| Behavior | C# owner | Status | Evidence/tests |
|---|---|---|---|
| Prices and payment | `TempleService` | Partial | `temple.pas:49-78`; `TempleServiceTests` covers all ten prices, character-first payment, pool fallback, no combining, and confirmation order |
| Disease cure | `TempleService` | Partial | `temple.pas:102-130`, `gdconsts.pas:73-77`; removes the six listed effects and recalculates Strength, but general effect handlers remain |
| Wound healing and Heal | `TempleService` | Partial | `temple.pas:135-183`, `fxengine.pas:167-175`; source dice, prices, byte-overflow HP restoration, and disease removal callbacks are tested. Damage condition dispatch and other removal callbacks remain incomplete |
| Remove Curse | `TempleService` / `RemoveCurseService` | Partial | `temple.pas:298-327`, `magic.pas:1707-1727`; curse effect and first cursed-item unequipping are ported. Supported special-item callbacks and ability recalculation are connected; unsupported callback kinds and presentation remain |
| Headless temple composition | `TempleSession` | Partial | Repeated service calls, shared payment/pool updates, and pool/share state are covered by `TempleSessionTests` |
| Temple main menu | `ShopScreenSession.ForTemple`, `MonoGameShop.StartTemple` | Partial | `temple.pas:411-470`; `ShopScreenSessionTempleTests`. Mouse input is not modeled |

## Deferred or partial behavior

- `TempleMainMenu`: mouse input is not modeled. Bottom-line messages use the
  shop's intentional minimum pause (`ShopScreenSession.MinimumMessageSeconds`),
  and "is cured." uses the same pause.
- `PrimeTemple`: DOS overlay priming has no current .NET equivalent.

The headless prerequisite slice is complete for every source temple command:
payment, repeated-service composition, cure/raise/poison/curse/stone-to-flesh
requests, and shared pool state are owned and tested. Remaining rule gaps are
the broader effect-removal/ability-recalculation prerequisite; remaining
original interaction work is presentation.
