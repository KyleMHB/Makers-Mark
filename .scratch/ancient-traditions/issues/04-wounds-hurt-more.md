# 04: Wounds hurt more, and marks that survive a merge

**Status:** ready-for-agent

**Blocked by:** None (can start immediately)

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, which holds the effect pool, the design rules and the planned traditions. Read the doc before writing a def.

**What to build:** The Wounds hurt more effect for Pistols and Bows, and its tradition: Interrogator's Load (Pistol,
`MakersMark_Ranged_FireRate`, 20–25%). A wound this weapon makes gives 50% more pain for as long as it lasts, so targets go
down to pain sooner and more of them live.

- **Mark the wound** the way Bleed does: the comp every injury def already carries gets a second saved flag, set in the
  existing `AddHediff` prefix.
- **Scale the pain** with a postfix on the `Hediff_Injury.PainOffset` getter, like the one on `BleedRate`. `HediffSet` caches
  total pain and dirties the cache when a hediff is added, after the mark is set, so no extra call is needed.
- **Fix the merge, for Bleed too.** `HediffSet.AddDirect` calls `Hediff_Injury.TryMergeWith`, which folds a new untended
  injury into an existing one of the same def on the same part and throws the new one away. Today the new wound's mark is
  lost with it. Carry both marks across: when a marked injury merges into another, the surviving injury gets the mark.
- Mechanoids and other pawns that feel no pain are unaffected; nothing special is needed.

**For each effect:** add it to `LostEffect`, let `LostEffects.Fits` accept it only on the categories named here, give it an info card label, value and description in the English Keyed file, and keep its size as a constant beside the others in `LostEffects`. **For each def:** write the name and lore to fit the mechanics (the name here is a suggestion), pick 2–4 fragments, mark the effect Built in the doc's pool, and add a rated row to its Current traditions table. Chinese and Russian come in 12.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05.

## Acceptance criteria

- [ ] A wound made by the weapon has 50% more `PainOffset` than the same wound from another weapon.
- [ ] A second hit on the same body part that merges into an unmarked wound leaves the merged wound marked, for pain and for bleed.
- [ ] The marks survive a save and reload.
- [ ] The def loads without config errors and the info card shows the effect.
