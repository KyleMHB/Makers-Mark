# 04: Master rosters

**Status:** ready-for-agent

**Blocked by:** Maker Record 03, 01

**Recommended model:** opus

**Spec:** [Maker's Mark spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Depends on the Maker Record library (`E:\Coding\MakerRecord`); "Maker Record NN" refers to its tickets.

**What to build:** Add the master craftsman trait, which only spawns and is never earned. Each specialist faction keeps 1-3 named masters as real world pawns with high Crafting, the trait and the faction's tradition. Roster pawns are protected from world-pawn cleanup. The faction's tagged gear credits a roster master through the Maker Record hook, and the same masters appear in that faction's raids and caravans.

## Acceptance criteria

- [ ] Each specialist faction has 1-3 roster masters after world generation.
- [ ] Rosters and the gear crediting them survive save, reload and several world-pawn cleanup passes with no dangling references (harness case).
- [ ] Tagged gear from a specialist faction names one of its roster masters.
- [ ] A roster master can appear in a raid or caravan of their faction.
