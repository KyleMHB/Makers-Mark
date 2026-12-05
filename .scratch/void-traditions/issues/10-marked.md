# 10: Marked, with Otherworldly hunger

**Status:** ready-for-agent

**Blocked by:** 06 (Otherworldly hunger)

**Recommended model:** sonnet

**Spec:** [Void lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-anomaly-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`. This effect was agreed on 2026-12-05, after the spec, and is recorded in the doc's Void pool.

**What to build:** An eighth Void tradition and its effect. A Shotgun def (suggested stat `MakersMark_Pistol_Accuracy`, which also rolls on Shotguns, 20–25%, three fragments, with a name and lore that fit dark study) with Marked: a target the weapon hits takes 15% more damage from every attacker for 5 seconds. Its toll is Otherworldly hunger.

- **The mark** is a new HediffDef with `HediffCompProperties_Disappears` and one stage whose `statFactors` set `IncomingDamageFactor` to 1.15. The game applies that stat itself, in `DamageWorker_AddInjury.ApplyDamageToPart`, after armour, so no damage patch is needed. Both numbers live in the def's XML.
- **Add it in the existing `Pawn.PostApplyDamage` postfix,** beside Stagger, through `LostEffects.WeaponWith`.
- **One mark, refreshed.** A second hit restarts the timer and never stacks. Adding the same hediff again merges without restarting `HediffComp_Disappears`; set the comp's remaining ticks on the existing hediff instead, and check the field's name in the 1.7 code.
- **What it covers.** The stat only scales damage that counts as external violence, so bullets, blades and blasts, not burning or bleeding. Mechanoids and entities take hediffs and are marked like anyone else.
- **Show it.** The hediff is visible on the target's health tab; also show a mote on the first mark, per the doc's rule for hit effects.
- **The toll.** Map Marked to Otherworldly hunger in the effect-to-toll table. A hungry weapon stops marking and keeps its stat bonus, as 06 sets out for Lifedrain.
- `Fits` accepts Marked on Shotgun and Bow. Add the def to the Void draw, give the effect info card text, and add a rated row to the doc's Current traditions table.
- English keys only. Keep the label distinct from vanilla's wording, as 08 asks.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05.

**Shared helpers:** The mote on the first mark goes through `LostEffects.ShowLanded` (lost-effect-rules 02).

## Acceptance criteria

- [ ] A hit from a fed weapon marks the target, and a hit on it from any other attacker then does 15% more.
- [ ] A second hit restarts the mark's timer and doesn't stack it; the mark ends 5 seconds after the last hit.
- [ ] A hungry weapon marks nothing, and a kill with it restores the effect.
- [ ] The mark survives a save and reload, and the info card shows the bonus, Marked and Otherworldly hunger.
- [ ] The def loads only with Anomaly and without config errors.
