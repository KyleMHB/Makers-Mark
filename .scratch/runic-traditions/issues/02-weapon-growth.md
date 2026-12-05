# 02: Runic weapons grow with kills

**Status:** ready-for-agent

**Blocked by:** 01

**Recommended model:** opus

**Spec:** [Runic lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-runic-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** A Runic tag on a weapon grows. Each qualifying kill made with it raises the bonus in a straight line from the def's start to its cap, over the def's kill count (50 by default). Everything goes in XML.

- **Growth belongs to the item's tag.** It is saved with the item and kept when the item passes to another wielder, a trader or a captor. Reforging the Runic tag off loses it. Reforging it on again starts at the start bonus.
- **What counts:** a kill of a hostile humanlike or mechanoid made with the weapon while someone wields it, whoever that is. Animals, prisoners and executions don't count.
- **One place gives the current bonus.** Today each tag stores one fixed percent, read in about ten places. Give the tag one accessor that returns the current bonus, growth included, and move every reader to it, so the stat, the info card and the reforge window agree. For faction, colony and Ancient tags it returns the stored percent, as now.
- **Info card:** the Runic tag's line shows the current bonus, the cap and the progress, such as "18% (22 / 50 kills)".
- **Fully awakened:** when the cap is reached, send one letter naming the item, and the card says it is fully awakened. The letter never repeats for that tag.

This is opus because a mistake here silently loses saved growth or changes existing tags' bonuses.

## Acceptance criteria

- [ ] Killing a hostile humanlike or mechanoid with a Runic weapon raises its bonus by one step. Killing an animal or a prisoner, or an execution, doesn't.
- [ ] The bonus stops at the cap. The awakening letter fires once and the card says fully awakened.
- [ ] The info card shows the current bonus, the cap and the kill progress.
- [ ] Growth survives a change of wielder and a save and reload.
- [ ] Reforging the Runic tag off and on again resets it to the start bonus.
- [ ] Faction, colony and Ancient tags, in new games and in saves from before this ticket, keep exactly the bonus they had.
