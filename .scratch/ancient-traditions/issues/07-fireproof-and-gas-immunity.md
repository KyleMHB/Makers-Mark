# 07: Fireproof and Gas immunity

**Status:** ready-for-agent

**Blocked by:** None (can start immediately)

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, which holds the effect pool, the design rules and the planned traditions. Read the doc before writing a def.

**What to build:** Two wearer effects that switch a hazard off through a pawn stat, each with its tradition. Both are a
StatPart added at startup, like `StatPart_LostCarry`, reading `LostEffects.Worn`.

| Effect | Fits | Tradition | Trait | Range |
|---|---|---|---|---|
| Fireproof | Armour | Slagwalker Plate (Armour) | `MakersMark_Armour_Heat` | 25–35% |
| Gas immunity | Headgear | Fallout Warden's Hood (Headgear) | `MakersMark_Armour_Blunt` | 20–25% |

**Fireproof** sets the wearer's `Flammability` to 0.

- The stat has no `parts` list yet, so create it.
- At 0 the pawn can't have a fire attached (`FireUtility.CanEverAttachFire` needs 0.01 or more), takes no damage from
  standing in a burning cell, and a fire already on them dies on its next tick.
- A flame weapon's own hit still does its damage; only the fire that would follow is gone. Say so on the card.
- The wider range is for the heat armour trait, which the doc rates situational.

**Gas immunity** sets the wearer's `ToxicEnvironmentResistance` to 1.

- That stops toxic fallout, tox gas damage and lung rot from rot stink. It is a Core stat, so the def needs no Biotech.
- Biotech's tox gas also adds a `ToxGasExposure` hediff unless `GasUtility.IsAffectedByExposure(pawn)` is false. Patch that
  too so the wearer is clear of it. The method is in the base assembly; check it is safe to patch without Biotech.
- Rot stink still adds `LungRotExposure`, whose severity is scaled by the stat. Check that at full resistance it never
  grows into lung rot.
- Blind smoke only affects aim, and deadlife dust only affects corpses. Neither is part of this effect.
- The doc lists this effect as needing Biotech. Correct that row.

**For each effect:** add it to `LostEffect`, let `LostEffects.Fits` accept it only on the categories named here, give it an info card label, value and description in the English Keyed file, and keep its size as a constant beside the others in `LostEffects`. **For each def:** write the name and lore to fit the mechanics (the name here is a suggestion), pick 2–4 fragments, mark the effect Built in the doc's pool, and add a rated row to its Current traditions table. Chinese and Russian come in 12.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05.

## Acceptance criteria

- [ ] A pawn wearing Fireproof armour can't be set alight and takes no damage standing in a fire; taking the armour off ends that.
- [ ] A flame weapon's direct hit still damages the wearer.
- [ ] A pawn wearing the Gas immunity headgear gains no toxic buildup from fallout or tox gas and no lung rot from rot stink.
- [ ] Both defs load without config errors, with and without Biotech, and each shows its effect on the info card.
