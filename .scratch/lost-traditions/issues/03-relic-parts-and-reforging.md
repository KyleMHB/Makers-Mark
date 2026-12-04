# 03: Ancient relic parts and reforging

**Status:** ready-for-agent

**Blocked by:** 01

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** A generic ancient relic part item. Reforging is the only way a lost tradition goes on gear. A master can reforge an item with a known lost tradition at the smithy, and the reforge uses up one relic part in place of a faction seal. The reforge dialog shows the part as the cost and blocks the order when the colony has none.

Relic parts drop in ancient dangers, at a rate set in XML. Tickets 05 and 06 add drops at the chain's sites.

## Acceptance criteria

- [ ] Reforging with a lost tradition uses up one relic part and no seal; reforging with a faction tradition still uses a seal.
- [ ] Without a relic part, the reforge order for a lost tradition can't be placed.
- [ ] Ancient dangers can drop relic parts, at a rate set in XML.
