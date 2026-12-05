# 03: Windwright's Draw keeps hunted animals from turning

**Status:** ready-for-agent

**Blocked by:** None (can start immediately)

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`, whose "Changes to current traditions" table records this change, agreed on 2026-12-05.

**What to build:** The Hunted animals don't turn on you effect, and Windwright's Draw (Bow) swaps Animal damage for it.
Animal damage only mattered in animal fights; this matters on every hunt.

- **The game's rule.** When a wild animal is hurt, `Pawn_MindState` rolls `PawnUtility.GetManhunterOnDamageChance(pawn,
  instigator)`, which multiplies the animal's revenge chance by `1 - instigator.GetStatValue(StatDefOf.HuntingStealth)`. At
  100% hunting stealth the chance is zero, scaria included.
- **The effect** (Bow). A StatPart on `HuntingStealth`, added at startup like `StatPart_LostCarry`, sets the stat to 1 for a
  pawn whose primary weapon has the effect. Use the wielded-effect lookup from ancient-traditions 02 if it exists, else read
  `equipment.Primary` here.
- **Scope.** The stat belongs to the pawn, so while they hold the bow no animal they hurt turns on them, whatever they hurt
  it with. That is fine. It doesn't stop a herd fleeing, a predator already hunting them, or a manhunter pack.
- **Animal damage has no tradition after this** until one is written, and Big game damage (ancient-traditions 01) covers
  the hunting rifle. Keep the effect in the code. The effects batch's canary checks that every effect is used by a def and
  that 8 to 12 defs load: drop the first check and the upper bound, since the new Ancient traditions also pass 12.
- Its lore, about bringing game down where it stood, should turn to a hunter the herd never noticed.
- Its rating in the doc was middling because of the effect. Rate it again.

**In every save,** items already reforged with the tradition get the new effect in place of the old one; nothing needs migrating, because a tag names its def and the def names the effect. Rewrite the def's lore where it describes the old effect, update its row in the doc's Current traditions table and remove its row from the planned changes. English only; Chinese, Russian and the changelog come in 04.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` and Core's XML on 2026-12-05.

**Shared helpers:** Use `LostEffects.Wielded` from lost-effect-rules 01 in place of reading `equipment.Primary`, if it is done.

## Acceptance criteria

- [ ] A pawn holding the bow has 100% hunting stealth, and the stat's explanation names the tradition.
- [ ] With an animal's revenge chance forced to 1 in a test, a hit from the bow's wielder doesn't turn it manhunter; a hit from another pawn does.
- [ ] Windwright's Draw no longer adds animal damage, and its info card shows the new effect.
- [ ] The def loads without config errors and the effects batch passes with its canary loosened.
