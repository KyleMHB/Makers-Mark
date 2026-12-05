# 05: Agony, and tolls with Unease

**Status:** ready-for-agent

**Blocked by:** 01

**Recommended model:** sonnet

**Spec:** [Void lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-anomaly-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** The Agony effect, and the toll machinery the other two Void effects reuse, with its first toll, Unease.

- **Agony** (Pistol, Rifle). Each hit with the weapon adds psychic pain to the target: a hediff that adds pain without damage, fades over about an hour, and stacks to about +30% pain. Mechanoids and pawns that feel no pain are immune. Numbers in XML, beside the other effect settings.
- **Tolls.** Each Void effect has one fixed toll: Agony has Unease, Lifedrain has Otherworldly hunger, Regrowth has Pull. Map effect to toll in one place. The info card shows the toll under the effect, and the item's inspect line shows the toll's state. Tolls send no letters or alerts.
- **Unease.** A flat −3 mood thought on whoever wields the item, colonist or not, while it's equipped. The thought names the item.
- **The toll rule** for 06 and 07 too: a toll never escalates and costs at most −5 mood.

**Shared helpers:** Call `LostEffects.ShowLanded` (lost-effect-rules 02) when Agony is first applied to a target, not on each stack.

## Acceptance criteria

- [ ] A hit with an Agony weapon adds pain to a pawn that feels it, fading over time and never above the cap; a mechanoid or a pawn without pain gets nothing.
- [ ] Wielding an Agony weapon gives a flat −3 mood thought that ends when it's unequipped.
- [ ] The info card shows the bonus, Agony and Unease.
- [ ] No letter or alert is sent for the toll.
