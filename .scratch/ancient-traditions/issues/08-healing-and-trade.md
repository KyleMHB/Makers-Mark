# 08: Faster healing, and Better trade and recruiting

**Status:** ready-for-agent

**Blocked by:** None (can start immediately)

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, which holds the effect pool, the design rules and the planned traditions. Read the doc before writing a def.

**What to build:** Two wearer effects that multiply pawn stats, each with its tradition. Both are StatParts added at startup,
like `StatPart_LostCarry`, reading `LostEffects.Worn`.

| Effect | Stats | Fits | Tradition | Trait | Range |
|---|---|---|---|---|---|
| Faster healing | `InjuryHealingFactor` ×1.5, `ImmunityGainSpeed` ×1.1 | Clothing | Desert Hospital Linen (Clothing) | `MakersMark_Clothing_HeatInsulation` | 25–35% |
| Better trade and recruiting | `TradePriceImprovement` ×1.25, `NegotiationAbility` ×1.25 | Headgear, Clothing | Envoy's Mantle (Clothing) | `MakersMark_Clothing_ColdInsulation` | 25–35% |

- **Faster healing.** Neither stat has a cap or a curve. Immunity gain is kept small because it decides whether a pawn
  survives a disease. Void's Regrowth heals three times as fast with a toll, so 1.5 leaves it room.
- **Trade.** `TradePriceImprovement` is capped at 0.395 after the StatParts, so a top negotiator gains nothing from it;
  that is fine. `NegotiationAbility` drives recruiting, enslaving and peace talks.
- The doc names `SocialImpact` as the hook for this effect. Negotiation is what recruiting reads, so use it and correct the
  doc's row.
- The wider ranges are for the insulation traits, which the doc rates situational. Envoy's Mantle shares its trait with
  Weave of the Long Night, with a different effect, which rule 3 allows.

**For each effect:** add it to `LostEffect`, let `LostEffects.Fits` accept it only on the categories named here, give it an info card label, value and description in the English Keyed file, and keep its size as a constant beside the others in `LostEffects`. **For each def:** write the name and lore to fit the mechanics (the name here is a suggestion), pick 2–4 fragments, mark the effect Built in the doc's pool, and add a rated row to its Current traditions table. Chinese and Russian come in 12.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05.

## Acceptance criteria

- [ ] A pawn wearing the healing clothing has 1.5 times the `InjuryHealingFactor` and 1.1 times the `ImmunityGainSpeed`, and each stat's explanation names the tradition.
- [ ] A pawn wearing the envoy clothing has 1.25 times the `NegotiationAbility` and `TradePriceImprovement`, the latter no higher than the game's cap.
- [ ] Taking the clothing off removes the bonuses.
- [ ] Both defs load without config errors and each shows its effect on the info card.
