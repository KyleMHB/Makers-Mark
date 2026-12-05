# 03: Runic apparel grows with days worn

**Status:** ready-for-agent

**Blocked by:** 02

**Recommended model:** sonnet

**Spec:** [Runic lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-runic-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** A Runic tag on apparel grows with each day it is worn, by anyone, from the def's start to its cap over the def's day count (60 by default, in XML). It reuses 02's growth state, current-bonus accessor, info card line and awakening, with days worn as the deed. Days worn is the apparel default; a def that names another deed, such as the war-coat's hits absorbed (06), doesn't grow with days.

Worn apparel doesn't tick its comps in 1.7. Count wear time with a periodic sweep of worn gear, like the self-repair sweep the Ancient effects use.

## Acceptance criteria

- [ ] Worn Runic apparel gains one day's growth per day worn. Apparel lying on the map or in storage doesn't.
- [ ] The info card shows the current bonus, the cap and the progress in days.
- [ ] At the cap the item is fully awakened, with the same letter and card line as a weapon.
- [ ] Growth survives a change of wearer and a save and reload.
