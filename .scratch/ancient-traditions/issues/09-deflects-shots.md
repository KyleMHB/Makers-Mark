# 09: Deflects shots

**Status:** ready-for-agent

**Blocked by:** None (can start immediately)

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, which holds the effect pool, the design rules and the planned traditions. Read the doc before writing a def.

**What to build:** The Deflects shots effect for Armour, and its tradition: Glancing Facet Standard (Armour,
`MakersMark_Armour_Sharp`, 20–25%). A shot that hits the wearer has a 15% chance to do nothing.

- **Where.** The existing `Pawn.PreApplyDamage` prefix runs on the victim. When `LostEffects.Worn(__instance, effect)` is
  true and the roll passes, set `absorbed` and skip the original, as the shield belt's absorb does through the same
  parameter. The prefix needs the method's `out bool absorbed` added if 06 hasn't done it.
- **Which hits.** Only `dinfo.Def.isRanged` (bullets, arrows, beams). Melee and explosions land as usual, and so does
  damage that ignores armour.
- **One roll per hit,** with no state. Two deflecting pieces on one pawn still give one 15% chance.
- Show a "deflected" mote on the wearer, per the doc's rule for hit effects.
- It shares its trait with Ironclad Protocol, with a different effect, which rule 3 allows.
- **Balance check.** 15% fewer bullet hits on top of the sharp armour bonus is the strongest defensive effect in the pool.
  If it reads as too much in play, lower the chance before anything else.

**For each effect:** add it to `LostEffect`, let `LostEffects.Fits` accept it only on the categories named here, give it an info card label, value and description in the English Keyed file, and keep its size as a constant beside the others in `LostEffects`. **For each def:** write the name and lore to fit the mechanics (the name here is a suggestion), pick 2–4 fragments, mark the effect Built in the doc's pool, and add a rated row to its Current traditions table. Chinese and Russian come in 12.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05.

**Shared helpers:** Show the deflected shot through `LostEffects.ShowLanded` (lost-effect-rules 02), or add that helper as it says if it isn't done.

## Acceptance criteria

- [ ] With the chance forced to 1 in a test, a bullet does no damage to the wearer and a melee hit and an explosion do theirs.
- [ ] At the shipped chance, about 15% of bullet hits on the wearer over many shots do nothing.
- [ ] A deflected shot shows a mote.
- [ ] The def loads without config errors and the info card shows the effect.
