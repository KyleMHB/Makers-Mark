# 02: Founding quest: goals and completion

**Status:** done

**Blocked by:** 01

**Recommended model:** sonnet

**Spec:** [Colony speciality spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-colony-speciality.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** On the first day of a new game, and on the first load of a save the mod is added to, a letter offers the founding quest. The player picks a gear category and names a candidate who is not already a master. The quest tracks three goals in any order: the candidate has Crafting 14; the candidate has crafted 12 items at Excellent or better in the category while a colonist and while the candidate; the candidate has crafted a Masterwork or Legendary in the category. Progress shows where the player can read it, such as "Blades: 7/12".

For now the quest completes as soon as all three goals are met (ticket 04 adds the visit). The candidate gains the master craftsman trait and a picker lists the category's traits. Picking one founds the colony speciality from ticket 01 with a size rolled in the trait's range. The picker also offers to decline: the quest fails and a new founding quest starts with every goal reset and the category picked again. If the picker is closed, the founding stays pending and can be reopened from the quest.

## Acceptance criteria

- [x] A new game and a save the mod is added to each get the founding quest once.
- [x] Only the candidate's Excellent-or-better items in the category count; items from before they were the candidate don't.
- [x] The goals tick off in any order, and items made before Crafting 14 count.
- [x] Completion grants the trait and opens the picker; the chosen trait's size is within range and founds the speciality.
- [x] Declining resets everything and starts a new quest.
- [x] A closed picker can be reopened, and quest progress and a pending founding survive a save and reload.

## Comments

2026-12-04: Confirmed by the user. If the founding master dies or leaves before choosing a trait, the picker offers only Decline, which restarts the founding quest. The quest makes one master, so "any living master made by this quest" leaves no one else to choose.
