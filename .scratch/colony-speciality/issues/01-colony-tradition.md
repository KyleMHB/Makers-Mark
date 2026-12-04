# 01: Colony tradition

**Status:** ready-for-agent

**Blocked by:** None (can start immediately)

**Recommended model:** opus

**Spec:** [Colony speciality spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-colony-speciality.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** The colony can hold a speciality of its own: a tradition of the player faction with a version number. A dev action founds one directly for a chosen category and trait, so this works before any quest exists. Colony masters then craft gear in that category carrying the colony's tag, alongside learned traditions, and reforge with it without spending a seal. The colony's tradition has no tech cap. The faction info for the player's colony shows its speciality.

Two traditions now count as the same only when faction, category and version all match. Faction traditions and traditions in existing saves read as version 0, so saved tags keep matching. A reforge order may pick two colony traditions of different versions: the "no faction twice" rule treats them as different.

## Acceptance criteria

- [ ] The dev action founds a colony speciality; a colony master's craft in that category carries the colony tag, and a non-master's does not.
- [ ] Reforging with the colony tradition spends no seal; reforging with a faction tradition still does.
- [ ] The colony tradition goes on items of any tech level in its category.
- [ ] A save made before this change loads with every existing tag, learned tradition and reforge order intact and matching as before.
- [ ] Two colony traditions in the same category with different versions can both sit on one item and both be picked in one reforge order.
- [ ] The colony speciality survives a save and reload.
