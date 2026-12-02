# 06: Learn traditions from masters

**Status:** ready-for-agent

**Blocked by:** 02, 04

**Recommended model:** sonnet

**Spec:** [Maker's Mark spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Depends on the Maker Record library (`E:\Coding\MakerRecord`); "Maker Record NN" refers to its tickets.

**What to build:** Traditions are known by the colony, with no limit. A "Learn tradition" prisoner interaction lets a warden learn a captured master's tradition over a few days, as Ideology's conversion works. A master who joins by any route teaches their tradition at once. Only masters can craft with faction tags: a master crafting gear the colony knows traditions for can apply them, within the item's slots and the era rule.

## Acceptance criteria

- [ ] A warden learns a captured master's tradition over a few days; the colony's known traditions list shows it.
- [ ] A recruited master's tradition is known at once.
- [ ] A colony master crafts an item carrying a known tradition; a non-master crafter cannot.
- [ ] Known traditions survive save and reload, and stay if the master leaves or the faction is destroyed.
