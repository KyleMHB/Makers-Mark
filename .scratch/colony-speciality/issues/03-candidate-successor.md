# 03: Candidate successor and switching

**Status:** ready-for-agent

**Blocked by:** 02

**Recommended model:** sonnet

**Spec:** [Colony speciality spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-colony-speciality.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** When the candidate dies, is kidnapped, is banished or leaves the colony, the quest asks the player to name a successor. The player can also switch candidate at any time. The successor needn't be eligible yet. The body of work count carries over; Crafting 14 and the masterpiece are personal, so the successor must meet them. A rescued candidate doesn't get their place back automatically, but the player can switch back to them.

## Acceptance criteria

- [ ] Killing the candidate asks for a successor; the item count carries over and the Crafting 14 and masterpiece goals reset to the successor's own.
- [ ] Kidnapping, banishment and leaving the colony each ask for a successor.
- [ ] A voluntary switch behaves the same way.
- [ ] The successor's later Excellent-or-better items in the category add to the carried count.
