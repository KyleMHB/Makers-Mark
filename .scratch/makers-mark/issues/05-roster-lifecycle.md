# 05: Roster lifecycle

**Status:** ready-for-agent

**Blocked by:** 04

**Recommended model:** opus

**Spec:** [Maker's Mark spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Depends on the Maker Record library (`E:\Coding\MakerRecord`); "Maker Record NN" refers to its tickets.

**What to build:** When a master dies, joins the player or is held prisoner, the faction generates a replacement after about one in-game year, up to its cap. A released master goes back on the roster. When a faction is destroyed, its living masters stop being roster pawns and lose cleanup protection; tags, traditions and records stay. Factions added mid-game roll a specialty and build a roster when they're added.

## Acceptance criteria

- [ ] A killed master is replaced after the cooldown, not before (harness case).
- [ ] A released prisoner master rejoins their roster.
- [ ] Destroying a faction drops its roster without breaking items that name its masters.
- [ ] A faction added mid-game gets a specialty and roster.
