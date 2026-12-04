# 08: Proving ritual

**Status:** ready-for-agent

**Blocked by:** 04, 07

**Recommended model:** sonnet

**Spec:** [Colony speciality spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-colony-speciality.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** With Makers and Takers loaded and the colony's primary ideoligion holding Self-made Loved (`GearOrigin_SelfMade_Loved`), a proving ritual can take the place of the judge's visit in the founding and change quests. The candidate crafts before the colony and the ritual's quality sets the chance of success. Success completes the quest as the visit would; failure reopens the stage after about 15 days. The ritual loads only when Makers and Takers is active.

## Acceptance criteria

- [ ] With Self-made Loved, the ritual is offered once the goals are met, as an alternative to the visit.
- [ ] A successful ritual completes the quest; a failed one reopens the stage after the cooldown.
- [ ] Without Makers and Takers, the ritual's defs don't load and nothing errors.
