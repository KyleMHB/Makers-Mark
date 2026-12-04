# 05: First fragment and the ancient site

**Status:** ready-for-agent

**Blocked by:** 03, 04

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** First fragments drop as loot from ancient dangers, on the home map or other settled maps, and, with Ideology, from hacked terminals in ancient complexes. A first fragment only drops for a drawn tradition whose chain hasn't started, and no first fragment drops within a cooldown, about 30 days, after the last one. Drop chances and the cooldown go in XML.

Finding a first fragment sends a letter naming the lost tradition with a line of its lore, and starts its quest. Several chains can run at once, one per tradition. The quest reveals a guarded ancient site on the world map, built from vanilla quest and site parts as in the Maker's Mark ADR on colony quests. The second fragment is inside, and the site can drop relic parts.

## Acceptance criteria

- [ ] An ancient danger can drop a first fragment, and so can a hacked ancient complex terminal when Ideology is loaded.
- [ ] No first fragment drops for a tradition whose chain has started, or within the cooldown.
- [ ] Finding it sends the letter and starts the quest, which reveals the ancient site with the second fragment inside.
- [ ] Without Ideology, nothing errors and ancient dangers still drop first fragments.
- [ ] The chain's progress and the cooldown survive a save and reload.
