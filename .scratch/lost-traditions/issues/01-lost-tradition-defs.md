# 01: Lost tradition defs and the world draw

**Status:** ready-for-agent

**Blocked by:** None (can start immediately)

**Recommended model:** opus

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** A lost tradition def: a name, lore text, a fixed category, and a stat bonus that works like a `CraftBonusDef` with a 20–25% range set per def. Effects come in ticket 02. Add two defs to test with.

At world generation, 2–4 lost traditions are drawn without repeats, and each rolls its bonus size once. A save from before this feature draws them on its first load. The colony doesn't know them yet.

A lost tradition is stored as a `Tradition` with an optional lost-tradition def, which takes part in `SameAs`. Faction traditions, colony traditions and existing saves read it as empty, so saved tags keep matching.

A dev action teaches the colony one of the drawn lost traditions, so this works before any fragment or quest exists. After that, colony masters craft gear in its category carrying its tag on items of any tech level, alongside other known traditions, and a non-master's craft doesn't get it. The tag takes a normal slot and follows the diminishing-returns rule. Unique and persona weapons never get it. The info card shows the tradition's name and its bonus.

## Acceptance criteria

- [ ] A new world draws 2–4 lost traditions with no repeats, each with a bonus inside its def's range.
- [ ] A save made before this change draws them on first load, and every existing tag, learned tradition and reforge order still matches as before.
- [ ] After the dev action, a colony master's craft in the category carries the tag on an item of any tech level; a non-master's doesn't; unique and persona weapons never do.
- [ ] The info card shows the lost tradition's name and bonus.
- [ ] Drawn and known lost traditions survive a save and reload.
