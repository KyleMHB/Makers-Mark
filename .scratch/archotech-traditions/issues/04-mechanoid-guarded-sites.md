# 04: Mechanoids guard an Archotech chain's sites, and the last holds a persona core

**Status:** ready-for-agent

**Blocked by:** 01, void-traditions 04 (picking the site guard by flavour)

**Recommended model:** sonnet

**Spec:** [Archotech lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-archotech-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** An Archotech chain's guarded sites are guarded by mechanoids, and the last of them holds a persona core.

- **The guard.** The lost chain quest picks site parts by the `ItemStashQuestThreat` tag (`LostChainDefs.xml`), and Void 04 makes that pick depend on the flavour. In the same place, an Archotech site uses Core's `SleepingMechanoids` site part. With Royalty, it sometimes uses the `MechCluster` site part instead, at a chance set in XML.
- **When a site is guarded.** The quest already sets `siteThreatChance` to 1 or 0 on a condition. Keep that condition as it is and swap only what guards the site; don't make every Archotech site guarded.
- **The persona core.** The guarded site holding the last-but-one fragment (fragment 3 of 4 by default) also holds one persona core next to its fragment. Earlier sites don't.
- The sites' fragments and relic-part chance are otherwise unchanged. Ancient, Runic and Void sites keep their guards.

## Acceptance criteria

- [ ] An Archotech chain's guarded site spawns sleeping mechanoids, or with Royalty sometimes a mech cluster, and no item stash threat.
- [ ] Without Royalty, only sleeping mechanoids are used and nothing errors.
- [ ] The site holding the last-but-one fragment also holds exactly one persona core; earlier sites hold none.
- [ ] Sites of other flavours are unchanged.
