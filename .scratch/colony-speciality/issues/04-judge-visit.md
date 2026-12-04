# 04: Judge visit

**Status:** ready-for-agent

**Blocked by:** 02

**Recommended model:** sonnet

**Spec:** [Colony speciality spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-colony-speciality.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** Once the founding quest's three goals are met, a judge visits for a few days to inspect the colony's work instead of the quest completing at once. The judge is a master from a non-hostile specialist faction, otherwise an elder of a non-hostile faction; if every faction is hostile, a wandering judge with no faction comes. When the judge leaves satisfied, the quest completes as in ticket 02. If the judge dies, the colony attacks them, or they leave early because of a siege, the visit stage reopens after about 15 days with the goals intact.

## Acceptance criteria

- [ ] The visit is offered only when all three goals are met.
- [ ] A completed visit completes the quest, grants the trait and opens the picker.
- [ ] Killing the judge reopens the visit after the cooldown, keeping the goals.
- [ ] With every faction hostile, a wandering judge comes.
- [ ] A visit in progress survives a save and reload.
