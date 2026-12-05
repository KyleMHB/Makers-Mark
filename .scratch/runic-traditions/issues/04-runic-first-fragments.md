# 04: Runic first fragments

**Status:** ready-for-agent

**Blocked by:** 01

**Recommended model:** sonnet

**Spec:** [Runic lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-runic-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** Runic first fragments turn up in play.

- **A successful relic hunt:** when Ideology's relic hunt quest ends in success (vanilla records the `RelicHuntSuccess` history event), the colony gets a guaranteed first fragment for an unstarted Runic tradition, if one exists and the shared cooldown has passed. The fragment arrives with the colony as a found fragment, so its letter is sent and its quest starts.
- **Ancient dangers:** the existing first-fragment loot roll in an ancient danger draws from unstarted Ancient and Runic traditions, at its existing rate. The spec says "both flavours" because it was written when there were two; Void and Archotech traditions have their own sources and never come from this roll or from a relic hunt, whether or not their tickets are built yet. Pick by a list of flavours the roll allows, not by "every flavour".
- **Terminals stay Ancient-only.** Hacked terminals in Ideology's ancient complexes drop only Ancient first fragments, as now.
- Both sources respect the 30-day cooldown shared with Ancient traditions.

## Acceptance criteria

- [ ] A successful relic hunt gives one Runic first fragment and starts its quest. A failed or expired hunt gives nothing.
- [ ] A relic hunt inside the cooldown, or with no unstarted Runic tradition left, gives nothing and doesn't error.
- [ ] An ancient danger's loot roll can produce an Ancient or a Runic fragment with Ideology, and only Ancient without it.
- [ ] Neither source ever drops a Void or Archotech fragment.
- [ ] A terminal never drops a Runic fragment.
