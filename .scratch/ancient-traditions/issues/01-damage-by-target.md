# 01: Damage against insectoids, big game and unhurt targets

**Status:** ready-for-agent

**Blocked by:** None (can start immediately)

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, which holds the effect pool, the design rules and the planned traditions. Read the doc before writing a def.

**What to build:** Three weapon effects that raise damage against one kind of target, each with its tradition. All three go in
the existing `Pawn.PreApplyDamage` prefix beside Mechanoid and Animal damage, through `LostEffects.WeaponWith`.

| Effect | Size | Target | Fits | Tradition | Trait | Range |
|---|---|---|---|---|---|---|
| Insectoid damage | +25% | `RaceProps.Insect` | Blade, Blunt, Shotgun, Heavy | Hivecleaner Charge (Shotgun) | `MakersMark_Ranged_FireRate` | 20–25% |
| Big game damage | +35% | an animal whose `Pawn.BodySize` is at least 2 | Rifle | Megafauna Bore (Rifle) | `MakersMark_Ranged_AimTime` | 20–25% |
| Opening shot | +30% | a pawn with no injuries | Bow, Rifle | Marksman's First Draw (Bow) | `MakersMark_Ranged_AimTime` | 20–25% |

- **Insects are animals too** (`RaceProps.Animal` is true for them), so an Animal damage weapon already hits them harder.
  That stays; the two effects sit on different traditions.
- **Big game threshold.** Size 2 takes in bears (2.15), muffalo, cows and horses (2.4), rhinos (3), elephants, megasloths
  and thrumbos (4), and leaves out deer (1.2) and wargs (1.4). `BodySize` includes the life stage, so young animals are
  smaller. Put the threshold in XML, as the doc asks; a field on the def is enough. It stacks with Animal damage.
- **Unhurt** means the target's `health.hediffSet.hediffs` holds no `Hediff_Injury`. Don't use
  `HasNaturallyHealingInjury`, which ignores tended and permanent injuries. Each bullet calls `PreApplyDamage` on its own, so
  only the first hit of a burst gets the bonus. Old scars count as injuries: decide whether a scarred target is "unhurt",
  and say so on the card. Recommended: permanent injuries don't count against it.
- The effects batch's canary no longer has an upper bound on the def count (dropped on 2026-12-05), so new defs need no change to it.
- The planned Rifle tradition was listed with a damage trait, but no damage trait rolls on Rifles, so it takes aim time.

**For each effect:** add it to `LostEffect`, let `LostEffects.Fits` accept it only on the categories named here, give it an info card label, value and description in the English Keyed file, and keep its size as a constant beside the others in `LostEffects`. **For each def:** write the name and lore to fit the mechanics (the name here is a suggestion), pick 2–4 fragments, mark the effect Built in the doc's pool, and add a rated row to its Current traditions table. Chinese and Russian come in 12.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05.

**Shared helpers:** Opening shot calls `LostEffects.ShowLanded` (lost-effect-rules 02) on the boosted hit. Insectoid and Big game damage are flat bonuses and show no mote.

## Acceptance criteria

- [ ] A hit from an Insectoid damage weapon does 25% more to an insectoid and the usual damage to anything else.
- [ ] A hit from a Big game weapon does 35% more to an animal of body size 2 or more, and the usual damage to a smaller animal, a human or a mechanoid.
- [ ] A hit from an Opening shot weapon does 30% more to a target with no injuries and the usual damage to a wounded one.
- [ ] The three defs load without config errors and each shows its effect on the info card.
