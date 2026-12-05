# 02: Reforging an Archotech tradition uses up a persona core

**Status:** ready-for-agent

**Blocked by:** 01, void-traditions 02 (one supply per flavour)

**Recommended model:** sonnet

**Spec:** [Archotech lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-archotech-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** Reforging with an Archotech tradition spends one vanilla persona core (`AIPersonaCore`) in place of an ancient relic part.

- Void 02 makes a tradition's supply depend on its flavour. Set the Archotech flavour's supply to the persona core there; don't add a special case.
- The reforge window's cost line, its "no supply" reason and its hint name the persona core and say how to get one: exotic traders, quest rewards, and the chain's last guarded site.
- The reforge job takes a persona core from storage the way it takes a relic part now.

## Acceptance criteria

- [ ] Reforging with the Archotech tradition uses up one persona core and no relic part or seal.
- [ ] With no persona core in reach, the reforge can't start, and the window says a persona core is missing.
- [ ] Ancient, Runic, Void and faction traditions still spend what they did before.
