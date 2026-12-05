# 08: Soothe aura and Calm mind

**Status:** ready-for-agent

**Blocked by:** 01

**Recommended model:** sonnet

**Spec:** [Archotech lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-archotech-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** Two apparel effects.

- **Soothe aura** (Headgear, Armour, Utility). Colonists within a few cells of the wearer get a small mood lift, like a weak psychic soother. The radius and size go in XML.
  - **Check first** how the psychic soother applies its effect in 1.7, and reuse that rather than writing a new aura.
  - The wearer counts as near themself.
- **Calm mind** (Headgear). The wearer's mental break threshold falls, so it takes worse mood to break.
  - **Check first** that `MentalBreakThreshold` is the stat to change in 1.7, and that apparel can offset it.
- Each has an info card line, as the other apparel effects do.

**Shared helpers:** Calm mind is a StatPart read through `LostEffects.OnPawn` (lost-effect-rules 01), not a stat offset on the item, and Soothe aura gives each colonist its lift once however many wearers are near.

## Acceptance criteria

- [ ] Colonists near a Soothe aura wearer get the mood lift, and lose it when they move away or it's taken off.
- [ ] A Calm mind wearer's mental break threshold is lower while it's worn, and restored when it's taken off.
- [ ] The info card shows each effect.
