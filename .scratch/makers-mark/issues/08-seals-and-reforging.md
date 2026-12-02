# 08: Seals and reforging

**Status:** ready-for-agent

**Blocked by:** 03, 06

**Recommended model:** sonnet

**Spec:** [Maker's Mark spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Depends on the Maker Record library (`E:\Coding\MakerRecord`); "Maker Record NN" refers to its tickets.

**What to build:** Add the faction seal item, sold in small numbers by friendly specialist traders. A colony master reforges an existing item at the smithy to add a known tradition's tag: it costs materials scaled by market value, work time and one seal of that faction. It fills a free slot or overwrites a filled one, and quality is never at risk.

## Acceptance criteria

- [ ] Friendly specialist traders stock a few seals.
- [ ] A master reforges a known tradition onto an item, using up one seal and the materials (harness case: capture a master, learn, craft, reforge a second tag).
- [ ] Reforging is refused without a seal, without a master, on unique or persona weapons, and above the faction's tech level.
- [ ] Overwriting a filled slot replaces that tag.
