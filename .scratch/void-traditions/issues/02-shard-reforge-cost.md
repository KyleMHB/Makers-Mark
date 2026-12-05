# 02: Reforging a Void tradition uses up a shard

**Status:** ready-for-agent

**Blocked by:** 01

**Recommended model:** sonnet

**Spec:** [Void lost traditions spec](https://github.com/KyleMHB/mod-ideas/blob/main/specs/makers-mark-anomaly-traditions.md) (idea [#26](https://github.com/KyleMHB/mod-ideas/issues/26)). Where the spec lists an open question with a recommendation, build the recommendation.

**What to build:** Reforging with a Void tradition spends one of vanilla Anomaly's shards (`Shard`) in place of an ancient relic part.

- `Tradition` decides its supply through `NeedsRelicPart`, `SupplyDef`, `IsSupply`, `SupplyCount` and `SharesSupplyWith`. Make the supply depend on the tradition's flavour, so a Void tradition's supply is a shard. Archotech will need the same for persona cores, so shape it as one supply per flavour, not a Void special case.
- The reforge window's cost line, its "no supply" reason and its hint name the shard and say how to get one, as they do for relic parts and seals.
- Two Void traditions chosen in one reforge share the shard count, as relic parts do now.

## Acceptance criteria

- [ ] Reforging with a Void tradition uses up one shard and no relic part or seal.
- [ ] With no shard in reach, the reforge can't start, and the window says a shard is missing.
- [ ] Ancient and faction traditions still spend relic parts and seals exactly as before.
