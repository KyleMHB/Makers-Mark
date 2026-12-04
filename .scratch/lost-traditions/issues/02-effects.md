# 02: Lost tradition effects

**Status:** ready-for-agent

**Blocked by:** 01

**Recommended model:** sonnet

**Spec:** [Lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-lost-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** Each lost tradition def names one bespoke effect that no faction can roll. Build the first three or four from the spec's candidates: slower wear, self-repair over time, bonus damage against mechanoids, and less mass. Each effect has its own info-card line. An item with two lost traditions that share an effect has it once.

Self-repair can't rely on the item's own tick. In 1.7 an equipped weapon ticks only its verbs, and worn apparel doesn't tick its comps. Use a game component that sweeps colonists' gear every so often, plus a rare tick for items lying on the map.

Then write the Ancient flavour's defs: 8–12 lost traditions across the categories, each with a name, lore, a category, a stat and an effect that make sense together.

## Acceptance criteria

- [ ] Each effect works on an equipped weapon or worn apparel, and the info card shows it.
- [ ] Self-repair works while the item is in use and while it lies on the map.
- [ ] Two lost traditions with the same effect on one item give the effect once.
- [ ] 8–12 Ancient defs load without config errors, and each effect is used by at least one def.
