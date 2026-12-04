# 06: Change quest and former specialities

**Status:** ready-for-agent

**Blocked by:** 03, 04

**Recommended model:** sonnet

**Spec:** [Colony speciality spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-colony-speciality.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** One year after the founding or the last change, the player can start a change quest from the quest or the colony's faction info. A colony master is the candidate; they make 12 items at Excellent or better and a Masterwork or Legendary in the chosen category, which may be the current one, then a judge visits. At the end the player picks a new trait, founding a new version of the colony tradition. The old one becomes a former speciality: masters still craft and reforge with it, but its size drops to two thirds, rounded down, once. Gear already made keeps the size it had. Failing or declining keeps the current speciality. If the candidate is lost, the successor must be a colony master; with none left, the quest pauses until there is one.

## Acceptance criteria

- [ ] The change quest can't start within a year of the founding or the last change.
- [ ] Completing it founds a new version and keeps the old at two thirds size; existing gear keeps its tag size.
- [ ] A same-category change leaves an item able to hold both old and new tags.
- [ ] Failing or declining keeps the current speciality.
- [ ] A later change doesn't reduce an older former speciality again.
- [ ] Former specialities and the cooldown survive a save and reload.
