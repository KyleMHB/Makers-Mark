# 06: Psychic attunement and Psychic ward

**Status:** ready-for-agent

**Blocked by:** 05 (ward's immunity to daze needs the daze hediff)

**Recommended model:** sonnet

**Spec:** [Archotech lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-archotech-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** Two apparel effects.

- **Psychic attunement.** The wearer's `PsychicSensitivity` rises by an amount set in XML. It's a real choice: psycasts and soothes get stronger, and so do drones.
- **Psychic ward.**
  - The wearer is immune to the mood effects of psychic drones.
  - The wearer can't be dazed (05).
  - Vanilla `PsychicShock` on the wearer lasts half as long.
- **Check first** how drone immunity is best done in 1.7: through the psychic drone thought's worker, or another route that doesn't touch the wearer's sensitivity. Lowering sensitivity would also weaken soothes and psycasts, which the spec doesn't ask for.
- Each has an info card line, as the other apparel effects do.

**Shared helpers:** Attunement is a StatPart on `PsychicSensitivity` read through `LostEffects.Worn` (lost-effect-rules 01), not a stat offset on the item, so two attunement pieces on one pawn raise it once. Ward's checks read `Worn` too.

## Acceptance criteria

- [ ] Wearing attunement apparel raises psychic sensitivity, and taking it off restores it.
- [ ] Under a psychic drone, a ward wearer gets no drone mood thought; others still do.
- [ ] A ward wearer can't be dazed, and psychic shock on them lasts half as long.
- [ ] The info card shows each effect.
