# 03: Quality slots and stacking

**Status:** ready-for-agent

**Blocked by:** 02

**Recommended model:** sonnet

**Spec:** [Maker's Mark spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Depends on the Maker Record library (`E:\Coding\MakerRecord`); "Maker Record NN" refers to its tickets.

**What to build:** Quality sets how many tags an item can hold: 1 for Awful to Normal, 2 for Good and Excellent, 3 for Masterwork, 4 for Legendary. The colony's own origin mark takes no slot. Tags boosting different stats stack in full; repeats of the same stat shrink (100%, then 50%, and so on).

## Acceptance criteria

- [ ] Slot counts per quality match the spec's table (harness case).
- [ ] Two tags on different stats both apply in full; two on the same stat give 100% + 50%, and the info card explains it.
- [ ] A `perf.*` case times stat calculations for a 30-pawn colony each carrying 4-tag gear, at a stated budget.
