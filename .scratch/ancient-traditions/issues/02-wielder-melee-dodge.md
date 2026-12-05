# 02: Wielder melee dodge

**Status:** ready-for-agent

**Blocked by:** None (can start immediately)

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, which holds the effect pool, the design rules and the planned traditions. Read the doc before writing a def.

**What to build:** The Wielder melee dodge effect for Blades and Blunts, and its tradition: Duellist's Measure (Blade,
`MakersMark_Blade_AttackSpeed`, 20–25%).

- **A wielded-effect lookup.** `LostEffects.Worn` covers apparel. Add its twin for the pawn's primary weapon, and use it
  here. The same effect on both a weapon and apparel must count once per pawn; that matters when Wearer melee dodge is built.
- **A StatPart on `MeleeDodgeChance`,** added at startup like `StatPart_LostCarry`. The stat has a post-process curve
  ((5, 0), (20, 0.30), (60, 0.50)), and a StatPart changes the raw value before it. Add 6 raw points, about what six Melee
  levels give: roughly +12 points of dodge for a mid-skill fighter and +3 for a master near the cap. Check the stat's skill
  offset in Core's XML before settling the number.
- **The card says what it does in play,** such as "dodges like a fighter six Melee levels better", not a percent the curve
  would make wrong.
- Vanilla already gives no dodge to a pawn that is aiming a ranged weapon, downed or surprised. Leave that alone.

**For each effect:** add it to `LostEffect`, let `LostEffects.Fits` accept it only on the categories named here, give it an info card label, value and description in the English Keyed file, and keep its size as a constant beside the others in `LostEffects`. **For each def:** write the name and lore to fit the mechanics (the name here is a suggestion), pick 2–4 fragments, mark the effect Built in the doc's pool, and add a rated row to its Current traditions table. Chinese and Russian come in 12.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05.

**Shared helpers:** Use `LostEffects.Wielded` and `OnPawn` from lost-effect-rules 01, or build them as it says if it isn't done. Name the enum value `MeleeDodge`: one value serves the wielder and wearer rows.

## Acceptance criteria

- [ ] A pawn wielding the weapon has a higher `MeleeDodgeChance` than the same pawn without it, and the stat's explanation names the tradition.
- [ ] Unequipping the weapon removes the bonus at once.
- [ ] The def loads without config errors and the info card shows the effect.
