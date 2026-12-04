# 07: Makers and Takers: Self-made threshold

**Status:** ready-for-agent

**Blocked by:** 02

**Recommended model:** sonnet

**Spec:** [Colony speciality spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-colony-speciality.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** When Makers and Takers is loaded and the candidate's own ideoligion holds the Self-made meme (`GearOrigin_SelfMade`), the body of work in the founding, journeyman and change quests needs 8 items instead of 12. Detection is by defName, so Maker's Mark gains no dependency on Makers and Takers or Ideology.

## Acceptance criteria

- [ ] A Self-made candidate needs 8 items; a candidate without it needs 12.
- [ ] Switching to a candidate of another ideoligion updates the threshold.
- [ ] Without Makers and Takers or Ideology loaded, nothing errors and the threshold is 12.
