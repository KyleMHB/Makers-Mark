# 09: Unblinking, with Unease

**Status:** ready-for-agent

**Blocked by:** 05 (the toll machinery and Unease)

**Recommended model:** sonnet

**Spec:** [Void lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-anomaly-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)) and this repo's `docs/lost-traditions.md`. This effect was agreed on 2026-12-05, after the spec, and is recorded in the doc's Void pool.

**What to build:** A seventh Void tradition and its effect. A Headgear def (suggested stat `MakersMark_Armour_Sharp`, 20–25%, three fragments, with a name and lore that fit dark study) with Unblinking: hostile invisible pawns near the wearer are made visible. Its toll is Unease.

- **The effect.** On the 250-tick gear sweep, for each pawn wearing it, look through `pawn.Map.mapPawns.AllPawnsSpawned` for pawns within a radius (suggested 12 cells, with the other effect numbers) that are `HostileTo` the wearer and `IsPsychologicallyInvisible()` (`RimWorld.InvisibilityUtility`), and call `GetInvisibilityComp()?.BecomeVisible()` on each.
- **Hostiles only.** Colonists hidden by an invisibility psycast use the same comp class (`HediffComp_Invisibility`), on the `PsychicInvisibility` hediff. Don't reveal them.
- **It doesn't last, by design.** A sightstealer hides again 1,200 ticks after it was last revealed, and a revenant when it next wanders or escapes. The sweep reveals them again while they stay in range.
- **Don't spam.** `BecomeVisible` already does nothing for a visible pawn, and the sightstealer's own "revealed" message has a cooldown. Check in play that a sightstealer pack near the wearer gives one howl and message, not one every sweep.
- **The sweep covers colonists' gear only.** That is fine: only the colony's wearer needs it.
- **The toll.** Map Unblinking to Unease in 05's effect-to-toll table. 05 words Unease for a wielder; make it cover a wearer too, with the thought naming the item. A pawn wearing this and wielding an Agony weapon still has one −3 thought, per 05's once-per-pawn rule.
- Add the def to the Void draw, so a world draws its 1–2 from seven or more. Add the effect to `LostEffect`, let `Fits` accept it only on Headgear, give it info card text, and add a rated row to the doc's Current traditions table.
- English keys only. Keep the label distinct from vanilla's wording, as 08 asks.

Game facts were read from the decompiled 1.7 `Assembly-CSharp.dll` on 2026-12-05. A revealed revenant was not traced through every state change: watch one in play.

## Acceptance criteria

- [ ] An invisible hostile sightstealer within the radius of the wearer becomes visible within one sweep, and colonists can target it.
- [ ] One outside the radius stays invisible, and so does an invisible colonist beside the wearer.
- [ ] A revealed revenant keeps hunting, escaping and hiding without errors.
- [ ] The wearer has the −3 Unease thought while the headgear is on, and the info card shows the bonus, Unblinking and Unease.
- [ ] The def loads only with Anomaly and without config errors.
