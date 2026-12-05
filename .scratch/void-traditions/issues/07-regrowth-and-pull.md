# 07: Regrowth, with Pull

**Status:** ready-for-agent

**Blocked by:** 05

**Recommended model:** sonnet

**Spec:** [Void lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-anomaly-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** The Regrowth effect and its toll, using 05's toll machinery.

- **Regrowth** (Armour, Clothing). The wearer's wounds heal about three times as fast, and one scar fades about every 10 days of wear. Scars only, not missing parts or other permanent conditions. Numbers in XML.
- **Pull.** Attachment builds over 15 days of wear by one pawn. Once attached, if that pawn stops wearing it for more than a day, for any reason including taking it off by choice, they get −5 mood for 3 days, then nothing. It doesn't come back, and attachment starts again from zero with the next wearer.
- **Wear time.** Worn apparel doesn't tick its comps in 1.7. Count wear with a periodic sweep of worn gear, like the self-repair sweep in `LostEffectsSweep`.
- **State on the inspect line and card,** such as "Attached" or "Attaching: 9 / 15 days". No letter or alert.
- **Saved on the tag.** The wear time, the attached pawn and the withdrawal state are saved on the item's tag. `Tradition.Copy()` lists its fields by hand, and every current caller copies a known tradition onto an item, so a tag added that way starts unattached. Keep these fields out of `SameAs`, so an attached tag still matches its tradition. Reforging the tag off loses them. If runic-traditions 02 is done, save them the way it saves growth.

**Shared helpers:** Regrowth's healing is a StatPart on `InjuryHealingFactor` read through `LostEffects.Worn` (lost-effect-rules 01), not a stat offset on the item, so two Regrowth pieces on one pawn heal no faster than one. It is a different effect from Faster healing (ancient-traditions 08), so a pawn wearing both gets both.

## Acceptance criteria

- [ ] Wearing Regrowth apparel speeds wound healing, and a scar fades after about 10 days of wear.
- [ ] Taking the item off before 15 days of wear brings no withdrawal.
- [ ] After 15 days, losing the item for over a day gives −5 mood for 3 days, once.
- [ ] Wear time and attachment survive a save and reload.
- [ ] No letter or alert is sent for the toll.
