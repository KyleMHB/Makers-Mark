# 06: The war-coat grows with hits absorbed

**Status:** ready-for-agent

**Blocked by:** 03

**Recommended model:** sonnet

**Spec:** [Runic lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-runic-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`. This deed was agreed on 2026-12-05, after the spec, and is recorded in the doc under Runic. The spec has apparel grow only with days worn.

**What to build:** A hits-absorbed deed, and the Armour war-coat def from 01 set to it. The war-coat grows each time its own armour turns aside a real hit, in place of days worn. Its count to the cap is 100 hits by default, in the def's XML.

- **What the game does.** `DamageWorker_AddInjury.ApplyDamageToPart(DamageInfo, Pawn, DamageResult)` calls `ArmorUtility.GetPostArmorDamage`, which walks `pawn.apparel.WornApparel` from the last item to the first. For each piece that covers the hit part it calls the private `ArmorUtility.ApplyArmor(ref float damAmount, float armorPenetration, float armorRating, Thing armorThing, ref DamageDef damageDef, Pawn pawn, out bool metalArmor)`. That deals a quarter of `damAmount` to the piece, then rolls: the hit is deflected (`damAmount` becomes 0), halved, or passes unchanged. Once a layer deflects, the layers under it are never checked. The last call has `armorThing == null` and is the pawn's own armour.
- **Where to count.** A prefix and postfix on `ApplyArmor`: keep `damAmount` in `__state`, and after the roll count a hit when `armorThing` carries a Runic tag with this deed and `damAmount` went down (deflected or halved). A hit that passed doesn't count.
- **Knowing the attacker.** `ApplyArmor` has no `DamageInfo`, and the damage it sends to the piece through `Thing.TakeDamage` has no instigator, so the existing Slower wear patch can't be used. Set the current `DamageInfo` in a prefix on `ApplyDamageToPart` and clear it in a finalizer. Don't set it on `Thing.TakeDamage`, which `ApplyArmor` calls in the middle of the hit.
- **What counts as a hit:** the attacker (`dinfo.Instigator`) is a hostile humanlike or mechanoid, as for 02's kills; the damage is external violence; and the damage reaching the war-coat is at least 5, set in XML. Animals, friendly fire, falls, fire and scratches don't count, so it can't be farmed.
- The card shows progress in hits, such as "18% (40 / 100 hits)", through 02's per-deed key.
- English keys only.

**Check first:**
- Whether `ApplySmallPawnDamagePropagation` or an explosion's several parts can call `ApplyDamageToPart` more than once for one hit, and if so, count a hit at most once per `DamageInfo`.
- The 100-hit count assumes about ten raids in 60 days with about ten absorbed hits each on a front-line fighter. It needs a playtest.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05.

## Acceptance criteria

- [ ] A hostile raider's hit that the war-coat deflects or reduces raises its bonus by one step. A hit that passes through doesn't.
- [ ] Hits from animals, colonists, fire and hits under the minimum damage don't count.
- [ ] A hit deflected by armour worn over the war-coat doesn't count for it.
- [ ] The war-coat doesn't grow with days worn; other Runic apparel still does.
- [ ] The card shows the hit progress, and at the cap the coat is fully awakened as in 02.
- [ ] Growth survives a change of wearer and a save and reload.
