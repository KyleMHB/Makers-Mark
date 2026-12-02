# 07: Licenses and quest rewards

**Status:** ready-for-agent

**Blocked by:** 06

**Recommended model:** sonnet

**Spec:** [Maker's Mark spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Depends on the Maker Record library (`E:\Coding\MakerRecord`); "Maker Record NN" refers to its tickets.

**What to build:** A specialist faction's traders occasionally sell a rare license that teaches the colony its tradition, and a rare quest offers a tradition as a reward. A licensed tradition can be owned before any master arrives; it is usable once one does.

## Acceptance criteria

- [ ] A trader of a specialist faction can stock a license; buying it adds the tradition.
- [ ] A quest reward can grant a tradition.
- [ ] Both routes are rare by default and their rates are in XML for tuning.
