# 11: Shroud, with Pull

**Status:** ready-for-agent

**Blocked by:** 07 (Pull)

**Recommended model:** sonnet

**Spec:** [Void lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-anomaly-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`. This effect was agreed on 2026-12-05, after the spec, and is recorded in the doc's Void pool.

**What to build:** A ninth Void tradition and its effect. A Utility def (suggested stat `MakersMark_Utility_MoveSpeed`, 20–25%, three fragments, with a name and lore that fit dark study) with Shroud: darkness never works against the wearer. Its toll is Pull.

Darkness does three things to a pawn in 1.7. Shroud switches off all three for the wearer, each through `LostEffects.Worn`:

- **Mood.** `ThoughtWorker_Dark.CurrentStateInternal(Pawn p)` gives the "in darkness" thought. Postfix it to return inactive for a wearer.
- **Speed.** `StatPart_Glow` slows move speed, global work speed and reading in the dark (to 80% at no light) and lowers surgery success. Prefix its private `ActiveFor(Thing t)` to return false for a wearer; the stat's explanation reads the same method, so the card stays right.
- **Unnatural darkness.** `GameCondition_UnnaturalDarkness.AffectedByDarkness(Pawn)` picks who gets the `DarknessExposure` hediff that claws at them. Postfix it to return false for a wearer, and make sure a wearer who puts the item on while exposed loses the hediff (its `ShouldRemove`, or the gear sweep).

Notes:

- **Aim is not part of it.** Darkness only changes accuracy through Ideology precepts, which give bonuses in the dark. Leave them alone.
- **Unnatural darkness is the part to watch.** It makes one pawn safe in an event meant to pin the colony indoors. The relic-part cost and Pull are the price. If it proves too much in play, cut that part first and keep mood and speed.
- **The toll.** Map Shroud to Pull in the effect-to-toll table; it reuses 07's wear-time sweep and attachment.
- `Fits` accepts Shroud on Utility. Add the def to the Void draw, give the effect info card text that names all three parts, and add a rated row to the doc's Current traditions table.
- English keys only. Keep the label distinct from vanilla's wording, as 08 asks.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05. Other readers of `AffectedByDarkness` were not searched for: check before patching it.

## Acceptance criteria

- [ ] A wearer left in the dark gets no "in darkness" thought, and another pawn beside them does.
- [ ] A wearer's move speed and work speed in the dark match their speed in the light.
- [ ] Under unnatural darkness, a wearer standing in the dark gets no `DarknessExposure` and takes no damage from it; a pawn without the item does.
- [ ] Pull builds and gives withdrawal as in 07, and the info card shows the bonus, Shroud and Pull.
- [ ] The def loads only with Anomaly and without config errors.
