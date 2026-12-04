# 04: Fragments and decoding

**Status:** ready-for-agent

**Blocked by:** 01

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** A fragment item that names its lost tradition and its number (1, 2 or 3 of 3). Fragments can't be destroyed and can't be sold to traders, as vanilla protects quest items.

Once the colony holds all three fragments of a tradition, a researcher can study them at a research bench or hi-tech research bench over several days, and the hi-tech bench is faster. When the study ends, the colony knows the tradition, as with the dev action from ticket 01. Study time per bench goes in XML.

A dev action spawns a fragment of a chosen tradition and number, so this works before any quest exists.

## Acceptance criteria

- [ ] A fragment can't be damaged, burned or sold.
- [ ] Study is only possible with all three fragments of one tradition, at either bench; the hi-tech bench finishes sooner.
- [ ] Finishing the study adds the tradition to the colony's known traditions, and colony masters can reforge with it.
- [ ] A study in progress, and fragments on the map, survive a save and reload.
